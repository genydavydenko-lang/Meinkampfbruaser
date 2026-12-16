using System.Text;
using System.Text.Json;

namespace Browser.Security;

internal sealed class SavedPassword
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Site { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SourceBrowser { get; set; } = string.Empty;
    public DateTime ImportedAtUtc { get; set; } = DateTime.UtcNow;
}

internal sealed record PasswordAccount(string Id, string Username, string Site);

internal sealed class PasswordVault
{
    private static readonly string VaultPath = Path.Combine(BrowserSettings.Folder, "passwords.dat");
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public IReadOnlyList<SavedPassword> Snapshot()
    {
        lock (Gate) return LoadUnsafe().OrderBy(item => item.Site).ToList();
    }

    public int ImportCsv(string filePath, string sourceBrowser)
    {
        var text = File.ReadAllText(filePath, Encoding.UTF8);
        var rows = ParseCsv(text).ToList();
        if (rows.Count < 2) return 0;
        var headers = rows[0].Select((value, index) => (Name: NormalizeHeader(value), Index: index))
            .Where(item => item.Name.Length > 0).ToDictionary(item => item.Name, item => item.Index, StringComparer.OrdinalIgnoreCase);
        int Column(params string[] names)
        {
            foreach (var name in names) if (headers.TryGetValue(NormalizeHeader(name), out var index)) return index;
            return -1;
        }
        var urlColumn = Column("url", "origin", "website", "hostname");
        var userColumn = Column("username", "username_value", "login", "user");
        var passColumn = Column("password", "password_value", "passwordvalue");
        var nameColumn = Column("name", "title", "sitename");
        if (urlColumn < 0 || userColumn < 0 || passColumn < 0)
            throw new InvalidDataException("В CSV не найдены обязательные столбцы URL, username и password.");

        var imported = new List<SavedPassword>();
        foreach (var row in rows.Skip(1))
        {
            string Get(int index) => index >= 0 && index < row.Length ? row[index].Trim() : string.Empty;
            var url = Get(urlColumn);
            var username = Get(userColumn);
            var password = Get(passColumn);
            if (password.Length == 0 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) continue;
            var site = Get(nameColumn);
            if (site.Length == 0) site = uri.Host;
            imported.Add(new SavedPassword
            {
                Url = uri.GetLeftPart(UriPartial.Authority),
                Site = site,
                Username = username,
                Password = password,
                SourceBrowser = sourceBrowser,
                ImportedAtUtc = DateTime.UtcNow
            });
        }

        lock (Gate)
        {
            var saved = LoadUnsafe();
            foreach (var item in imported)
            {
                var existing = saved.FirstOrDefault(old =>
                    old.Url.Equals(item.Url, StringComparison.OrdinalIgnoreCase) &&
                    old.Username.Equals(item.Username, StringComparison.OrdinalIgnoreCase));
                if (existing is null) saved.Add(item);
                else
                {
                    existing.Site = item.Site;
                    existing.Password = item.Password;
                    existing.SourceBrowser = item.SourceBrowser;
                    existing.ImportedAtUtc = DateTime.UtcNow;
                }
            }
            SaveUnsafe(saved);
        }
        return imported.Count;
    }

    public IReadOnlyList<PasswordAccount> FindAccountsForOrigin(string origin)
    {
        if (!PasswordAssistant.TryNormalizeOrigin(origin, out var normalized))
            return Array.Empty<PasswordAccount>();

        lock (Gate)
        {
            return LoadUnsafe()
                .Where(item => PasswordAssistant.OriginsEqual(item.Url, normalized))
                .OrderBy(item => item.Username)
                .Select(item => new PasswordAccount(item.Id, item.Username, item.Site))
                .ToList();
        }
    }

