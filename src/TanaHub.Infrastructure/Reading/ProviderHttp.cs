using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

// Keep credentials local to one request. Never send them to a URL from a search
// result or a page manifest, or to a redirect target.
internal sealed class ProviderHttp(HttpClient client, Uri root, AuthenticationHeaderValue? credentials = null, string? apiKey = null)
{
    internal const int MaxImageBytes = 16 * 1024 * 1024;
    private const int MaxDocumentBytes = 6 * 1024 * 1024;

    internal static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ConnectTimeout = TimeSpan.FromSeconds(7),
            PooledConnectionLifetime = TimeSpan.FromMinutes(3),
            ConnectCallback = ConnectAsync
        })
        { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TanaHub/0.1");
        return client;
    }

    internal static Uri ValidateAddress(string address, bool allowInsecureLan)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https")
            || url.Host.Length == 0 || url.Port <= 0 || url.UserInfo.Length != 0
            || address.Any(char.IsControl) || address.IndexOfAny(['\\', '@', '?', '#', '%']) >= 0
            || !address.IsNormalized() || address.Split('/').Any(s => s is "." or "..")
            || url.AbsolutePath.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '/' or '.'))
            || url.AbsolutePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new ReadingException("Use the server base URL, without a login, query or extension repository.");
        var literal = IPAddress.TryParse(url.IdnHost, out var ip) ? Normalize(ip) : null;
        if (literal != null && !Allowed(literal, true))
            throw new ReadingException("This server address is not supported.");
        var loopback = url.IdnHost == "localhost" || (literal != null && IPAddress.IsLoopback(literal));
        if (url.Scheme == "http" && !loopback)
        {
            if (literal == null || !Private(literal))
                throw new ReadingException("Use HTTPS, localhost or a private network IP address.");
            if (!allowInsecureLan)
                throw new ReadingException("Confirm the unencrypted local network connection first.");
        }
        return new Uri(url.AbsoluteUri.TrimEnd('/') + "/");
    }

    private static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    private static bool Private(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return b.Length == 4 ? b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168) : ip.IsIPv6UniqueLocal;
    }

    private static bool Allowed(IPAddress ip, bool explicitlyLocal)
    {
        if (IPAddress.IsLoopback(ip) || Private(ip)) return explicitlyLocal;
        var b = ip.GetAddressBytes();
        if (b.Length == 16) return (b[0] & 0xe0) == 0x20 && !ip.IsIPv6Teredo && !(b[0] == 0x20 && b[1] == 2);
        return b[0] is > 0 and < 224 && !(b[0] == 169 && b[1] == 254)
            && !(b[0] == 100 && b[1] is >= 64 and <= 127) && !(b[0] == 198 && b[1] is 18 or 19);
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var endpoint = context.DnsEndPoint;
        var local = endpoint.Host == "localhost";
        var literal = IPAddress.TryParse(endpoint.Host, out var ip);
        var candidates = literal ? [ip!] : await Dns.GetHostAddressesAsync(endpoint.Host, ct);
        // Connect to the checked addresses directly so a second lookup cannot
        // change the destination. TLS still verifies the original host.
        var addresses = candidates.Select(Normalize).Where(address =>
            local ? IPAddress.IsLoopback(address) : Allowed(address, literal)).ToArray();
        if (addresses.Length == 0)
            throw new HttpRequestException("Unsupported network destination.");
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, endpoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    internal static ProviderHttp ForServer(HttpClient client, ReadingServer server, string secret)
    {
        var address = ValidateAddress(server.Address, allowInsecureLan: true);
        if (server.Authentication == "None") return new ProviderHttp(client, address);
        if (string.IsNullOrEmpty(secret) || secret.Any(char.IsControl))
            throw new ReadingException("Reconnect this server to update its credentials.");
        return server.Authentication == "ApiKey"
            ? new ProviderHttp(client, address, apiKey: secret)
            : new ProviderHttp(client, address, new AuthenticationHeaderValue("Basic", secret));
    }

    internal static (string Authentication, string Secret) Credentials(string kind, string? username, string? password, string? apiKey)
    {
        if (!string.IsNullOrEmpty(apiKey))
        {
            if (kind != "Komga" || apiKey.Any(c => c is < '!' or > '~') || !string.IsNullOrEmpty(username) || !string.IsNullOrEmpty(password))
                throw new ReadingException("Enter a Komga API key or a username and password.");
            return ("ApiKey", apiKey);
        }
        if (string.IsNullOrEmpty(username) && string.IsNullOrEmpty(password)) return ("None", "");
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)
            || username.Contains(':') || username.Any(char.IsControl) || password.Any(char.IsControl))
            throw new ReadingException("Enter both a username and a password for Basic authentication.");
        return ("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}")));
    }

    public async Task<JsonElement> JsonAsync(string path, object? body, CancellationToken ct)
    {
        var content = await FetchAsync(path, body, image: false, ct);
        try { return JsonSerializer.Deserialize<JsonElement>(content); }
        catch (JsonException) { throw Incompatible(); }
    }

    public async Task<byte[]> ImageAsync(string path, CancellationToken ct)
    {
        var bytes = await FetchAsync(path, null, image: true, ct);
        PageImage.Validate(bytes);
        return bytes;
    }

    internal static ReadingException Incompatible() =>
        new("Unexpected response. Check the server type, base URL and supported API version.");

    private async Task<byte[]> FetchAsync(string path, object? body, bool image, CancellationToken ct)
    {
        var target = new Uri(root, path);
        if (!root.IsBaseOf(target) || target.Authority != root.Authority || target.Scheme != root.Scheme
            || target.UserInfo.Length != 0 || path.StartsWith('/'))
            throw Incompatible();
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, target);
        if (body != null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = credentials;
        if (apiKey != null) request.Headers.Add("X-API-Key", apiKey);
        request.Headers.Accept.ParseAdd(image ? "image/jpeg, image/png, image/webp" : "application/json");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(18));
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new ReadingException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Authentication failed. Check your credentials and the server's authentication mode.",
                    HttpStatusCode.Forbidden => "Access denied. Check your account and its permission to read pages.",
                    HttpStatusCode.NotFound when image => "This page is missing. Refresh the chapters and try again.",
                    HttpStatusCode.NotFound => "Not found. Check the server URL or refresh the source.",
                    HttpStatusCode.TooManyRequests => "The service is busy. Wait a little before trying again.",
                    >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest => "Redirect blocked. Enter the final server URL directly.",
                    _ => "The service could not complete the request. Try again later."
                });
            var limit = image ? MaxImageBytes : MaxDocumentBytes;
            if (response.Content.Headers.ContentLength > limit) throw TooLarge(image);
            using var data = new MemoryStream();
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[65536];
            while (await stream.ReadAsync(buffer, timeout.Token) is var length && length > 0)
            {
                if (data.Length + length > limit) throw TooLarge(image);
                data.Write(buffer, 0, length);
            }
            return data.ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReadingException("The server took too long to respond. Try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new ReadingException("Cannot reach the server. Check its address and certificate. For a local server, use localhost or its IP address.");
        }
    }

    private static ReadingException TooLarge(bool image) => new(image
        ? "This page is larger than 16 MB. Try a smaller edition."
        : "This response is too large. Narrow the search or choose a smaller edition.");
}
