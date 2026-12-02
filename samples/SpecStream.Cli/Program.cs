// dotnet run --project samples/SpecStream.Cli -- check            live, no key, nothing charged
// dotnet run --project samples/SpecStream.Cli -- search <query>   and extract <url>, cse, bing, tavily, exa, plugin
using Microsoft.SemanticKernel;
using SpecStream;
using SpecStream.SemanticKernel;

if (args.Length == 0)
{
    Console.Error.WriteLine("usage: check | search <q> | extract <url>... | cse <q> | bing <q> | tavily <q> | exa <q> | plugin <q>");
    return 2;
}

var client = new SpecStreamClient();
var rest = string.Join(' ', args.Skip(1));
void Print(IEnumerable<(string? Title, string? Url)> items)
{
    var i = 0;
    foreach (var (title, url) in items) Console.WriteLine($"{++i}. {title}\n   {url}");
}

try
{
    switch (args[0])
    {
        case "check":
            var dialects = await client.DialectsAsync();
            Console.WriteLine($"API reachable: {dialects.Select(d => d.Name).Distinct().Count()} drop-in APIs on {dialects.Count} routes at {client.BaseAddress}");
            foreach (var d in dialects.Where(d => d.Id is "google" or "bing" or "tavily" or "exa"))
                Console.WriteLine($"  {d.Name,-32} replaces {d.Replaces}");
            foreach (var l in await client.FindListsAsync("nonprofits", 3))
                Console.WriteLine($"  ready list: {l.Rows,9} rows  {l.Page}");
            var kernel = Kernel.CreateBuilder().Build();
            var plugin = kernel.Plugins.AddFromObject(new SpecStreamPlugin(client), "specstream");
            Console.WriteLine($"  Semantic Kernel plugin: {string.Join(", ", plugin.Select(f => f.Name))}");
            if (!client.HasKey)
                Console.WriteLine("SPECSTREAM_API_KEY is not set: search, extract and the drop-in routes need it (Agents & API at https://specstream.ai/workspace)");
            break;
        case "search":
            Print((await client.WebSearchAsync(rest)).Select(s => (s.Title, s.Url)));
            break;
        case "extract":
            foreach (var p in await client.ExtractAsync(args.Skip(1)))
            {
                var text = p.Text ?? "";
                Console.WriteLine($"# {p.Title} ({p.Url}, {p.Status})\n{(text.Length > 1500 ? text[..1500] + "..." : text)}\n");
            }
            break;
        case "cse":
            Print(((await client.GoogleCseAsync(rest)).Items ?? []).Select(i => (i.Title, i.Link)));
            break;
        case "bing":
            Print(((await client.BingAsync(rest)).WebPages?.Value ?? []).Select(i => (i.Name, i.Url)));
            break;
        case "tavily":
            Print(((await client.TavilyAsync(rest)).Results ?? []).Select(i => (i.Title, i.Url)));
            break;
        case "exa":
            Print(((await client.ExaAsync(rest)).Results ?? []).Select(i => (i.Title, i.Url)));
            break;
        case "plugin":
            var k = Kernel.CreateBuilder().Build();
            k.Plugins.AddFromObject(new SpecStreamPlugin(client), "specstream");
            Console.WriteLine(await k.InvokeAsync("specstream", "web_search", new() { ["query"] = rest }));
            break;
        default:
            Console.Error.WriteLine($"unknown command: {args[0]}");
            return 2;
    }
}
catch (Exception e) when (e is SpecStreamApiException or SpecStreamNoKeyException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
catch (KernelException e) when (e.InnerException is SpecStreamApiException or SpecStreamNoKeyException)
{
    Console.Error.WriteLine(e.InnerException.Message);
    return 1;
}
return 0;
