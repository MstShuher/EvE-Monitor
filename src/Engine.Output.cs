// ================================================================
// ДВИЖОК, часть 6: вывод данных.
// CSV по персонажам, история, общий файл живые_данные.json, поток.jsonl, таблица.html и HTTP http://localhost:8765/.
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
    partial class Engine
    {
        // ---------- вывод ----------
        static string Csv(string s) { return (s.Contains(";") || s.Contains("\"")) ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }
        static string H(string s) { return WebUtility.HtmlEncode(s ?? ""); }
        static string J(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ") + "\""; }

        // запись «целиком или никак»: читающая программа никогда не увидит половину файла
        static void WriteAtomic(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(tmp, path, null, true); else File.Move(tmp, path);
                    return;
                }
                catch (IOException) { Thread.Sleep(15); }
                catch (UnauthorizedAccessException) { Thread.Sleep(15); }
            }
        }
        static void WriteBom(string path, string text) { WriteAtomic(path, "\uFEFF" + text); }

        // наши дополнительные колонки к колонкам игры (кто, цвет, zKillboard, опасность ...)
        public static List<string> ExtraCols(Table t)
        {
            if (t.Key == "overview") return new List<string> { "Игрок", "Кто", "Цвет ника", "Метка", "zKillboard" };
            if (t.Key == "probes") return new List<string> { "Статус", "Значок", "Фон" };
            if (t.Key == "dscan") return new List<string> { "Опасность" };
            return new List<string>();
        }
        // значения дополнительных колонок для строки i
        public static List<string> ExtraVals(Table t, int i)
        {
            var f = t.Info.Count > i ? t.Info[i] : new RowInfo();
            if (t.Key == "overview") return new List<string> { f.Player ? "да" : "нет", f.Player ? f.Who : "", f.TextColor, f.TagColor, f.Player ? f.Intel : "" };
            if (t.Key == "probes") return new List<string> { f.Who, f.TagColor, f.BgColor };
            if (t.Key == "dscan") return new List<string> { f.Danger };
            return new List<string>();
        }

        // после скана: CSV персонажа, история, данные окна для общего файла, затем Publish
        public void Output(List<Table> tables, DateTime time, long ms)
        {
            Seq++; LastTables = tables;
            string ts = time.ToString("yyyy-MM-dd HH:mm:ss.fff");
            bool hist = On("история", true);
            string cdir = ClientDir, hdir = Path.Combine(cdir, "история");
            if (hist) Directory.CreateDirectory(hdir);
            foreach (var t in tables)
            {
                var cols = t.Cols.Concat(ExtraCols(t)).ToList();
                var sb = new StringBuilder();
                sb.AppendLine("Время;" + string.Join(";", cols.Select(Csv)));
                for (int i = 0; i < t.Rows.Count; i++) sb.AppendLine(ts + ";" + string.Join(";", t.Rows[i].Concat(ExtraVals(t, i)).Select(Csv)));
                WriteBom(Path.Combine(cdir, t.Title + ".csv"), sb.ToString());
                if (hist && t.Rows.Count > 0 && t.Changed)
                {
                    string hf = Path.Combine(hdir, t.Title + " " + time.ToString("yyyy-MM-dd") + ".csv");
                    var hs = new StringBuilder();
                    string head = "Время;" + string.Join(";", cols.Select(Csv));
                    string lastHead = null;
                    if (File.Exists(hf)) lastHead = File.ReadLines(hf, Encoding.UTF8).LastOrDefault(l => l.StartsWith("Время;"));
                    if (lastHead != head) hs.AppendLine(head);
                    for (int i = 0; i < t.Rows.Count; i++) hs.AppendLine(ts + ";" + string.Join(";", t.Rows[i].Concat(ExtraVals(t, i)).Select(Csv)));
                    try { File.AppendAllText(hf, hs.ToString(), new UTF8Encoding(!File.Exists(hf))); } catch { }
                }
            }

            // ---- данные этого окна для общего файла ----
            var js = new StringBuilder();
            js.Append("{\"character\":" + J(Name) + ",\"window\":" + J(Title) + ",\"available\":true,\"seq\":" + Seq + ",\"time\":" + J(ts) +
                      ",\"unix_ms\":" + (long)(time.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalMilliseconds + ",\"scan_ms\":" + ms + ",\"timing\":" + J(Timing) + ",\"capture\":" + J(LastMode));
            foreach (var t in tables)
            {
                js.Append(",\"" + t.Key + "\":{\"title\":" + J(t.Title) + ",\"error\":" + (t.Error == null ? "null" : J(t.Error)) + ",\"changed\":" + (t.Changed ? "true" : "false") +
                          ",\"cols\":[" + string.Join(",", t.Cols.Select(J)) + "],\"rows\":[");
                for (int i = 0; i < t.Rows.Count; i++)
                {
                    if (i > 0) js.Append(",");
                    var f = t.Info.Count > i ? t.Info[i] : new RowInfo();
                    js.Append("{" + string.Join(",", t.Cols.Select((c, k) => J(c) + ":" + J(k < t.Rows[i].Length ? t.Rows[i][k] : ""))));
                    js.Append(",\"text_color\":" + J(f.TextColor) + (t.Key == "overview" ? "" : ",\"bg_color\":" + J(f.BgColor)) + ",\"tag_color\":" + J(f.TagColor));
                    if (t.Key == "overview") js.Append(",\"player\":" + (f.Player ? "true" : "false") + ",\"who\":" + J(f.Who) + ",\"hostile\":" + (f.Hostile ? "true" : "false") + ",\"zkill\":" + J(f.Player ? f.Intel : ""));
                    if (t.Key == "probes") js.Append(",\"new\":" + (f.IsNew ? "true" : "false") + ",\"unknown_new\":" + (f.Hostile ? "true" : "false"));
                    if (t.Key == "dscan") js.Append(",\"danger\":" + J(f.Danger));
                    js.Append("}");
                }
                js.Append("]}");
            }
            js.Append(",\"combat_probes\":" + CombatCount + ",\"danger_ships\":[" + string.Join(",", DangerNow.Select(d => "{\"ship\":" + J(d.Item1) + ",\"category\":" + J(d.Item2) + ",\"count\":" + d.Item3 + "}")) + "]");
            js.Append(",\"super_siren\":" + (ProbeAlarm || CombatAlarm ? "true" : "false"));
            js.Append(",\"alerts\":[" + string.Join(",", Alerts.Select(J)) + "]}");
            ClientJson = js.ToString();

            var h = new StringBuilder();
            h.Append("<h1>" + H(Name) + "</h1><div class=\"m\">Скан №" + Seq + ": " + ts + " · " + ms + " мс · " + H(LastMode) + "</div>");
            if (ProbeAlarm) h.Append("<div class=\"a\">СУПЕР СИРЕНА: новый неизвестный сигнал в зондах</div>");
            if (CombatAlarm) h.Append("<div class=\"a\">СУПЕР СИРЕНА: боевые зонды на пеленгаторе (" + CombatCount + ")</div>");
            foreach (var a in Alerts) h.Append("<div class=\"a\">" + H(a) + "</div>");
            foreach (var t in tables)
            {
                h.Append("<h2>" + H(t.Title) + " (" + t.Rows.Count + ")</h2>");
                if (t.Error != null) { h.Append("<div class=\"e\">" + H(t.Error) + "</div>"); continue; }
                var cols = t.Cols.Concat(ExtraCols(t)).ToList();
                h.Append("<table><tr>" + string.Concat(cols.Select(c => "<th>" + H(c) + "</th>")) + "</tr>");
                for (int i = 0; i < t.Rows.Count; i++)
                {
                    var f = t.Info.Count > i ? t.Info[i] : new RowInfo();
                    string mark = Colored(f.TextColor) ? f.TextColor : (Colored(f.BgColor) ? f.BgColor : f.TagColor);
                    string hc = Colors.Html(mark);
                    h.Append("<tr" + (f.Hostile || f.Danger.Length > 0 ? " style=\"background:#3a1414\"" : "") + ">");
                    var vals = t.Rows[i].Concat(ExtraVals(t, i)).ToList();
                    for (int k = 0; k < vals.Count; k++)
                        h.Append("<td>" + (k == 0 && hc.Length > 0 ? "<span class=\"dot\" style=\"background:" + hc + "\"></span>" : "") + H(vals[k]) + "</td>");
                    h.Append("</tr>");
                }
                h.Append("</table>");
            }
            ClientHtml = h.ToString();
            Publish(this);
        }

        // окно недоступно: в общий файл пишем только состояние
        public void OutputBad()
        {
            ClientJson = "{\"character\":" + J(Name) + ",\"window\":" + J(Title) + ",\"available\":false,\"reason\":" + J(WhyBad) +
                         ",\"time\":" + J(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")) + ",\"super_siren\":false,\"alerts\":[]}";
            ClientHtml = "<h1>" + H(Name) + "</h1><div class=\"e\">Окно недоступно: " + H(WhyBad) + "</div>";
            Publish(this);
        }

        // общий файл для другой программы: все окна EVE сразу
        public static void Publish(Engine e)
        {
            lock (pubLock)
            {
                gSeq++;
                List<Engine> cl; lock (Clients) cl = Clients.Where(c => !c.Gone).ToList();
                if (e != null && !e.Gone && !cl.Contains(e)) cl.Add(e);
                var now = DateTime.Now; string ts = now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                string dataDir = gDataDir;
                if (dataDir == null) return;
                List<string> log; lock (AlertLog) log = AlertLog.Take(30).ToList();
                var js = new StringBuilder();
                js.Append("{\"seq\":" + gSeq + ",\"time\":" + J(ts) + ",\"unix_ms\":" + (long)(now.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalMilliseconds +
                          ",\"super_siren\":" + (cl.Any(c => c.ProbeAlarm || c.CombatAlarm) ? "true" : "false") + ",\"muted\":" + (Siren.Muted ? "true" : "false") +
                          ",\"clients\":[" + string.Join(",", cl.Where(c => c.ClientJson.Length > 0).Select(c => c.ClientJson)) + "]" +
                          ",\"alert_log\":[" + string.Join(",", log.Select(J)) + "]}");
                string json = js.ToString();
                liveJson = json;
                try
                {
                    WriteAtomic(Path.Combine(dataDir, "живые_данные.json"), json);
                    string stream = Path.Combine(dataDir, "поток.jsonl");
                    if (File.Exists(stream) && new FileInfo(stream).Length > 50L * 1024 * 1024) { File.Delete(stream + ".old"); File.Move(stream, stream + ".old"); }
                    using (var fs = new FileStream(stream, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    { var bytes = Encoding.UTF8.GetBytes(json + "\n"); fs.Write(bytes, 0, bytes.Length); }
                }
                catch { }

                var h = new StringBuilder();
                h.Append("<!DOCTYPE html><html lang=\"ru\"><head><meta charset=\"utf-8\"><meta http-equiv=\"refresh\" content=\"2\"><title>EVE Монитор</title><style>");
                h.Append("body{background:#111517;color:#d8dee2;font:14px Segoe UI,Arial,sans-serif;margin:16px}h1{font-size:18px;margin:18px 0 4px;color:#fff}h2{font-size:16px;margin:16px 0 6px;color:#8fd3ff}");
                h.Append(".m{color:#8a959c;font-size:12px}table{border-collapse:collapse;width:100%}th,td{border:1px solid #2b3338;padding:3px 7px;text-align:left;white-space:nowrap}th{background:#1d2428;color:#aeb9bf}.e{color:#ffb35c}.a{background:#5a1111;color:#fff;padding:6px 10px;margin:8px 0;border-radius:6px}.dot{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:6px;vertical-align:middle}");
                h.Append("</style></head><body><div class=\"m\">EVE Монитор · " + ts + " · окон EVE: " + cl.Count + (Siren.Muted ? " · ТИШИНА ещё " + Siren.MuteLeft : "") + "</div>");
                foreach (var c in cl) h.Append(c.ClientHtml);
                if (cl.Count == 0) h.Append("<div class=\"e\">Окна EVE не найдены</div>");
                h.Append("</body></html>");
                liveHtml = h.ToString();
                try { WriteBom(Path.Combine(dataDir, "таблица.html"), liveHtml); } catch { }
                Journal.Flush(); Intel.SaveIfDue();
                if (Dig.Dirty && (DateTime.Now - lastDigSave).TotalSeconds > 60) { try { Dig.Save(); } catch { } lastDigSave = DateTime.Now; }
            }
        }

        // ---- данные по сети только для этого компьютера: http://localhost:8765/ ----
        public void StartHttp()
        {
            int port = GetI("порт", 8765); if (port <= 0) { HttpInfo = "выключен"; return; }
            try
            {
                http = new HttpListener(); http.Prefixes.Add("http://localhost:" + port + "/"); http.Start();
                HttpInfo = "http://localhost:" + port + "/";
                var th = new Thread(() =>
                {
                    while (http.IsListening)
                    {
                        try
                        {
                            var ctx = http.GetContext();
                            bool html = ctx.Request.Url.AbsolutePath.StartsWith("/html");
                            var bytes = Encoding.UTF8.GetBytes(html ? liveHtml : liveJson);
                            ctx.Response.ContentType = html ? "text/html; charset=utf-8" : "application/json; charset=utf-8";
                            ctx.Response.AddHeader("Access-Control-Allow-Origin", "*");
                            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length); ctx.Response.Close();
                        }
                        catch { }
                    }
                }) { IsBackground = true };
                th.Start();
            }
            catch (Exception ex) { HttpInfo = "не запустился (" + ex.Message + ")"; }
        }
    }
}
