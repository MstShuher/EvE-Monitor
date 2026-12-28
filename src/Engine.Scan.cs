// ================================================================
// ДВИЖОК, часть 7: один скан всех панелей окна и обучение цифрам по картинке (режим /seed).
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
        // ---------- обучение цифрам по картинке с известными числами ----------
        public string Seed(string png, Rectangle r, string[] labels)
        {
            var f = FromFile(png); var g = f.Gray; int iw = f.W;
            var lines = new List<int[]>(); int s = -1;
            for (int y = r.Y; y <= r.Bottom; y++)
            {
                bool ink = false;
                if (y < r.Bottom) { int lo = 255, hi = 0; for (int x = r.X; x < r.Right; x++) { int v = g[y * iw + x]; if (v < lo) lo = v; if (v > hi) hi = v; } ink = hi - lo > 60; }
                if (ink && s < 0) s = y;
                if (!ink && s >= 0) { if (y - s >= 5) lines.Add(new[] { s, y - 1 }); s = -1; }
            }
            int added = 0; var rep = new StringBuilder();
            for (int i = 0; i < Math.Min(lines.Count, labels.Length); i++)
            {
                var segs = Digits.Segment(g, iw, f.H, Rectangle.FromLTRB(r.X + 1, lines[i][0] + 1, r.Right - 1, lines[i][1] + 1));
                string lab = labels[i];
                if (segs.Count != lab.Length) { rep.AppendLine(lab + ": символов на картинке " + segs.Count + ", пропущено"); continue; }
                for (int k = 0; k < lab.Length; k++) if (char.IsDigit(lab[k])) { Dig.Add(lab[k], segs[k]); added++; }
                rep.AppendLine(lab + ": ок");
            }
            Dig.Save();
            rep.AppendLine("строк найдено: " + lines.Count + ", образцов добавлено: " + added + ", разных цифр: " + Dig.Distinct);
            return rep.ToString();
        }

        // один скан окна: при необходимости ищем панели заново, потом читаем все панели одновременно
        public List<Table> ScanFrame(Frame cap, out string det)
        {
            det = null;
            if (NeedDetect) det = Detect(cap);
            int sc = Math.Max(1, Math.Min(4, GetI("увеличение", 2)));
            var pms = new long[Panels.Length];
            var tasks = Panels.Select((p, i) => Task.Run(() => { var sw = Stopwatch.StartNew(); var r = ReadPanel(p, cap, sc); pms[i] = sw.ElapsedMilliseconds; return r; })).ToArray();
            Task.WaitAll(tasks);
            PanelMs = string.Join(", ", Panels.Select((p, i) => p.Title + " " + pms[i])) + "; куски из кэша " + stripHit + " из " + (stripHit + stripMiss);
            stripHit = stripMiss = 0;
            return tasks.Select(t => t.Result).ToList();
        }
        public string PanelMs = "", Timing = "";
        int stripHit, stripMiss;
    }
}
