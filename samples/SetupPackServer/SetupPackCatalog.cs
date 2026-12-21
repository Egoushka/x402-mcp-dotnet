using System.Text.RegularExpressions;

namespace X402.Mcp.SetupPack;

/// <summary>One section of the public setup pack.</summary>
public sealed record SetupPackSlice(
    string Id,
    string Title,
    string Summary,
    string Body,
    IReadOnlyList<string> Sources);

/// <summary>Bounded free-search result: summary and sources, not the paid body.</summary>
public sealed record SetupPackMatch(
    string Id,
    string Title,
    string Summary,
    string CanonicalUrl,
    IReadOnlyList<string> Sources);

/// <summary>Loads the canonical Markdown pack from <c>packs/x402-mcp-setup.md</c>.</summary>
public sealed partial class SetupPackCatalog
{
    public const string FileName = "x402-mcp-setup.md";

    private SetupPackCatalog(
        string id,
        string title,
        string version,
        string canonicalUrl,
        IReadOnlyList<SetupPackSlice> slices)
    {
        Id = id;
        Title = title;
        Version = version;
        CanonicalUrl = canonicalUrl;
        Slices = slices;
    }

    public string Id { get; }
    public string Title { get; }
    public string Version { get; }
    public string CanonicalUrl { get; }
    public IReadOnlyList<SetupPackSlice> Slices { get; }

    public static SetupPackCatalog Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Setup pack Markdown was not found: {path}", path);
        }

        var lines = File.ReadAllLines(path);
        var title = string.Empty;
        var version = string.Empty;
        var canonical = string.Empty;
        var slices = new List<SetupPackSlice>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;

        while (index < lines.Length && SliceHeading().IsMatch(lines[index]) is false)
        {
            var line = lines[index++].Trim();
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                title = line[2..].Trim();
            }
            else if (line.StartsWith("Version:", StringComparison.OrdinalIgnoreCase))
            {
                version = line["Version:".Length..].Trim();
            }
            else if (line.StartsWith("Canonical:", StringComparison.OrdinalIgnoreCase))
            {
                canonical = line["Canonical:".Length..].Trim();
            }
        }

        while (index < lines.Length)
        {
            var heading = lines[index++].Trim();
            var match = SliceHeading().Match(heading);
            if (!match.Success)
            {
                throw new FormatException($"Unexpected content before a slice heading: '{heading}'.");
            }

            var id = match.Groups[1].Value;
            var sliceTitle = match.Groups[2].Value.Trim();
            if (!seenIds.Add(id))
            {
                throw new FormatException($"Duplicate setup pack slice '{id}'.");
            }

            var summary = string.Empty;
            var sources = new List<string>();
            var body = new List<string>();
            var inSources = false;
            var inBody = false;

            while (index < lines.Length && !SliceHeading().IsMatch(lines[index].Trim()))
            {
                var raw = lines[index++];
                var line = raw.Trim();

                if (!inBody && line.StartsWith("Summary:", StringComparison.OrdinalIgnoreCase))
                {
                    summary = line["Summary:".Length..].Trim();
                    continue;
                }

                if (!inBody && line.Equals("Sources:", StringComparison.OrdinalIgnoreCase))
                {
                    inSources = true;
                    continue;
                }

                if (!inBody && line.Equals("### Body", StringComparison.OrdinalIgnoreCase))
                {
                    inBody = true;
                    continue;
                }

                if (!inBody && inSources && line.StartsWith("- ", StringComparison.Ordinal))
                {
                    sources.Add(line[2..].Trim());
                    continue;
                }

                if (!inBody && line.Length == 0)
                {
                    inSources = false;
                    continue;
                }

                if (inBody)
                {
                    body.Add(raw);
                }
            }

            var bodyText = string.Join("\n", body).Trim();
            if (string.IsNullOrWhiteSpace(summary) || string.IsNullOrWhiteSpace(bodyText))
            {
                throw new FormatException($"Slice '{id}' needs a Summary and a Body.");
            }

            slices.Add(new SetupPackSlice(id, sliceTitle, summary, bodyText, sources));
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(canonical))
        {
            throw new FormatException("The pack needs a title, Version and Canonical line.");
        }

        if (!Uri.TryCreate(canonical, UriKind.Absolute, out var canonicalUri) || canonicalUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new FormatException("The pack Canonical line must be an https URL.");
        }

        if (slices.Count == 0)
        {
            throw new FormatException("The pack needs at least one slice.");
        }

        foreach (var slice in slices)
        {
            if (slice.Sources.Count == 0 || slice.Sources.Any(source => !Uri.TryCreate(source, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new FormatException($"Slice '{slice.Id}' needs https source URLs.");
            }
        }

        var idSlug = Path.GetFileNameWithoutExtension(path);
        return new SetupPackCatalog(idSlug, title, version, canonical, slices);
    }

    public SetupPackSlice Compose(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var slice = Slices.FirstOrDefault(s => string.Equals(s.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
        return slice ?? throw new ArgumentException($"Unknown pack slice '{id}'. Call pack_list for valid ids.", nameof(id));
    }

    public IReadOnlyList<SetupPackMatch> Search(string query, int limit = 5) // derive: default top-5 free search results, capped at 10
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        query = query.Trim();
        if (query.Length > 200)
        {
            throw new ArgumentException("Query must be 200 characters or fewer.", nameof(query));
        }

        limit = Math.Clamp(limit, 1, 10);
        var tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0 || tokens.Length > 12)
        {
            throw new ArgumentException("Query must contain between 1 and 12 words.", nameof(query));
        }

        return Slices
            .Where(slice =>
            {
                var haystack = $"{slice.Id}\n{slice.Title}\n{slice.Summary}\n{slice.Body}";
                return tokens.All(token => haystack.Contains(token, StringComparison.OrdinalIgnoreCase));
            })
            .Take(limit)
            .Select(slice => new SetupPackMatch(slice.Id, slice.Title, slice.Summary, CanonicalUrl, slice.Sources))
            .ToList();
    }

    [GeneratedRegex(@"^##\s+([a-z0-9-]+)\s+-\s+(.+)$")]
    private static partial Regex SliceHeading();
}
