// ================================================================
// Простые классы данных: слово с картинки, окно панели, строка таблицы, таблица, кадр.
// Здесь нет логики - только то, что хранится и передаётся между частями программы.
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
    // Одно слово, которое распознал Tesseract
    class Word
    {
        public string T;            // текст слова
        public int X, Y, W, H;      // где оно на кадре (левый верхний угол, ширина, высота)
        public float C;             // уверенность распознавания 0-100
        public int R { get { return X + W; } }      // правый край
        public int B { get { return Y + H; } }      // нижний край
        public int Cy { get { return Y + H / 2; } } // середина по высоте
    }

    // Одна панель игры (обзорка, разведзонды или пеленгатор) и где она на экране
    class PanelDef
    {
        public string Key, Title;       // ключ (overview / probes / dscan) и название по-русски
        public string TitleKey, Lang;   // часть заголовка окна для поиска; языки Tesseract
        public string[] BottomKeys;     // слова, по которым видно низ окна («Радиус», «пусковой»)
        public Rectangle Rect; public bool Has;          // место на кадре; найдено ли
        public long LastSig; public Table LastTable;     // подпись прошлой картинки и прошлая таблица (если не изменилась - не читаем заново)
    }

    // Цвета и смысл одной строки таблицы
    class RowInfo
    {
        public string TextColor = "нет", BgColor = "нет", TagColor = "нет";   // цвет ника, фон строки, значок слева
        public bool Player;             // это корабль игрока (не NPC, не станция, не контейнер)
        public string Who = "";         // враг / флот / корпорация / нейтрал ...
        public bool Hostile;            // обзорка: враг; зонды: новый неизвестный (красный на оранжевом)
        public bool Npc;                // обзорка: красный NPC (у NPC звёздочка в конце имени)
        public bool Neutral, IsNew;     // нейтрал; сигнал только что появился (оранжевый фон)
        public string Key = "";         // ключ строки для «уже видели» (ник или код сигнала без лишних знаков)
        public string Intel = "";       // zKillboard (обзорка)
        public string Danger = "";      // бубледуйка / тяжёлая бубледуйка (пеленгатор)
    }

    // Прочитанная панель: колонки и строки
    class Table
    {
        public string Key, Title;
        public List<string> Cols = new List<string>();       // названия колонок как в игре
        public List<string[]> Rows = new List<string[]>();   // строки: по значению на колонку
        public List<RowInfo> Info = new List<RowInfo>();     // цвета и смысл каждой строки
        public string Error;            // текст ошибки (окно не найдено, нет строк ...), иначе null
        public bool Changed;            // изменилась ли таблица с прошлого скана
    }

    // Кадр (снимок окна игры)
    class Frame
    {
        public Bitmap Bmp;
        public byte[] Gray, Rgb;        // яркость пикселей и цвет (по 3 байта: B, G, R)
        public int W, H;                // ширина и высота
    }
}
