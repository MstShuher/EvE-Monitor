// ================================================================
// Классификатор цифр: исправляет ошибки распознавания чисел (перечёркнутый ноль EVE путают с 8, 9, 6).
// Хранит образцы цифр в файле training\digits.txt и сам дообучается на уверенно прочитанных цифрах.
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
    // ---------------- классификатор цифр ----------------
    class Digits
    {
        public const int GW = 6, GH = 10, N = GW * GH;   // [N]=ширина, [N+1]=верх, [N+2]=низ символа
        public Dictionary<char, List<float[]>> T = new Dictionary<char, List<float[]>>();
        string file; public bool Dirty; int learnCount;
        public double Limit = 9;
        public StringBuilder Log;
        // загрузка образцов цифр из файла training\digits.txt
        public Digits(string f) { file = f; Load(); }
        public int Distinct { get { lock (T) return T.Count(kv => char.IsDigit(kv.Key) && kv.Value.Count > 0); } }
        public bool Ready { get { lock (T) return "0689".All(c => T.ContainsKey(c) && T[c].Count > 0); } }

        void Load()
        {
            T.Clear();
            if (!File.Exists(file)) return;
            foreach (var line in File.ReadAllLines(file))
            {
                var p = line.Split(';');
                if (p.Length < 2 || p[0].Length != 1) continue;
                var v = p[1].Split(' ').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                if (v.Length != N + 3) continue;
                Add(p[0][0], v);
            }
            Dirty = false;
        }
        // сохранение образцов цифр в файл
        public void Save()
        {
            Dirty = false;
            var sb = new StringBuilder();
            lock (T) foreach (var kv in T) foreach (var v in kv.Value)
                sb.AppendLine(kv.Key + ";" + string.Join(" ", v.Select(x => x.ToString("0.###", CultureInfo.InvariantCulture))));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
        }
        // добавить образец цифры (не больше 60 на каждую цифру)
        public void Add(char c, float[] v)
        {
            lock (T)
            {
                List<float[]> l;
                if (!T.TryGetValue(c, out l)) { l = new List<float[]>(); T[c] = l; }
                l.Add(v); if (l.Count > 60) l.RemoveAt(0);
            }
        }

        // режем картинку слова на отдельные символы и превращаем каждый в «отпечаток» 6x10 точек
        public static List<float[]> Segment(byte[] g, int iw, int ih, Rectangle box)
        {
            var res = new List<float[]>();
            int x0 = Math.Max(0, box.X - 2), x1 = Math.Min(iw - 1, box.Right + 1), y0 = Math.Max(0, box.Y - 1), y1 = Math.Min(ih - 1, box.Bottom);
            if (x1 <= x0 || y1 <= y0) return res;
            int mn = 255, mx = 0;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int v = g[y * iw + x]; if (v < mn) mn = v; if (v > mx) mx = v; }
            if (mx - mn < 50) return res;
            int thr = (mx + mn) / 2;
            int ys = -1, ye = -1;
            for (int y = y0; y <= y1; y++) { bool ink = false; for (int x = x0; x <= x1; x++) if (g[y * iw + x] > thr) { ink = true; break; } if (ink) { if (ys < 0) ys = y; ye = y; } }
            if (ys < 0) return res;
            int rs = -1;
            for (int x = x0; x <= x1 + 1; x++)
            {
                bool ink = false;
                if (x <= x1) for (int y = ys; y <= ye; y++) if (g[y * iw + x] > thr) { ink = true; break; }
                if (ink && rs < 0) rs = x;
                if (!ink && rs >= 0)
                {
                    int re = x - 1, gs = -1, ge = -1;
                    for (int y = ys; y <= ye; y++) { bool k = false; for (int xx = rs; xx <= re; xx++) if (g[y * iw + xx] > thr) { k = true; break; } if (k) { if (gs < 0) gs = y; ge = y; } }
                    var v = new float[N + 3];
                    for (int cy = 0; cy < GH; cy++) for (int cx = 0; cx < GW; cx++)
                    {
                        int sx = rs + (int)((cx + 0.5) * (re - rs + 1) / GW);
                        int sy = ys + (int)((cy + 0.5) * (ye - ys + 1) / GH);
                        float f = (g[sy * iw + sx] - mn) / (float)(mx - mn);
                        v[cy * GW + cx] = f < 0 ? 0 : (f > 1 ? 1 : f);
                    }
                    v[N] = re - rs + 1; v[N + 1] = gs - ys; v[N + 2] = ge - ys;
                    res.Add(v); rs = -1;
                }
            }
            return res;
        }

        // ближайшая цифра из набора allowed; second = расстояние до лучшей другой цифры
        public char Classify(float[] v, string allowed, out double bd, out double second)
        {
            char best = '?'; bd = double.MaxValue;
            var per = new Dictionary<char, double>();
            lock (T)
                foreach (var kv in T)
                {
                    if (!char.IsDigit(kv.Key) || allowed.IndexOf(kv.Key) < 0) continue;
                    foreach (var t in kv.Value)
                    {
                        double d = 0;
                        for (int i = 0; i < N; i++) { double e = v[i] - t[i]; d += e * e; }
                        double dw = v[N] - t[N]; d += dw * dw * 2;
                        if (d < bd) { bd = d; best = kv.Key; }
                        double pv; if (!per.TryGetValue(kv.Key, out pv) || d < pv) per[kv.Key] = d;
                    }
                }
            char b2 = best;
            second = per.Where(q => q.Key != b2).Select(q => q.Value).DefaultIfEmpty(999).Min();
            return best;
        }

        void L(string a, string b, double d) { if (Log != null && a != b) lock (Log) Log.AppendLine(a + " -> " + b + "  (" + d.ToString("0.0") + ")"); }

        const string Suspicious = "0689@oOоОDВБ";
        // Перечёркнутый ноль EVE распознавалки путают с 8, 9, 6 или читают как два символа.
        // Исправляем осторожно: только «подозрительные» символы и только среди 0, 6, 8, 9.
        public string Fix(Word w, byte[] g, int iw, int ih)
        {
            string t = w.T;
            if (!Ready) return t;
            bool code = Regex.IsMatch(t, @"^[A-ZА-Я0-9@]{3}-[0-9@OoОоDВБSЗ]{3}$");
            bool num = Regex.IsMatch(t, @"^[-+0-9@oOоОDВБSЗ.,%]+$") && Regex.IsMatch(t, @"[0-9@]");
            if (!code && !num) return t;
            var segs = Segment(g, iw, ih, new Rectangle(w.X, w.Y, w.W, w.H));
            if (segs.Count == 0) return t;
            double d, sec;

            // самообучение: уверенно прочитанные цифры 1-7 запоминаем (0, 8, 9 Tesseract путает)
            if (num && w.C >= 92 && segs.Count == t.Length && Regex.IsMatch(t, @"^[-1-7.,]+$") && learnCount < 3000)
                for (int i = 0; i < t.Length; i++)
                    if (t[i] >= '1' && t[i] <= '7' && segs[i][N] >= 2) { Add(t[i], segs[i]); learnCount++; Dirty = true; }

            string tt = t.EndsWith("%") ? t.Substring(0, t.Length - 1) : t;
            var sg = t.EndsWith("%") ? segs.Take(Math.Max(0, segs.Count - 1)).ToList() : segs;
            if (code) { tt = t; sg = segs; }

            if (sg.Count == tt.Length)
            {
                // символы совпали по количеству: меняем только подозрительные позиции
                var ch = tt.ToCharArray(); double worst = 0;
                for (int i = 0; i < ch.Length; i++)
                {
                    if (code && i < 4) continue;
                    if (Suspicious.IndexOf(ch[i]) < 0 || sg[i][N] < 3) continue;
                    char c = Classify(sg[i], "0689", out d, out sec);
                    if (c == '?') continue;
                    if (c != ch[i] && ((d <= Limit && sec - d >= 3) || (d <= 20 && sec - d >= 6))) { ch[i] = c; worst = Math.Max(worst, d); }
                }
                string r = new string(ch) + (t.EndsWith("%") && !code ? "%" : "");
                L(t, r, worst); return r;
            }
            if (code) return t;

            // количество не совпало (ноль прочитан как два символа): собираем число заново, но только при высокой уверенности
            float maxH = 0, baseLine = 0, top = 1000;
            foreach (var s in sg) { float h = s[N + 2] - s[N + 1] + 1; if (s[N] >= 3 && h > maxH) maxH = h; }
            foreach (var s in sg) if (s[N] >= 3 && s[N + 2] - s[N + 1] + 1 >= maxH * 0.7f) { baseLine = Math.Max(baseLine, s[N + 2]); top = Math.Min(top, s[N + 1]); }
            if (maxH < 5) return t;
            var sb = new StringBuilder(); double wst = 0;
            foreach (var s in sg)
            {
                float h = s[N + 2] - s[N + 1] + 1;
                if (s[N + 1] >= top + maxH * 0.5f && s[N] <= 4) { sb.Append(s[N + 2] > baseLine ? ',' : '.'); continue; }
                if (h <= Math.Max(2, maxH / 4) && s[N + 1] > top + maxH / 4 && s[N + 2] < baseLine - maxH / 4) { sb.Append('-'); continue; }
                char c = Classify(s, "0123456789", out d, out sec); wst = Math.Max(wst, d);
                if (d > Limit && !(d <= 16 && sec - d >= 6)) { L(t, t + " [не уверен]", d); return t; }
                sb.Append(c);
            }
            if (t.EndsWith("%")) sb.Append('%');
            string r2 = sb.ToString();
            if (!Regex.IsMatch(r2, @"^-?\d[\d,]*(\.\d+)?%?$")) return t;
            L(t, r2, wst); return r2;
        }
    }
}
