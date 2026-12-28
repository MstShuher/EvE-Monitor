// ================================================================
// Главное окно программы: кнопки, галочки сирен, выбор персонажа, таблицы, тревоги.
// Справа вверху меню «Тема» и «Язык». Все надписи берутся из Localization (см. Ui.cs).
// Здесь же запуск чтения: на каждое окно EVE свой поток (Manager -> ClientLoop -> Tick).
// ================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace EveMonitor
{
    class MainForm : Form
    {
        Engine en;
        Label status, lChar, lSir;
        ComboBox cbClient;
        CheckBox cMute, cHist, cTop;
        Button bPause, bFind, bMini, bHtml, bFolder, bSnd;
        FlowLayoutPanel top, row2, tabBar;
        Panel content;
        MenuStrip menu; ToolStripMenuItem mTheme, mLang, mLight, mDark;
        ToolTip tip = new ToolTip();
        List<Tuple<CheckBox, string>> sirenChecks = new List<Tuple<CheckBox, string>>();
        Dictionary<string, DataGridView> grids = new Dictionary<string, DataGridView>();
        List<Button> tabBtns = new List<Button>(); List<Control> tabViews = new List<Control>(); List<string> tabKeys = new List<string>();
        int tabSel = 0;
        Dictionary<string, int> tabCounts = new Dictionary<string, int>();
        ListBox alertList;
        volatile bool paused, closing;
        Thread manager;
        MiniForm mini;
        int shownAlertVersion = -1;
        Engine shownClient; long shownSeq = -1;
        bool sync;
        string fitNote = "";
        bool testMode;   // служебная проверка /ui: окно не запускает чтение

        // создание главного окна: меню, кнопки, галочки, вкладки с таблицами
        public MainForm(Engine e)
        {
            en = e;
            Name = "MainForm";
            Width = 1250; Height = 700; StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Siren.VoiceOn = en.On("голос", true); Siren.VoiceVol = en.GetI("громкость_голоса", 100);
            Theme.Dark = en.Get("тема", "светлая") == "тёмная";

            // меню справа вверху: Тема и Язык
            menu = new MenuStrip { Dock = DockStyle.Top, Padding = new Padding(6, 2, 6, 0) };
            mTheme = new ToolStripMenuItem { Alignment = ToolStripItemAlignment.Right };
            mLang = new ToolStripMenuItem { Alignment = ToolStripItemAlignment.Right };
            mLight = new ToolStripMenuItem(); mDark = new ToolStripMenuItem();
            mLight.Click += (s, a) => SetTheme(false); mDark.Click += (s, a) => SetTheme(true);
            mTheme.DropDownItems.Add(mLight); mTheme.DropDownItems.Add(mDark);
            mLang.DropDownOpening += (s, a) => FillLangMenu();
            menu.Items.Add(mLang); menu.Items.Add(mTheme);   // справа налево: Тема, потом Язык
            MainMenuStrip = menu;

            // первая строка: ⏸, Поиск окон, Мини окно, Браузер, Папка с данными, Звуки, потом галочки
            top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 4, 6, 0), WrapContents = true };
            Func<string, Button> mkb = n => new Button { Name = n, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(70, 28), Height = 28, Padding = new Padding(4, 0, 4, 0) };
            bPause = new Button { Name = "bPause", Width = 38, Height = 28 };
            bPause.Paint += DrawPauseIcon;
            bFind = mkb("bFind"); bMini = mkb("bMini"); bHtml = mkb("bHtml"); bFolder = mkb("bFolder"); bSnd = mkb("bSnd");
            cMute = new CheckBox { Name = "cMute", AutoSize = true, Margin = new Padding(12, 8, 6, 0) };
            cHist = new CheckBox { Name = "cHist", Checked = en.On("история", true), AutoSize = true, Margin = new Padding(8, 8, 6, 0) };
            cTop = new CheckBox { Name = "cTop", AutoSize = true, Margin = new Padding(6, 8, 6, 0) };
            lChar = new Label { Name = "lChar", AutoSize = true, Margin = new Padding(12, 9, 0, 0) };
            cbClient = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(4, 4, 4, 0), DrawMode = DrawMode.OwnerDrawFixed };
            // список рисуем сами, чтобы в тёмной теме он тоже был тёмным
            cbClient.DrawItem += (s, a) =>
            {
                bool sel = (a.State & DrawItemState.Selected) != 0;
                using (var br = new SolidBrush(sel ? Theme.TabSel : Theme.GridBack)) a.Graphics.FillRectangle(br, a.Bounds);
                if (a.Index >= 0)
                    TextRenderer.DrawText(a.Graphics, cbClient.Items[a.Index].ToString(), cbClient.Font, a.Bounds, sel ? Theme.TabSelText : (Theme.Dark ? Theme.DText : SystemColors.WindowText), TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };
            top.Controls.AddRange(new Control[] { bPause, bFind, bMini, bHtml, bFolder, bSnd, cMute, cHist, cTop, lChar, cbClient });

            // вторая строка: галочки сирен
            row2 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(6, 2, 6, 0), WrapContents = true };
            lSir = new Label { Name = "lSir", AutoSize = true, Margin = new Padding(4, 6, 4, 0) };
            row2.Controls.Add(lSir);
            Action<string, string, bool> mk = (txt, key, def) =>
            {
                var c = new CheckBox { Name = txt, Checked = en.On(key, def), AutoSize = true, Margin = new Padding(6, 4, 6, 0) };
                c.CheckedChanged += (s, a) => en.Set(key, c.Checked ? "1" : "0"); row2.Controls.Add(c); sirenChecks.Add(Tuple.Create(c, txt));
            };
            mk("s_enemies", "сирена_враги", true);
            mk("s_neutrals", "сирена_нейтралы", false);
            mk("s_npc", "сирена_нпс", true);
            mk("s_probes", "сирена_зонды", true);
            mk("s_dscan", "сирена_пеленгатор", true);
            mk("s_danger", "сирена_опасные", true);
            mk("s_watch", "сирена_сторож", true);
            mk("s_zkill", "zkill", true);
            mk("s_journal", "журнал", true);

            // вкладки: свои кнопки (их можно покрасить в тёмный цвет) и место под таблицу
            tabBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(6, 4, 6, 0), WrapContents = true };
            content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 2, 6, 2) };
            foreach (var p in en.Panels)
            {
                var g = new DataGridView
                {
                    Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                    RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect
                };
                grids[p.Key] = g; AddTab("tab_" + p.Key, g);
            }
            alertList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
            AddTab("tab_alerts", alertList);
            SelectTab(0);

            status = new Label { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
            Controls.Add(content); Controls.Add(tabBar); Controls.Add(row2); Controls.Add(top); Controls.Add(menu); Controls.Add(status);

            ApplyTexts();
            Theme.Apply(this); PaintTabs();
            status.Text = L.T("st_start");

            // узкое окно: кнопки и галочки переносятся вниз, высота строк подстраивается
            Resize += (s, a) => FitRows();
            Shown += (s, a) => { FitRows(); CheckText(); };

            bPause.Click += (s, a) => { paused = !paused; bPause.Invalidate(); tip.SetToolTip(bPause, L.T(paused ? "btn_play_tip" : "btn_pause_tip")); if (paused) Siren.Loop(false, 3, 0); };
            bFind.Click += (s, a) => { lock (Engine.Clients) foreach (var c in Engine.Clients) c.LayoutDirty = true; status.Text = L.T("st_find"); };
            bFolder.Click += (s, a) => Process.Start("explorer.exe", "\"" + en.DataDir + "\"");
            bHtml.Click += (s, a) => { var f = Path.Combine(en.DataDir, "таблица.html"); if (File.Exists(f)) Process.Start(f); };
            bSnd.Click += (s, a) => { using (var f = new SirenForm(en)) f.ShowDialog(this); };
            bMini.Click += (s, a) => ToggleMini();
            cMute.CheckedChanged += (s, a) => { if (!sync) Siren.Mute(cMute.Checked); };
            cHist.CheckedChanged += (s, a) => en.Set("история", cHist.Checked ? "1" : "0");
            cTop.CheckedChanged += (s, a) => TopMost = cTop.Checked;
            cbClient.SelectedIndexChanged += (s, a) => { shownSeq = -1; };

            var other = Screen.AllScreens.FirstOrDefault(sc => !sc.Primary);
            if (other != null)
            {
                StartPosition = FormStartPosition.Manual;
                var wa = other.WorkingArea;
                Width = Math.Min(Width, wa.Width); Height = Math.Min(Height, wa.Height);
                Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
            }
            var ui = new System.Windows.Forms.Timer { Interval = 400 };
            ui.Tick += (s, a) => UiTick();
            HandleCreated += (s, a) => { try { Native.SetWindowDisplayAffinity(Handle, 0x11); } catch { } };
            Shown += (s, a) =>
            {
                if (testMode) return;
                en.StartHttp(); ui.Start();
                manager = new Thread(Manager) { IsBackground = true }; manager.Start();
                if (en.On("мини_окно", false)) ToggleMini();
            };
            FormClosing += (s, a) =>
            {
                closing = true; Siren.Loop(false, 3, 0);
                en.Set("мини_окно", mini != null && !mini.IsDisposed ? "1" : "0");
                if (mini != null && !mini.IsDisposed) mini.Close();
                try { if (Engine.Dig.Dirty) Engine.Dig.Save(); } catch { }
            };
        }

        // все надписи окна из файла языка (вызывается при запуске и при смене языка)
        void ApplyTexts()
        {
            Text = L.T("app_title");
            bFind.Text = L.T("btn_find"); bMini.Text = L.T("btn_mini"); bHtml.Text = L.T("btn_browser");
            bFolder.Text = L.T("btn_folder"); bSnd.Text = L.T("btn_sounds");
            tip.SetToolTip(bPause, L.T(paused ? "btn_play_tip" : "btn_pause_tip"));
            cMute.Text = L.T("chk_pause5"); cHist.Text = L.T("chk_history"); cTop.Text = L.T("chk_topmost");
            lChar.Text = L.T("lbl_character"); lSir.Text = L.T("lbl_sirens");
            foreach (var t in sirenChecks) t.Item1.Text = L.T(t.Item2);
            mTheme.Text = L.T("menu_theme"); mLang.Text = L.T("menu_lang");
            mLight.Text = L.T("theme_light"); mDark.Text = L.T("theme_dark");
            mLight.Checked = !Theme.Dark; mDark.Checked = Theme.Dark;
            TabTexts();
            shownAlertVersion = -1;
        }

        // проверка, что текст влезает; если что-то исправили - пишем в строку состояния и в отчёт
        void CheckText()
        {
            FitRows();
            var bad = Fit.Check(this);
            Fit.Report(bad);
            fitNote = bad.Count > 0 ? L.F("st_textfix", bad.Count) + " · " : "";
            FitRows();
        }

        // высота строк с кнопками под ширину окна
        void FitRows()
        {
            foreach (var p in new[] { top, row2, tabBar })
            {
                int h = p.GetPreferredSize(new Size(Math.Max(100, p.ClientSize.Width), 0)).Height + 4;
                if (p.Height != h) p.Height = h;
            }
        }

        // меню «Язык»: все папки из Localization
        void FillLangMenu()
        {
            mLang.DropDownItems.Clear();
            foreach (var l in L.List())
            {
                var it = new ToolStripMenuItem(l.Item2) { Checked = l.Item1 == L.Current };
                string folder = l.Item1;
                it.Click += (s, a) => SetLang(folder);
                mLang.DropDownItems.Add(it);
            }
            Theme.Apply(this); PaintTabs();
        }

        // сменить язык на лету
        void SetLang(string folder)
        {
            L.Load(folder); en.Set("язык", L.Current);
            ApplyTexts(); Theme.Apply(this); PaintTabs();
            MinimumSize = Size.Empty;
            BeginInvoke((Action)CheckText);
        }

        // сменить тему на лету (цвета строк с обзорки остаются как есть)
        void SetTheme(bool dark)
        {
            Theme.Dark = dark; en.Set("тема", dark ? "тёмная" : "светлая");
            mLight.Checked = !dark; mDark.Checked = dark;
            Theme.Apply(this); PaintTabs();
            if (mini != null && !mini.IsDisposed) mini.Invalidate();
            shownSeq = -1;
        }

        // рисуем значок на кнопке паузы: две полоски (пауза) или треугольник (продолжить)
        void DrawPauseIcon(object s, PaintEventArgs e)
        {
            var b = (Button)s;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = b.Width / 2, cy = b.Height / 2;
            using (var br = new SolidBrush(paused ? Color.FromArgb(40, 170, 70) : b.ForeColor))
            {
                if (paused) g.FillPolygon(br, new[] { new Point(cx - 5, cy - 7), new Point(cx - 5, cy + 7), new Point(cx + 7, cy) });
                else { g.FillRectangle(br, cx - 6, cy - 7, 4, 14); g.FillRectangle(br, cx + 2, cy - 7, 4, 14); }
            }
        }

        // добавить вкладку: кнопка в полосе вкладок + таблица в общем месте
        void AddTab(string key, Control view)
        {
            int idx = tabBtns.Count;
            var b = new Button { Tag = "tab", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(60, 26), FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0), Padding = new Padding(6, 0, 6, 0) };
            b.FlatAppearance.BorderSize = 1;
            b.Click += (s, a) => SelectTab(idx);
            tabBar.Controls.Add(b); tabBtns.Add(b); tabKeys.Add(key);
            view.Visible = false; content.Controls.Add(view); tabViews.Add(view);
        }

        // показать вкладку номер i
        void SelectTab(int i)
        {
            tabSel = i;
            for (int k = 0; k < tabViews.Count; k++) tabViews[k].Visible = k == i;
            PaintTabs();
        }

        // подписи вкладок: название и число строк
        void TabTexts()
        {
            for (int k = 0; k < tabBtns.Count; k++)
            {
                int n; string t = L.T(tabKeys[k]);
                tabBtns[k].Text = tabCounts.TryGetValue(tabKeys[k], out n) ? t + " (" + n + ")" : t;
            }
        }

        // цвета кнопок вкладок под тему; выбранная выделена
        void PaintTabs()
        {
            for (int k = 0; k < tabBtns.Count; k++)
            {
                var b = tabBtns[k]; bool sel = k == tabSel;
                b.BackColor = sel ? Theme.TabSel : (Theme.Dark ? Theme.DButton : SystemColors.ControlLight);
                b.ForeColor = sel ? Theme.TabSelText : Theme.Text;
                b.FlatAppearance.BorderColor = Theme.Dark ? Theme.DBorder : SystemColors.ControlDark;
                b.Font = new Font(Font, sel ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        // служебная проверка: нарисовать окно в картинку (язык, тема, ширина) без запуска чтения
        public string Shot(string lang, bool dark, int w, string file)
        {
            L.Load(lang); Theme.Dark = dark;
            testMode = true; StartPosition = FormStartPosition.Manual; Location = new Point(-4000, -4000); ShowInTaskbar = false;
            Width = w; Height = 520; Show(); Application.DoEvents();
            ApplyTexts(); Theme.Apply(this); PaintTabs(); PerformLayout(); FitRows();
            var bad = Fit.Check(this); FitRows(); PerformLayout();
            status.Text = (bad.Count > 0 ? L.F("st_textfix", bad.Count) + " · " : "") + L.T("st_no_eve");
            using (var b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(file); }
            using (var sf = new SirenForm(en))
            {
                sf.StartPosition = FormStartPosition.Manual; sf.Location = new Point(-4000, -4000); sf.ShowInTaskbar = false; sf.Show(); Application.DoEvents(); bad.AddRange(Fit.Check(sf));
                using (var b = new Bitmap(sf.Width, sf.Height)) { sf.DrawToBitmap(b, new Rectangle(0, 0, sf.Width, sf.Height)); b.Save(file.Replace(".png", "_snd.png")); }
            }
            return string.Join("\r\n", bad) + "\r\nmin=" + MinimumSize.Width + " w=" + Width;
        }

        // открыть / закрыть мини-окно
        void ToggleMini()
        {
            if (mini != null && !mini.IsDisposed) { mini.Close(); mini = null; return; }
            mini = new MiniForm(en); mini.Show();
        }

        // окна EVE: появилось новое - свой поток чтения; пропало - сторож
        void Manager()
        {
            var have = new Dictionary<IntPtr, Engine>();
            while (!closing)
            {
                try
                {
                    var wins = en.FindAll();
                    foreach (var w in wins)
                    {
                        Engine c;
                        if (have.TryGetValue(w.Item1, out c)) { c.Title = w.Item2; continue; }
                        c = new Engine(en.Dir) { Handle = w.Item1, Title = w.Item2 };
                        have[w.Item1] = c; lock (Engine.Clients) Engine.Clients.Add(c);
                        var cc = c; new Thread(() => ClientLoop(cc)) { IsBackground = true }.Start();
                    }
                    foreach (var kv in have.ToList())
                        if (!wins.Any(w => w.Item1 == kv.Key))
                        {
                            have.Remove(kv.Key); lock (Engine.Clients) Engine.Clients.Remove(kv.Value);
                            kv.Value.Closed();
                        }
                }
                catch { }
                Thread.Sleep(1500);
            }
        }

        // поток одного окна EVE: скан за сканом, пока окно открыто
        void ClientLoop(Engine c)
        {
            while (!closing && !c.Gone)
            {
                var start = DateTime.Now;
                if (!paused)
                {
                    try { Tick(c); }
                    catch (Exception ex) { c.StatusText = c.Name + " · " + L.T("st_error") + ": " + ex.Message; }
                }
                double interval = 0; double.TryParse(en.Get("интервал", "0").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out interval);
                int wait = (int)(interval * 1000 - (DateTime.Now - start).TotalMilliseconds);
                Thread.Sleep(Math.Max(paused ? 300 : 50, wait));
            }
        }

        // один скан окна: снимок -> панели -> тревоги -> запись данных -> строка состояния
        void Tick(Engine c)
        {
            var sw = Stopwatch.StartNew();
            var cap = c.Capture(c.Handle);
            if (cap == null)
            {
                string why = c.LastMode == "свернуто" ? "окно свернуто" : "нет картинки окна";
                c.Bad(why); c.OutputBad();
                c.StatusText = c.Name + " · " + L.T(c.LastMode == "свернуто" ? "st_minimized" : "st_nopic");
                Thread.Sleep(700); return;
            }
            long tCap = sw.ElapsedMilliseconds;
            using (cap.Bmp)
            {
                string det;
                var tables = c.ScanFrame(cap, out det);
                long tScan = sw.ElapsedMilliseconds;
                bool none = c.Panels.All(p => !p.Has);
                c.CheckAlerts(tables);
                long tAl = sw.ElapsedMilliseconds;
                sw.Stop();
                var now = DateTime.Now;
                if (none) c.Bad("на экране нет обзорки, зондов и пеленгатора"); else c.Good();
                var so = Stopwatch.StartNew();
                c.Output(tables, now, sw.ElapsedMilliseconds);
                c.Timing = "снимок " + tCap + ", панели " + (tScan - tCap) + " (" + c.PanelMs + "), тревоги " + (tAl - tScan) + ", запись " + so.ElapsedMilliseconds;
                string s = c.Name + " · " + c.LastMode + " · " + L.F("st_scan", c.Seq) + " · " + now.ToString("HH:mm:ss") + " · " + sw.ElapsedMilliseconds + " " + L.T("st_ms") + " · " +
                    string.Join(", ", tables.Select(t => L.T("tab_" + t.Key) + ": " + (t.Error ?? t.Rows.Count + " " + L.T("st_rows")))) + " · " + L.T("st_data") + ": " + Engine.HttpInfo;
                if (det != null) s += " · " + det;
                if (c.Alerts.Count > 0) s = L.T("st_alarm") + ": " + c.Alerts[0] + " · " + s;
                if (c.ProbeAlarm) s = L.T("st_super_probe") + " · " + s;
                if (c.CombatAlarm) s = L.F("st_super_combat", c.CombatCount) + " · " + s;
                c.StatusText = s;
            }
        }

        // раз в 0,4 с обновляем окно: список персонажей, строку состояния, таблицы, тревоги
        void UiTick()
        {
            if (closing) return;
            List<Engine> cl; lock (Engine.Clients) cl = Engine.Clients.Where(c => !c.Gone).ToList();
            var names = cl.Select(c => c.Name).ToList();
            var cur = cbClient.Items.Cast<string>().ToList();
            if (!names.SequenceEqual(cur))
            {
                string sel = cbClient.SelectedItem as string;
                cbClient.Items.Clear(); foreach (var n in names) cbClient.Items.Add(n);
                int i = sel != null ? names.IndexOf(sel) : -1;
                if (cbClient.Items.Count > 0) cbClient.SelectedIndex = i >= 0 ? i : 0;
                shownSeq = -1;
            }
            var selc = cl.FirstOrDefault(c => c.Name == (cbClient.SelectedItem as string));
            sync = true; cMute.Checked = Siren.Muted;
            string mt = Siren.Muted ? L.F("chk_pause5_left", Siren.MuteLeft) : L.T("chk_pause5");
            if (cMute.Text != mt) cMute.Text = mt;
            sync = false;
            string others = cl.Count > 1 ? " · " + L.F("st_windows", cl.Count) + " (" + string.Join(", ", cl.Where(c => c != selc).Select(c => c.Name + (c.ProbeAlarm || c.CombatAlarm ? " " + L.T("st_super") : (c.Unavailable ? " " + L.T("st_unavail") : "")))) + ")" : "";
            status.Text = fitNote + (paused ? L.T("st_paused") + " · " : "") + (Siren.Muted ? L.F("st_mute", Siren.MuteLeft) + " · " : "") +
                (selc == null ? L.T("st_no_eve") : selc.StatusText) + others;
            if (selc != null && (selc != shownClient || selc.Seq != shownSeq) && selc.LastTables != null)
            {
                shownClient = selc; shownSeq = selc.Seq;
                Show(selc.LastTables);
            }
            int ver; lock (Engine.AlertLog) ver = Engine.AlertVersion;
            if (ver != shownAlertVersion)
            {
                shownAlertVersion = ver;
                List<string> log; lock (Engine.AlertLog) log = Engine.AlertLog.ToList();
                alertList.BeginUpdate(); alertList.Items.Clear(); foreach (var a in log) alertList.Items.Add(a); alertList.EndUpdate();
                tabCounts["tab_alerts"] = log.Count; TabTexts();
            }
        }

        // заполнить таблицы на вкладках данными выбранного персонажа
        void Show(List<Table> tables)
        {
            foreach (var t in tables)
            {
                var g = grids[t.Key];
                tabCounts["tab_" + t.Key] = t.Rows.Count;
                var cols = t.Cols.Concat(Engine.ExtraCols(t)).ToList();
                bool same = g.Columns.Count == cols.Count;
                for (int i = 0; same && i < cols.Count; i++) same = g.Columns[i].HeaderText == cols[i];
                if (!same) { g.Columns.Clear(); foreach (var c in cols) g.Columns.Add(c, c); }
                g.Rows.Clear();
                if (t.Error != null && t.Cols.Count == 0) continue;
                for (int i = 0; i < t.Rows.Count; i++)
                {
                    var f = t.Info.Count > i ? t.Info[i] : new RowInfo();
                    var all = t.Rows[i].Concat(Engine.ExtraVals(t, i)).ToArray();
                    if (all.Length != g.Columns.Count) continue;
                    int idx = g.Rows.Add(all);
                    string mark = f.TextColor != "нет" && f.TextColor != "белый" && f.TextColor != "серый" ? f.TextColor : (f.BgColor != "нет" ? f.BgColor : f.TagColor);
                    var c = f.Danger.Length > 0 ? Color.FromArgb(255, 200, 200) : Colors.Ui(mark);
                    // цвета с обзорки одинаковые в обеих темах; на светлой подложке текст всегда чёрный
                    if (!c.IsEmpty) { g.Rows[idx].DefaultCellStyle.BackColor = c; g.Rows[idx].DefaultCellStyle.ForeColor = Color.Black; }
                    if (f.Hostile || f.Danger.Length > 0) g.Rows[idx].DefaultCellStyle.Font = new Font(g.Font, FontStyle.Bold);
                }
            }
            TabTexts();
        }
    }
}
