using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Browser.Settings;

namespace Browser.Net;

public sealed record DohProviderInfo(DohMode Mode, string Title, string Endpoint)
{
    public override string ToString() => Title;
}

public sealed record DohTestResult(bool Ok, string Message);

/// <summary>
/// DNS over HTTPS for the browser engine. WebView2 has no DoH API, so the setting is applied
/// with Chromium command-line switches passed through CoreWebView2EnvironmentOptions.
/// The test method sends a real DNS wire query to the endpoint; it does not prove that the
/// browser process uses that endpoint, only that the endpoint answers.
/// </summary>
public static class Doh
{
    public static readonly IReadOnlyList<DohProviderInfo> Providers = new[]
    {
        new DohProviderInfo(DohMode.System, "Системный DNS Windows", string.Empty),
        new DohProviderInfo(DohMode.Cloudflare, "Cloudflare", "https://cloudflare-dns.com/dns-query"),
        new DohProviderInfo(DohMode.Google, "Google Public DNS", "https://dns.google/dns-query"),
        new DohProviderInfo(DohMode.Quad9, "Quad9", "https://dns.quad9.net/dns-query"),
        new DohProviderInfo(DohMode.Custom, "Свой DoH endpoint", string.Empty),
    };

    /// <summary>Chromium switches. An empty result means the system resolver is used.</summary>
    public static string BuildBrowserArguments(AppSettings settings)
    {
        var template = settings.DohTemplate;
        if (string.IsNullOrWhiteSpace(template) || !AppSettings.IsValidTemplate(template)) return string.Empty;
        return $"--dns-over-https-mode=secure --dns-over-https-templates={template.Trim()}";
    }

    public static async Task<DohTestResult> TestAsync(string? template, CancellationToken cancellationToken)
    {
        var text = (template ?? string.Empty).Trim();
        if (!AppSettings.IsValidTemplate(text))
            return new DohTestResult(false, "Укажите адрес вида https://dns.example.net/dns-query");

        var query = BuildQuery("example.com");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var client = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan,
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        try
        {
            var response = await SendPostAsync(client, text, query, timeout.Token);
            if (response is null)
                response = await SendGetAsync(client, text, query, timeout.Token);
            if (response is null)
                return new DohTestResult(false, "Сервер не принял DNS-запрос (POST и GET не выполнились).");
            return Describe(response);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DohTestResult(false, "Сервер не ответил за 8 секунд.");
        }
        catch (Exception ex)
        {
            return new DohTestResult(false, "Ошибка: " + ex.Message);
        }
    }

    private static async Task<byte[]?> SendPostAsync(HttpClient client, string template, byte[] query, CancellationToken token)
    {
        var url = template.Replace("{?dns}", string.Empty, StringComparison.Ordinal);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        request.Content = new ByteArrayContent(query);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/dns-message");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-message"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token);
        if (!response.IsSuccessStatusCode) return null;
        var body = await response.Content.ReadAsByteArrayAsync(token);
        return body.Length >= 12 ? body : null;
    }

    private static async Task<byte[]?> SendGetAsync(HttpClient client, string template, byte[] query, CancellationToken token)
    {
        var url = template.Replace("{?dns}", string.Empty, StringComparison.Ordinal);
        var separator = url.Contains('?') ? "&" : "?";
        var encoded = Base64Url.EncodeToString(query);
        if (!Uri.TryCreate(url + separator + "dns=" + encoded, UriKind.Absolute, out var uri)) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get, uri)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-message"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token);
        if (!response.IsSuccessStatusCode) return null;
        var body = await response.Content.ReadAsByteArrayAsync(token);
        return body.Length >= 12 ? body : null;
    }

    private static DohTestResult Describe(byte[] response)
    {
        var rcode = response[3] & 0x0F;
        var answers = (response[6] << 8) | response[7];
        if (rcode != 0) return new DohTestResult(false, $"Сервер ответил кодом ошибки DNS {rcode}.");
        var address = ReadFirstAnswer(response);
        return new DohTestResult(true, address is null
            ? "DNS-сервер ответил. Записей в ответе: " + answers + "."
            : $"DNS-сервер ответил. example.com → {address}.");
    }

    /// <summary>Reads the first A/AAAA answer as text. Returns null when the record type is not an address.</summary>
    private static string? ReadFirstAnswer(byte[] data)
    {
        try
        {
            var offset = 12;
            SkipName(data, ref offset);
            if (offset + 4 > data.Length) return null;
            offset += 4; // qtype + qclass
            for (var i = 0; i < 8 && offset + 12 <= data.Length; i++)
            {
                SkipName(data, ref offset);
                if (offset + 10 > data.Length) return null;
                var type = (data[offset] << 8) | data[offset + 1];
                var length = (data[offset + 8] << 8) | data[offset + 9];
                offset += 10;
                if (offset + length > data.Length) return null;
                if (type == 1 && length == 4)
                    return $"{data[offset]}.{data[offset + 1]}.{data[offset + 2]}.{data[offset + 3]}";
                if (type == 28 && length == 16)
                {
                    var parts = new string[8];
                    for (var part = 0; part < 8; part++)
                        parts[part] = ((data[offset + part * 2] << 8) | data[offset + part * 2 + 1]).ToString("x");
                    return string.Join(':', parts);
                }
                offset += length;
            }
        }
        catch
        {
            // A malformed answer is still a valid DNS reply; the caller reports the answer count.
        }
        return null;
    }

    private static void SkipName(byte[] data, ref int offset)
    {
        while (offset < data.Length)
        {
            var length = data[offset++];
            if (length == 0) return;
            if ((length & 0xC0) == 0xC0)
            {
                offset++;
                return;
            }
            offset += length;
        }
    }

    private static byte[] BuildQuery(string name)
    {
        var bytes = new List<byte>(32)
        {
            0x50, 0x53, // id
            0x01, 0x00, // recursion desired
            0x00, 0x01, // one question
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        };
        foreach (var label in name.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = Encoding.ASCII.GetBytes(label);
            bytes.Add((byte)part.Length);
            bytes.AddRange(part);
        }
        bytes.Add(0x00);
        bytes.Add(0x00); bytes.Add(0x01); // A
        bytes.Add(0x00); bytes.Add(0x01); // IN
        return bytes.ToArray();
    }
}
