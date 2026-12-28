// ================================================================
// Окно «Звуки»: громкость, выбор звука сирены, голос, кнопки проверки.
// Раскладка сама растягивается под длину текста (для любого языка), цвета - по теме.
// ================================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveMonitor
{
    // ---------------- окно настройки сирены и голоса ----------------
    class SirenForm : Form
    {
        // создание окна «Звуки»
        public SirenForm(Engine en)
        {
            Name = "SirenForm";
            Text = L.T("sound_title"); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 9.5f);
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(10);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // всё по столбику сверху вниз; ширина = самая длинная надпись
            var col = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            var lv = new Label { Name = "lv", AutoSize = true, Text = L.F("snd_volume", en.GetI("громкость", 80)), Margin = new Padding(3, 4, 3, 0) };
            var tr = new TrackBar { Width = 340, Minimum = 0, Maximum = 100, TickFrequency = 10, Value = Math.Max(0, Math.Min(100, en.GetI("громкость", 80))) };
            var gb = new GroupBox { Name = "gb", Text = L.T("snd_sound"), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(340, 0), Padding = new Padding(8, 4, 8, 6) };
            var gcol = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            var rb = new RadioButton[4];
            for (int i = 0; i < 4; i++) { rb[i] = new RadioButton { Name = "rb" + i, AutoSize = true, Text = L.T("snd_name" + i), Checked = en.GetI("звук", 0) == i, Margin = new Padding(3, 3, 3, 3) }; gcol.Controls.Add(rb[i]); }
            gb.Controls.Add(gcol);
            var test = new Button { Name = "test", AutoSize = true, MinimumSize = new Size(150, 30), Text = L.T("snd_test"), Margin = new Padding(3, 8, 3, 3) };
            var note = new Label { Name = "note", AutoSize = true, Text = L.T("snd_note"), ForeColor = Color.Gray, Margin = new Padding(3, 4, 3, 6) };
            var cv = new CheckBox { Name = "cv", AutoSize = true, Text = L.T("snd_voice"), Checked = en.On("голос", true) };
            var lvv = new Label { Name = "lvv", AutoSize = true, Text = L.F("snd_voice_vol", en.GetI("громкость_голоса", 100)), Margin = new Padding(3, 8, 3, 0) };
            var trv = new TrackBar { Width = 340, Minimum = 0, Maximum = 100, TickFrequency = 20, Value = Math.Max(0, Math.Min(100, en.GetI("громкость_голоса", 100))) };
            var btns = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
            var testv = new Button { Name = "testv", AutoSize = true, MinimumSize = new Size(150, 30), Text = L.T("snd_test_voice") };
            var ok = new Button { Name = "ok", AutoSize = true, MinimumSize = new Size(100, 30), Text = L.T("snd_ok"), DialogResult = DialogResult.OK, Margin = new Padding(40, 3, 3, 3) };
            btns.Controls.AddRange(new Control[] { testv, ok });
            col.Controls.AddRange(new Control[] { lv, tr, gb, test, note, cv, lvv, trv, btns });
            Controls.Add(col); AcceptButton = ok;

            Func<int> kind = () => rb[1].Checked ? 1 : (rb[2].Checked ? 2 : (rb[3].Checked ? 3 : 0));
            tr.ValueChanged += (s, a) => { lv.Text = L.F("snd_volume", tr.Value); en.Set("громкость", tr.Value.ToString()); };
            for (int i = 0; i < 4; i++) rb[i].CheckedChanged += (s, a) => en.Set("звук", kind().ToString());
            test.Click += (s, a) => Siren.Play(kind(), tr.Value, true);
            cv.CheckedChanged += (s, a) => { en.Set("голос", cv.Checked ? "1" : "0"); Siren.VoiceOn = cv.Checked; };
            trv.ValueChanged += (s, a) => { lvv.Text = L.F("snd_voice_vol", trv.Value); en.Set("громкость_голоса", trv.Value.ToString()); Siren.VoiceVol = trv.Value; };
            testv.Click += (s, a) =>
            {
                List<Engine> cl; lock (Engine.Clients) cl = Engine.Clients.ToList();
                Siren.Play(kind(), tr.Value, true);
                Siren.Say((cl.Count > 0 ? cl[0].Name : "MyPilot") + ", новая сигнатура", true);
            };
            Theme.Apply(this);
            note.ForeColor = Theme.Dark ? Color.Silver : Color.DimGray;
            Shown += (s, a) => { var bad = Fit.Check(this); if (bad.Count > 0) Fit.Report(bad); };
        }
    }
}
