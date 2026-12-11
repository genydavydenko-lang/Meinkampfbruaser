# BrowserSearch backend

Собственный поисковый движок проекта: краулер, индексатор, SQLite-хранилище.
Отдельный процесс, в браузере не запускается. HTTP API появится на этапе D.

## Требования

- .NET 10 SDK.

## Сборка и тесты

```bash
cd SearchEngine
dotnet build src/BrowserSearch.Cli/BrowserSearch.Cli.csproj
dotnet test tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj
```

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

- robots.txt: Disallow/Allow, `*` и `$`, Crawl-delay, Sitemap; при ошибке загрузки robots сайт не обходится.
- sitemap.xml и sitemapindex.
- Лимиты: документы, глубина, страницы на сайт, задержка на хост, 2 параллельные загрузки.
- Таймауты, повторы на 429/5xx, до 5 редиректов, лимит тела 8 МБ.
- Извлечение заголовка, описания и текста; удаление nav/header/footer/рекламы.
- Нормализация, токенизация, определение языка ru/en.
- Точные и почти-дубли (SHA-256 и SimHash), обновление изменившихся страниц.
- Инвертированный индекс с частотами по полям (заголовок, URL, описание, текст).

## Что пока нет

- HTTP API и поиск с ранжированием BM25F (этап D).
- Страница результатов и интеграция с браузером (этап D/E).
- Проверка `simhash` на больших индексах, реиндексация по расписанию, API-статистика.

## Структура

| Проект | Назначение |
| --- | --- |
| `src/BrowserSearch.Core` | модели и интерфейсы |
| `src/BrowserSearch.Storage` | SQLite: схема, очередь, документы, индекс |
| `src/BrowserSearch.Crawl` | robots, sitemap, HTTP, очередь, crawler |
| `src/BrowserSearch.Index` | извлечение текста, нормализация, SimHash, запись в индекс |
| `src/BrowserSearch.Cli` | локальный запуск seed/crawl/stats |
| `tests/BrowserSearch.Tests` | xUnit тесты |
