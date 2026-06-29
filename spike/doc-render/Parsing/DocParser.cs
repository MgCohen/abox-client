using System.Text;
using System.Text.RegularExpressions;
using DocRender.Catalog;

namespace DocRender.Parsing;

/// <summary>
/// Parses one document instance (the markdown shape the engine emits) into a <see cref="DocInstance"/>.
/// The only runtime "understanding" of a document: front matter, then each <c>##</c> block (and its
/// <c>###</c> members for collections), with the <c>&lt;!-- id --&gt;</c> handle, <c>key: value</c> attr
/// lines, and markdown body. The generated <c>&lt;!-- INDEX --&gt;</c> outline is skipped.
/// </summary>
public static partial class DocParser
{
    public static DocInstance Parse(string markdown)
    {
        var text = markdown.Replace("\r\n", "\n");
        var (frontMatter, afterFront) = ExtractFrontMatter(text);
        var body = StripIndex(afterFront);

        var docType = frontMatter.TryGetValue("docType", out var dt) ? dt : "unknown";
        var blocks = ParseBlocks(body);
        return new DocInstance(frontMatter, docType, blocks);
    }

    // ---- front matter ----------------------------------------------------------------

    private static (Dictionary<string, string>, string) ExtractFrontMatter(string text)
    {
        var fm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!text.StartsWith("---\n"))
            return (fm, text);

        var end = text.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (end < 0)
            return (fm, text);

        foreach (var line in text[4..end].Split('\n'))
            TryAddKeyValue(line, fm);

        // Resume after the closing fence's line.
        var rest = text[(end + 4)..];
        var nl = rest.IndexOf('\n');
        return (fm, nl < 0 ? "" : rest[(nl + 1)..]);
    }

    private static string StripIndex(string text)
    {
        var start = text.IndexOf("<!-- INDEX:START", StringComparison.Ordinal);
        if (start < 0) return text;
        var end = text.IndexOf("INDEX:END", start, StringComparison.Ordinal);
        if (end < 0) return text;
        var endLine = text.IndexOf('\n', end);
        return text[..start] + (endLine < 0 ? "" : text[(endLine + 1)..]);
    }

    // ---- block walk ------------------------------------------------------------------

    private static List<DocBlock> ParseBlocks(string body)
    {
        var blocks = new List<DocBlock>();
        // Sections split on top-level "## " headers (not "### ").
        foreach (var section in SplitOnHeading(body, level: 2))
        {
            var resolution = BlockCatalog.Resolve(section.Heading);
            var type = resolution?.Type ?? UnknownType(section.Heading);
            var isCollection = resolution?.IsCollection ?? false;

            if (isCollection)
            {
                // The collection header carries no body, but may carry a meta comment (id + group)
                // on the line right after "## Heading", before its first "### " member.
                var (cid, cgroup, _, _) = ParseLeading(section.Content);

                var members = new List<DocBlock>();
                foreach (var member in SplitOnHeading(section.Content, level: 3))
                {
                    var (mid, _, mattrs, mbody) = ParseLeading(member.Content);
                    members.Add(new DocBlock(type, mid, member.Heading, mattrs, mbody, []));
                }
                blocks.Add(new DocBlock(type, cid, section.Heading, EmptyAttrs, "", members) { Group = cgroup });
            }
            else
            {
                var (id, group, attrs, mdBody) = ParseLeading(section.Content);
                blocks.Add(new DocBlock(type, id, section.Heading, attrs, mdBody, []) { Group = group });
            }
        }
        return blocks;
    }

    /// <summary>
    /// From a block's content (everything after its heading), pull the optional meta comment
    /// (<c>&lt;!-- id: N, group: Label --&gt;</c> — comma-separated <c>key: value</c> pairs; <c>id</c>
    /// and <c>group</c> are lifted out, any others fold into attrs), the run of <c>key: value</c> attr
    /// lines that immediately follow, then the rest is markdown body.
    /// </summary>
    private static (int? id, string? group, Dictionary<string, string> attrs, string body) ParseLeading(string content)
    {
        var lines = content.Split('\n');
        var attrs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int? id = null;
        string? group = null;
        var i = 0;

        // Skip blank lines right after the heading.
        while (i < lines.Length && lines[i].Trim().Length == 0) i++;

        // Optional meta comment: <!-- key: value, key: value -->.
        if (i < lines.Length)
        {
            var m = MetaComment().Match(lines[i]);
            if (m.Success)
            {
                foreach (var pair in m.Groups[1].Value.Split(','))
                {
                    var kv = pair.Split(':', 2);
                    if (kv.Length != 2) continue;
                    var key = kv[0].Trim();
                    var val = kv[1].Trim();
                    if (key.Equals("id", StringComparison.OrdinalIgnoreCase) && int.TryParse(val, out var n)) id = n;
                    else if (key.Equals("group", StringComparison.OrdinalIgnoreCase)) group = val;
                    else if (key.Length > 0) attrs[key] = val;
                }
                i++;
            }
        }

        // Contiguous attr lines (key: value), until a blank line or first prose/markdown line.
        while (i < lines.Length)
        {
            var line = lines[i];
            if (line.Trim().Length == 0) break;          // blank ends the attr window
            if (!TryAddKeyValue(line, attrs)) break;      // first non-attr line is body
            i++;
        }

        var body = string.Join('\n', lines[i..]).Trim('\n');
        return (id, group, attrs, body);
    }

    // ---- helpers ---------------------------------------------------------------------

    private readonly record struct Section(string Heading, string Content);

    /// <summary>Split text into sections at exactly <paramref name="level"/> "#" headings.</summary>
    private static List<Section> SplitOnHeading(string text, int level)
    {
        var prefix = new string('#', level) + " ";
        var deeper = new string('#', level + 1) + " ";
        var sections = new List<Section>();
        string? heading = null;
        var buf = new StringBuilder();

        void Flush()
        {
            if (heading is not null) sections.Add(new Section(heading, buf.ToString()));
            buf.Clear();
        }

        foreach (var line in text.Split('\n'))
        {
            // A heading of exactly this level starts a new section; deeper headings stay in content.
            if (line.StartsWith(prefix) && !line.StartsWith(deeper))
            {
                Flush();
                heading = line[prefix.Length..].Trim();
            }
            else if (heading is not null)
            {
                buf.Append(line).Append('\n');
            }
        }
        Flush();
        return sections;
    }

    private static bool TryAddKeyValue(string line, Dictionary<string, string> into)
    {
        var m = KeyValue().Match(line);
        if (!m.Success) return false;
        into[m.Groups[1].Value] = m.Groups[2].Value.Trim();
        return true;
    }

    private static string UnknownType(string heading) =>
        "unknown:" + heading.Trim().ToLowerInvariant();

    private static readonly Dictionary<string, string> EmptyAttrs =
        new(StringComparer.OrdinalIgnoreCase);

    // Whole inner content of a single-line HTML comment, e.g. "id: 3, group: Overview".
    [GeneratedRegex(@"^<!--\s*(.+?)\s*-->\s*$")]
    private static partial Regex MetaComment();

    // A leading "key: value": key is a bare identifier (letters/digits/-/_), then a colon-space.
    [GeneratedRegex(@"^([A-Za-z][\w-]*):\s+(.+)$")]
    private static partial Regex KeyValue();
}
