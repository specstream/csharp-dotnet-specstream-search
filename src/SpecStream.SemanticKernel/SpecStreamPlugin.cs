using System.ComponentModel;
using System.Text;
using Microsoft.SemanticKernel;

namespace SpecStream.SemanticKernel;

/// <summary>
/// Live web search and page reading for a Semantic Kernel agent:
/// <c>kernel.Plugins.AddFromObject(new SpecStreamPlugin(new SpecStreamClient()), "specstream");</c>
/// </summary>
public sealed class SpecStreamPlugin(SpecStreamClient client)
{
    [KernelFunction("web_search")]
    [Description("Searches the live web and returns ranked results with title, URL and snippet. Use it for anything current or outside your training data.")]
    public async Task<string> WebSearchAsync(
        [Description("What to search for, in plain words")] string query,
        [Description("How many results, 1 to 20")] int count = 8,
        CancellationToken ct = default)
    {
        var sources = await client.WebSearchAsync(query, Math.Clamp(count, 1, 20), ct);
        var sb = new StringBuilder();
        var n = 0;
        foreach (var s in sources)
            sb.Append(++n).Append(". ").Append(s.Title).Append('\n').Append(s.Url).Append('\n').Append(s.Snippet).Append("\n\n");
        return n == 0 ? "No results." : sb.ToString();
    }

    [KernelFunction("read_page")]
    [Description("Reads one web page, PDF or Office file and returns its main text as Markdown.")]
    public async Task<string> ReadPageAsync(
        [Description("The full https address of the page")] string url,
        [Description("The most characters to return")] int maxChars = 12000,
        CancellationToken ct = default)
    {
        var pages = await client.ExtractAsync([url], ct);
        var page = pages.FirstOrDefault();
        var text = page?.Text ?? "";
        if (text.Length > maxChars) text = text[..maxChars];
        return page is null ? "The page could not be read." : $"# {page.Title}\n{page.Url}\n\n{text}";
    }
}
