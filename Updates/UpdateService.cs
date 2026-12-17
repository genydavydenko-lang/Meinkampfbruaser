using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Browser.Security;

namespace Browser.Updates;

internal sealed record BrowserUpdate(string Version, string DownloadUrl, string? Sha256, string Tag);
internal sealed record UpdateCheckResult(BrowserUpdate? Update, string? Message);

internal static class UpdateService
{
    private const string Repository = "genydavydenko-lang/Meinkampfbruaser";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(5) };

    public static void SaveToken(BrowserSettings settings, string token)
    {
        settings.GitHubTokenProtected = string.IsNullOrWhiteSpace(token)
            ? string.Empty
            : WindowsDataProtection.ProtectText(token.Trim());
    }

    public static string ReadToken(BrowserSettings settings)
    {
        try { return WindowsDataProtection.UnprotectText(settings.GitHubTokenProtected); }
        catch { return string.Empty; }
    }

    public static async Task<UpdateCheckResult> CheckAsync(BrowserSettings settings, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repository + "/releases?per_page=50");
        request.Headers.UserAgent.ParseAdd("PacketStauzer-Updater/1.1");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        // The repository is public. A token is optional and is only useful for a higher API rate limit.
        var token = ReadToken(settings);
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return new UpdateCheckResult(null, "Публичный репозиторий или список релизов GitHub не найден.");
        if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.TooManyRequests)
            return new UpdateCheckResult(null, "GitHub ограничил запросы к API (rate limit). Это не означает, что обновлений нет. Повторите проверку позже или добавьте необязательный токен в настройках.");
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        BrowserUpdate? latestPublished = null;
        var current = Version.TryParse(AppInfo.Version, out var parsedCurrent) ? parsedCurrent : new Version(0, 0);

        foreach (var release in json.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.GetBoolean()) continue;
            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) continue;

            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                if (!name.StartsWith("browser-win-x64-", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                var versionText = name["browser-win-x64-".Length..^4];
                if (!Version.TryParse(versionText, out var candidate)) continue;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (string.IsNullOrWhiteSpace(url)) continue;
                var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
                var tag = release.TryGetProperty("tag_name", out var t) ? t.GetString() ?? string.Empty : string.Empty;
                if (latestPublished is null || candidate > Version.Parse(latestPublished.Version))
                    latestPublished = new BrowserUpdate(candidate.ToString(), url, digest, tag);
            }
        }

        if (latestPublished is null)
            return new UpdateCheckResult(null, "В публичных релизах пока нет ZIP-пакета для Windows x64.");
        if (Version.Parse(latestPublished.Version) <= current)
            return new UpdateCheckResult(null, $"Установлена версия {current}. Последний опубликованный релиз: {latestPublished.Version}. Новее опубликованного релиза нет.");
        return new UpdateCheckResult(latestPublished, null);
    }
    public static async Task DownloadAndInstallAsync(BrowserSettings settings, BrowserUpdate update, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, update.DownloadUrl);
        request.Headers.UserAgent.ParseAdd("PacketStauzer-Updater/1.1");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(update.Sha256))
        {
            var expected = update.Sha256.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? update.Sha256[7..] : update.Sha256;
            var actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Контрольная сумма загруженного обновления не совпала. Установка отменена.");
        }

        var temp = Path.Combine(Path.GetTempPath(), "PacketStauzer-Update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var zip = Path.Combine(temp, "update.zip");
        await File.WriteAllBytesAsync(zip, bytes, cancellationToken);

        // A download is not an update yet: the archive must carry the exact version we checked.
        try
        {
            using var archive = ZipFile.OpenRead(zip);
            var stamp = archive.Entries.FirstOrDefault(entry =>
                entry.FullName.Replace('\\', '/').Equals("VERSION.txt", StringComparison.OrdinalIgnoreCase));
            if (stamp is null) throw new InvalidDataException("В архиве обновления нет VERSION.txt.");
            using var reader = new StreamReader(stamp.Open());
            var stampText = await reader.ReadToEndAsync(cancellationToken);
            var match = System.Text.RegularExpressions.Regex.Match(stampText, @"Version:\s*([^\s;]+)");
            if (!match.Success || !Version.TryParse(match.Groups[1].Value.Trim(), out var packed) ||
                !Version.TryParse(update.Version, out var wanted) || packed != wanted)
                throw new InvalidDataException($"Версия в архиве обновления не совпадает с ожидаемой {update.Version}.");
        }
        catch (InvalidDataException) { throw; }
        catch (Exception ex)
        {
            throw new InvalidDataException("Не удалось проверить версию архива обновления: " + ex.Message, ex);
        }

        var script = Path.Combine(AppContext.BaseDirectory, "Updater.ps1");
        if (!File.Exists(script)) throw new FileNotFoundException("Не найден модуль установки обновления.", script);
        var executable = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Browser.exe");
        var start = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" -ProcessId {Environment.ProcessId} -InstallDir \"{AppContext.BaseDirectory}\" -ZipPath \"{zip}\" -Executable \"{executable}\" -ExpectedVersion \"{update.Version}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        var updaterProcess = Process.Start(start);
        if (updaterProcess is null) throw new InvalidOperationException("Не удалось запустить установщик обновления.");
    }
}