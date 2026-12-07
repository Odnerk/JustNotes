using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using JustNotes.Models;

namespace JustNotes.Services;

public static partial class MarkdownService
{
    public static string RenderHtml(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "";

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder();
        var inCodeBlock = false;
        var inUl = false;
        var inOl = false;
        var inBlockquote = false;
        var checkboxIndex = 0;

        void CloseLists()
        {
            if (inUl) { sb.Append("</ul>"); inUl = false; }
            if (inOl) { sb.Append("</ol>"); inOl = false; }
        }

        void CloseBlockquote()
        {
            if (inBlockquote) { sb.Append("</blockquote>"); inBlockquote = false; }
        }

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();

            if (trimmed.StartsWith("```"))
            {
                CloseLists();
                CloseBlockquote();
                if (!inCodeBlock)
                {
                    inCodeBlock = true;
                    sb.Append("<pre><code>");
                }
                else
                {
                    inCodeBlock = false;
                    sb.Append("</code></pre>");
                }
                continue;
            }

            if (inCodeBlock)
            {
                sb.Append(WebUtility.HtmlEncode(rawLine)).Append('\n');
                continue;
            }

            if (string.IsNullOrWhiteSpace(rawLine))
            {
                CloseLists();
                CloseBlockquote();
                continue;
            }

            var headingMatch = HeadingRegex().Match(rawLine);
            if (headingMatch.Success)
            {
                CloseLists();
                CloseBlockquote();
                var level = headingMatch.Groups[1].Value.Length;
                var text = RenderInline(headingMatch.Groups[2].Value);
                sb.Append($"<h{level}>{text}</h{level}>");
                continue;
            }

            if (rawLine.StartsWith("> ") || rawLine == ">")
            {
                CloseLists();
                if (!inBlockquote)
                {
                    inBlockquote = true;
                    sb.Append("<blockquote>");
                }
                var quoteText = rawLine.Length > 1 ? rawLine[2..] : "";
                sb.Append($"<p>{RenderInline(quoteText)}</p>");
                continue;
            }

            CloseBlockquote();

            var taskMatch = TaskListRegex().Match(rawLine);
            if (taskMatch.Success)
            {
                if (inOl) { sb.Append("</ol>"); inOl = false; }
                if (!inUl) { sb.Append("<ul>"); inUl = true; }
                var isChecked = taskMatch.Groups[1].Value.Equals("x", StringComparison.OrdinalIgnoreCase);
                var checkedAttr = isChecked ? " checked" : "";
                var idx = checkboxIndex++;
                var itemText = RenderInline(taskMatch.Groups[2].Value);
                sb.Append($"<li><input type=\"checkbox\" data-checkbox-index=\"{idx}\"{checkedAttr} /><span>{itemText}</span></li>");
                continue;
            }

            var ulMatch = UnorderedListRegex().Match(rawLine);
            if (ulMatch.Success)
            {
                if (inOl) { sb.Append("</ol>"); inOl = false; }
                if (!inUl) { sb.Append("<ul>"); inUl = true; }
                sb.Append($"<li>{RenderInline(ulMatch.Groups[1].Value)}</li>");
                continue;
            }

            var olMatch = OrderedListRegex().Match(rawLine);
            if (olMatch.Success)
            {
                if (inUl) { sb.Append("</ul>"); inUl = false; }
                if (!inOl) { sb.Append("<ol>"); inOl = true; }
                sb.Append($"<li>{RenderInline(olMatch.Groups[1].Value)}</li>");
                continue;
            }

            CloseLists();
            sb.Append($"<p>{RenderInline(rawLine)}</p>");
        }

        if (inCodeBlock) sb.Append("</code></pre>");
        CloseLists();
        CloseBlockquote();

