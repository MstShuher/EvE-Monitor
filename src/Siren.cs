// ================================================================
// Звук: сирены (вой, пик-пик, клаксон, супер сирена) и голос (Microsoft Irina).
// Всё играет по очереди в одном потоке: сначала сирена, потом голос. Здесь же «Пауза 5 минут».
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
    // ---------------- звук: сирены и голос по очереди (сначала сирена, потом голос) ----------------
    static class Siren
    {
        public static readonly string[] Names = { "Сирена (вой)", "Тревога (пик-пик)", "Клаксон", "СУПЕР СИРЕНА (очень громко и противно)" };

        // создаём звук сирены (WAV в памяти): kind 0 - вой, 1 - пик-пик, 2 - клаксон, 3 - супер сирена
        static byte[] Make(int kind, double vol)
        {
            int rate = 22050; double dur = kind == 0 ? 1.6 : (kind == 1 ? 2.0 : (kind == 2 ? 1.4 : 3.0));
            int n = (int)(rate * dur);
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            double amp = kind == 3 ? 32700 : 30000 * vol * vol, ph = 0, ph2 = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)rate, s = 0;
                if (kind == 0)
                {   // вой: частота плавно 600 -> 1400 -> 600 Гц
                    double cyc = (t % 0.8) / 0.8; double f = 600 + 800 * (cyc < 0.5 ? cyc * 2 : (1 - cyc) * 2);
                    ph += 2 * Math.PI * f / rate; s = Math.Sin(ph) * 0.85 + Math.Sin(ph * 2) * 0.15;
                }
                else if (kind == 1)
                {   // частые короткие пики 1000 Гц
                    double cyc = t % 0.11; ph += 2 * Math.PI * 1000 / rate;
                    s = cyc < 0.065 ? Math.Sign(Math.Sin(ph)) * 0.6 + Math.Sin(ph) * 0.4 : 0;
                    if (cyc < 0.004) s *= cyc / 0.004; if (cyc > 0.061 && cyc < 0.065) s *= (0.065 - cyc) / 0.004;
                }
                else if (kind == 3)
                {   // супер сирена: два резких квадратных тона, быстрые переключения и рычание - на полной громкости
                    double f1 = (t % 0.16) < 0.08 ? 1450 : 980;
                    double wob = 1 + 0.08 * Math.Sin(2 * Math.PI * 9 * t);
                    ph += 2 * Math.PI * f1 * wob / rate; ph2 += 2 * Math.PI * (f1 * 1.5 + 37) / rate;
                    s = Math.Sign(Math.Sin(ph)) * 0.7 + Math.Sign(Math.Sin(ph2)) * 0.3;
                    s *= ((t % 0.5) < 0.42) ? 1 : 0.55;
                }
                else
                {   // клаксон: два тона по очереди
                    double cyc = t % 0.7; double f = cyc < 0.35 ? 440 : 587; ph += 2 * Math.PI * f / rate;
                    double env = Math.Min(1, (cyc % 0.35) / 0.01) * Math.Max(0, 1 - (cyc % 0.35) / 0.4);
                    s = (Math.Sign(Math.Sin(ph)) * 0.5 + Math.Sin(ph) * 0.5) * env;
                }
                double fade = Math.Min(1, Math.Min(t / 0.02, (dur - t) / 0.05));
                w.Write((short)Math.Max(-32000, Math.Min(32000, s * amp * fade)));
            }
            return ms.ToArray();
        }

        class Item { public int Kind = -1, Vol; public string Text; public bool Force; }
        static readonly Queue<Item> q = new Queue<Item>();
        static Thread th; static volatile SoundPlayer player;
        static System.Speech.Synthesis.SpeechSynthesizer syn;
        static volatile bool loopOn; static volatile int loopKind = 3, loopVol = 100;
        static DateTime last = DateTime.MinValue;
        static readonly Dictionary<string, DateTime> lastSay = new Dictionary<string, DateTime>();
        public static volatile bool VoiceOn = true;
        public static volatile int VoiceVol = 100;
        // «пауза 5 минут»: все сирены и голос молчат до этого времени
        public static DateTime MuteUntil = DateTime.MinValue;
        public static bool Muted { get { return DateTime.Now < MuteUntil; } }
        public static string MuteLeft { get { var l = MuteUntil - DateTime.Now; return l.TotalSeconds <= 0 ? "" : (int)l.TotalMinutes + ":" + l.Seconds.ToString("00"); } }

        // включить / выключить «Паузу» на 5 минут
        public static void Mute(bool on)
        {
            MuteUntil = on ? DateTime.Now.AddMinutes(5) : DateTime.MinValue;
            if (on) { lock (q) q.Clear(); StopSound(); StopVoice(); }
        }
        // остановить звук прямо сейчас
        static void StopSound() { try { var p = player; if (p != null) p.Stop(); } catch { } }
        // остановить голос прямо сейчас
        static void StopVoice() { try { if (syn != null) syn.SpeakAsyncCancelAll(); } catch { } }

        // запуск звукового потока (один раз)
        static void Start()
        {
            lock (q) { if (th != null) return; th = new Thread(Run) { IsBackground = true }; th.Start(); }
        }
        // звуковой поток: сначала очередь (сирена, голос), иначе - непрерывная супер сирена, если она включена
        static void Run()
        {
            while (true)
            {
                Item it = null;
                lock (q) if (q.Count > 0) it = q.Dequeue();
                try
                {
                    if (it != null)
                    {
                        if (Muted && !it.Force) continue;
                        if (it.Text != null) Speak(it.Text, it.Vol, it.Force); else PlaySync(it.Kind, it.Vol);
                        continue;
                    }
                    if (loopOn && !Muted) { PlaySync(loopKind, loopVol); continue; }
                }
                catch { }
                Thread.Sleep(80);
            }
        }
        // проиграть сирену и дождаться конца
        static void PlaySync(int kind, int vol)
        {
            kind = Math.Max(0, Math.Min(3, kind)); vol = Math.Max(0, Math.Min(100, vol));
            byte[] wav; int key = kind * 1000 + vol;
            lock (wavCache) if (!wavCache.TryGetValue(key, out wav)) { wav = Make(kind, vol / 100.0); wavCache[key] = wav; }   // звук собираем один раз
            var p = new SoundPlayer(new MemoryStream(wav));
            p.Load(); player = p; p.PlaySync();
        }
        static readonly Dictionary<int, byte[]> wavCache = new Dictionary<int, byte[]>();
        // сказать фразу русским голосом и дождаться конца (прерывается «Паузой 5 минут»)
        static void Speak(string text, int vol, bool force)
        {
            if (syn == null)
            {
                syn = new System.Speech.Synthesis.SpeechSynthesizer();
                var ru = syn.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.Name.StartsWith("ru"));
                if (ru != null) syn.SelectVoice(ru.VoiceInfo.Name);
                syn.SetOutputToDefaultAudioDevice(); syn.Rate = 1;
            }
            syn.Volume = Math.Max(0, Math.Min(100, vol));
            var pr = syn.SpeakAsync(text);
            var t0 = DateTime.Now;
            while (!pr.IsCompleted && (DateTime.Now - t0).TotalSeconds < 15)
            {
                if (Muted && !force) { StopVoice(); break; }
                Thread.Sleep(30);
            }
        }

        // обычная сирена (один раз)
        public static void Play(int kind, int volume, bool force)
        {
            Start();
            if (!force && (Muted || loopOn)) return;   // пауза или идёт непрерывная тревога - не перебиваем
            if (!force && (DateTime.Now - last).TotalSeconds < (kind == 1 ? 1.2 : 2.5)) return;
            last = DateTime.Now;
            lock (q)
            {
                if (force) { q.Clear(); StopSound(); StopVoice(); }
                if (q.Count(i => i.Text == null) < 2) q.Enqueue(new Item { Kind = kind, Vol = volume, Force = force });
            }
        }
        // голос: говорит после сирены, одну и ту же фразу не чаще раза в 8 секунд
        public static void Say(string text, bool force)
        {
            Start();
            if (!force && (Muted || !VoiceOn)) return;
            lock (lastSay)
            {
                DateTime t; if (!force && lastSay.TryGetValue(text, out t) && (DateTime.Now - t).TotalSeconds < 8) return;
                lastSay[text] = DateTime.Now;
            }
            lock (q)
            {
                if (q.Any(i => i.Text == text)) return;
                if (q.Count(i => i.Text != null) >= 4) return;
                q.Enqueue(new Item { Text = text, Vol = VoiceVol, Force = force });
            }
        }
        // непрерывная сирена (новый неизвестный сигнал, боевые зонды): играет по кругу, пока включена
        public static void Loop(bool on, int kind, int volume)
        {
            Start(); loopKind = kind; loopVol = volume;
            if (!on && loopOn) StopSound();
            loopOn = on;
        }
    }
}
