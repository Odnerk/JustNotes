using System.Text.RegularExpressions;
using JustNotes.Models;

namespace JustNotes.Services;

public static partial class NoteHelpers
{
    public static readonly string[] FolderColors =
    [
        "#c26d4a",
        "#4f7cac",
        "#6b8e6b",
        "#8c6bb1",
        "#c48f3d",
        "#4f8c8a"
    ];

    public static List<NoteItem> FilterNotes(
        IEnumerable<NoteItem> notes,
        SidebarFilter filter,
        string? query = null)
    {
        var normalized = (query ?? "").Trim().ToLowerInvariant();

        return notes.Where(note =>
        {
            if (filter.Type == SidebarFilterType.Trash)
            {
                if (!note.Trashed) return false;
            }
            else
            {
                if (note.Trashed) return false;
                if (filter.Type == SidebarFilterType.Pinned && !note.Pinned) return false;
                if (filter.Type == SidebarFilterType.Folder && note.FolderId != filter.FolderId) return false;
                if (filter.Type == SidebarFilterType.Tag &&
                    (filter.Tag is null || !note.Tags.Contains(filter.Tag)))
                {
                    return false;
                }
            }

            if (string.IsNullOrEmpty(normalized)) return true;

            var inTitle = note.Title.Contains(normalized, StringComparison.OrdinalIgnoreCase);
            var inContent = note.Content.Contains(normalized, StringComparison.OrdinalIgnoreCase);
            var inTags = note.Tags.Any(t => t.Contains(normalized, StringComparison.OrdinalIgnoreCase));
            return inTitle || inContent || inTags;
        }).ToList();
    }

    public static List<NoteItem> SortNotes(
        IEnumerable<NoteItem> notes,
        SortBy sortBy,
        bool keepPinnedFirst = true)
    {
        var list = notes.ToList();
        list.Sort((a, b) =>
        {
            if (keepPinnedFirst && a.Pinned != b.Pinned)
            {
                return a.Pinned ? -1 : 1;
            }

            return sortBy switch
            {
                SortBy.Title => string.Compare(
                    string.IsNullOrWhiteSpace(a.Title) ? "Untitled" : a.Title,
                    string.IsNullOrWhiteSpace(b.Title) ? "Untitled" : b.Title,
                    StringComparison.OrdinalIgnoreCase),
                SortBy.CreatedAt => b.CreatedAt.CompareTo(a.CreatedAt),
                _ => b.UpdatedAt.CompareTo(a.UpdatedAt)
            };
        });
        return list;
    }

