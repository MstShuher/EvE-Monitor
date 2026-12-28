// ================================================================
// Цвета: определение цвета ника, фона строки и значка-метки по пикселям кадра.
// Также цвета для таблиц в окне программы и на HTML-странице.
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
    // ---------------- цвета ----------------
    static class Colors
    {
        // перевод цвета из RGB в HSV: оттенок h (0-360), насыщенность s и яркость v (0-1)
        public static void Hsv(double r, double g, double b, out double h, out double s, out double v)
        {
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            v = mx / 255.0; s = mx <= 0 ? 0 : (mx - mn) / mx; h = 0;
            if (mx - mn < 1e-6) return;
            if (mx == r) h = 60 * (((g - b) / (mx - mn)) % 6);
            else if (mx == g) h = 60 * ((b - r) / (mx - mn) + 2);
            else h = 60 * ((r - g) / (mx - mn) + 4);
            if (h < 0) h += 360;
        }

        // название цвета по RGB (красный, оранжевый, ... ); background=true - для фона строки (тёмные и серые не считаются цветом)
        public static string Name(double r, double g, double b, bool background)
        {
            double h, s, v; Hsv(r, g, b, out h, out s, out v);
            if (background) { if (v < 0.16 || s < 0.30) return "нет"; }
            else
            {
                if (v < 0.25) return "нет";
                if (s < 0.25) return v > 0.72 ? "белый" : "серый";
            }
            if (h < 14 || h >= 340) return "красный";
            if (h < 40) return "оранжевый";
            if (h < 70) return "жёлтый";
            if (h < 165) return "зелёный";
            if (h < 200) return "голубой";
            if (h < 250) return "синий";
            if (h < 290) return "фиолетовый";
            return "розовый";
        }

        // Цвет фона и текста в прямоугольнике (ячейка строки)
        public static void Cell(Frame f, Rectangle r, out string text, out string bg)
        {
            text = "нет"; bg = "нет";
            r.Intersect(new Rectangle(0, 0, f.W, f.H));
            if (r.Width < 3 || r.Height < 3) return;
            var lum = new List<int>();
            for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++) lum.Add(f.Gray[y * f.W + x]);
            lum.Sort(); int med = lum[lum.Count / 2];
            double br = 0, bgc = 0, bb = 0; int nb = 0;
            double tr = 0, tg = 0, tb = 0; int nt = 0;
            int hiThr = med + 45;
            for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++)
            {
                int i = (y * f.W + x) * 3; int l = f.Gray[y * f.W + x];
                if (l <= med + 8) { bb += f.Rgb[i]; bgc += f.Rgb[i + 1]; br += f.Rgb[i + 2]; nb++; }
                else if (l >= hiThr) { tb += f.Rgb[i]; tg += f.Rgb[i + 1]; tr += f.Rgb[i + 2]; nt++; }
            }
            if (nb > 0) bg = Name(br / nb, bgc / nb, bb / nb, true);
            if (nt >= 6)
            {
                text = Name(tr / nt, tg / nt, tb / nt, false);
                var cnt = new Dictionary<string, int>();
                for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++)
                {
                    if (f.Gray[y * f.W + x] < hiThr) continue;
                    int i = (y * f.W + x) * 3; string n = Name(f.Rgb[i + 2], f.Rgb[i + 1], f.Rgb[i], false);
                    if (n == "нет" || n == "белый" || n == "серый") continue;
                    int c; cnt.TryGetValue(n, out c); cnt[n] = c + 1;
                }
                if (cnt.Count > 0) { var best = cnt.OrderByDescending(k => k.Value).First(); if (best.Value >= Math.Max(5, nt / 5)) text = best.Key; }
            }
        }

        // Метка-значок: самый частый насыщенный цвет в области иконки
        public static string Tag(Frame f, Rectangle r, string bgName)
        {
            r.Intersect(new Rectangle(0, 0, f.W, f.H));
            if (r.Width < 3 || r.Height < 3) return "нет";
            var cnt = new Dictionary<string, int>();
            for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++)
            {
                int i = (y * f.W + x) * 3; double h, s, v;
                Hsv(f.Rgb[i + 2], f.Rgb[i + 1], f.Rgb[i], out h, out s, out v);
                if (s < 0.45 || v < 0.35) continue;
                string n = Name(f.Rgb[i + 2], f.Rgb[i + 1], f.Rgb[i], false);
                if (n == bgName) continue;   // цвет фона строки - это не метка
                int c; cnt.TryGetValue(n, out c); cnt[n] = c + 1;
            }
            if (cnt.Count == 0) return "нет";
            var best = cnt.OrderByDescending(k => k.Value).First();
            return best.Value >= 4 ? best.Key : "нет";
        }

        // светлый цвет строки для таблицы в окне программы
        public static Color Ui(string n)
        {
            switch (n)
            {
                case "красный": return Color.FromArgb(255, 205, 205);
                case "оранжевый": return Color.FromArgb(255, 222, 190);
                case "жёлтый": return Color.FromArgb(255, 245, 185);
                case "зелёный": return Color.FromArgb(205, 240, 205);
                case "голубой": return Color.FromArgb(200, 238, 250);
                case "синий": return Color.FromArgb(200, 215, 250);
                case "фиолетовый": return Color.FromArgb(225, 210, 250);
                case "розовый": return Color.FromArgb(250, 210, 238);
                default: return Color.Empty;
            }
        }
        // цвет кружка для HTML-страницы таблица.html
        public static string Html(string n)
        {
            switch (n)
            {
                case "красный": return "#e5484d"; case "оранжевый": return "#f08a24"; case "жёлтый": return "#e5c33c";
                case "зелёный": return "#3fb950"; case "голубой": return "#4cc2ff"; case "синий": return "#3b6cf6";
                case "фиолетовый": return "#a371f7"; case "розовый": return "#f778ba"; case "белый": return "#e6e6e6";
                case "серый": return "#9aa4aa"; default: return "";
            }
        }
    }
}