    public SavedPassword? FindForOrigin(string id, string origin)
    {
        if (!PasswordAssistant.TryNormalizeOrigin(origin, out var normalized))
            return null;

        lock (Gate)
        {
            var item = LoadUnsafe().FirstOrDefault(candidate =>
                candidate.Id == id && PasswordAssistant.OriginsEqual(candidate.Url, normalized));
            return item is null ? null : new SavedPassword
            {
                Id = item.Id,
                Url = item.Url,
                Site = item.Site,
                Username = item.Username,
                Password = item.Password,
                SourceBrowser = item.SourceBrowser,
                ImportedAtUtc = item.ImportedAtUtc
            };
        }
    }

    public bool SaveOrUpdate(string origin, string site, string username, string password)
    {
        if (!PasswordAssistant.TryNormalizeOrigin(origin, out var normalized))
            return false;
        if (string.IsNullOrWhiteSpace(password) || password.Length > 4096 ||
            username.Length > 1024 || site.Length > 512)
            return false;

        username = username.Trim();
        site = string.IsNullOrWhiteSpace(site) ? new Uri(normalized).Host : site.Trim();
        lock (Gate)
        {
            var saved = LoadUnsafe();
            var existing = saved.FirstOrDefault(item =>
                PasswordAssistant.OriginsEqual(item.Url, normalized) &&
                item.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                saved.Add(new SavedPassword
                {
                    Url = normalized,
                    Site = site,
                    Username = username,
                    Password = password,
                    SourceBrowser = "PacketStauzer",
                    ImportedAtUtc = DateTime.UtcNow
                });
            }
            else
            {
                existing.Url = normalized;
                existing.Site = site;
                existing.Password = password;
                existing.SourceBrowser = "PacketStauzer";
                existing.ImportedAtUtc = DateTime.UtcNow;
            }

            SaveUnsafe(saved);
            return true;
        }
    }

    public string? GetPassword(string id)
    {
        lock (Gate) return LoadUnsafe().FirstOrDefault(item => item.Id == id)?.Password;
    }

    public bool Delete(string id)
    {
        lock (Gate)
        {
            var saved = LoadUnsafe();
            var removed = saved.RemoveAll(item => item.Id == id) > 0;
            if (removed) SaveUnsafe(saved);
            return removed;
        }
    }

    public void ClearAll()
    {
        lock (Gate)
        {
            if (File.Exists(VaultPath))
            {
                var encrypted = File.ReadAllBytes(VaultPath);
                try { File.Delete(VaultPath); }
                finally { Array.Clear(encrypted); }
            }
        }
    }

    private static List<SavedPassword> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(VaultPath)) return new List<SavedPassword>();
            var encrypted = File.ReadAllBytes(VaultPath);
            var plain = WindowsDataProtection.Unprotect(encrypted);
            try { return JsonSerializer.Deserialize<List<SavedPassword>>(plain, Options) ?? new List<SavedPassword>(); }
            finally { Array.Clear(plain); }
        }
        catch { return new List<SavedPassword>(); }
    }

    private static void SaveUnsafe(List<SavedPassword> saved)
    {
        Directory.CreateDirectory(BrowserSettings.Folder);
        var plain = JsonSerializer.SerializeToUtf8Bytes(saved, Options);
        try
        {
            var encrypted = WindowsDataProtection.Protect(plain);
            var temp = VaultPath + ".tmp";
            File.WriteAllBytes(temp, encrypted);
            File.Move(temp, VaultPath, true);
            Array.Clear(encrypted);
        }
        finally { Array.Clear(plain); }
    }

    private static string NormalizeHeader(string value) =>
        value.Trim().TrimStart('\uFEFF').ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty);

    private static IEnumerable<string[]> ParseCsv(string text)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else field.Append(ch);
            }
            else if (ch == '"' && field.Length == 0) quoted = true;
            else if (ch == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (ch == '\r' || ch == '\n')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                if (row.Any(value => value.Length > 0)) yield return row.ToArray();
                row.Clear();
            }
            else field.Append(ch);
        }
        row.Add(field.ToString());
        if (row.Any(value => value.Length > 0)) yield return row.ToArray();
    }
}