// ================================================================
// Интерфейс: языки (папка Localization), темы (светлая / тёмная) и проверка, что текст влезает.
// Язык = папка в Localization (Russian, English, ...). В ней файл interface.txt: строки «ключ = текст».
// Хочешь новый язык - скопируй папку English, назови Deutsch и переведи правую часть строк.
// ================================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace EveMonitor
{
    // ---------------- языки ----------------
    static class L
    {
        public static string Dir;                       // папка Localization рядом с программой
        public static string Current = "Russian";       // выбранный язык (имя папки)
        static Dictionary<string, string> words = new Dictionary<string, string>();

        // русские тексты по умолчанию: если в файле языка нет ключа, берётся отсюда
        public static readonly string[,] Defaults = {
            { "language_name", "Русский" },
            { "app_title", "EvE Monitor" },
            { "mini_title", "EvE Monitor — тревоги" },
            { "sound_title", "Звуки" },
            { "btn_pause_tip", "Пауза: остановить чтение экрана" },
            { "btn_play_tip", "Продолжить чтение экрана" },
            { "btn_find", "Поиск окон" },
            { "btn_mini", "Мини окно" },
            { "btn_browser", "Браузер" },
            { "btn_folder", "Папка с данными" },
            { "btn_sounds", "Звуки" },
            { "chk_pause5", "Пауза 5 минут" },
            { "chk_pause5_left", "Пауза (ещё {0})" },
            { "chk_history", "История" },
            { "chk_topmost", "Поверх окон" },
            { "lbl_character", "Персонаж:" },
            { "lbl_sirens", "Сирена:" },
            { "s_enemies", "враги (красный, оранжевый, жёлтый ник)" },
            { "s_neutrals", "нейтралы (все, кроме своих)" },
            { "s_npc", "красные NPC" },
            { "s_probes", "Развед зонды (новые красные сигнатуры)" },
            { "s_dscan", "пеленгатор (боевые зонды — супер сирена, изменилось количество — обычная)" },
            { "s_danger", "пеленгатор: опасные корабли" },
            { "s_watch", "сторож: окно недоступно" },
            { "s_zkill", "проверка на zKillboard" },
            { "s_journal", "журнал игроков" },
            { "menu_theme", "Тема" },
            { "theme_light", "Светлая" },
            { "theme_dark", "Тёмная" },
            { "menu_lang", "Язык" },
            { "tab_overview", "Обзорная панель" },
            { "tab_probes", "Разведзонды" },
            { "tab_dscan", "Пеленгатор" },
            { "tab_alerts", "Тревоги" },
            { "st_start", "Запуск…" },
            { "st_find", "Окна будут найдены заново при следующем скане" },
            { "st_no_eve", "Окно EVE не найдено — запустите игру (жду)…" },
            { "st_paused", "ПАУЗА — чтение экрана остановлено" },
            { "st_mute", "ПАУЗА СИРЕН ещё {0}" },
            { "st_windows", "окон EVE: {0}" },
            { "st_super", "СУПЕР СИРЕНА" },
            { "st_unavail", "недоступно" },
            { "st_minimized", "окно свернуто: свёрнутая игра не рисует картинку. Не сворачивайте её, а просто закройте другими окнами" },
            { "st_nopic", "не удалось получить картинку окна" },
            { "st_error", "ошибка" },
            { "st_scan", "скан №{0}" },
            { "st_ms", "мс" },
            { "st_rows", "строк" },
            { "st_data", "данные" },
            { "st_alarm", "ТРЕВОГА" },
            { "st_super_probe", "СУПЕР СИРЕНА: новый неизвестный сигнал в зондах" },
            { "st_super_combat", "СУПЕР СИРЕНА: боевые зонды на пеленгаторе ({0})" },
            { "st_textfix", "Проверка текста: не влезало надписей — {0}, размер исправлен (список: Localization\\проверка_текста.txt)" },
            { "mini_mute_line", "ПАУЗА — сирены молчат ещё {0}" },
            { "mini_no_eve", "Окна EVE не найдены" },
            { "mini_super", "СУПЕР СИРЕНА" },
            { "mini_newsig", "новая сигнатура" },
            { "mini_combat", "боевые зонды ({0})" },
            { "mini_newsig_combat", "новая сигнатура + боевые зонды" },
            { "mini_unavail", "окно недоступно" },
            { "mini_quiet", "тихо" },
            { "mini_sec", "с" },
            { "snd_volume", "Громкость: {0}%" },
            { "snd_sound", "Звук" },
            { "snd_name0", "Сирена (вой)" },
            { "snd_name1", "Тревога (пик-пик)" },
            { "snd_name2", "Клаксон" },
            { "snd_name3", "СУПЕР СИРЕНА (очень громко и противно)" },
            { "snd_test", "Проверить звук" },
            { "snd_note", "Супер сирена всегда играет на полной громкости" },
            { "snd_voice", "Голос после сирены (ник окна и тип тревоги)" },
            { "snd_voice_vol", "Громкость голоса: {0}%" },
            { "snd_test_voice", "Проверить голос" },
            { "snd_ok", "Готово" },
        };

        // английский перевод (файл English создаётся из него, если папки ещё нет)
        static readonly Dictionary<string, string> English = new Dictionary<string, string> {
            { "language_name", "English" },
            { "app_title", "EvE Monitor" },
            { "mini_title", "EvE Monitor — alarms" },
            { "sound_title", "Sounds" },
            { "btn_pause_tip", "Pause: stop reading the screen" },
            { "btn_play_tip", "Continue reading the screen" },
            { "btn_find", "Find windows" },
            { "btn_mini", "Mini window" },
            { "btn_browser", "Browser" },
            { "btn_folder", "Data folder" },
            { "btn_sounds", "Sounds" },
            { "chk_pause5", "Pause 5 minutes" },
            { "chk_pause5_left", "Pause ({0} left)" },
            { "chk_history", "History" },
            { "chk_topmost", "Always on top" },
            { "lbl_character", "Character:" },
            { "lbl_sirens", "Siren:" },
            { "s_enemies", "enemies (red, orange, yellow name)" },
            { "s_neutrals", "neutrals (everyone except friends)" },
            { "s_npc", "red NPCs" },
            { "s_probes", "Probe scanner (new red signatures)" },
            { "s_dscan", "d-scan (combat probes — super siren, count changed — normal)" },
            { "s_danger", "d-scan: dangerous ships" },
            { "s_watch", "watchdog: window unavailable" },
            { "s_zkill", "zKillboard check" },
            { "s_journal", "player log" },
            { "menu_theme", "Theme" },
            { "theme_light", "Light" },
            { "theme_dark", "Dark" },
            { "menu_lang", "Language" },
            { "tab_overview", "Overview" },
            { "tab_probes", "Probe scanner" },
            { "tab_dscan", "D-scan" },
            { "tab_alerts", "Alarms" },
            { "st_start", "Starting…" },
            { "st_find", "Windows will be searched again on the next scan" },
            { "st_no_eve", "EVE window not found — start the game (waiting)…" },
            { "st_paused", "PAUSE — screen reading stopped" },
            { "st_mute", "SIRENS PAUSED for {0}" },
            { "st_windows", "EVE windows: {0}" },
            { "st_super", "SUPER SIREN" },
            { "st_unavail", "unavailable" },
            { "st_minimized", "window minimized: a minimized game draws no picture. Do not minimize it, just cover it with other windows" },
            { "st_nopic", "could not get the window picture" },
            { "st_error", "error" },
            { "st_scan", "scan #{0}" },
            { "st_ms", "ms" },
            { "st_rows", "rows" },
            { "st_data", "data" },
            { "st_alarm", "ALARM" },
            { "st_super_probe", "SUPER SIREN: new unknown signal in probe scanner" },
            { "st_super_combat", "SUPER SIREN: combat probes on d-scan ({0})" },
            { "st_textfix", "Text check: {0} labels did not fit, size fixed (list: Localization\\проверка_текста.txt)" },
            { "mini_mute_line", "PAUSE — sirens silent for {0}" },
            { "mini_no_eve", "No EVE windows found" },
            { "mini_super", "SUPER SIREN" },
            { "mini_newsig", "new signature" },
            { "mini_combat", "combat probes ({0})" },
            { "mini_newsig_combat", "new signature + combat probes" },
            { "mini_unavail", "window unavailable" },
            { "mini_quiet", "quiet" },
            { "mini_sec", "s" },
            { "snd_volume", "Volume: {0}%" },
            { "snd_sound", "Sound" },
            { "snd_name0", "Siren (wail)" },
            { "snd_name1", "Alarm (beep-beep)" },
            { "snd_name2", "Klaxon" },
            { "snd_name3", "SUPER SIREN (very loud and nasty)" },
            { "snd_test", "Test sound" },
            { "snd_note", "Super siren always plays at full volume" },
            { "snd_voice", "Voice after siren (window name and alarm type)" },
            { "snd_voice_vol", "Voice volume: {0}%" },
            { "snd_test_voice", "Test voice" },
            { "snd_ok", "Done" },
        };

        // создать папки Russian и English, если их нет (свои правки в файлах не трогаем)
        public static void Init(string programDir, string lang)
        {
            Dir = Path.Combine(programDir, "Localization");
            Directory.CreateDirectory(Dir);
            var ru = new Dictionary<string, string>();
            for (int i = 0; i < Defaults.GetLength(0); i++) ru[Defaults[i, 0]] = Defaults[i, 1];
            WriteIfMissing("Russian", ru);
            WriteIfMissing("English", English);
            Load(lang);
        }

        // записать файл языка, если его ещё нет
        static void WriteIfMissing(string name, Dictionary<string, string> d)
        {
            string f = Path.Combine(Dir, name, "interface.txt");
            if (File.Exists(f)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            var sb = new StringBuilder();
            sb.AppendLine("# Язык интерфейса EvE Monitor. Формат: ключ = текст. Ключ слева не менять, переводить только текст справа.");
            sb.AppendLine("# {0} - сюда программа подставит число или время. Строки с # - комментарии.");
            for (int i = 0; i < Defaults.GetLength(0); i++)
            {
                string k = Defaults[i, 0], v;
                sb.AppendLine(k + " = " + (d.TryGetValue(k, out v) ? v : Defaults[i, 1]));
            }
            File.WriteAllText(f, sb.ToString(), new UTF8Encoding(true));
        }

        // список языков: каждая папка с файлом interface.txt (имя папки, название для меню)
        public static List<Tuple<string, string>> List()
        {
            var r = new List<Tuple<string, string>>();
            foreach (var d in Directory.GetDirectories(Dir).OrderBy(x => x))
            {
                string f = Path.Combine(d, "interface.txt");
                if (!File.Exists(f)) continue;
                var w = Read(f); string n;
                r.Add(Tuple.Create(Path.GetFileName(d), w.TryGetValue("language_name", out n) ? n : Path.GetFileName(d)));
            }
            return r;
        }

        // прочитать файл языка «ключ = текст»
        static Dictionary<string, string> Read(string f)
        {
            var d = new Dictionary<string, string>();
            try
            {
                foreach (var line in File.ReadAllLines(f, Encoding.UTF8))
                {
                    var t = line.Trim();
                    if (t.Length == 0 || t.StartsWith("#")) continue;
                    int i = t.IndexOf('=');
                    if (i <= 0) continue;
                    d[t.Substring(0, i).Trim()] = t.Substring(i + 1).Trim().Replace("\\n", "\n");
                }
            }
            catch { }
            return d;
        }

        // включить язык (если папки нет - русский)
        public static void Load(string lang)
        {
            string f = Path.Combine(Dir, lang ?? "", "interface.txt");
            if (string.IsNullOrEmpty(lang) || !File.Exists(f)) { lang = "Russian"; f = Path.Combine(Dir, lang, "interface.txt"); }
            Current = lang;
            words = Read(f);
        }

        // текст по ключу; нет в файле - русский по умолчанию
        public static string T(string key)
        {
            string v;
            var w = words;
            if (w.TryGetValue(key, out v) && v.Length > 0) return v;
            for (int i = 0; i < Defaults.GetLength(0); i++) if (Defaults[i, 0] == key) return Defaults[i, 1];
            return key;
        }

        // текст с подстановкой {0}
        public static string F(string key, object a)
        {
            try { return string.Format(T(key), a); } catch { return T(key) + " " + a; }
        }
    }

    // ---------------- темы ----------------
    static class Theme
    {
        public static bool Dark;
        // тёмная: тёмно-серый фон и белый текст
        public static readonly Color DBack = Color.FromArgb(45, 45, 48), DPanel = Color.FromArgb(37, 37, 38),
            DButton = Color.FromArgb(63, 63, 70), DBorder = Color.FromArgb(90, 90, 96), DText = Color.White, DGrid = Color.FromArgb(70, 70, 74);

        public static Color Back { get { return Dark ? DBack : SystemColors.Control; } }
        public static Color Text { get { return Dark ? DText : SystemColors.ControlText; } }
        public static Color GridBack { get { return Dark ? DPanel : SystemColors.Window; } }
        public static Color TabSel { get { return Dark ? Color.FromArgb(0, 122, 204) : Color.FromArgb(204, 228, 247); } }
        public static Color TabSelText { get { return Dark ? Color.White : Color.Black; } }

        // покрасить окно и всё, что в нём лежит
        public static void Apply(Control root)
        {
            root.BackColor = Back; root.ForeColor = Text;
            foreach (Control c in root.Controls) Paint(c);
        }

        static void Paint(Control c)
        {
            if (c is Button)
            {
                var b = (Button)c;
                if ("tab".Equals(b.Tag)) { }   // кнопки вкладок красит сам MainForm
                else if (Dark) { b.FlatStyle = FlatStyle.Flat; b.BackColor = DButton; b.ForeColor = DText; b.FlatAppearance.BorderColor = DBorder; }
                else { b.FlatStyle = FlatStyle.Standard; b.BackColor = SystemColors.Control; b.ForeColor = SystemColors.ControlText; b.UseVisualStyleBackColor = true; }
            }
            else if (c is DataGridView)
            {
                var g = (DataGridView)c;
                g.EnableHeadersVisualStyles = !Dark;
                g.BackgroundColor = GridBack; g.GridColor = Dark ? DGrid : SystemColors.ControlDark;
                g.DefaultCellStyle.BackColor = GridBack; g.DefaultCellStyle.ForeColor = Dark ? DText : SystemColors.ControlText;
                g.ColumnHeadersDefaultCellStyle.BackColor = Dark ? DButton : SystemColors.Control;
                g.ColumnHeadersDefaultCellStyle.ForeColor = Dark ? DText : SystemColors.ControlText;
                g.BorderStyle = Dark ? BorderStyle.None : BorderStyle.FixedSingle;
            }
            else if (c is ListBox || c is ComboBox || c is TextBox)
            {
                c.BackColor = GridBack; c.ForeColor = Dark ? DText : SystemColors.WindowText;
                if (c is ComboBox) ((ComboBox)c).FlatStyle = Dark ? FlatStyle.Flat : FlatStyle.Standard;
            }
            else if (c is MenuStrip)
            {
                var m = (MenuStrip)c;
                m.Renderer = Dark ? (ToolStripRenderer)new ToolStripProfessionalRenderer(new DarkMenu()) : new ToolStripProfessionalRenderer();
                m.BackColor = Back; m.ForeColor = Text;
                foreach (ToolStripItem it in m.Items) PaintItem(it);
            }
            else { c.BackColor = Back; c.ForeColor = Text; }
            if (!(c is DataGridView)) foreach (Control k in c.Controls) Paint(k);
        }

        static void PaintItem(ToolStripItem it)
        {
            it.ForeColor = Text;
            var mi = it as ToolStripMenuItem;
            if (mi == null) return;
            mi.DropDown.BackColor = Dark ? DPanel : SystemColors.Menu;
            foreach (ToolStripItem k in mi.DropDownItems) PaintItem(k);
        }

        // цвета меню для тёмной темы
        class DarkMenu : ProfessionalColorTable
        {
            public override Color MenuStripGradientBegin { get { return DBack; } }
            public override Color MenuStripGradientEnd { get { return DBack; } }
            public override Color MenuItemSelected { get { return DButton; } }
            public override Color MenuItemSelectedGradientBegin { get { return DButton; } }
            public override Color MenuItemSelectedGradientEnd { get { return DButton; } }
            public override Color MenuItemPressedGradientBegin { get { return DPanel; } }
            public override Color MenuItemPressedGradientEnd { get { return DPanel; } }
            public override Color MenuItemBorder { get { return DBorder; } }
            public override Color MenuBorder { get { return DBorder; } }
            public override Color ToolStripDropDownBackground { get { return DPanel; } }
            public override Color ImageMarginGradientBegin { get { return DPanel; } }
            public override Color ImageMarginGradientMiddle { get { return DPanel; } }
            public override Color ImageMarginGradientEnd { get { return DPanel; } }
            public override Color CheckBackground { get { return DButton; } }
            public override Color CheckSelectedBackground { get { return DButton; } }
            public override Color SeparatorDark { get { return DBorder; } }
        }
    }

    // ---------------- проверка, что текст влезает ----------------
    static class Fit
    {
        // проходим по всем надписям окна: если текст шире места - увеличиваем место и запоминаем.
        // Возвращает список того, что не влезало (пустой - всё хорошо).
        public static List<string> Check(Form f)
        {
            var bad = new List<string>();
            int needW = 0;
            Walk(f, f, bad, ref needW);
            // если какая-то надпись шире самого окна - окно не даём сделать уже неё
            int border = f.Width - f.ClientSize.Width;
            if (needW > 0 && f.MinimumSize.Width < needW + border) f.MinimumSize = new Size(needW + border, f.MinimumSize.Height);
            if (f.Width < f.MinimumSize.Width) f.Width = f.MinimumSize.Width;
            return bad;
        }

        static void Walk(Form f, Control c, List<string> bad, ref int needW)
        {
            foreach (Control k in c.Controls)
            {
                if (k.Visible && k.Text.Length > 0 && (k is Button || k is CheckBox || k is RadioButton || k is Label))
                {
                    int extra = k is Button ? 16 : (k is CheckBox || k is RadioButton ? 22 : 2);
                    var sz = TextRenderer.MeasureText(k.Text, k.Font);
                    int need = sz.Width + extra + k.Padding.Horizontal;
                    if (!k.AutoSize && need > k.Width)
                    {
                        bad.Add(f.Name + " / " + k.Name + ": «" + k.Text + "» нужно " + need + " px, было " + k.Width);
                        k.Width = need;
                        if (k.Height < sz.Height + 6) k.Height = sz.Height + 6;
                    }
                    // надпись шире всего окна - окно станет минимум такой ширины
                    needW = Math.Max(needW, need + k.Margin.Horizontal + 16);
                }
                if (!(k is DataGridView)) Walk(f, k, bad, ref needW);
            }
        }

        // записать отчёт о проверке в Localization\проверка_текста.txt
        public static void Report(List<string> bad)
        {
            try
            {
                File.WriteAllLines(Path.Combine(L.Dir, "проверка_текста.txt"),
                    new[] { DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  язык: " + L.Current + "  не влезало: " + bad.Count }.Concat(bad), new UTF8Encoding(true));
            }
            catch { }
        }
    }
}
