// ================================================================
// Мини-окно поверх всех окон: по строке на персонажа «ник — тихо / тревога», галочка «Пауза 5 минут».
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
    // ---------------- мини-окно поверх всех окон: ник персонажа и его тревога ----------------
    class MiniForm : Form
    {
        Engine en; Panel box; CheckBox mute; System.Windows.Forms.Timer tm; bool sync;
        List<Tuple<string, Color, bool>> lines = new List<Tuple<string, Color, bool>>();

        // создание мини-окна (место и размер берутся из настроек)
        public MiniForm(Engine e)
        {
            en = e;
            Name = "MiniForm"; Text = L.T("mini_title"); FormBorderStyle = FormBorderStyle.SizableToolWindow; TopMost = true; ShowInTaskbar = false;
            BackColor = Color.FromArgb(18, 22, 25); ForeColor = Color.Gainsboro; Font = new Font("Segoe UI", 10.5f);
            StartPosition = FormStartPosition.Manual;
            int x = en.GetI("мини_x", int.MinValue), y = en.GetI("мини_y", int.MinValue);
            Width = Math.Max(260, en.GetI("мини_ширина", 440)); Height = Math.Max(110, en.GetI("мини_высота", 150));
            var wa = Screen.PrimaryScreen.WorkingArea;
            if (x == int.MinValue || !Screen.AllScreens.Any(s => s.WorkingArea.Contains(x + 20, y + 20))) { x = wa.Right - Width - 20; y = wa.Top + 60; }
            Location = new Point(x, y);
            box = new Panel { Dock = DockStyle.Fill };
            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(box, true, null);
            box.Paint += Draw;
            mute = new CheckBox { Text = L.T("chk_pause5"), Dock = DockStyle.Bottom, Height = 26, ForeColor = Color.Gainsboro, Padding = new Padding(8, 0, 0, 0) };
            mute.CheckedChanged += (s, a) => { if (!sync) Siren.Mute(mute.Checked); };
            Controls.Add(box); Controls.Add(mute);
            tm = new System.Windows.Forms.Timer { Interval = 500 };
            tm.Tick += (s, a) => Refresh2();
            tm.Start();
            HandleCreated += (s, a) => { try { Native.SetWindowDisplayAffinity(Handle, 0x11); } catch { } };
            FormClosing += (s, a) =>
            {
                tm.Stop();
                if (WindowState == FormWindowState.Normal)
                { en.Set("мини_x", Left.ToString()); en.Set("мини_y", Top.ToString()); en.Set("мини_ширина", Width.ToString()); en.Set("мини_высота", Height.ToString()); }
            };
        }

        // раз в 0,5 с: собираем строки «ник — состояние» и цвет каждой строки
        void Refresh2()
        {
            sync = true; mute.Checked = Siren.Muted; mute.Text = Siren.Muted ? L.F("chk_pause5_left", Siren.MuteLeft) : L.T("chk_pause5"); Text = L.T("mini_title"); sync = false;
            var l = new List<Tuple<string, Color, bool>>();
            if (Siren.Muted) l.Add(Tuple.Create(L.F("mini_mute_line", Siren.MuteLeft), Color.Gold, true));
            List<Engine> cl; lock (Engine.Clients) cl = Engine.Clients.Where(c => !c.Gone).ToList();
            if (cl.Count == 0) l.Add(Tuple.Create(L.T("mini_no_eve"), Color.Gray, false));
            bool alarm = false;
            foreach (var c in cl)
            {
                if (c.ProbeAlarm || c.CombatAlarm)
                {
                    alarm = true;
                    string what = c.ProbeAlarm && c.CombatAlarm ? L.T("mini_newsig_combat") : (c.ProbeAlarm ? L.T("mini_newsig") : L.F("mini_combat", c.CombatCount));
                    l.Add(Tuple.Create(c.Name + " — " + L.T("mini_super") + ": " + what, Color.FromArgb(255, 90, 90), true));
                }
                else if (c.Unavailable) l.Add(Tuple.Create(c.Name + " — " + L.T("mini_unavail") + ": " + c.WhyBad, Color.FromArgb(255, 150, 60), true));
                else if ((DateTime.Now - c.LastAlertTime).TotalSeconds < 30)
                    l.Add(Tuple.Create(c.Name + " — " + c.LastAlertText + " (" + (int)(DateTime.Now - c.LastAlertTime).TotalSeconds + " " + L.T("mini_sec") + ")", Color.FromArgb(255, 190, 90), true));
                else l.Add(Tuple.Create(c.Name + " — " + L.T("mini_quiet"), Color.FromArgb(110, 210, 120), false));
            }
            lines = l;
            box.BackColor = alarm && DateTime.Now.Millisecond < 500 ? Color.FromArgb(70, 12, 12) : Color.FromArgb(18, 22, 25);
            int need = l.Count * 24 + 16 + mute.Height + (Height - ClientSize.Height);
            if (Height < need) Height = need;
            box.Invalidate();
        }

        // рисуем строки мини-окна
        void Draw(object s, PaintEventArgs e)
        {
            int y = 6;
            foreach (var l in lines)
            {
                using (var f = new Font(Font, l.Item3 ? FontStyle.Bold : FontStyle.Regular))
                    TextRenderer.DrawText(e.Graphics, l.Item1, f, new Rectangle(8, y, box.Width - 12, 24), l.Item2, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                y += 24;
            }
        }
    }
}
