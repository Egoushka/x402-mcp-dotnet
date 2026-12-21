using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using X402.Mcp;

namespace X402.Mcp.SetupPack;

/// <summary>Free discovery tools and one paid slice-composition tool for the setup pack.</summary>
[McpServerToolType]
public sealed class SetupPackTools(SetupPackCatalog catalog)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "pack_list"), Description("Free: list the slices in the x402 MCP setup pack with their summaries and sources.")]
    public string PackList() => JsonSerializer.Serialize(new
    {
        pack = catalog.Id,
        catalog.Title,
        catalog.Version,
        canonical = catalog.CanonicalUrl,
        slices = catalog.Slices.Select(slice => new
        {
            slice.Id,
            slice.Title,
            slice.Summary,
            slice.Sources,
        }),
    }, JsonOptions);

    [McpServerTool(Name = "pack_search"), Description("Free: search the setup pack summaries and sources for a setup task or error.")]
    public string PackSearch(
        [Description("Setup task or error words, 1 to 12 words, 200 characters or fewer.")] string query)
    {
        var matches = catalog.Search(query);
        return JsonSerializer.Serialize(new
        {
            pack = catalog.Id,
            catalog.Version,
            query = query.Trim(),
            matches,
        }, JsonOptions);
    }

    [McpServerTool(Name = "pack_compose"), Description("Paid: return one complete setup slice from the x402 MCP setup pack with commands, checks, limits and citations.")]
    [PaidTool("1000", Description = "One complete, cited x402 MCP setup pack slice")]
    public string PackCompose(
        [Description("Slice id from pack_list, for example dotnet-server or agent-payment.")] string slice)
    {
        var selected = catalog.Compose(slice);
        return JsonSerializer.Serialize(new
        {
            pack = catalog.Id,
            catalog.Version,
            canonical = catalog.CanonicalUrl,
            slice = new
            {
                selected.Id,
                selected.Title,
                selected.Summary,
                selected.Body,
                selected.Sources,
            },
        }, JsonOptions);
    }
}