    public static List<TagCount> GetTagCounts(IEnumerable<NoteItem> notes)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var note in notes)
        {
            if (note.Trashed) continue;
            foreach (var tag in note.Tags)
            {
                counts[tag] = counts.TryGetValue(tag, out var current) ? current + 1 : 1;
            }
        }

        return counts
            .Select(kvp => new TagCount(kvp.Key, kvp.Value))
            .OrderByDescending(tc => tc.Count)
            .ThenBy(tc => tc.Tag, StringComparer.Ordinal)
            .ToList();
    }

    public static string NormalizeTag(string raw)
    {
        var trimmed = raw.Trim().TrimStart('#').ToLowerInvariant();
        var hyphenated = WhitespaceRegex().Replace(trimmed, "-");
        return InvalidTagCharRegex().Replace(hyphenated, "");
    }

    public static string FormatRelativeTime(long timestampMs, long? nowMs = null)
    {
        var currentMs = nowMs ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var diffSeconds = Math.Max(0, (currentMs - timestampMs) / 1000);
        if (diffSeconds < 45) return "Just now";
        var diffMinutes = diffSeconds / 60;
        if (diffMinutes < 60) return $"{diffMinutes}m ago";
        var diffHours = diffMinutes / 60;
        if (diffHours < 24) return $"{diffHours}h ago";
        var diffDays = diffHours / 24;
        if (diffDays == 1) return "Yesterday";
        if (diffDays < 7) return $"{diffDays}d ago";

        var dt = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs).ToLocalTime();
        var nowDt = DateTimeOffset.FromUnixTimeMilliseconds(currentMs).ToLocalTime();
        return dt.Year != nowDt.Year
            ? dt.ToString("MMM d, yyyy")
            : dt.ToString("MMM d");
    }

    public static string CreateId(string prefix = "id") =>
        $"{prefix}_{Guid.NewGuid().ToString("N")[..8]}";

    public static PersistedData GetSeedData(long? nowMs = null)
    {
        var now = nowMs ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        const long hour = 3_600_000;
        const long day = 86_400_000;

        var folders = new List<FolderItem>
        {
            new() { Id = "fld_personal", Name = "Personal", Color = "#c26d4a", CreatedAt = now - day * 5 },
            new() { Id = "fld_work", Name = "Work", Color = "#4f7cac", CreatedAt = now - day * 4 },
            new() { Id = "fld_ideas", Name = "Ideas", Color = "#6b8e6b", CreatedAt = now - day * 3 }
        };

        var notes = new List<NoteItem>
        {
            new()
            {
                Id = "note_welcome",
                Title = "Welcome to JustNotes",
                Content = """
                    A calm, local-first space for your thoughts, drafts, and daily checklists.

                    ## What you can do here
                    - **Write in Markdown** with live **Split** or **Preview** modes
                    - **Organize** with folders, `#tags`, and pinned notes
                    - **Search instantly** with `Ctrl + K` (or `⌘ + K`)
                    - **Export anytime** as `.md` files or a full JSON backup

                    ### Try checking off a task
                    - [x] Open JustNotes for the first time
                    - [ ] Write your first note or daily plan
                    - [ ] Try switching between Light and Dark themes

                    > "The palest ink is better than the best memory." — Chinese Proverb
                    """,
                FolderId = "fld_personal",
                Tags = ["welcome", "guide"],
                Pinned = true,
                Trashed = false,
                CreatedAt = now - hour * 12,
                UpdatedAt = now - 60_000 * 18
            },
            new()
            {
                Id = "note_weekly",
                Title = "Weekly Focus & Priorities",
                Content = """
                    ## Top 3 Outcomes
                    1. Finalize Q2 roadmap review slides
                    2. Ship onboarding polish & keyboard shortcuts
                    3. Schedule 1:1s with design and engineering

                    ### Meeting Notes
                    - Keep scope tight for Friday's release
                    - Follow up on accessibility contrast audit

                    ```csharp
                    // Quick reminder: focus on high-leverage work
                    var priorities = new[] { "clarity", "speed", "craft" };
                    ```
                    """,
                FolderId = "fld_work",
                Tags = ["planning", "weekly"],
                Pinned = false,
                Trashed = false,
                CreatedAt = now - day * 2,
                UpdatedAt = now - hour * 3
            },
            new()
            {
                Id = "note_reading",
                Title = "Reading List & Quotes",
                Content = """
                    Books and essays to revisit this month:

                    - **The Timeless Way of Building** — Christopher Alexander
                    - **The Design of Everyday Things** — Don Norman
                    - **How to Take Smart Notes** — Sönke Ahrens

                    ### Favorite Excerpt
                    > Simplicity is about subtracting the obvious and adding the meaningful.
                    """,
                FolderId = "fld_ideas",
                Tags = ["books", "design"],
                Pinned = false,
                Trashed = false,
                CreatedAt = now - day * 4,
                UpdatedAt = now - day
            }
        };

        return new PersistedData
        {
            Notes = notes,
            Folders = folders,
            ActiveNoteId = notes[0].Id,
            Theme = ThemeMode.Light,
            EditorMode = EditorMode.Split,
            SortBy = SortBy.UpdatedAt
        };
    }

    private static readonly Lazy<Dictionary<string, NoteItem>> SeedNotesById = new(() =>
        GetSeedData(0).Notes.ToDictionary(n => n.Id, StringComparer.Ordinal));

    private static readonly HashSet<string> SampleFolderIds = new(StringComparer.Ordinal)
    {
        "fld_personal",
        "fld_work",
        "fld_ideas"
    };

    public static bool IsUntouchedSampleNote(NoteItem note)
    {
        if (!SeedNotesById.Value.TryGetValue(note.Id, out var sample))
        {
            return false;
        }

        return string.Equals(note.Title, sample.Title, StringComparison.Ordinal) &&
               string.Equals(note.Content, sample.Content, StringComparison.Ordinal);
    }

    public static bool IsSampleFolder(FolderItem folder) =>
        SampleFolderIds.Contains(folder.Id);

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[^a-z0-9-_]")]
    private static partial Regex InvalidTagCharRegex();
}
