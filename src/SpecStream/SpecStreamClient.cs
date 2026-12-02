using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpecStream;

/// <summary>
/// Client for SpecStream, the live web data engine, on <see cref="HttpClient"/> and System.Text.Json.
/// One key answers SpecStream's own Search and Extract APIs and the drop-in routes that speak
/// Google Custom Search, Bing Web Search v7, Tavily and Exa in their own request and reply shapes.
/// <see cref="DialectsAsync"/> and <see cref="FindListsAsync"/> need no key and cost nothing.
/// </summary>
public sealed class SpecStreamClient
{
    public const string DefaultBaseUrl = "https://api.specstream.ai";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly HttpClient _http;
    private readonly string? _apiKey;

    /// <param name="apiKey">Created under Agents &amp; API at https://specstream.ai/workspace. Null reads SPECSTREAM_API_KEY.</param>
    /// <param name="http">Your own HttpClient, such as one from IHttpClientFactory. Its BaseAddress is set when empty.</param>
    public SpecStreamClient(string? apiKey = null, HttpClient? http = null)
    {
        _apiKey = string.IsNullOrEmpty(apiKey) ? Environment.GetEnvironmentVariable("SPECSTREAM_API_KEY") : apiKey;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        _http.BaseAddress ??= new Uri(DefaultBaseUrl);
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("csharp-dotnet-specstream-search/1.0");
    }

    public bool HasKey => !string.IsNullOrEmpty(_apiKey);

    public Uri? BaseAddress => _http.BaseAddress;

    /// <summary>GET /v1/web-search on the fast tier: $1 per 1,000 searches of up to <paramref name="num"/> results.</summary>
    public async Task<IReadOnlyList<Source>> WebSearchAsync(string q, int num = 10, CancellationToken ct = default)
    {
        var reply = await SendAsync<Envelope<SearchData>>(HttpMethod.Get, $"/v1/web-search?q={E(q)}&num={num}&speed=fast", Bearer(), null, ct);
        return reply.Data?.Sources ?? [];
    }

    /// <summary>POST /v1/extract: the main text of 1 to 20 pages as Markdown, $0.80 per 1,000 pages.</summary>
    public async Task<IReadOnlyList<Page>> ExtractAsync(IEnumerable<string> urls, CancellationToken ct = default)
    {
        var body = new { urls = urls.Take(20).ToArray(), format = "markdown" };
        var reply = await SendAsync<Envelope<ExtractData>>(HttpMethod.Post, "/v1/extract", Bearer(), body, ct);
        return reply.Data?.Results ?? [];
    }

    /// <summary>GET /customsearch/v1, the Google Custom Search JSON API shape, keyed by key= in the address.</summary>
    public async Task<GoogleCseReply> GoogleCseAsync(string q, int num = 10, CancellationToken ct = default)
        => await SendAsync<GoogleCseReply>(HttpMethod.Get, $"/customsearch/v1?key={E(Key())}&q={E(q)}&num={num}", null, null, ct);

    /// <summary>GET /v7.0/search, the Bing Web Search API v7 shape, keyed by Ocp-Apim-Subscription-Key.</summary>
    public async Task<BingReply> BingAsync(string q, int count = 10, CancellationToken ct = default)
        => await SendAsync<BingReply>(HttpMethod.Get, $"/v7.0/search?q={E(q)}&count={count}", ("Ocp-Apim-Subscription-Key", Key()), null, ct);

    /// <summary>POST /tavily/search, the Tavily shape, keyed by Authorization: Bearer.</summary>
    public async Task<TavilyReply> TavilyAsync(string q, int maxResults = 5, CancellationToken ct = default)
        => await SendAsync<TavilyReply>(HttpMethod.Post, "/tavily/search", Bearer(), new { query = q, max_results = maxResults }, ct);

    /// <summary>POST /exa/search, the Exa shape, keyed by x-api-key.</summary>
    public async Task<ExaReply> ExaAsync(string q, int numResults = 10, CancellationToken ct = default)
        => await SendAsync<ExaReply>(HttpMethod.Post, "/exa/search", ("x-api-key", Key()), new { query = q, numResults }, ct);

    /// <summary>Every drop-in route, live, each with the address it replaces and a cURL line. No key, nothing charged.</summary>
    public async Task<IReadOnlyList<Dialect>> DialectsAsync(CancellationToken ct = default)
    {
        var reply = await SendAsync<Envelope<DialectData>>(HttpMethod.Get, "/v1/search-dialects", null, null, ct);
        return reply.Data?.Dialects ?? [];
    }

