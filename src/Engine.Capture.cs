// ================================================================
// ДВИЖОК, часть 2: снимок окна и распознавание текста.
// Поиск окон EVE, снимок окна игры, подготовка картинки и запуск Tesseract по кускам (с кэшем кусков).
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
        // ---------- окно и картинка ----------
        // все окна EVE (у каждого клиента свой заголовок «EVE - ник»)
        public List<Tuple<IntPtr, string>> FindAll()
        {
            var res = new List<Tuple<IntPtr, string>>();
            string flt = Get("окно", "");
            foreach (var p in Process.GetProcessesByName("exefile"))
            {
                try
                {
                    var h = p.MainWindowHandle; if (h == IntPtr.Zero) continue;
                    string t = p.MainWindowTitle ?? "";
                    if (flt.Length > 0 && t.IndexOf(flt, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    res.Add(Tuple.Create(h, t));
                }
                catch { }
            }
            return res;
        }

        // снимок окна игры: сначала прямо из окна (работает, даже если EVE закрыт другими окнами), иначе с экрана
        public Frame Capture(IntPtr h)
        {
            Native.RECT r;
            if (!Native.GetClientRect(h, out r) || r.R - r.L < 200 || r.B - r.T < 200) { LastMode = "свернуто"; return null; }
            var pt = new Native.POINT(); Native.ClientToScreen(h, ref pt);
            int w = r.R - r.L, hh = r.B - r.T;
            // 1) картинка прямо из окна игры: работает, даже если EVE закрыт другими окнами
            var bmp = new Bitmap(w, hh, PixelFormat.Format24bppRgb);
            bool ok;
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr dc = g.GetHdc();
                try { ok = Native.PrintWindow(h, dc, 2 | 1); } finally { g.ReleaseHdc(dc); }
            }
            var f = new Frame { Bmp = bmp, W = w, H = hh };
            Fill(f);
            if (ok && !IsBlack(f)) { LastMode = "из окна"; return f; }
            if (Native.IsIconic(h)) { bmp.Dispose(); LastMode = "свернуто"; return null; }
            // 2) запасной вариант: снимок экрана (окно должно быть видно)
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(pt.X, pt.Y, 0, 0, new Size(w, hh));
            Fill(f); LastMode = "с экрана";
            return f;
        }
        // кадр почти чёрный - снимок не получился
        static bool IsBlack(Frame f)
        {
            long s = 0;
            for (int i = 0; i < 400; i++) s += f.Gray[((i * 37) % f.H) * f.W + (i * 61) % f.W];
            return s < 400 * 3;
        }
        // из картинки делаем массивы: Rgb (цвет, порядок B,G,R) и Gray (яркость = самый яркий из трёх каналов)
        public static void Fill(Frame f)
        {
            var b = f.Bmp;
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            int n = d.Stride * b.Height; var a = new byte[n]; Marshal.Copy(d.Scan0, a, 0, n); b.UnlockBits(d);
            int bw = b.Width, bh = b.Height, stride = d.Stride;
            var gray = new byte[bw * bh]; var rgb = new byte[bw * bh * 3];
            // строки кадра обрабатываем параллельно на всех ядрах
            Parallel.For(0, bh, y =>
            {
                int si = y * stride, j = y * bw;
                Buffer.BlockCopy(a, si, rgb, j * 3, bw * 3);
                for (int x = 0; x < bw; x++, si += 3, j++)
                {
                    byte c0 = a[si], c1 = a[si + 1], c2 = a[si + 2];
                    gray[j] = c0 > c1 ? (c0 > c2 ? c0 : c2) : (c1 > c2 ? c1 : c2);
                }
            });
            f.Gray = gray; f.Rgb = rgb;
        }
        // кадр из PNG-файла (для режима /test)
        public static Frame FromFile(string png)
        {
            using (var b = new Bitmap(png))
            {
                var f = new Frame { Bmp = b.Clone(new Rectangle(0, 0, b.Width, b.Height), PixelFormat.Format24bppRgb), W = b.Width, H = b.Height };
                Fill(f); return f;
            }
        }

        // Подготовка для распознавания: увеличение и «текст ярче фона вокруг» -> чёрный текст на белом
        public static Bitmap Prep(Frame f, Rectangle r, int sc)
        {
            r.Intersect(new Rectangle(0, 0, f.W, f.H));
            int W = r.Width * sc, Hh = r.Height * sc;
            // увеличение серого канала (билинейно)
            var m = new int[W * Hh];
            for (int y = 0; y < Hh; y++)
            {
                double sy = (y + 0.5) / sc - 0.5; int y0 = (int)Math.Floor(sy); double fy = sy - y0;
                int ya = Math.Max(0, Math.Min(r.Height - 1, y0)) + r.Y, yb = Math.Max(0, Math.Min(r.Height - 1, y0 + 1)) + r.Y;
                for (int x = 0; x < W; x++)
                {
                    double sx = (x + 0.5) / sc - 0.5; int x0 = (int)Math.Floor(sx); double fx = sx - x0;
                    int xa = Math.Max(0, Math.Min(r.Width - 1, x0)) + r.X, xb = Math.Max(0, Math.Min(r.Width - 1, x0 + 1)) + r.X;
                    double v = f.Gray[ya * f.W + xa] * (1 - fx) * (1 - fy) + f.Gray[ya * f.W + xb] * fx * (1 - fy) + f.Gray[yb * f.W + xa] * (1 - fx) * fy + f.Gray[yb * f.W + xb] * fx * fy;
                    m[y * W + x] = (int)v;
                }
            }
            var ii = new long[(W + 1) * (Hh + 1)];
            for (int y = 0; y < Hh; y++) { long row = 0; for (int x = 0; x < W; x++) { row += m[y * W + x]; ii[(y + 1) * (W + 1) + x + 1] = ii[y * (W + 1) + x + 1] + row; } }
            int R = 11 * sc;
            var big = new Bitmap(W, Hh, PixelFormat.Format24bppRgb);
            var d = big.LockBits(new Rectangle(0, 0, W, Hh), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            var b = new byte[d.Stride * Hh];
            for (int y = 0; y < Hh; y++)
            {
                int ya = Math.Max(0, y - R), yb = Math.Min(Hh, y + R + 1);
                for (int x = 0; x < W; x++)
                {
                    int xa = Math.Max(0, x - R), xb = Math.Min(W, x + R + 1);
                    long sum = ii[yb * (W + 1) + xb] - ii[ya * (W + 1) + xb] - ii[yb * (W + 1) + xa] + ii[ya * (W + 1) + xa];
                    int mean = (int)(sum / ((yb - ya) * (xb - xa)));
                    int dv = m[y * W + x] - Math.Max(mean, 25) - 8;
                    int o = dv * 255 / 70; if (o < 0) o = 0; if (o > 255) o = 255; o = 255 - o;
                    int i = y * d.Stride + x * 3; b[i] = b[i + 1] = b[i + 2] = (byte)o;
                }
            }
            Marshal.Copy(b, 0, d.Scan0, b.Length); big.UnlockBits(d);
            return big;
        }

        static string Q(string s) { return "\"" + s + "\""; }
        static int ocrId;

        // запуск tesseract.exe на одной картинке; результат - список слов с координатами на кадре
        public List<Word> Ocr(Bitmap img, string lang, int psm, int sc, int offX, int offY)
        {
            string f = Path.Combine(TempDir, "o" + Interlocked.Increment(ref ocrId) % 64 + ".png");
            img.Save(f, ImageFormat.Png);
            var psi = new ProcessStartInfo(TessExe, Q(f) + " stdout --tessdata-dir " + Q(TessData) + " -l " + lang + " --psm " + psm + " tsv");
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["OMP_THREAD_LIMIT"] = "1";
            string o;
            using (var p = Process.Start(psi))
            {
                var e = p.StandardError.ReadToEndAsync();
                o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); e.Wait();
            }
            var res = new List<Word>();
            foreach (var line in o.Split('\n'))
            {
                var a = line.TrimEnd('\r').Split('\t');
                if (a.Length < 12 || a[0] != "5") continue;
                string t = a[11].Trim(); if (t.Length == 0) continue;
                var w = new Word();
                w.T = t;
                w.X = (int)Math.Round(int.Parse(a[6]) / (double)sc) + offX;
                w.Y = (int)Math.Round(int.Parse(a[7]) / (double)sc) + offY;
                w.W = Math.Max(1, (int)Math.Round(int.Parse(a[8]) / (double)sc));
                w.H = Math.Max(1, (int)Math.Round(int.Parse(a[9]) / (double)sc));
                float c; float.TryParse(a[10], NumberStyles.Float, CultureInfo.InvariantCulture, out c); w.C = c;
                res.Add(w);
            }
            return res;
        }

        // Высокое окно режем на полосы по пустым строкам и распознаём полосы одновременно (так быстрее)
        public List<Word> OcrSplit(Frame f, Rectangle r, string lang, int psm, int sc, int maxParts)
        {
            r.Intersect(new Rectangle(0, 0, f.W, f.H));
            int parts = Math.Max(1, Math.Min(maxParts, r.Height / (maxParts >= 8 ? 110 : 170)));
            var cuts = new List<int> { r.Y };
            for (int k = 1; k < parts; k++)
            {
                int target = r.Y + r.Height * k / parts, best = -1, bestScore = int.MaxValue;
                for (int y = Math.Max(r.Y + 20, target - 25); y <= Math.Min(r.Bottom - 20, target + 25); y++)
                {
                    int lo = 255, hi = 0;
                    for (int x = r.X; x < r.Right; x += 2) { int v = f.Gray[y * f.W + x]; if (v < lo) lo = v; if (v > hi) hi = v; }
                    int score = (hi - lo) * 4 + Math.Abs(y - target);
                    if (score < bestScore) { bestScore = score; best = y; }
                }
                if (best > cuts[cuts.Count - 1] + 15) cuts.Add(best);
            }
            cuts.Add(r.Bottom);
            var pieces = new List<Rectangle>();
            for (int k = 0; k + 1 < cuts.Count; k++) pieces.Add(Rectangle.FromLTRB(r.X, cuts[k], r.Right, cuts[k + 1]));
            // кусок, картинка которого не изменилась с прошлого скана, не распознаём заново - берём прошлые слова
            var tasks = new Task<List<Word>>[pieces.Count];
            for (int k = 0; k < pieces.Count; k++)
            {
                var pr = pieces[k];
                string key = lang + "|" + psm + "|" + sc + "|" + pr;
                long sig = StripSignature(f, pr);
                Tuple<long, List<Word>> old;
                lock (stripCache) stripCache.TryGetValue(key, out old);
                if (old != null && old.Item1 == sig) { var ow = old.Item2; tasks[k] = Task.FromResult(ow); Interlocked.Increment(ref stripHit); continue; }
                Interlocked.Increment(ref stripMiss);
                tasks[k] = Task.Run(() =>
                {
                    // подготовка картинки тоже идёт одновременно для всех кусков (массивы кадра только читаются)
                    List<Word> w; using (var img = Prep(f, pr, sc)) w = Ocr(img, lang, psm, sc, pr.X, pr.Y);
                    lock (stripCache) { if (stripCache.Count > 400) stripCache.Clear(); stripCache[key] = Tuple.Create(sig, w); }
                    return w;
                });
            }
            Task.WaitAll(tasks);
            // копии слов: Dig.Fix и разбор строк не должны портить кэш
            return tasks.SelectMany(t => t.Result).Select(w => new Word { T = w.T, X = w.X, Y = w.Y, W = w.W, H = w.H, C = w.C }).ToList();
        }
        readonly Dictionary<string, Tuple<long, List<Word>>> stripCache = new Dictionary<string, Tuple<long, List<Word>>>();
        // подпись куска: каждый пиксель, чтобы не пропустить смену одной цифры
        static long StripSignature(Frame f, Rectangle r)
        {
            r.Intersect(new Rectangle(0, 0, f.W, f.H)); long h = 1469598103934665603L;
            for (int y = r.Y; y < r.Bottom; y++) { int o = y * f.W; for (int x = r.X; x < r.Right; x++) h = (h ^ (f.Gray[o + x] >> 2)) * 1099511628211L; }
            return h;
        }

        static bool Has(string s, string k) { return s.ToLowerInvariant().Replace('ё', 'е').Contains(k); }
    }
}
