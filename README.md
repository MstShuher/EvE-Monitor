# EvE Monitor

Программа для Windows, которая в реальном времени читает с экрана три окна EVE Online: **обзорную панель**, **разведзонды** и **пеленгатор**. Она складывает прочитанное в файлы и включает сирену и голос, когда появляется опасность.

> Программа **только смотрит на экран**: делает снимок окна игры и распознаёт текст (Tesseract OCR). Она ничего не нажимает в игре, не отправляет ввод и не читает память клиента.

[English below](#english)

## Возможности

- Читает обзорку, разведзонды и пеленгатор примерно раз в 1–2 секунды.
- Следит сразу за несколькими окнами `EVE - Ник` и подписывает каждое ником персонажа.
- **Супер сирена:**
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

## Данные для других программ

Всё, что программа читает, она сразу пишет в папку `data\`. Другие программы могут читать эти файлы параллельно:

| Файл | Что внутри |
|---|---|
| `data\live.json` | последний скан всех окон (перезаписывается атомарно) |
| `data\stream.jsonl` | каждый скан отдельной строкой JSON |
| `data\table.html` | таблица для браузера |
| `data\alerts.txt` | журнал тревог |
| `data\<ник>\*.csv` | таблицы по каждому персонажу |
| `http://localhost:8765/` | тот же JSON по HTTP (`/html` — страница) |

## Установка

Нужна Windows 10 или 11. Всё нужное для сборки (.NET Framework 4) уже есть в системе, Visual Studio не нужна.

1. Скачайте репозиторий: зелёная кнопка **Code → Download ZIP**. Распакуйте в любую папку.
2. Запустите **`EvE Monitor.exe`**. Всё, программа работает, ставить ничего не нужно.

Если Windows покажет «Система Windows защитила ваш компьютер», нажмите «Подробнее» → «Выполнить в любом случае». Так бывает, потому что у программы нет цифровой подписи.

Собрать exe из исходников самому: запустите `build.bat`. Он соберёт `EvE Monitor.exe` из папки `src` и запустит программу. Visual Studio не нужна.

Tesseract OCR уже лежит в папке `tesseract`, ставить ничего не нужно. Это Tesseract 5.4.0 от [UB Mannheim](https://github.com/UB-Mannheim/tesseract/wiki) с моделями `rus` из [tessdata_best](https://github.com/tesseract-ocr/tessdata_best) и `rusf`, `eng`, `engf` из [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast). Лицензия Apache 2.0, подробности в `tesseract\README.txt`.

При первом запуске программа сама создаст `settings.ini` и папку `data\`.

### Настройки игры

- Клиент EVE на русском языке (названия колонок читаются по-русски).
- Окна обзорки, разведзондов и пеленгатора должны быть видны. Игру можно перекрывать другими окнами, но **не сворачивать**: свёрнутая игра не рисует картинку.

## Языки интерфейса

Языки лежат в `Localization\<Язык>\interface.txt`, каждая строка имеет вид `ключ = текст`.

Чтобы добавить свой язык:
1. Скопируйте папку `English`, например в `Polski`.
2. Переведите правую часть строк, включая `language_name`.

Язык сразу появится в меню «Язык». Если какой-то строки нет, будет русский текст. Программа сама проверяет, что надписи влезают, и пишет отчёт в `Localization\text_check.txt`.

## Структура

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

## Лицензия

MIT, см. файл [LICENSE](LICENSE).

## English

EvE Monitor is a Windows tool that reads three EVE Online windows from the screen in real time: Overview, Probe Scanner and Directional Scanner. It writes everything to JSON, CSV and HTML files, and to a local HTTP endpoint, so other programs can read the data in parallel. It also raises sirens and voice alerts: new unknown signatures and combat probes trigger the super siren; hostiles, red NPCs, d-scan changes, dangerous ships and unavailable windows trigger a normal siren.

The tool is read-only: it only takes screenshots of the game window and runs OCR (Tesseract). It sends no input to the game and does not read client memory.

Setup: download the repository (Code → Download ZIP), unpack it and run `EvE Monitor.exe` — nothing else to install. To build the exe from source yourself, run `build.bat`. Tesseract OCR 5.4.0 with language models is already included in the `tesseract` folder (Apache 2.0).

Features: **dark theme** (and light), **several interface languages** (Russian, English, German) switched in the top-right menu, and a **browser view** — the "Browser" button opens `data\table.html`, and while the program runs the same page is served at `http://localhost:8765/html` and refreshes itself every 2 seconds.

Adding a language is easy: copy `Localization\English` to a new folder and translate the right-hand side of each line. Need a language that is missing? Ask in [Issues](https://github.com/MstShuher/EvE-Monitor/issues) and it will be added. The game client itself must use the Russian language, because column names are read in Russian.

License: MIT, see [LICENSE](LICENSE).
