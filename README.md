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
- Светлая и тёмная тема.
- Языки интерфейса: русский, английский, немецкий. Можно добавить свой.

## Данные для других программ

Всё, что программа читает, она сразу пишет в папку `данные\`. Другие программы могут читать эти файлы параллельно:

| Файл | Что внутри |
|---|---|
| `данные\живые_данные.json` | последний скан всех окон (перезаписывается атомарно) |
| `данные\поток.jsonl` | каждый скан отдельной строкой JSON |
| `данные\таблица.html` | таблица для браузера |
| `данные\тревоги.txt` | журнал тревог |
| `данные\<ник>\*.csv` | таблицы по каждому персонажу |
| `http://localhost:8765/` | тот же JSON по HTTP (`/html` — страница) |

## Установка

Нужна Windows 10 или 11. Всё нужное для сборки (.NET Framework 4) уже есть в системе, Visual Studio не нужна.

1. Скачайте репозиторий (Code → Download ZIP) и распакуйте.
2. Установите Tesseract 5.x для Windows от [UB Mannheim](https://github.com/UB-Mannheim/tesseract/wiki).
3. Запустите `setup-tesseract.bat`. Он скопирует Tesseract в папку `tesseract` рядом с программой и скачает языковые модели:
   - `rus` из [tessdata_best](https://github.com/tesseract-ocr/tessdata_best);
   - `rusf`, `eng`, `engf` из [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast).
4. Запустите `build.bat`. Он соберёт `EvE Monitor.exe` и запустит программу.

При первом запуске программа сама создаст `настройки.ini` и папку `данные\`.

### Настройки игры

- Клиент EVE на русском языке (названия колонок читаются по-русски).
- Окна обзорки, разведзондов и пеленгатора должны быть видны. Игру можно перекрывать другими окнами, но **не сворачивать**: свёрнутая игра не рисует картинку.

## Языки интерфейса

Языки лежат в `Localization\<Язык>\interface.txt`, каждая строка имеет вид `ключ = текст`.

Чтобы добавить свой язык:
1. Скопируйте папку `English`, например в `Polski`.
2. Переведите правую часть строк, включая `language_name`.

Язык сразу появится в меню «Язык». Если какой-то строки нет, будет русский текст. Программа сама проверяет, что надписи влезают, и пишет отчёт в `Localization\проверка_текста.txt`.

## Структура

```
src\                 исходный код C# (20 файлов), подробно: docs\Что где лежит.txt
Localization\        языки интерфейса
обучение\цифры.txt   образцы цифр для точного чтения расстояний
опасные_корабли.txt  список опасных кораблей для пеленгатора
исправления.txt      частые ошибки распознавания (неправильно=правильно)
docs\                инструкция пользователя и описание кода
build.bat            сборка и запуск
setup-tesseract.bat  подготовка Tesseract
```

## Лицензия

MIT, см. файл [LICENSE](LICENSE).

## English

EvE Monitor is a Windows tool that reads three EVE Online windows from the screen in real time: Overview, Probe Scanner and Directional Scanner. It writes everything to JSON, CSV and HTML files, and to a local HTTP endpoint, so other programs can read the data in parallel. It also raises sirens and voice alerts: new unknown signatures and combat probes trigger the super siren; hostiles, red NPCs, d-scan changes, dangerous ships and unavailable windows trigger a normal siren.

The tool is read-only: it only takes screenshots of the game window and runs OCR (Tesseract). It sends no input to the game and does not read client memory.

Setup:
1. Install [Tesseract for Windows (UB Mannheim)](https://github.com/UB-Mannheim/tesseract/wiki).
2. Run `setup-tesseract.bat`.
3. Run `build.bat`.

The interface language and theme can be switched in the top-right menu. To add a language, copy `Localization\English` to a new folder and translate the right-hand side of each line. The game client itself must use the Russian language, because column names are read in Russian.

License: MIT, see [LICENSE](LICENSE).
