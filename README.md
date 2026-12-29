# EvE Monitor

A Windows tool that reads three EVE Online windows from the screen in real time: **Overview**, **Probe Scanner** and **Directional Scanner**. It saves everything it reads to files and raises a siren and a voice alert when danger appears.

> The tool **only looks at the screen**: it takes a picture of the game window and recognizes the text (Tesseract OCR). It never clicks anything in the game, sends no input and does not read the client's memory.

[Русская версия ниже](#русский)

## ⚠ Disclaimer

- This is an unofficial tool. It is **not made, approved or supported by CCP Games**. CCP does not approve any third-party software and says such software is used at your own risk ([Third party applications](https://support.eveonline.com/hc/en-us/articles/5888034246428-Third-party-applications), [Third Party Policies](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies)).
- The tool does not send input to the game, does not modify the client and does not read memory or network traffic. But screen-reading tools are a **grey zone**: CCP has not given any explicit permission for them, and its policy can change at any time.
- **Watching several EVE windows at once is the riskiest mode.** In 2016 Team Security stated that overlays using elements of other EVE clients are against the rules, because they give real-time intel from other game instances without switching windows ([Team Security, 2016](https://www.eveonline.com/news/view/overlays-isk-buyer-amnesty-and-account-security)). Showing alarms and tables from several clients may fall under this. To watch only one window, set `окно=<part of window title>` in `settings.ini`.
- You alone are responsible for your account. The author accepts no liability for warnings, bans or any other consequences (see also the no-warranty clause of the MIT license). If you are unsure, do not use the tool.

## Features

- Reads the Overview, Probe Scanner and D-Scan about once every 1–2 seconds.
- Watches several `EVE - Name` windows at once and labels each one with the character name.
- **Loud siren:**
  - a new unknown signature in the Probe Scanner (red on an orange background). The siren keeps going until the background is no longer orange;
  - combat probes on D-Scan.
- Normal siren:
  - hostiles (red, orange, yellow name);
  - red NPCs;
  - neutrals (optional);
  - the number of objects on D-Scan changed;
  - dangerous ships (interdictors and heavy interdictors);
  - a game window became unavailable.
- Voice after the siren: "character name, alarm type".
- "Pause 5 minutes" checkbox mutes the sirens for 5 minutes.
- Mini window on top of all windows: one line per character.
- zKillboard check for players and a log of every player met.
- **Dark theme** (dark grey background, white text) and light theme, switched in the "Theme" menu in the top-right corner.
- **Several interface languages:** Russian, English, German, chosen in the "Language" menu in the top-right corner.
  - Adding your own language is easy: copy the `Localization\English` folder and translate the lines (see [Interface languages](#interface-languages)).
  - Need a language that is missing? Ask in [Issues](https://github.com/MstShuher/EvE-Monitor/issues) and it will be added.
- **Browser view:** all tables can be opened in a browser. The "Browser" button opens `data\table.html`. While the program runs, the same page is also available at `http://localhost:8765/html` and refreshes itself every 2 seconds.

## Data for other programs

Everything the tool reads is written to the `data\` folder right away. Other programs can read these files at the same time:

| File | Contents |
|---|---|
| `data\live.json` | the latest scan of all windows (replaced atomically) |
| `data\stream.jsonl` | every scan as a separate JSON line |
| `data\table.html` | tables for the browser |
| `data\alerts.txt` | alarm log |
| `data\<name>\*.csv` | tables for each character |
| `http://localhost:8765/` | the same JSON over HTTP (`/html` — the page) |

## Installation

Windows 10 or 11.

1. Download the repository: green **Code → Download ZIP** button. Unpack it into any folder.
2. Run **`EvE Monitor.exe`**. That's it, nothing else to install.

If Windows shows "Windows protected your PC", click "More info" → "Run anyway". This happens because the program has no digital signature.

To build the exe from source yourself, run `build.bat`. It builds `EvE Monitor.exe` from the `src` folder and starts it. Only .NET Framework 4 is needed, and it is already part of Windows. Visual Studio is not needed.

Tesseract OCR is already included in the `tesseract` folder. It is Tesseract 5.4.0 by [UB Mannheim](https://github.com/UB-Mannheim/tesseract/wiki) with the `rus` model from [tessdata_best](https://github.com/tesseract-ocr/tessdata_best) and `rusf`, `eng`, `engf` from [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast). License: Apache 2.0, see `tesseract\README.txt`.

On first start the program creates `settings.ini` and the `data\` folder by itself.

### Game settings

- The EVE client must be in Russian (column names are read in Russian).
- The Overview, Probe Scanner and D-Scan windows must be visible. The game can be covered by other windows but **must not be minimized**: a minimized game draws no picture.

## Interface languages

Languages live in `Localization\<Language>\interface.txt`, each line looks like `key = text`.

To add your own language:
1. Copy the `English` folder, for example to `Polski`.
2. Translate the right-hand side of each line, including `language_name`.

The language shows up in the "Language" menu right away. Missing lines fall back to Russian. The program checks that all labels fit and writes a report to `Localization\text_check.txt`.

## Structure

```
EvE Monitor.exe      the ready-to-run program
src\                 C# source code (20 files), details: docs\code_map_ru.txt
tesseract\           Tesseract OCR 5.4.0 with language models
Localization\        interface languages
training\digits.txt  digit samples for exact distance reading
danger_ships.txt     list of dangerous ships for D-Scan
ocr_fixes.txt        common recognition mistakes (wrong=right)
docs\                user manual (manual_ru.txt) and code map
build.bat            build the exe from src and start it
```

## License

MIT, see [LICENSE](LICENSE).

---

## Русский

Программа для Windows, которая в реальном времени читает с экрана три окна EVE Online: **обзорную панель**, **разведзонды** и **пеленгатор**. Она складывает прочитанное в файлы и включает сирену и голос, когда появляется опасность.

> Программа **только смотрит на экран**: делает снимок окна игры и распознаёт текст (Tesseract OCR). Она ничего не нажимает в игре, не отправляет ввод и не читает память клиента.

### ⚠ Предупреждение

- Это неофициальная программа. Она **не создана, не одобрена и не поддерживается CCP Games**. CCP не одобряет никакие сторонние программы и пишет, что их используют на свой риск ([Third party applications](https://support.eveonline.com/hc/en-us/articles/5888034246428-Third-party-applications), [Third Party Policies](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies)).
- Программа не отправляет ввод в игру, не меняет клиент и не читает память или сетевой трафик. Но программы, которые читают экран, — это **серая зона**: явного разрешения CCP на них нет, и правила могут измениться в любой момент.
- **Самый рискованный режим — слежение сразу за несколькими окнами EVE.** В 2016 году Team Security заявила, что оверлеи с элементами других клиентов EVE против правил: они дают разведданные в реальном времени из других окон игры без переключения ([Team Security, 2016](https://www.eveonline.com/news/view/overlays-isk-buyer-amnesty-and-account-security)). Тревоги и таблицы сразу с нескольких клиентов могут попасть под это. Чтобы следить только за одним окном, впишите в `settings.ini` строку `окно=<часть заголовка окна>`.
- За свой аккаунт отвечаете только вы. Автор не несёт ответственности за предупреждения, баны и любые другие последствия (см. также отказ от гарантий в лицензии MIT). Если сомневаетесь — не используйте программу.

### Возможности

- Читает обзорку, разведзонды и пеленгатор примерно раз в 1–2 секунды.
- Следит сразу за несколькими окнами `EVE - Ник` и подписывает каждое ником персонажа.
- **Громкая сирена:**
  - новая неизвестная сигнатура в разведзондах (красная на оранжевом фоне), сирена воет, пока фон не перестанет быть оранжевым;
  - боевые зонды на пеленгаторе.
- Обычная сирена:
  - враги (красный, оранжевый, жёлтый ник);
  - красные NPC;
  - нейтралы, если включить;
  - изменилось число объектов на пеленгаторе;
  - опасные корабли (бубледуйки и тяжёлые бубледуйки);
  - окно игры стало недоступно.
- Голос после сирены: «ник, тип тревоги».
- Галочка «Пауза 5 минут» глушит сирены на 5 минут.
- Мини-окно поверх всех окон: по строке на каждого персонажа.
- Проверка игроков на zKillboard и журнал встреченных игроков.
- **Тёмная тема** (тёмно-серый фон, белый текст) и светлая. Переключаются в меню «Тема» справа вверху.
- **Несколько языков интерфейса:** русский, английский, немецкий. Меню «Язык» справа вверху.
  - Свой язык добавляется легко: скопируйте папку `Localization\English` и переведите строки (см. [Языки интерфейса](#языки-интерфейса)).
  - Нужен язык, которого нет? Напишите в [Issues](https://github.com/MstShuher/EvE-Monitor/issues), я его добавлю.
- **Окно в браузере:** все таблицы можно открыть в браузере. Кнопка «Браузер» открывает `data\table.html`, а пока программа работает, та же страница доступна по адресу `http://localhost:8765/html` и сама обновляется каждые 2 секунды.

### Данные для других программ

Всё, что программа читает, она сразу пишет в папку `data\`. Другие программы могут читать эти файлы параллельно:

| Файл | Что внутри |
|---|---|
| `data\live.json` | последний скан всех окон (перезаписывается атомарно) |
| `data\stream.jsonl` | каждый скан отдельной строкой JSON |
| `data\table.html` | таблица для браузера |
| `data\alerts.txt` | журнал тревог |
| `data\<ник>\*.csv` | таблицы по каждому персонажу |
| `http://localhost:8765/` | тот же JSON по HTTP (`/html` — страница) |

### Установка

Нужна Windows 10 или 11.

1. Скачайте репозиторий: зелёная кнопка **Code → Download ZIP**. Распакуйте в любую папку.
2. Запустите **`EvE Monitor.exe`**. Всё, программа работает, ставить ничего не нужно.

Если Windows покажет «Система Windows защитила ваш компьютер», нажмите «Подробнее» → «Выполнить в любом случае». Так бывает, потому что у программы нет цифровой подписи.

Собрать exe из исходников самому: запустите `build.bat`. Он соберёт `EvE Monitor.exe` из папки `src` и запустит программу. Нужен только .NET Framework 4, он уже есть в Windows. Visual Studio не нужна.

Tesseract OCR уже лежит в папке `tesseract`, ставить ничего не нужно. Это Tesseract 5.4.0 от [UB Mannheim](https://github.com/UB-Mannheim/tesseract/wiki) с моделями `rus` из [tessdata_best](https://github.com/tesseract-ocr/tessdata_best) и `rusf`, `eng`, `engf` из [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast). Лицензия Apache 2.0, подробности в `tesseract\README.txt`.

При первом запуске программа сама создаст `settings.ini` и папку `data\`.

#### Настройки игры

- Клиент EVE на русском языке (названия колонок читаются по-русски).
- Окна обзорки, разведзондов и пеленгатора должны быть видны. Игру можно перекрывать другими окнами, но **не сворачивать**: свёрнутая игра не рисует картинку.

### Языки интерфейса

Языки лежат в `Localization\<Язык>\interface.txt`, каждая строка имеет вид `ключ = текст`.

Чтобы добавить свой язык:
1. Скопируйте папку `English`, например в `Polski`.
2. Переведите правую часть строк, включая `language_name`.

Язык сразу появится в меню «Язык». Если какой-то строки нет, будет русский текст. Программа сама проверяет, что надписи влезают, и пишет отчёт в `Localization\text_check.txt`.

### Структура

```
EvE Monitor.exe      готовая программа, запускать её
src\                 исходный код C# (20 файлов), подробно: docs\code_map_ru.txt
tesseract\           Tesseract OCR 5.4.0 с языковыми моделями
Localization\        языки интерфейса
training\digits.txt  образцы цифр для точного чтения расстояний
danger_ships.txt     список опасных кораблей для пеленгатора
ocr_fixes.txt        частые ошибки распознавания (неправильно=правильно)
docs\                инструкция пользователя (manual_ru.txt) и описание кода
build.bat            собрать exe из src и запустить
```

### Лицензия

MIT, см. файл [LICENSE](LICENSE).
