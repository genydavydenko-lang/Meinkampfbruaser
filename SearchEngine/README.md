# BrowserSearch backend

Собственный поисковый движок проекта: краулер, индексатор, SQLite-хранилище, поиск BM25F и HTTP API.
Отдельные процессы, в браузере не запускаются. API слушает только `127.0.0.1`.

Подробности API и ранжирования: `../docs/API.md`.

## Требования

- .NET 10 SDK.

## Сборка и тесты

```bash
cd SearchEngine
dotnet build src/BrowserSearch.Api/BrowserSearch.Api.csproj
dotnet build src/BrowserSearch.Cli/BrowserSearch.Cli.csproj
dotnet test tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj
```

## Запуск API

Браузер запускает API сам. Ручной запуск нужен для отладки и для админ-API.

```bash
# только loopback, порт 5180
BROWSERSEARCH_ADMIN_TOKEN=<токен> dotnet run --project src/BrowserSearch.Api

# другой путь к базе
BROWSERSEARCH_DB=/path/to/search.db dotnet run --project src/BrowserSearch.Api -- --db /path/to/search.db
```

Проверка:

```bash
curl "http://127.0.0.1:5180/api/search?q=html"
curl "http://127.0.0.1:5180/api/stats"
```

Страница результатов: `http://127.0.0.1:5180/search?q=html`.

## Запуск crawler

```bash
# добавить 12 стартовых сайтов и ссылки из их sitemap
dotnet run --project src/BrowserSearch.Cli -- seed

# один сайт, без sitemap
dotnet run --project src/BrowserSearch.Cli -- seed --host www.w3.org --sitemap-urls 0

# обход с лимитами владельца
dotnet run --project src/BrowserSearch.Cli -- crawl --max-docs 2000 --workers 2 --depth 2 --delay-ms 1000

# состояние индекса
dotnet run --project src/BrowserSearch.Cli -- stats
```

Путь к базе по умолчанию: `%LOCALAPPDATA%\BrowserSearch\search.db` (Linux/macOS — каталог
`LocalApplicationData`). Переопределяется флагом `--db` или переменной `BROWSERSEARCH_DB`.

Ctrl+C останавливает обход. Очередь хранится в базе, поэтому следующий запуск продолжит с места остановки.

## Что уже работает

- Поиск по индексу: BM25F, AND с откатом на OR, исправление опечаток через BK-tree, пагинация, сниппеты.
- JSON API, HTML-страница результатов, статистика индекса, админ-API по токену.

- robots.txt: Disallow/Allow, `*` и `$`, Crawl-delay, Sitemap; при ошибке загрузки robots сайт не обходится.
- sitemap.xml и sitemapindex.
- Лимиты: документы, глубина, страницы на сайт, задержка на хост, 2 параллельные загрузки.
- Таймауты, повторы на 429/5xx, до 5 редиректов, лимит тела 8 МБ.
- Извлечение заголовка, описания и текста; удаление nav/header/footer/рекламы.
- Нормализация, токенизация, определение языка ru/en.
- Точные и почти-дубли (SHA-256 и SimHash), обновление изменившихся страниц.
- Инвертированный индекс с частотами по полям (заголовок, URL, описание, текст).

## Что пока нет

- Интеграция с браузером сделана в этапе E: браузер запускает `browsersearch-api.exe` из папки `search` при первом поиске. См. `../docs/API.md`.
- Запуск обхода из API (обход остаётся в CLI).
- Проверка `simhash` на больших индексах, реиндексация по расписанию.

## Структура

| Проект | Назначение |
| --- | --- |
| `src/BrowserSearch.Core` | модели и интерфейсы |
| `src/BrowserSearch.Storage` | SQLite: схема, очередь, документы, индекс |
| `src/BrowserSearch.Crawl` | robots, sitemap, HTTP, очередь, crawler |
| `src/BrowserSearch.Index` | извлечение текста, нормализация, SimHash, запись в индекс |
| `src/BrowserSearch.Search` | запрос, BM25F, BK-tree, сниппеты |
| `src/BrowserSearch.Api` | HTTP API, HTML-страница, админ-API |
| `src/BrowserSearch.Cli` | локальный запуск seed/crawl/stats |
| `tests/BrowserSearch.Tests` | xUnit тесты (включая API) |


## Веб-резерв

HTML-маршрут `/search` сначала ищет в локальном SQLite-индексе. Если совпадений нет, backend делает ограниченный запрос к DuckDuckGo HTML и отображает до 10 результатов в собственной странице браузера. Это внешний резерв, а не собственный индекс; он требует интернета и может быть ограничен upstream-сервисом. JSON-маршрут `/api/search` остаётся чисто локальным.
