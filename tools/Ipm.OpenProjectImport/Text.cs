using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Ipm.OpenProjectImport;

/// <summary>Turns OpenProject text and names into what IPM expects.</summary>
internal static partial class Text
{
    /// <summary>
    /// An IPM user name (<c>^[a-z][a-z0-9._-]{2,30}$</c>) from an OpenProject login: lower case, spaces become dots ("Abo Usama" → "abo.usama",
    /// which the IPM login also accepts typed the old way), anything else dropped. <paramref name="taken"/> keeps them unique.
    /// </summary>
    public static string UserName(string login, ISet<string> taken)
    {
        var lowered = string.Join('.', login.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var builder = new StringBuilder();
        foreach (var c in lowered)
        {
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_' or '-')
            {
                builder.Append(c);
            }
        }

        var name = builder.ToString().Trim('.', '_', '-');
        if (name.Length == 0 || name[0] is < 'a' or > 'z')
        {
            name = "u" + name;
        }

        if (name.Length < 3)
        {
            name = name.PadRight(3, '0');
        }

        name = name.Length > 31 ? name[..31] : name;
        var unique = name;
        for (var i = 2; !taken.Add(unique); i++)
        {
            var suffix = i.ToString(CultureInfo.InvariantCulture);
            unique = (name.Length + suffix.Length > 31 ? name[..(31 - suffix.Length)] : name) + suffix;
        }

        return unique;
    }

    /// <summary>A key such as <c>project_manager</c> from a field name ("Project Manager").</summary>
    public static string Key(string name, string fallback)
    {
        var builder = new StringBuilder();
        foreach (var c in name.Trim().ToLowerInvariant())
        {
            builder.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : '_');
        }

        var key = UnderscoreRuns().Replace(builder.ToString(), "_").Trim('_');
        if (key.Length < 2 || key[0] is < 'a' or > 'z')
        {
            key = fallback;
        }

        return key.Length > 31 ? key[..31].TrimEnd('_') : key;
    }

    /// <summary>
    /// The mentions of OpenProject (<c>&lt;mention data-id="12" data-type="user" …&gt;@Name&lt;/mention&gt;</c>) become IPM mentions
    /// (<c>@username</c>); the people mentioned are collected. A mention of someone not imported keeps its visible text.
    /// </summary>
    public static string Mentions(string text, IReadOnlyDictionary<long, (Guid Id, string UserName)> users, ISet<Guid> mentioned) =>
        MentionTag().Replace(text, m =>
        {
            var visible = m.Groups["text"].Value;
            if (m.Groups["type"].Value == "user" && long.TryParse(m.Groups["id"].Value, CultureInfo.InvariantCulture, out var id) && users.TryGetValue(id, out var user))
            {
                mentioned.Add(user.Id);
                return "@" + user.UserName;
            }

            return visible;
        });

    /// <summary>
    /// Links to OpenProject files (<c>/api/v3/attachments/123/content</c>, as images or links) would point nowhere in IPM: they become the
    /// name of the file, which is attached to the same work item or comment.
    /// </summary>
    public static string AttachmentLinks(string text, IReadOnlyDictionary<long, string> fileNames)
    {
        string Name(string id) =>
            long.TryParse(id, CultureInfo.InvariantCulture, out var key) && fileNames.TryGetValue(key, out var name) ? name : $"#{id}";

        var result = MarkdownAttachment().Replace(text, m => $"[مرفق: {Name(m.Groups["id"].Value)}]");
        result = ImgAttachment().Replace(result, m => $"[مرفق: {Name(m.Groups["id"].Value)}]");
        return BareAttachment().Replace(result, m => $"[مرفق: {Name(m.Groups["id"].Value)}]");
    }

    /// <summary>
    /// OpenProject keeps text as Markdown with HTML bits from its editor (<c>&amp;nbsp;</c>, <c>&amp;quot;</c>, <c>&lt;br&gt;</c>); IPM shows text as
    /// it is, so line breaks become new lines and entities their characters. The Markdown itself is kept.
    /// </summary>
    public static string Plain(string text)
    {
        var lines = LineBreakTag().Replace(text, "\n");
        return System.Net.WebUtility.HtmlDecode(lines).Replace('\u00A0', ' ');
    }

    public static string Clip(string text, int max) => text.Length <= max ? text : text[..max];

    [GeneratedRegex(@"<br\s*\/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTag();

    [GeneratedRegex("_+")]
    private static partial Regex UnderscoreRuns();

    [GeneratedRegex("""<mention\b[^>]*?data-id="(?<id>\d+)"[^>]*?data-type="(?<type>\w+)"[^>]*>(?<text>.*?)</mention>""", RegexOptions.Singleline)]
    private static partial Regex MentionTag();

    [GeneratedRegex(@"!?\[[^\]]*\]\((?:https?://[^)\s]*)?/api/v3/attachments/(?<id>\d+)/content[^)]*\)")]
    private static partial Regex MarkdownAttachment();

    [GeneratedRegex("""<img\b[^>]*?src="(?:https?://[^"]*)?/api/v3/attachments/(?<id>\d+)/content"[^>]*>""")]
    private static partial Regex ImgAttachment();

    [GeneratedRegex(@"(?:https?://\S*?)?/api/v3/attachments/(?<id>\d+)/content")]
    private static partial Regex BareAttachment();
}
