// ================================================================
// ДВИЖОК, часть 5: тревоги и сторож.
// Когда включать сирену и что говорить голосом; супер сирена; сторож «окно недоступно / закрылось».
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
        // ---------- тревоги ----------
        public static int Lev(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
        // видели ли этот ключ (ник / код сигнала) за последние keepSec секунд; похожие ключи (ошибки чтения) считаются одним
        static bool Seen(Dictionary<string, DateTime> seen, string key, int keepSec)
        {
            var now = DateTime.Now;
            foreach (var k in seen.Keys.ToList()) if ((now - seen[k]).TotalSeconds > keepSec) seen.Remove(k);
            string hit = seen.Keys.FirstOrDefault(k => k == key || (key.Length > 4 && Lev(k, key) <= 2));
            if (hit != null) { seen.Remove(hit); seen[key] = now; return true; }
            seen[key] = now; return false;
        }

        // главная проверка после каждого скана: враги, нейтралы, новые сигнатуры, пеленгатор, боевые зонды, бубледуйки
        public void CheckAlerts(List<Table> tables)
        {
            Alerts.Clear();
            var say = new List<string>();
            foreach (var t in tables)
            {
                if (t.Key == "overview")
                {
                    int nc = t.Cols.IndexOf("Название"), tc = t.Cols.IndexOf("Тип"), dc = t.Cols.IndexOf("Расстояние");
                    for (int i = 0; i < t.Rows.Count; i++)
                    {
                        var inf = t.Info[i]; if (inf.Key.Length == 0) continue;
                        string nm = nc >= 0 ? t.Rows[i][nc] : inf.Key;
                        if (inf.Player)
                        {
                            inf.Intel = On("zkill", true) ? Intel.Text(nm) : "";
                            if (On("журнал", true)) Journal.Note(Name, nm, tc >= 0 ? t.Rows[i][tc] : "", inf.Who, inf.TextColor, dc >= 0 ? t.Rows[i][dc] : "");
                        }
                        string extra = inf.Intel.Length > 0 && inf.Intel != "проверяю…" ? " · zKill: " + inf.Intel : "";
                        if (inf.Hostile && !Seen(seenHostile, inf.Key, 60) && On("сирена_враги", true)) { Alerts.Add("Враг на гриде: " + nm + " (" + inf.Who + ")" + extra); say.Add("враг в обзорке"); }
                        if (inf.Npc && !Seen(seenNpc, inf.Key, 60) && On("сирена_нпс", true)) { Alerts.Add("Красный NPC на гриде: " + nm); say.Add("красный нпс в обзорке"); }
                        if (inf.Neutral && !Seen(seenNeutral, inf.Key, 60) && On("сирена_нейтралы", false)) { Alerts.Add("Нейтрал на гриде: " + nm + extra); say.Add("нейтрал в обзорке"); }
                    }
                }
                if (t.Key == "probes")
                    for (int i = 0; i < t.Rows.Count; i++)
                    {
                        var inf = t.Info[i];
                        if (inf.Hostile && inf.Key.Length > 0 && !Seen(seenProbe, inf.Key, 600) && On("сирена_зонды", true))
                            Alerts.Add("Новый неизвестный сигнал: " + string.Join(" ", t.Rows[i].Where(s => s.Length > 0).Take(3)));
                    }
                if (t.Key == "dscan")
                {
                    if (t.Changed)
                    {
                        var cur = t.Rows.Select(r => Regex.Replace(string.Join("", r.Take(Math.Min(2, r.Length))).ToLowerInvariant(), @"[^a-zа-я]", "")).Select(s => s.Length > 16 ? s.Substring(0, 16) : s).OrderBy(s => s).ToList();
                        // только изменение количества строк: ники (например китайские) каждый раз читаются по-разному
                        // есть боевые зонды - у них приоритет (супер сирена), обычную сирену на количество не включаем
                        bool combatNow = t.Error == null && t.Rows.Any(r => IsCombatProbe(string.Join(" ", r)));
                        if (dscanPrev != null && dscanPrev.Count != cur.Count && !combatNow && On("сирена_пеленгатор", true))
                        {
                            int diff = cur.Count - dscanPrev.Count;
                            Alerts.Add("Пеленгатор: было " + dscanPrev.Count + ", стало " + cur.Count);
                            say.Add("пеленгатор " + (diff > 0 ? "плюс " : "минус ") + Math.Abs(diff));
                        }
                        dscanPrev = cur;
                    }
                    // опасные корабли: тревога, когда их становится больше, чем было за последние 30 секунд
                    int tcol = t.Cols.IndexOf("Тип");
                    var counts = new Dictionary<string, int>(); var cats = new Dictionary<string, string>();
                    for (int i = 0; i < t.Rows.Count; i++)
                    {
                        string ship, cat;
                        string src = tcol >= 0 ? t.Rows[i][tcol] : string.Join(" ", t.Rows[i]);
                        if (!IsCombatProbe(string.Join(" ", t.Rows[i])) && DangerShips.Match(src, out ship, out cat))
                        {
                            t.Info[i].Danger = cat + ": " + ship;
                            int c; counts.TryGetValue(ship, out c); counts[ship] = c + 1; cats[ship] = cat;
                        }
                        else t.Info[i].Danger = "";
                    }
                    var now = DateTime.Now;
                    foreach (var kv in counts)
                    {
                        Tuple<int, DateTime> mx; dangerMax.TryGetValue(kv.Key, out mx);
                        int prev = mx != null && (now - mx.Item2).TotalSeconds < 30 ? mx.Item1 : 0;
                        if (kv.Value > prev && On("сирена_опасные", true))
                        {
                            Alerts.Add("Пеленгатор: опасный корабль " + kv.Key + " (" + cats[kv.Key] + ")" + (kv.Value > 1 ? " ×" + kv.Value : ""));
                            say.Add(cats[kv.Key]);   // «ник, бубледуйка» / «ник, тяжёлая бубледуйка»
                        }
                        dangerMax[kv.Key] = Tuple.Create(Math.Max(prev, kv.Value), now);
                    }
                    DangerNow = counts.Select(kv => Tuple.Create(kv.Key, cats[kv.Key], kv.Value)).ToList();
                }
            }
            // зонды: красный крестик на оранжевом фоне - супер сирена без перерыва, пока фон не перестанет быть оранжевым
            var pt = tables.FirstOrDefault(x => x.Key == "probes");
            bool probeAlarm = pt != null && pt.Error == null && pt.Info.Any(i => i.Hostile) && On("сирена_зонды", true);
            // пеленгатор: боевые зонды (Combat Scanner Probe I, Sisters / Satori-Horigu Combat Scanner Probe) - супер сирена, пока они видны
            var dt = tables.FirstOrDefault(x => x.Key == "dscan");
            int combat = dt == null || dt.Error != null ? 0 : dt.Rows.Count(r => IsCombatProbe(string.Join(" ", r)));
            bool combatAlarm = combat > 0 && On("сирена_пеленгатор", true);
            if (combatAlarm && !CombatAlarm) Alerts.Add("Боевые зонды на пеленгаторе: " + combat);
            ProbeAlarm = probeAlarm; CombatAlarm = combatAlarm; CombatCount = combat;
            UpdateLoop();   // сначала супер сирена (если есть), обычная её не перебивает
            if (Alerts.Count > 0) Raise(Alerts, say);
        }

        // тревога: записать, сирена, потом голос «ник окна, тип тревоги»
        void Raise(List<string> alerts, List<string> say)
        {
            string ts = DateTime.Now.ToString("HH:mm:ss");
            lock (AlertLog)
            {
                foreach (var a in alerts) AlertLog.Insert(0, ts + "  [" + Name + "]  " + a);
                while (AlertLog.Count > 300) AlertLog.RemoveAt(AlertLog.Count - 1);
                AlertVersion++;
            }
            LastAlertText = alerts[0]; LastAlertTime = DateTime.Now;
            Siren.Play(GetI("звук", 0), GetI("громкость", 80), false);
            foreach (var s in say.Distinct()) Siren.Say(Name + ", " + s, false);
            try { File.AppendAllText(Path.Combine(DataDir, "тревоги.txt"), string.Join("", alerts.Select(a => DateTime.Now.ToString("yyyy-MM-dd ") + ts + "  [" + Name + "]  " + a + "\r\n")), new UTF8Encoding(false)); } catch { }
        }

        // супер сирена играет, пока хотя бы у одного окна есть супер тревога; голос повторяет, у кого именно
        public static void UpdateLoop()
        {
            List<Engine> cl; lock (Clients) cl = Clients.Where(c => !c.Gone).ToList();
            bool any = cl.Any(c => c.ProbeAlarm || c.CombatAlarm);
            Siren.Loop(any, GetIS("звук_зонды", 3), GetIS("громкость", 80));
            foreach (var c in cl)
                if ((c.ProbeAlarm || c.CombatAlarm) && (DateTime.Now - c.LastSuperSay).TotalSeconds > 20)
                {
                    c.LastSuperSay = DateTime.Now;
                    Siren.Say(c.Name + ", " + (c.ProbeAlarm && c.CombatAlarm ? "новая сигнатура и боевые зонды" : (c.ProbeAlarm ? "новая сигнатура" : "боевые зонды")), false);
                }
        }
        static int GetIS(string k, int d) { string v; int r; lock (Cfg) return Cfg.TryGetValue(k, out v) && int.TryParse(v, out r) ? r : d; }

        // ---------- сторож: окно недоступно ----------
        public void Good()
        {
            LastGood = DateTime.Now; EverGood = true; Unavailable = false; WhyBad = "";
        }
        // окно недоступно (свернуто / нет панелей): через сторож_сек секунд - тревога, повтор раз в минуту
        public void Bad(string why)
        {
            WhyBad = why;
            if (LastGood == DateTime.MinValue) LastGood = DateTime.Now;
            if ((DateTime.Now - LastGood).TotalSeconds < GetI("сторож_сек", 15)) return;
            bool wasSuper = ProbeAlarm || CombatAlarm;
            Unavailable = true; ProbeAlarm = CombatAlarm = false; CombatCount = 0;
            if (wasSuper) UpdateLoop();
            if (EverGood && On("сирена_сторож", true) && (DateTime.Now - LastWatch).TotalSeconds > 60)
            {
                LastWatch = DateTime.Now;
                Raise(new List<string> { "Окно " + Name + " недоступно: " + why }, new List<string>());
                Siren.Say("окно " + Name + " недоступно", false);
            }
        }
        // окно EVE закрылось (игра закрыта или вылетела)
        public void Closed()
        {
            Gone = true; ProbeAlarm = CombatAlarm = false; UpdateLoop();
            if (EverGood && On("сирена_сторож", true))
            {
                Raise(new List<string> { "Окно " + Name + " закрылось (игра закрыта или вылетела)" }, new List<string>());
                Siren.Say("окно " + Name + " закрылось", false);
            }
            Publish(null);
        }
    }
}
