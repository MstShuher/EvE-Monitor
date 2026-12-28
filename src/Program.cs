// ================================================================
// Точка входа: запуск программы и служебные режимы /seed (обучение цифрам) и /test (проверка на снимке).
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
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Native.SetProcessDPIAware();
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            Engine en;
            try { en = new Engine(dir); }
            catch (Exception ex) { MessageBox.Show("Не удалось запуститься: " + ex.Message, "EvE Monitor"); return; }
            if (args.Length >= 7 && args[0] == "/seed")
            {
                var r = new Rectangle(int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4]), int.Parse(args[5]));
                File.WriteAllText(Path.Combine(en.TempDir, "seed.txt"), en.Seed(args[1], r, args[6].Split('|')), new UTF8Encoding(true));
                return;
            }
            if (args.Length >= 2 && args[0] == "/test")
            {
                // проверка на сохранённом снимке: EVE Монитор.exe /test снимок.png
                try
                {
                    en.Title = "EVE - test";
                    Engine.Dig.Log = new StringBuilder(); en.DebugWords = new StringBuilder();
                    var cap = Engine.FromFile(args[1]);
                    var sw = Stopwatch.StartNew(); string det = en.Detect(cap); long dms = sw.ElapsedMilliseconds;
                    var times = new List<long>(); List<Table> tables = null;
                    for (int k = 0; k < 2; k++)
                    {
                        foreach (var p in en.Panels) p.LastSig = 0;
                        sw.Restart(); string d2; tables = en.ScanFrame(cap, out d2); en.CheckAlerts(tables); times.Add(sw.ElapsedMilliseconds);
                    }
                    sw.Restart(); string d3; en.ScanFrame(cap, out d3); long cached = sw.ElapsedMilliseconds;
                    en.Output(tables, DateTime.Now, times.Last());
                    File.WriteAllText(Path.Combine(en.TempDir, "words.txt"), en.DebugWords.ToString(), new UTF8Encoding(true)); File.WriteAllText(Path.Combine(en.TempDir, "digits.txt"), Engine.Dig.Log.ToString(), new UTF8Encoding(true));
                    File.WriteAllText(Path.Combine(en.TempDir, "test.txt"), det + "\r\nпоиск окон: " + dms + " мс, скан: " + string.Join("/", times) + " мс, без изменений: " + cached + " мс\r\nтревоги: " + string.Join(" | ", en.Alerts) + "\r\n", new UTF8Encoding(true));
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(en.TempDir, "test.txt"), ex.ToString()); }
                return;
            }
            if (!File.Exists(en.TessExe)) { MessageBox.Show("Не найдена папка tesseract рядом с программой.\n" + en.TessExe, "EvE Monitor"); return; }
            L.Init(dir, en.Get("язык", "Russian"));
            Application.EnableVisualStyles();
            if (args.Length >= 5 && args[0] == "/ui") { var r = new MainForm(en).Shot(args[1], args[2] == "dark", int.Parse(args[3]), args[4]); File.WriteAllText(args[4] + ".txt", r, new UTF8Encoding(true)); return; }
            Application.Run(new MainForm(en));
        }
    }
}