        return sb.ToString();
    }

    public static string ToggleChecklistItem(string markdown, int checkboxIndex)
    {
        var current = 0;
        return ChecklistToggleRegex().Replace(markdown, match =>
        {
            if (current == checkboxIndex)
            {
                current++;
                var nextState = match.Groups[2].Value.Equals("x", StringComparison.OrdinalIgnoreCase)
                    ? " "
                    : "x";
                return $"{match.Groups[1].Value}{nextState}{match.Groups[3].Value}";
            }
            current++;
            return match.Value;
        });
    }

    public static string ExtractSnippet(string markdown, int maxLength = 120)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "No additional text";

        var plain = CodeBlockRegex().Replace(markdown, " [code] ");
        plain = InlineCodeRegex().Replace(plain, "$1");
        plain = LinkRegex().Replace(plain, "$1");
        plain = HeadingPrefixRegex().Replace(plain, "");
        plain = TaskPrefixRegex().Replace(plain, "");
        plain = ListPrefixRegex().Replace(plain, "");
        plain = EmphasisCharsRegex().Replace(plain, "");
        plain = MultiSpaceRegex().Replace(plain, " ").Trim();

        if (string.IsNullOrEmpty(plain)) return "No additional text";
        return plain.Length <= maxLength
            ? plain
            : $"{plain[..maxLength].TrimEnd()}…";
    }

    public static TextStats GetTextStats(string markdown)
    {
        var trimmed = markdown.Trim();
        var words = string.IsNullOrEmpty(trimmed)
            ? 0
            : MultiSpaceRegex().Split(trimmed).Length;
        var characters = markdown.Length;
        var readingMinutes = words == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(words / 200.0));
        return new TextStats(words, characters, readingMinutes);
    }

    private static string RenderInline(string text)
    {
        var encoded = WebUtility.HtmlEncode(text);

        // Inline code first so formatting inside backticks is not processed
        var codeTokens = new List<string>();
        encoded = InlineCodeRegex().Replace(encoded, m =>
        {
            codeTokens.Add($"<code>{m.Groups[1].Value}</code>");
            return $"\u0000CODE{codeTokens.Count - 1}\u0000";
        });

        // Links
        encoded = LinkRegex().Replace(encoded, m =>
        {
            var label = m.Groups[1].Value;
            var url = WebUtility.HtmlDecode(m.Groups[2].Value).Trim();
            if (!IsSafeUrl(url)) return label;
            var safeHref = WebUtility.HtmlEncode(url);
            return $"<a href=\"{safeHref}\" target=\"_blank\" rel=\"noopener noreferrer\">{label}</a>";
        });

        encoded = BoldRegex().Replace(encoded, "<strong>$1</strong>");
        encoded = ItalicRegex().Replace(encoded, "<em>$1</em>");
        encoded = StrikeRegex().Replace(encoded, "<del>$1</del>");

        for (var i = 0; i < codeTokens.Count; i++)
        {
            encoded = encoded.Replace($"\u0000CODE{i}\u0000", codeTokens[i]);
        }

        return encoded;
    }

    private static bool IsSafeUrl(string url) =>
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith('#');

    [GeneratedRegex(@"^(#{1,6})\s+(.+)$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^\s*(?:[-*+]|\d+\.)\s+\[([ xX])\]\s*(.*)$")]
    private static partial Regex TaskListRegex();

    [GeneratedRegex(@"^\s*[-*+]\s+(.+)$")]
    private static partial Regex UnorderedListRegex();

    [GeneratedRegex(@"^\s*\d+\.\s+(.+)$")]
    private static partial Regex OrderedListRegex();

    [GeneratedRegex(@"^(\s*(?:[-*+]|\d+\.)\s+\[)([ xX])(\])", RegexOptions.Multiline)]
    private static partial Regex ChecklistToggleRegex();

    [GeneratedRegex(@"```[\s\S]*?```")]
    private static partial Regex CodeBlockRegex();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"^#{1,6}\s+", RegexOptions.Multiline)]
    private static partial Regex HeadingPrefixRegex();

    [GeneratedRegex(@"^\s*[-*+]\s+\[[ xX]\]\s+", RegexOptions.Multiline)]
    private static partial Regex TaskPrefixRegex();

    [GeneratedRegex(@"^\s*[-*+>]\s+", RegexOptions.Multiline)]
    private static partial Regex ListPrefixRegex();

    [GeneratedRegex(@"[*_~]+")]
    private static partial Regex EmphasisCharsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)")]
    private static partial Regex ItalicRegex();

    [GeneratedRegex(@"~~(.+?)~~")]
    private static partial Regex StrikeRegex();
}
