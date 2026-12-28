// ================================================================
// Опасные корабли на пеленгаторе: бубледуйки и тяжёлые бубледуйки.
// Список читается из файла опасные_корабли.txt рядом с программой.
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
    // ---------------- опасные корабли на пеленгаторе (список в файле опасные_корабли.txt) ----------------
    static class DangerShips
    {
        static List<Tuple<string[], string, string>> list = new List<Tuple<string[], string, string>>();
        public static string File_;
        const string Default =
            "; Опасные корабли для пеленгатора. Формат: Категория: Корабль, Корабль, ...\r\n" +
            "; Строки с ; в начале не работают. Названия как в игре (английские).\r\n" +
            "; Голос называет категорию (то, что до двоеточия).\r\n" +
            "бубледуйка: Sabre, Flycatcher, Heretic, Eris\r\n" +
            "тяжёлая бубледуйка: Onyx, Broadsword, Phobos, Devoter, Fiend, Laelaps\r\n";

        static string[] Tok(string s) { return Regex.Split((s ?? "").ToLowerInvariant(), @"[^a-z0-9]+").Where(x => x.Length > 0).ToArray(); }

        // читаем опасные_корабли.txt (если файла нет - создаём со списком по умолчанию)
        public static void Load(string dir)
        {
            File_ = Path.Combine(dir, "опасные_корабли.txt");
            if (!File.Exists(File_)) File.WriteAllText(File_, Default, new UTF8Encoding(true));
            var l = new List<Tuple<string[], string, string>>();
            foreach (var line in File.ReadAllLines(File_, Encoding.UTF8))
            {
                var s = line.Trim(); if (s.StartsWith(";")) continue;
                int i = s.IndexOf(':'); if (i <= 0) continue;
                string cat = s.Substring(0, i).Trim();
                foreach (var ship in s.Substring(i + 1).Split(','))
                {
                    var t = Tok(ship); if (t.Length == 0) continue;
                    l.Add(Tuple.Create(t, ship.Trim(), cat));
                }
            }
            list = l.OrderByDescending(x => x.Item1.Length).ToList();
        }

        // ищем название корабля среди слов (небольшие ошибки распознавания допускаются у длинных слов)
        public static bool Match(string text, out string ship, out string cat)
        {
            ship = cat = null;
            var t = Tok(text);
            foreach (var e in list)
            {
                var k = e.Item1;
                for (int i = 0; i + k.Length <= t.Length; i++)
                {
                    bool ok = true;
                    for (int j = 0; j < k.Length && ok; j++)
                    {
                        string a = t[i + j], b = k[j];
                        if (a == b) continue;
                        if (b.Length >= 5 && Math.Abs(a.Length - b.Length) <= 1 && Engine.Lev(a, b) <= 1) continue;
                        ok = false;
                    }
                    if (ok) { ship = e.Item2; cat = e.Item3; return true; }
                }
            }
            return false;
        }
    }
}
