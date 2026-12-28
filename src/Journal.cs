// ================================================================
// Журнал «кого видел»: каждое появление игрока на обзорке.
// Пишет данные\журнал игроков.csv (все появления) и данные\игроки.csv (сводка по нику).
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
    // ---------------- журнал «кого видел» ----------------
    static class Journal
    {
        class Ent { public string Name, First, Last, Ship, Who, Seen, Intel; public int Count; }
        class Pend { public DateTime T; public string Obs, Name, Ship, Who, Color, Dist; }
        static readonly Dictionary<string, Ent> sum = new Dictionary<string, Ent>();
        static readonly Dictionary<string, DateTime> recent = new Dictionary<string, DateTime>();
        static readonly List<Pend> pend = new List<Pend>();
        static string dir; static bool dirty; static DateTime lastSave = DateTime.Now;
        static string Key(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"\[[^\]]*\]|[^\p{L}\p{N}]", ""); }
        static string C(string s) { s = s ?? ""; return (s.Contains(";") || s.Contains("\"")) ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }
        static string P(string s) { return (s ?? "").Replace(";", ","); }

        // загрузка сводки из данные\игроки.csv
        public static void Init(string dataDir)
        {
            dir = dataDir;
            string f = Path.Combine(dir, "игроки.csv");
            if (!File.Exists(f)) return;
            try
            {
                foreach (var l in File.ReadAllLines(f, Encoding.UTF8).Skip(1))
                {
                    var p = l.Split(';'); if (p.Length < 8) continue;
                    int c; int.TryParse(p[3], out c);
                    sum[Key(p[0])] = new Ent { Name = p[0], First = p[1], Last = p[2], Count = c, Ship = p[4], Who = p[5], Seen = p[6], Intel = p[7] };
                }
            }
            catch { }
        }

        // игрок на обзорке: в журнал одна строка на появление (повтор не раньше чем через 10 минут)
        public static void Note(string obs, string name, string ship, string who, string color, string dist)
        {
            string k = Key(name); if (k.Length < 2) return;
            var now = DateTime.Now;
            lock (sum)
            {
                foreach (var o in recent.Keys.ToList()) if ((now - recent[o]).TotalMinutes > 10) recent.Remove(o);
                string rk = obs + "|" + k;
                string hit = recent.Keys.FirstOrDefault(x => x == rk || (x.StartsWith(obs + "|") && k.Length > 4 && Engine.Lev(x.Substring(obs.Length + 1), k) <= 2));
                if (hit != null) { recent.Remove(hit); recent[rk] = now; return; }
                recent[rk] = now;
                pend.Add(new Pend { T = now, Obs = obs, Name = name, Ship = ship, Who = who, Color = color, Dist = dist });
                Ent e;
                if (!sum.TryGetValue(k, out e)) { e = new Ent { Name = name, First = now.ToString("yyyy-MM-dd HH:mm:ss") }; sum[k] = e; }
                e.Last = now.ToString("yyyy-MM-dd HH:mm:ss"); e.Count++; e.Ship = ship; e.Who = who;
                if (("," + e.Seen + ",").IndexOf("," + obs + ",") < 0) e.Seen = string.IsNullOrEmpty(e.Seen) ? obs : e.Seen + "," + obs;
                dirty = true;
            }
        }

        // записываем, когда пришёл ответ zKillboard (или через 20 секунд)
        public static void Flush()
        {
            if (dir == null) return;
            var sb = new StringBuilder();
            lock (sum)
            {
                foreach (var p in pend.ToList())
                {
                    if (!Intel.IsDone(p.Name) && (DateTime.Now - p.T).TotalSeconds < 20) continue;
                    string intel = Intel.Peek(p.Name);
                    sb.Append(p.T.ToString("yyyy-MM-dd") + ";" + p.T.ToString("HH:mm:ss") + ";" + C(p.Obs) + ";" + C(p.Name) + ";" + C(p.Ship) + ";" + C(p.Who) + ";" + C(p.Color) + ";" + C(p.Dist) + ";" + C(intel) + "\r\n");
                    Ent e; if (sum.TryGetValue(Key(p.Name), out e) && intel.Length > 0) e.Intel = intel;
                    pend.Remove(p); dirty = true;
                }
            }
            if (sb.Length > 0)
            {
                string f = Path.Combine(dir, "журнал игроков.csv");
                try
                {
                    bool nw = !File.Exists(f);
                    File.AppendAllText(f, (nw ? "Дата;Время;Кто видел;Ник;Корабль;Кто;Цвет ника;Расстояние;zKillboard\r\n" : "") + sb, new UTF8Encoding(nw));
                }
                catch { }
            }
            if (dirty && (DateTime.Now - lastSave).TotalSeconds > 30)
            {
                dirty = false; lastSave = DateTime.Now;
                var s = new StringBuilder("Ник;Первый раз;Последний раз;Сколько раз видели;Последний корабль;Кто;Кто видел;zKillboard\r\n");
                lock (sum) foreach (var e in sum.Values.OrderByDescending(x => x.Last))
                    s.Append(P(e.Name) + ";" + e.First + ";" + e.Last + ";" + e.Count + ";" + P(e.Ship) + ";" + P(e.Who) + ";" + P(e.Seen) + ";" + P(e.Intel) + "\r\n");
                try { File.WriteAllText(Path.Combine(dir, "игроки.csv"), s.ToString(), new UTF8Encoding(true)); } catch { }
            }
        }
    }
}
