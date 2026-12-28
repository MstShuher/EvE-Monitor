// ================================================================
// ДВИЖОК, часть 1: основа.
// Один объект Engine = одно окно EVE (один персонаж). Общие для всех окон вещи помечены static.
// Здесь: поля, имя персонажа из заголовка окна, боевые зонды, создание движка, settings.ini.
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
        public string Dir, TessExe, TessData, TempDir, DataDir;
        // общее для всех окон EVE
        public static Dictionary<string, string> Cfg = new Dictionary<string, string>();
        public static Digits Dig;
        static bool inited; static readonly object initLock = new object();
        public static readonly List<Engine> Clients = new List<Engine>();
        public static readonly List<string> AlertLog = new List<string>();    // журнал тревог всех окон
        public static int AlertVersion;
        static long gSeq; static readonly object pubLock = new object();
        static HttpListener http; public static string HttpInfo = ""; static string gDataDir;
        static volatile string liveJson = "{}", liveHtml = "";

        // своё у каждого окна EVE
        public IntPtr Handle; public volatile string Title = "";
        public volatile bool Gone, Unavailable, EverGood;
        public DateTime LastGood = DateTime.MinValue, LastWatch = DateTime.MinValue, LastAlertTime = DateTime.MinValue, LastSuperSay = DateTime.MinValue;
        public string LastAlertText = "", StatusText = "", WhyBad = "";
        public string ClientJson = "", ClientHtml = "";
        public List<Table> LastTables;
        public List<Tuple<string, string, int>> DangerNow = new List<Tuple<string, string, int>>();
        Dictionary<string, Tuple<int, DateTime>> dangerMax = new Dictionary<string, Tuple<int, DateTime>>();
        // ник персонажа из заголовка окна: «EVE - MyPilot» -> «MyPilot»
        public static string NameOf(string title)
        {
            string t = (title ?? "").Trim();
            if (t.StartsWith("EVE - ")) t = t.Substring(6); else if (t.StartsWith("EVE")) t = t.Substring(3).TrimStart(' ', '-');
            return t.Length == 0 ? "EVE (login)" : t;
        }
        public string Name { get { return NameOf(Title); } }
        public string ClientDir
        {
            get
            {
                string n = new string(Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
                string d = Path.Combine(DataDir, n); Directory.CreateDirectory(d); return d;
            }
        }

        public PanelDef[] Panels;
        public bool LayoutDirty = true;
        public string LastMode = "";
        public long Seq; public bool ProbeAlarm, CombatAlarm; public int CombatCount;
        // боевой зонд: допускаем ошибки распознавания (Cornbat, Combai, Scaner ...)
        public static bool IsCombatProbe(string s)
        {
            string n = Regex.Replace(s.ToLowerInvariant().Replace("rn", "m"), @"[^a-zа-я]", "");
            if (n.Contains("satori") || n.Contains("horigu")) return true;
            if (n.Contains("боевойзонд") || n.Contains("боевойразведзонд")) return true;
            bool combat = false;
            for (int i = 0; i + 6 <= n.Length && !combat; i++) if (Lev(n.Substring(i, 6), "combat") <= 1) combat = true;
            if (!combat) return false;
            if (n.Contains("core")) return false;
            return n.Contains("prob") || n.Contains("scan") || n.Contains("robe") || n.Contains("canner");
        }
        public List<string> Alerts = new List<string>();      // тревоги последнего скана
        DateTime lastDetect = DateTime.MinValue;
        static DateTime lastDigSave = DateTime.Now;
        Dictionary<string, int> miss = new Dictionary<string, int>();
        Dictionary<string, DateTime> seenHostile = new Dictionary<string, DateTime>(), seenNeutral = new Dictionary<string, DateTime>(), seenProbe = new Dictionary<string, DateTime>(), seenNpc = new Dictionary<string, DateTime>();
        List<string> dscanPrev;

        static readonly string[] Canon = {
            "Расстояние","Название","Тип","Типоразмер","Скорость","Радиальная скорость (м/с)",
            "Трансверсальная скорость (м/с)","Угловая скорость (град./сек.)","Код","Тип сигнала","Чёткость",
            "Группа","Корпорация","Альянс","Пилот","Статус" };

        // создание движка для одного окна EVE; общие вещи (настройки, цифры, списки) загружаются один раз
        public Engine(string dir)
        {
            Dir = dir;
            TessExe = Path.Combine(dir, "tesseract\\tesseract.exe");
            TessData = Path.Combine(dir, "tesseract\\tessdata");
            TempDir = Path.Combine(Path.GetTempPath(), "EveMonitor");
            DataDir = Path.Combine(dir, "data");
            Directory.CreateDirectory(TempDir); Directory.CreateDirectory(DataDir); gDataDir = DataDir;
            lock (initLock)
                if (!inited)
                {
                    LoadCfg();
                    Dig = new Digits(Path.Combine(dir, "training\\digits.txt")); LoadCorr();
                    DangerShips.Load(dir); Intel.Init(DataDir); Journal.Init(DataDir);
                    inited = true;
                }
            Panels = new[] {
                new PanelDef{ Key="overview", Title="Обзорная панель", TitleKey="обзорн", Lang=Get("язык_обзорная","rusf+engf"), BottomKeys=new string[0] },
                new PanelDef{ Key="probes", Title="Разведзонды", TitleKey="развед", Lang=Get("язык_зонды","rus+eng"), BottomKeys=new[]{"пусков","запуск"} },
                new PanelDef{ Key="dscan", Title="Пеленгатор", TitleKey="пеленг", Lang=Get("язык_пеленгатор","rusf+engf"), BottomKeys=new[]{"радиус"} },
            };
        }

        // ---------- настройки ----------
        public string CfgFile { get { return Path.Combine(Dir, "settings.ini"); } }
        // чтение settings.ini (если файла нет - создаём с настройками по умолчанию)
        void LoadCfg()
        {
            if (!File.Exists(CfgFile))
                File.WriteAllText(CfgFile,
                    "; Настройки EvE Monitor\r\n" +
                    "; пауза между сканами в секундах; 0 - сканировать без пауз (максимально быстро)\r\nинтервал=0\r\n" +
                    "; увеличение картинки перед распознаванием (2 - быстро, 3 - точнее, но медленнее)\r\nувеличение=3\r\n" +
                    "; часть заголовка окна игры, чтобы следить только за одним клиентом (например MyPilot); пусто - за всеми окнами EVE\r\nокно=\r\n" +
                    "; 1 - дописывать каждый скан в папку data\\<ник>\\history\r\nистория=1\r\n" +
                    "язык_обзорная=rusf+engf\r\nязык_зонды=rus+eng\r\nязык_пеленгатор=rusf+engf\r\n" +
                    "; через сколько секунд заново искать окна на экране\r\nпоиск_окон=120\r\n" +
                    "; сирены: 1 - включено, 0 - выключено\r\nсирена_враги=1\r\nсирена_нейтралы=0\r\nсирена_нпс=1\r\nсирена_зонды=1\r\nсирена_пеленгатор=1\r\n" +
                    "; звук: 0 - вой, 1 - пик-пик, 2 - клаксон, 3 - супер сирена; громкость 0-100\r\nзвук=0\r\nгромкость=80\r\n; звук супер сирены (новые красные сигнатуры, боевые зонды на пеленгаторе)\r\nзвук_зонды=3\r\n" +
                    "; пеленгатор: бубледуйки и тяжёлые бубледуйки (список в danger_ships.txt)\r\nсирена_опасные=1\r\n" +
                    "; сторож: окно EVE недоступно или закрылось; через сколько секунд\r\nсирена_сторож=1\r\nсторож_сек=15\r\n" +
                    "; голос после сирены «ник окна, тип тревоги»\r\nголос=1\r\nгромкость_голоса=100\r\n" +
                    "; проверка игроков на zKillboard и журнал игроков\r\nzkill=1\r\nжурнал=1\r\n; 1 - открывать мини-окно при запуске\r\nмини_окно=1\r\n" +
                    "; порт для чтения данных другой программой: http://localhost:порт/  (0 - выключить)\r\nпорт=8765\r\n",
                    new UTF8Encoding(true));
            foreach (var l in File.ReadAllLines(CfgFile, Encoding.UTF8))
            {
                var s = l.Trim(); if (s.StartsWith(";") || !s.Contains("=")) continue;
                int i = s.IndexOf('='); Cfg[s.Substring(0, i).Trim()] = s.Substring(i + 1).Trim();
            }
        }
        public string Get(string k, string d) { string v; lock (Cfg) return Cfg.TryGetValue(k, out v) && v.Length > 0 ? v : d; }
        public int GetI(string k, int d) { int v; return int.TryParse(Get(k, ""), out v) ? v : d; }
        public bool On(string k, bool d) { return Get(k, d ? "1" : "0") == "1"; }
        // изменить настройку и сразу записать её в settings.ini
        public void Set(string k, string v)
        {
            lock (Cfg)
            {
                Cfg[k] = v;
                var lines = File.ReadAllLines(CfgFile, Encoding.UTF8).ToList(); bool f = false;
                for (int i = 0; i < lines.Count; i++) if (lines[i].Trim().StartsWith(k + "=")) { lines[i] = k + "=" + v; f = true; }
                if (!f) lines.Add(k + "=" + v);
                File.WriteAllLines(CfgFile, lines, new UTF8Encoding(true));
            }
        }
    }
}
