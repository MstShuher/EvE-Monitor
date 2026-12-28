// ================================================================
// Проверка пилотов на zKillboard: ник -> ID через ESI (официальный сервис CCP) -> статистика убийств.
// Работает в отдельном потоке, результаты хранятся в данные\zkillboard.csv.
// ================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveMonitor
{
    // ---------------- проверка пилота на zKillboard (только чтение открытых данных) ----------------
    static class Intel
    {
        class Rec { public string Text = "проверяю…"; public long Id; public int Kills = -1, Losses, Danger = -1, Solo; public DateTime When; public bool Done; }
        static readonly Dictionary<string, Rec> cache = new Dictionary<string, Rec>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, int> reads = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static readonly Queue<string> q = new Queue<string>();
        static Thread th; static string file; static volatile bool dirty; static DateTime lastSave = DateTime.Now;
        const string UA = "EVE-Monitor/1.0 (personal read-only intel)";

        // ник без тикера корпорации и лишних знаков (ники EVE: латиница, цифры, пробел, ' - .)
        public static string Clean(string n)
        {
            n = Regex.Replace(n ?? "", @"\[[^\]]*\]|<[^>]*>|\([^)]*\)", " ").TrimEnd('*', ' ').Replace('\u2018', '\'').Replace('\u2019', '\'').Replace('`', '\'');
            // похожие русские буквы -> латинские; если остались другие нелатинские буквы, ник прочитан неверно - не проверяем
            const string cyr = "АВЕКМНОРСТХаеорсух", lat = "ABEKMHOPCTXaeopcyx";
            n = new string(n.Select(c => { int k = cyr.IndexOf(c); return k >= 0 ? lat[k] : c; }).ToArray());
            if (Regex.IsMatch(n, @"[^\x00-\x7F]")) return "";
            n = Regex.Replace(n, @"[^A-Za-z0-9 '\-.]", " ");
            return Regex.Replace(n, @"\s+", " ").Trim(' ', '.', '-', '\'');
        }

        // загрузка сохранённых результатов из данные\zkillboard.csv
        public static void Init(string dataDir)
        {
            file = Path.Combine(dataDir, "zkillboard.csv");
            if (!File.Exists(file)) return;
            try
            {
                foreach (var l in File.ReadAllLines(file, Encoding.UTF8).Skip(1))
                {
                    var p = l.Split(';'); if (p.Length < 8) continue;
                    var r = new Rec { Id = long.Parse(p[1]), Kills = int.Parse(p[2]), Losses = int.Parse(p[3]), Danger = int.Parse(p[4]), Solo = int.Parse(p[5]),
                        When = DateTime.ParseExact(p[6], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Text = p[7], Done = true };
                    cache[p[0]] = r;
                }
            }
            catch { }
        }
        // сохранить результаты не чаще раза в 20 секунд
        public static void SaveIfDue()
        {
            if (!dirty || file == null || (DateTime.Now - lastSave).TotalSeconds < 20) return;
            dirty = false; lastSave = DateTime.Now;
            var sb = new StringBuilder("Ник;ID;Убийств;Потерь;Опасность %;Соло;Проверено;Итог\r\n");
            lock (cache) foreach (var kv in cache.Where(k => k.Value.Done && k.Value.Id > 0))
                sb.Append(kv.Key + ";" + kv.Value.Id + ";" + kv.Value.Kills + ";" + kv.Value.Losses + ";" + kv.Value.Danger + ";" + kv.Value.Solo + ";" +
                          kv.Value.When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ";" + kv.Value.Text.Replace(";", ",") + "\r\n");
            try { File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true)); } catch { }
        }

        // результат проверки; ник отправляется на проверку, когда он прочитан одинаково 2 раза
        public static string Text(string raw)
        {
            string n = Clean(raw); if (n.Length < 3 || n.Length > 37) return "";
            lock (cache)
            {
                Rec r;
                if (cache.TryGetValue(n, out r))
                {
                    if (r.Done && (DateTime.Now - r.When).TotalHours > 24) { r.Done = false; r.When = DateTime.Now; lock (q) q.Enqueue(n); Start(); }
                    return r.Text;
                }
                int k; reads.TryGetValue(n, out k); reads[n] = k + 1;
                if (reads.Count > 5000) reads.Clear();
                if (k + 1 < 2) return "";
                cache[n] = new Rec(); lock (q) q.Enqueue(n); Start();
                return "проверяю…";
            }
        }
        // результат без постановки в очередь (для журнала)
        public static string Peek(string raw)
        {
            string n = Clean(raw); Rec r;
            lock (cache) return cache.TryGetValue(n, out r) ? r.Text : "";
        }
        // проверка этого ника уже закончена
        public static bool IsDone(string raw)
        {
            string n = Clean(raw); Rec r;
            lock (cache) return cache.TryGetValue(n, out r) && r.Done;
        }

        // запуск фонового потока проверок (один раз)
        static void Start()
        {
            lock (q) { if (th != null) return; th = new Thread(Run) { IsBackground = true }; th.Start(); }
        }
        // HTTPS-запрос (GET или POST с JSON), ответ текстом
        static string Http(string url, string post)
        {
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.UserAgent = UA; rq.Timeout = 12000; rq.ReadWriteTimeout = 12000;
            rq.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (post != null)
            {
                rq.Method = "POST"; rq.ContentType = "application/json";
                var b = Encoding.UTF8.GetBytes(post); using (var s = rq.GetRequestStream()) s.Write(b, 0, b.Length);
            }
            using (var rs = (HttpWebResponse)rq.GetResponse())
            using (var rd = new StreamReader(rs.GetResponseStream(), Encoding.UTF8)) return rd.ReadToEnd();
        }
        // число из JSON-ответа (0, если поля нет)
        static int I(Dictionary<string, object> d, string k)
        {
            object v; if (d == null || !d.TryGetValue(k, out v) || v == null) return 0;
            try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }
        // фоновый поток: берём ник из очереди -> ESI (ID пилота) -> zKillboard (статистика); пауза между запросами
        static void Run()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
            while (true)
            {
                string n = null; lock (q) if (q.Count > 0) n = q.Dequeue();
                if (n == null) { Thread.Sleep(300); continue; }
                Rec r; lock (cache) if (!cache.TryGetValue(n, out r)) continue;
                try
                {
                    var d = ser.DeserializeObject(Http("https://esi.evetech.net/latest/universe/ids/?datasource=tranquility", "[\"" + n.Replace("\\", "").Replace("\"", "") + "\"]")) as Dictionary<string, object>;
                    long id = 0;
                    object chars;
                    if (d != null && d.TryGetValue("characters", out chars) && chars is object[] && ((object[])chars).Length > 0)
                        id = Convert.ToInt64(((Dictionary<string, object>)((object[])chars)[0])["id"], CultureInfo.InvariantCulture);
                    if (id == 0) { r.Text = "нет такого пилота (ник прочитан с ошибкой?)"; r.Kills = -1; }
                    else
                    {
                        Thread.Sleep(1100);   // zKillboard просит не спешить
                        var s = ser.DeserializeObject(Http("https://zkillboard.com/api/stats/characterID/" + id + "/", null)) as Dictionary<string, object>;
                        int kills = I(s, "shipsDestroyed"), losses = I(s, "shipsLost"), danger = I(s, "dangerRatio"), solo = I(s, "soloKills");
                        r.Id = id; r.Kills = kills; r.Losses = losses; r.Danger = danger; r.Solo = solo;
                        r.Text = kills + losses == 0 ? "чистый (нет убийств и потерь)" :
                            "убийств " + kills + ", потерь " + losses + ", опасность " + danger + "%, соло " + solo + (kills >= 300 && danger >= 70 ? " — ОПАСНЫЙ" : "");
                    }
                    r.Done = true; r.When = DateTime.Now; dirty = true;
                }
                catch
                {
                    r.Text = "zKillboard не ответил"; r.Done = true; r.When = DateTime.Now.AddHours(-23.9);   // повторим через несколько минут
                }
                Thread.Sleep(1100);
            }
        }
    }
}
