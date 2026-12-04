# C# and .NET client for live web search, with a Semantic Kernel plugin and drop-in Bing v7 and Google CSE routes

A .NET 8 client on `HttpClient` and System.Text.Json for [SpecStream](https://specstream.ai/search-api?src=gh-csharp), the live web data engine, and a [Semantic Kernel](https://github.com/microsoft/semantic-kernel) plugin that gives an agent live web search and page reading. One key answers SpecStream's own Search and Extract APIs and the drop-in routes that speak Bing Web Search v7, Google Custom Search, Tavily and Exa in their own request and reply shapes.

Microsoft retired the Bing Search APIs in August 2025, and Google ends the Custom Search JSON API on January 1, 2027. Point the request you already send at `https://api.specstream.ai` and it answers in the same shape.

| Method | Route on `https://api.specstream.ai` | Key goes | Reply you read |
|---|---|---|---|
| `WebSearchAsync` | `GET /v1/web-search` | `Authorization: Bearer` | `data.sources[]` |
| `ExtractAsync` | `POST /v1/extract` | `Authorization: Bearer` | `data.results[]`, page text as Markdown |
| `BingAsync` | `GET /v7.0/search` | `Ocp-Apim-Subscription-Key` | `webPages.value[]` |
| `GoogleCseAsync` | `GET /customsearch/v1` | `key=` in the address | `items[]` |
| `TavilyAsync` | `POST /tavily/search` | `Authorization: Bearer` | `results[]` |
| `ExaAsync` | `POST /exa/search` | `x-api-key` | `results[]` |

Every search runs on the fast tier: $1 per 1,000 searches, 937 ms median over 6,548 live calls in the 7 days to December 1, 2026. SpecStream is first on WideSearch and scores 99 on SimpleQA Verified.

## Run

```bash
git clone https://github.com/specstream/csharp-dotnet-specstream-search
cd csharp-dotnet-specstream-search
dotnet run --project samples/SpecStream.Cli -- check      # live, no key, nothing charged
```

```
API reachable: 70 drop-in APIs on 78 routes at https://api.specstream.ai/
  Google Custom Search JSON API    replaces https://www.googleapis.com
  Tavily                           replaces https://api.tavily.com
  Exa                              replaces https://api.exa.ai
  Bing Web Search API v7           replaces https://api.bing.microsoft.com/v7.0/search
  ready list:    204755 rows  /data/nonprofits/california
  Semantic Kernel plugin: web_search, read_page
```

Get a key under Agents & API at [specstream.ai/workspace](https://specstream.ai/workspace). A new account gets $2 of credit with no card, which is 2,000 fast searches.

```bash
export SPECSTREAM_API_KEY=your_key
dotnet run --project samples/SpecStream.Cli -- search "what changed in .NET 9"
dotnet run --project samples/SpecStream.Cli -- extract https://learn.microsoft.com/dotnet/core/whats-new/dotnet-9/overview
dotnet run --project samples/SpecStream.Cli -- bing "best crm for startups"
dotnet run --project samples/SpecStream.Cli -- cse "best crm for startups"
dotnet run --project samples/SpecStream.Cli -- plugin "Semantic Kernel agent framework release"
```

## In your code

Reference `src/SpecStream` (no dependency beyond .NET 8), or copy `SpecStreamClient.cs` into your project.

```csharp
var client = new SpecStreamClient(); // reads SPECSTREAM_API_KEY

foreach (var s in await client.WebSearchAsync("latest PostgreSQL release notes"))
    Console.WriteLine($"{s.Title} {s.Url}");

var pages = await client.ExtractAsync(["https://www.postgresql.org/docs/release/"]);
Console.WriteLine(pages[0].Text); // Markdown, also from PDFs and Office files
```

With `IHttpClientFactory` in ASP.NET Core:

```csharp
builder.Services.AddHttpClient<SpecStreamClient, SpecStreamClient>((http, sp) =>
    new SpecStreamClient(builder.Configuration["SpecStream:ApiKey"], http));
```

Every reply field is nullable, so a field a page leaves out reads as `null` and never throws. A reply outside 2xx throws `SpecStreamApiException` with `Status` and `Body` in that route's own error shape, so a Bing caller still reads `InvalidAuthorization`.

## Semantic Kernel

`src/SpecStream.SemanticKernel` adds `web_search` and `read_page` as kernel functions, built against Microsoft.SemanticKernel 1.82.0:

```csharp
var builder = Kernel.CreateBuilder();
builder.AddAzureOpenAIChatCompletion(deployment, endpoint, azureKey); // or any chat model
builder.Plugins.AddFromObject(new SpecStreamPlugin(new SpecStreamClient()), "specstream");
var kernel = builder.Build();

var settings = new PromptExecutionSettings { FunctionChoiceBehavior = FunctionChoiceBehavior.Auto() };
Console.WriteLine(await kernel.InvokePromptAsync("What did the Fed decide at its last meeting? Cite the page.", new(settings)));
```

This is the grounding an agent had from Bing before Microsoft retired it, on a route that is live.

## Moving Bing or Google CSE code you already have

```diff
- https://api.bing.microsoft.com/v7.0/search
+ https://api.specstream.ai/v7.0/search
- https://www.googleapis.com/customsearch/v1?key=GOOGLE_KEY&cx=CX&q=...
+ https://api.specstream.ai/customsearch/v1?key=SPECSTREAM_KEY&q=...
```

The `Ocp-Apim-Subscription-Key` header stays; only its value becomes your SpecStream key. `DialectsAsync()` lists all 70 APIs SpecStream answers, live, each with the address it replaces and a cURL line.

## Prices

| | Price |
|---|---|
| Free credit on sign-up | $2, which is 2,000 fast searches, no card |
| Fast search, every drop-in route | $1 per 1,000 |
| Extract API, page text as Markdown | $0.80 per 1,000 pages |
| [Monthly Pro Pass](https://specstream.ai/v1/billing/credit-plans/checkout?plan=starter) | $49 a month: 5,000 ready list rows a month and $49 of API credit |

## Links

* Search API: [specstream.ai/search-api](https://specstream.ai/search-api)
* Extract API: [specstream.ai/extract-api](https://specstream.ai/extract-api)
* Moving from Bing Web Search v7: [specstream.ai/migrate/bing-web-search-v7](https://specstream.ai/migrate/bing-web-search-v7)
* Moving from Google Custom Search: [specstream.ai/migrate/google-cse](https://specstream.ai/migrate/google-cse)
* Every drop-in API: [specstream.ai/migrate](https://specstream.ai/migrate)
* Prices: [specstream.ai/pricing](https://specstream.ai/pricing)

## Related data and plans

* Side by side: [SerpApi alternative](https://specstream.ai/alternatives/serpapi), [Exa alternative](https://specstream.ai/alternatives/exa), [Tavily alternative](https://specstream.ai/alternatives/tavily), [Firecrawl alternative](https://specstream.ai/alternatives/firecrawl)
* Open samples with DOIs: [SpecStream tools](https://zenodo.org/records/23904369) and [Open Web Authority 100K](https://zenodo.org/records/24798026)
* API reference, quickstarts and the MCP server: [specstream.ai/docs](https://specstream.ai/docs)
* Every request ready to run in Postman: [SpecStream API collection](https://www.postman.com/specstream-9463290/specstream/collection/b1o0cmn/specstream-api)
* Ready datasets searched in plain words: [dataset finder](https://specstream.ai/tools/dataset-finder)
* Current offers: [specstream.ai/deals](https://specstream.ai/deals)
* Monthly plans: Starter $49, Growth $199 and Scale $499, each fee paid back as API credit; Enterprise from $2,500 a month. Every new account starts with $2 of credit, no card: [specstream.ai/pricing](https://specstream.ai/pricing)

## License

MIT
