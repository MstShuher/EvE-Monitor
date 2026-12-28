// ================================================================
// ДВИЖОК, часть 4: разбор панели в таблицу.
// Слова -> строки и колонки, исправление ошибок распознавания, цвета строк, кто игрок / враг / нейтрал.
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
        // ---------- разбор таблицы ----------
        static string NormH(string s) { return Regex.Replace(s.ToLowerInvariant().Replace('ё', 'е'), @"[^a-zа-я ]", "").Trim(); }
        // приводим название колонки к правильному виду (Растояние -> Расстояние и т.п.)
        static string Canonize(string h)
        {
            string n = NormH(h);
            foreach (var al in Alias) if (n.Contains(al[0])) return al[1];
            if (n.Length < 3) return h;
            string best = null; int bs = 0;
            foreach (var c in Canon)
            {
                string cn = NormH(c); int k = 0;
                while (k < n.Length && k < cn.Length && n[k] == cn[k]) k++;
                if (k < 3) continue;
                if (k < Math.Min(n.Length, cn.Length)) continue;
                if (k > bs || (k == bs && best != null && cn.Length < NormH(best).Length)) { bs = k; best = c; }
            }
            return best ?? h;
        }

        static readonly string[][] Alias = {
            new[]{"азван","Название"}, new[]{"kon","Код"}, new[]{"код","Код"}, new[]{"kod","Код"}, new[]{"асстоян","Расстояние"},
            new[]{"сигнал","Тип сигнала"}, new[]{"четк","Чёткость"}, new[]{"типоразм","Типоразмер"}, new[]{"радиальн","Радиальная скорость (м/с)"},
            new[]{"трансверс","Трансверсальная скорость (м/с)"}, new[]{"угловая","Угловая скорость (град./сек.)"}, new[]{"скорос","Скорость"} };

        public static Dictionary<string, string> Corr = new Dictionary<string, string>();
        // исправления.txt: частые ошибки распознавания слов (неправильно=правильно)
        void LoadCorr()
        {
            string cf = Path.Combine(Dir, "исправления.txt");
            if (!File.Exists(cf))
                File.WriteAllText(cf, "; Исправления частых ошибок распознавания: неправильно=правильно (по целым словам)\r\nМаму=Navy\r\nМаиу=Navy\r\nНуепа=Hyena\r\nFlite=Elite\r\nТотадо=Tornado\r\nТгасе=Trace\r\n", new UTF8Encoding(true));
            foreach (var l in File.ReadAllLines(cf, Encoding.UTF8))
            {
                var s = l.Trim(); if (s.StartsWith(";")) continue; int i = s.IndexOf('='); if (i <= 0) continue;
                Corr[s.Substring(0, i)] = s.Substring(i + 1);
            }
        }
        const string CyrLook = "АВЕКМНОРСТХаеорсух", LatLook = "ABEKMHOPCTXaeopcyx";
        // исправление одного слова: по списку исправлений, код сигнала латиницей, русские буквы-двойники -> латинские
        string FixWord(string w, bool latinCell)
        {
            string r; if (Corr.TryGetValue(w, out r)) return r;
            string core = w.TrimEnd('*', ':', ',', '.', ';', '!'), tail = w.Substring(core.Length);
            if (core.Length > 0 && Corr.TryGetValue(core, out r)) return r + tail;
            if (latinCell && Regex.IsMatch(w, @"^[A-Z0-9АВЕКМНОРСТХ@]{3}-[\d@OОoо]{3}$"))
            {   // код сигнала: буквы латиницей, после дефиса только цифры
                var cc = w.Select(c => { int k = CyrLook.IndexOf(c); return k >= 0 ? LatLook[k] : c; }).ToArray();
                for (int i = 0; i < cc.Length; i++) if (cc[i] == '@' || (i > 3 && (cc[i] == 'O' || cc[i] == 'o'))) cc[i] = '0';
                return new string(cc);
            }
            if (latinCell && w.Length > 1 && w.All(c => CyrLook.IndexOf(c) >= 0 || !char.IsLetter(c)) && w.Any(char.IsLetter))
                return new string(w.Select(c => { int k = CyrLook.IndexOf(c); return k >= 0 ? LatLook[k] : c; }).ToArray());
            return w;
        }

        static readonly Regex Alnum = new Regex(@"[0-9A-Za-zА-Яа-яЁё]");
        static bool IsNumCol(string c) { string n = NormH(c); return n.StartsWith("расстоян") || n.Contains("скорост") || n.StartsWith("четк") || n.StartsWith("типоразм"); }

        // исправление чисел и единиц: км, м, а.е., буква O вместо нуля
        static string FixNum(string col, string v)
        {
            string s = v.Replace('@', '0');
            if (NormH(col).StartsWith("расстоян") || NormH(col).StartsWith("типоразм"))
            {
                s = Regex.Replace(s, @"\b(a\.?e\.?|а\.?е\.?|ae|ае|a\.e|а\.е)\s*\.?$", "а.е.", RegexOptions.IgnoreCase);
                s = Regex.Replace(s, @"^[^\d\-]+(?=\d)", "");                     // мусор перед числом
                s = Regex.Replace(s, @"\b(km|xm|кm|kм|кМ|мм|юм|«4|«a)$", "км", RegexOptions.IgnoreCase);
                s = Regex.Replace(s, @"(?<=\d)\s*(m|M|М)$", " м");
                s = Regex.Replace(s, @"(?<=\d)[oOоО](?=[\d,. ]|$)", "0");
                s = Regex.Replace(s, @"^[oOоО](?=[\d.,])", "0");
                var m = Regex.Match(s, @"^(\d{3,4}) а\.е\.$");
                if (m.Success) { string d = m.Groups[1].Value; s = d.Substring(0, d.Length - 2) + "." + d.Substring(d.Length - 2) + " а.е."; }
            }
            return s.Trim();
        }

        // подпись картинки окна: если не изменилась - не распознаём заново
        static long Signature(Frame f, Rectangle r)
        {
            r.Intersect(new Rectangle(0, 0, f.W, f.H)); long h = 17;
            for (int y = r.Y; y < r.Bottom; y += 2) for (int x = r.X; x < r.Right; x += 2) h = h * 31 + (f.Gray[y * f.W + x] >> 3);
            return h;
        }

        // чтение одной панели: распознавание, строки и колонки, цвета, кто игрок / враг / новый сигнал
        public Table ReadPanel(PanelDef p, Frame cap, int sc)
        {
            var tb = new Table { Key = p.Key, Title = p.Title };
            if (!p.Has) { tb.Error = "окно не найдено на экране"; return tb; }
            var r = p.Rect; r.Intersect(new Rectangle(0, 0, cap.W, cap.H));
            if (r.Width < 20 || r.Height < 20) { tb.Error = "окно вне экрана"; LayoutDirty = true; return tb; }
            long sig = Signature(cap, r);
            if (sig == p.LastSig && p.LastTable != null) { var same = p.LastTable; same.Changed = false; return same; }

            var ws = OcrSplit(cap, r, p.Lang, 6, sc, 8);   // мелкие куски: неизменившиеся не распознаются заново
            var rows = new List<List<Word>>();
            foreach (var w in ws.OrderBy(w => w.Cy))
            {
                var last = rows.Count > 0 ? rows[rows.Count - 1] : null;
                if (last != null && Math.Abs(w.Cy - last.Average(x => x.Cy)) <= 7) last.Add(w); else rows.Add(new List<Word> { w });
            }
            int hi = rows.FindIndex(rw => rw.Any(w => Has(w.T, "асстоян") || Has(w.T, "азван")));
            if (hi < 0)
            {
                string txt = string.Join(" ", ws.Where(w => Alnum.IsMatch(w.T)).Select(w => w.T));
                if (txt.Length > 90) txt = txt.Substring(0, 90) + "…";
                tb.Error = "нет строк" + (txt.Length > 0 ? ": " + txt : "");
                lock (miss)
                {
                    int m; miss.TryGetValue(p.Key, out m); miss[p.Key] = m + 1;
                    if (m + 1 >= 3 && (DateTime.Now - lastDetect).TotalSeconds > 30) { LayoutDirty = true; miss[p.Key] = 0; }
                }
                p.LastSig = sig; p.LastTable = tb; tb.Changed = true;
                return tb;
            }
            lock (miss) miss[p.Key] = 0;

            var hdr = rows[hi].Where(w => Regex.IsMatch(w.T, "[A-Za-zА-Яа-яЁё]{2}")).OrderBy(w => w.X).ToList();
            var hx = new List<int>(); var hn = new List<string>(); int prevR = -1000;
            foreach (var w in hdr)
            {
                if (hx.Count > 0 && w.X - prevR < 10) hn[hn.Count - 1] += " " + w.T; else { hx.Add(w.X); hn.Add(w.T); }
                prevR = w.R;
            }
            if (hx.Count == 0) { tb.Error = "колонки не распознаны"; return tb; }
            tb.Cols = hn.Select(h => Canonize(h.Trim(' ', '|', '*', '^'))).ToList();
            int lastHdrR = hdr.Max(w => w.R);
            int nameCol = tb.Cols.IndexOf("Название"), typeCol = tb.Cols.IndexOf("Тип"), codeCol = tb.Cols.IndexOf("Код");

            for (int ri = hi + 1; ri < rows.Count; ri++)
            {
                var cells = new List<string>[hx.Count];
                for (int i = 0; i < cells.Length; i++) cells[i] = new List<string>();
                bool any = false; int rt = int.MaxValue, rb = 0;
                foreach (var w in rows[ri].OrderBy(w => w.X))
                {
                    if (w.R < hx[0] - 3 || w.X > lastHdrR + 40) continue;
                    if (!Alnum.IsMatch(w.T) && w.T != "-") continue;
                    int ci = 0; for (int i = 0; i < hx.Count; i++) if (w.X >= hx[i] - 5) ci = i;
                    string t = w.T;
                    if (IsNumCol(tb.Cols[ci]) || tb.Cols[ci] == "Код") t = Dig.Fix(w, cap.Gray, cap.W, cap.H);
                    cells[ci].Add(t); any = true; rt = Math.Min(rt, w.Y); rb = Math.Max(rb, w.B);
                }
                if (!any) continue;
                var row = new string[hx.Count];
                for (int i = 0; i < row.Length; i++)
                {
                    string v = string.Join(" ", cells[i]).Trim();
                    if (IsNumCol(tb.Cols[i])) v = FixNum(tb.Cols[i], v);
                    else if (cells[i].Count > 0)
                    {
                        bool lat = tb.Cols[i] == "Код" || cells[i].Count(x => Regex.IsMatch(x, "[A-Za-z]")) > 0;
                        v = string.Join(" ", cells[i].Select(x => FixWord(x, lat))).Trim();
                    }
                    row[i] = v;
                }
                if (row.Count(s => s.Length > 0) < 2) continue;

                // ---- цвета строки ----
                var info = new RowInfo();
                int bandT = rt - 3, bandB = rb + 3;
                int ncol = nameCol >= 0 ? nameCol : (codeCol >= 0 ? codeCol : Math.Min(1, hx.Count - 1));
                int cx0 = hx[ncol] - 3, cx1 = ncol + 1 < hx.Count ? hx[ncol + 1] - 6 : Math.Min(r.Right, hx[ncol] + 200);
                if (p.Key == "probes") { cx0 = hx[0] - 3; cx1 = Math.Min(r.Right, lastHdrR + 20); }
                string tc, bc;
                Colors.Cell(cap, Rectangle.FromLTRB(cx0, bandT, cx1, bandB), out tc, out bc);
                info.TextColor = tc; info.BgColor = bc;
                info.TagColor = Colors.Tag(cap, Rectangle.FromLTRB(r.X, bandT, Math.Max(r.X + 4, hx[0] - 3), bandB), bc);
                string name = nameCol >= 0 ? row[nameCol] : "";
                info.Key = Regex.Replace((codeCol >= 0 ? row[codeCol] : name).ToLowerInvariant(), @"[^a-zа-я0-9]", "");
                if (p.Key == "overview")
                {
                    string typ = typeCol >= 0 ? row[typeCol] : "";
                    string tl = typ.ToLowerInvariant();
                    string nl = name.ToLowerInvariant();
                    bool structure = NotPlayer.Any(k => tl.Contains(k)) || Regex.IsMatch(nl, @"\b(moon|planet|луна|планета)\b|академия|комплекс|центр|распределит|завод|фабрик|station|станция");
                    info.Player = name.Length > 0 && !name.TrimEnd().EndsWith("*") && typ.Length > 0 && !structure;   // у кораблей игроков звёздочка только у типа
                    string c = Colored(info.TextColor) ? info.TextColor : (Colored(info.BgColor) ? info.BgColor : info.TagColor);
                    info.Who = WhoByColor(c);
                    info.Hostile = info.Player && (c == "красный" || c == "оранжевый" || c == "жёлтый");
                    info.Neutral = info.Player && !Colored(c);
                    info.Npc = !info.Player && !structure && name.TrimEnd().EndsWith("*") && c == "красный";   // красный NPC
                }
                else if (p.Key == "probes")
                {
                    // значок слева: зелёный ромб - известный (зелёнка), красный крестик - неизвестный; оранжевый фон - новый
                    info.IsNew = info.BgColor == "оранжевый" || info.BgColor == "жёлтый" || info.BgColor == "красный";
                    // по тексту: «Скрытый сигнал», нет типа сигнала или чёткость меньше 100% - сигнал ещё не отсканирован (неизвестный)
                    bool textUnk = TextUnknownSignal(tb.Cols, row);
                    bool unk = info.TagColor == "красный" || info.TagColor == "розовый" || textUnk;
                    bool known = info.TagColor == "зелёный" && !textUnk;
                    info.Who = (unk ? "неизвестный" : (known ? "известный (зелёнка)" : "")) + (info.IsNew ? (unk || known ? ", " : "") + "новый" : "");
                    info.Hostile = unk && info.IsNew;
                }
                tb.Rows.Add(row); tb.Info.Add(info);
            }
            tb.Changed = true;
            p.LastSig = sig; p.LastTable = tb;
            return tb;
        }

        static readonly string[] NotPlayer = { "mobile", "depo", "contain", "wreck", "tower", "office", "beacon", "structure", "citadel", "astrahus", "fortizar", "keepstar", "raitaru", "azbel", "sotiyo", "athanor", "tatara", "skyhook", "station", "gate", "deployable", "сооружен", "контейнер", "обломк" };
        static bool Colored(string c) { return c != "нет" && c != "белый" && c != "серый"; }
        // сигнал не отсканирован до конца: «Скрытый сигнал», пустой тип сигнала или чёткость меньше 100%
        static bool TextUnknownSignal(List<string> cols, string[] row)
        {
            int nc = cols.IndexOf("Название"), tc = cols.IndexOf("Тип сигнала"), sc = cols.IndexOf("Чёткость");
            string name = nc >= 0 && nc < row.Length ? row[nc].ToLowerInvariant() : "";
            string type = tc >= 0 && tc < row.Length ? row[tc].Trim() : null;
            if (name.Contains("скрыт") || name.Contains("cosmic signature")) return true;
            if (type != null && type.Length == 0 && name.Length > 0) return true;
            if (sc >= 0 && sc < row.Length)
            {
                var m = Regex.Match(row[sc].Replace(',', '.'), @"(\d+(\.\d+)?)");
                double v; if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v < 100) return true;
            }
            return false;
        }

        // кто это по цвету ника (стенды EVE)
        static string WhoByColor(string c)
        {
            switch (c)
            {
                case "красный": return "враг (красный)";
                case "оранжевый": return "враг (оранжевый)";
                case "жёлтый": return "подозрительный (жёлтый)";
                case "фиолетовый": case "розовый": return "флот";
                case "зелёный": return "корпорация";
                case "синий": return "альянс / отличная репутация";
                case "голубой": return "хорошая репутация";
                default: return "нейтрал";
            }
        }
    }
}
