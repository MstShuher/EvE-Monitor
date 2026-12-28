// ================================================================
// ДВИЖОК, часть 3: поиск панелей на экране.
// Находит обзорку, разведзонды и пеленгатор по строке с названиями колонок (или по заголовку окна).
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
        // ---------- поиск окон по заголовкам ----------
        public string Detect(Frame cap)
        {
            var ws = OcrSplit(cap, new Rectangle(0, 0, cap.W, cap.H), "rusf", 11, 2, 6);
            if (DebugWords != null) foreach (var w in ws) DebugWords.AppendLine(w.T + "\t" + w.X + "\t" + w.Y + "\t" + w.W + "\t" + w.H);
            var titles = new Dictionary<string, Word>();
            foreach (var p in Panels)
            {
                var t = ws.Where(w => Has(w.T, p.TitleKey) && w.H < 30).OrderBy(w => w.Y).FirstOrDefault();
                if (t != null) titles[p.Key] = t;
            }
            // 1) ищем строки с названиями колонок (работает и в сжатом виде, где у окон нет заголовков)
            var heads = new List<Tuple<string, List<Word>>>();
            foreach (var nz in ws.Where(w => Has(w.T, "азван")).OrderBy(w => w.Y))
            {
                var line = ws.Where(w => Math.Abs(w.Cy - nz.Cy) <= 6 && IsHeaderWord(w.T)).OrderBy(w => w.X).ToList();
                int k = line.IndexOf(nz); if (k < 0) continue;
                int a = k, b = k;
                while (a > 0 && line[a].X - line[a - 1].R < 450) a--;
                while (b + 1 < line.Count && line[b + 1].X - line[b].R < 450) b++;
                var seg = line.GetRange(a, b - a + 1);
                if (heads.Any(hh => hh.Item2.Contains(nz))) continue;
                string kind;
                var ra = seg.FirstOrDefault(w => Has(w.T, "асстоян"));
                if (seg.Any(w => Has(w.T, "код") || Has(w.T, "сигнал") || Has(w.T, "четк"))) kind = "probes";
                else if (ra == null) continue;
                else kind = ra.X < nz.X ? "overview" : "dscan";
                heads.Add(Tuple.Create(kind, seg));
            }
            var found = new List<string>();
            foreach (var p in Panels)
            {
                var hd = heads.FirstOrDefault(hh => hh.Item1 == p.Key);
                int left, top, right, bottom = cap.H;
                if (hd != null)
                {
                    var seg = hd.Item2;
                    left = Math.Max(0, seg.Min(w => w.X) - 32); right = Math.Min(cap.W, seg.Max(w => w.R) + 45); top = Math.Max(0, seg.Min(w => w.Y) - 4);
                }
                else
                {
                    // 2) запасной способ: по заголовку окна (пустое окно зондов без колонок)
                    Word t; if (!titles.TryGetValue(p.Key, out t)) continue;
                    left = Math.Max(0, t.X - 8); top = t.B + 2; right = cap.W;
                    foreach (var o in titles.Values)
                        if (o != t && o.X > t.X + 100 && Math.Abs(o.Y - t.Y) < 300) right = Math.Min(right, o.X - 8);
                    foreach (var o in heads.Select(hh => hh.Item2[0]))
                        if (o.X > t.X + 100 && Math.Abs(o.Y - t.Y) < 300) right = Math.Min(right, o.X - 48);
                }
                // низ окна: следующая строка колонок или заголовок окна ниже, «Радиус», «пусковой»
                foreach (var hh in heads)
                {
                    var o = hh.Item2; if (o == (hd != null ? hd.Item2 : null)) continue;
                    if (o.Min(w => w.Y) > top + 20 && o.Max(w => w.R) > left && o.Min(w => w.X) < right) bottom = Math.Min(bottom, o.Min(w => w.Y) - 30);
                }
                foreach (var o in titles.Values)
                    if (o.Y > top + 20 && o.R > left && o.X < right) bottom = Math.Min(bottom, o.Y - 6);
                foreach (var w in ws)
                    if (w.Y > top + 20 && w.Y < bottom && w.X >= left && w.X < right && p.BottomKeys.Any(k2 => Has(w.T, k2)))
                        bottom = Math.Min(bottom, w.Y - 4);
                if (bottom - top < 30 || right - left < 60) continue;
                p.Rect = Rectangle.FromLTRB(left, top, right, bottom); p.Has = true; p.LastSig = 0;
                found.Add(p.Title);
            }
            lastDetect = DateTime.Now; LayoutDirty = false;
            File.WriteAllLines(Path.Combine(ClientDir, "windows.txt"), Panels.Select(p => p.Title + ": " + (p.Has ? p.Rect.ToString() : "не найдено")), new UTF8Encoding(true));
            return found.Count == 0 ? "окна не найдены" : "найдены: " + string.Join(", ", found);
        }

        public StringBuilder DebugWords;
        // слово похоже на название колонки EVE
        static bool IsHeaderWord(string t)
        {
            string n = NormH(t);
            if (n.Length < 2) return false;
            if (Regex.IsMatch(t, @"^\((м/с|град|m/s|deg)")) return true;
            if (Alias.Any(a => n.Contains(a[0]))) return true;
            string[] extra = { "скорост", "сигнал", "тип", "код", "корпорац", "альянс", "групп", "пилот", "статус", "фракц", "ополчен", "размер", "метк", "радиальн", "трансверс", "углов", "расстоян", "назван" };
            return extra.Any(e => n.StartsWith(e)) || Canon.Any(c => NormH(c).StartsWith(n) && n.Length >= 3);
        }
        public bool NeedDetect { get { return LayoutDirty || (DateTime.Now - lastDetect).TotalSeconds > GetI("поиск_окон", 120); } }
    }
}
