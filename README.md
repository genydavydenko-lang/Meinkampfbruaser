# Браузер — рабочий прототип

Минималистичный браузер для Windows на **C# WinForms + Microsoft Edge WebView2 (Chromium)**.

Название продукта пока не выбрано.

## Скачать

<p align="center">
  <a href="https://github.com/genydavydenko-lang/Meinkampfbruaser/releases/download/latest-test/browser-win-x64.zip">
    <img alt="СКАЧАТЬ БРАУЗЕР" src="https://img.shields.io/badge/СКАЧАТЬ_БРАУЗЕР-Windows_x64-2563EB?style=for-the-badge&logo=windows&logoColor=white" />
  </a>
</p>

Кнопка скачивает ZIP с последней успешно опубликованной тестовой сборкой. Если файл пока не появился, значит GitHub Actions ещё собирает программу или сборка завершилась ошибкой.

После скачивания распакуй архив и запусти **Browser.exe**.

**Требования:** Windows 10/11 x64 и Microsoft Edge WebView2 Runtime. .NET 10 уже включён в архив, отдельно устанавливать его не нужно.

- [Установить WebView2 Runtime, если его нет](https://developer.microsoft.com/microsoft-edge/webview2/)

Архив стал больше, потому что содержит .NET. Это переносимая публикация, а не установщик: распакуй ZIP и запусти `Browser.exe`.

**Предупреждение Windows:** пока приложение не подписано доверенным сертификатом издателя, SmartScreen может показывать предупреждение о неизвестном приложении. Убрать его одной настройкой программы нельзя.
- [Посмотреть сборки и ошибки](https://github.com/genydavydenko-lang/Meinkampfbruaser/actions)

## Что уже есть

- Отображение сайтов через Chromium/WebView2.
- Адресная строка и поиск через Google.
- Назад, вперёд и обновление страницы.
- Создание и закрытие вкладок.
- Горячие клавиши Ctrl+L, Ctrl+T, Ctrl+W.
- Общий профиль WebView2 для вкладок.
- Попытка приостанавливать неактивные вкладки.

## Первый тест

1. Открой браузер.
2. Проверь загрузку Google и другого сайта.
3. Проверь адресную строку, назад, вперёд и обновление.
4. Создай и закрой несколько вкладок.
5. Проверь Ctrl+L, Ctrl+T и Ctrl+W.
6. Проверь, не зависает ли окно при переключении вкладок.

Если обнаружится ошибка, пришли скриншот и её текст.

## Сборка из исходников

Требуется Windows 10/11 x64 и .NET 10 SDK.

```powershell
dotnet restore NeonBrowser.csproj
dotnet publish NeonBrowser.csproj -c Release -r win-x64 --self-contained true
```

## Структура репозитория

| Путь | Назначение |
|---|---|
| `MainForm.cs` | Окно и вкладки |
| `Program.cs` | Точка входа |
| `NeonBrowser.csproj` | Настройки проекта |
| `build.bat` | Локальная сборка |
| `.github/workflows/build.yml` | Автосборка и публикация ZIP |
| `docs/PROJECT_STATUS.md` | Статус проекта |
| `docs/AI_HANDOFF.md` | Передача задач между ИИ |

## Пока не реализовано

Site Pool, живые превью сайтов, media-aware Smart Sleep, Unified View, собственная система репутации доменов, настройки, расширения и менеджер паролей.
