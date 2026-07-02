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

                // A collection whose member type composes a child (procedure → step) nests a third
                // heading level; ordinary collections stay two-level.
                var childType = BlockCatalog.ComposedChild(type);

                var members = new List<DocBlock>();
                foreach (var member in SplitOnHeading(section.Content, level: 3))
                {
                    if (childType is null)
                    {
                        var (mid, _, mattrs, mbody) = ParseLeading(member.Content);
                        members.Add(new DocBlock(type, mid, member.Heading, mattrs, mbody, []));
                    }
                    else
                    {
                        members.Add(ParseComposedMember(type, childType, member));
                    }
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

    /// <summary>
    /// Parse one member of a <em>composed</em> collection (e.g. a <c>procedure</c> within
    /// <c>## Procedures</c>): its own leading attrs + preamble body come from the text before the first
    /// sub-heading, and each following sub-heading (<c>#### N. …</c>) becomes a <paramref name="childType"/>
    /// sub-member (e.g. a <c>step</c>) whose enforced ordinal id is lifted out of the heading.
    /// </summary>
    private static DocBlock ParseComposedMember(string type, string childType, Section member)
    {
        var (mid, _, mattrs, mbody) = ParseLeading(Preamble(member.Content, level: 4));

        var subs = new List<DocBlock>();
        foreach (var sub in SplitOnHeading(member.Content, level: 4))
        {
            var (subId, subTitle) = SplitOrdinal(sub.Heading);
            var (_, _, sattrs, sbody) = ParseLeading(sub.Content);
            if (subId is not null) sattrs["id"] = subId;   // ordinal is in the heading, not a meta line
            subs.Add(new DocBlock(childType, null, subTitle, sattrs, sbody, []));
        }

        return new DocBlock(type, mid, member.Heading, mattrs, mbody, subs);
    }

    // ---- helpers ---------------------------------------------------------------------

    private readonly record struct Section(string Heading, string Content);

    /// <summary>The text of a member before its first sub-heading of <paramref name="level"/> — the
    /// member's own body, with its composed sub-members (which start at that level) excluded.</summary>
    private static string Preamble(string content, int level)
    {
        var prefix = new string('#', level) + " ";
        var deeper = new string('#', level + 1) + " ";
        var buf = new StringBuilder();
        foreach (var line in content.Split('\n'))
        {
            if (line.StartsWith(prefix) && !line.StartsWith(deeper)) break;
            buf.Append(line).Append('\n');
        }
        return buf.ToString();
    }

    /// <summary>Lift a leading ordinal id out of a step heading: "1. Locate the file" → ("1",
    /// "Locate the file"); "1.2.a Branch" → ("1.2.a", "Branch"). No ordinal → (null, whole heading).</summary>
    private static (string? id, string title) SplitOrdinal(string heading)
    {
        var m = StepOrdinal().Match(heading.Trim());
        return m.Success ? (m.Groups[1].Value, m.Groups[2].Value.Trim()) : (null, heading.Trim());
    }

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

    // A step heading's enforced ordinal: "N", "N.M", or "N.M.a" (catalog id pattern), then the
    // imperative. The ordinal's trailing dot ("1. Foo") is optional to tolerate "1.2 Foo".
    [GeneratedRegex(@"^(\d+(?:\.\d+)*(?:\.[a-z])?)\.?\s+(.+)$")]
    private static partial Regex StepOrdinal();
}