    /// <summary>The ready data lists whose title matches q, largest first. No key, nothing charged.</summary>
    public async Task<IReadOnlyList<ReadyList>> FindListsAsync(string q, int limit = 10, CancellationToken ct = default)
    {
        var reply = await SendAsync<ListsReply>(HttpMethod.Get, $"/v1/data/lists/search?q={E(q)}&limit={limit}", null, null, ct);
        return reply.Lists ?? [];
    }

    private static string E(string v) => Uri.EscapeDataString(v);

    private string Key() => HasKey ? _apiKey! : throw new SpecStreamNoKeyException();

    private (string, string) Bearer() => ("Authorization", "Bearer " + Key());

    private async Task<T> SendAsync<T>(HttpMethod method, string path, (string Name, string Value)? header, object? body, CancellationToken ct)
        where T : new()
    {
        using var req = new HttpRequestMessage(method, path);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (header is { } h) req.Headers.TryAddWithoutValidation(h.Name, h.Value);
        if (body is not null) req.Content = JsonContent.Create(body);
        using var resp = await _http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new SpecStreamApiException((int)resp.StatusCode, text);
        return JsonSerializer.Deserialize<T>(text, Options) ?? new T();
    }
}

/// <summary>Any reply outside 2xx. <see cref="Body"/> holds the reply as the route sent it, in that route's own error shape.</summary>
public sealed class SpecStreamApiException(int status, string body)
    : Exception($"HTTP {status}: {(body.Length > 300 ? body[..300] : body)}")
{
    public int Status { get; } = status;
    public string Body { get; } = body;
}

/// <summary>A keyed call on a client with no key.</summary>
public sealed class SpecStreamNoKeyException()
    : InvalidOperationException("Set SPECSTREAM_API_KEY: create a key under Agents & API at https://specstream.ai/workspace");

// Every field is nullable: a reply may leave any of them out or send null, and none of that throws.
public sealed class Envelope<T> { public T? Data { get; set; } }
public sealed class SearchData { public List<Source>? Sources { get; set; } }
public sealed class Source
{
    public string? Title { get; set; }
    public string? Url { get; set; }
    public string? Snippet { get; set; }
    public string? Excerpt { get; set; }
    public string? Published { get; set; }
}
public sealed class ExtractData { public List<Page>? Results { get; set; } }
public sealed class Page
{
    public string? Url { get; set; }
    public string? Status { get; set; }
    public string? Title { get; set; }
    public string? Published { get; set; }
    public string? Text { get; set; }
}
public sealed class GoogleCseReply { public List<GoogleCseItem>? Items { get; set; } }
public sealed class GoogleCseItem
{
    public string? Title { get; set; }
    public string? Link { get; set; }
    public string? DisplayLink { get; set; }
    public string? Snippet { get; set; }
}
public sealed class BingReply { public BingWebPages? WebPages { get; set; } }
public sealed class BingWebPages
{
    public long? TotalEstimatedMatches { get; set; }
    public List<BingPage>? Value { get; set; }
}
public sealed class BingPage
{
    public string? Name { get; set; }
    public string? Url { get; set; }
    public string? Snippet { get; set; }
}
public sealed class TavilyReply
{
    public string? Query { get; set; }
    public List<TavilyResult>? Results { get; set; }
    [JsonPropertyName("response_time")] public double? ResponseTime { get; set; }
}
public sealed class TavilyResult
{
    public string? Title { get; set; }
    public string? Url { get; set; }
    public string? Content { get; set; }
    public double? Score { get; set; }
}
public sealed class ExaReply
{
    public string? RequestId { get; set; }
    public List<ExaResult>? Results { get; set; }
}
public sealed class ExaResult
{
    public string? Id { get; set; }
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? PublishedDate { get; set; }
    public string? Text { get; set; }
}
public sealed class DialectData { public List<Dialect>? Dialects { get; set; } }
public sealed class Dialect
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Kind { get; set; }
    public string? Replaces { get; set; }
    public string? Curl { get; set; }
}
public sealed class ListsReply { public List<ReadyList>? Lists { get; set; } }
public sealed class ReadyList
{
    public string? Page { get; set; }
    public string? Title { get; set; }
    public string? Family { get; set; }
    public long? Rows { get; set; }
    [JsonPropertyName("price_usd")] public decimal? PriceUsd { get; set; }
    [JsonPropertyName("feed_usd_month")] public decimal? FeedUsdMonth { get; set; }
}
