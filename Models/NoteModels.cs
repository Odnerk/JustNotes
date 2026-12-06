namespace JustNotes.Models;

public enum ThemeMode
{
    Light,
    Dark
}

public enum EditorMode
{
    Write,
    Split,
    Preview
}

public enum SortBy
{
    UpdatedAt,
    CreatedAt,
    Title
}

public enum SidebarFilterType
{
    All,
    Pinned,
    Trash,
    Folder,
    Tag
}

public sealed record SidebarFilter(
    SidebarFilterType Type,
    string? FolderId = null,
    string? Tag = null
);

public sealed class UserAccount
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public long CreatedAt { get; set; }
}

public sealed class FolderItem
{
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#c26d4a";
    public long CreatedAt { get; set; }
}

public sealed class NoteItem
{
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public string? FolderId { get; set; }
    public List<string> Tags { get; set; } = [];
    public bool Pinned { get; set; }
    public bool Trashed { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }
}

public sealed class PersistedData
{
    public List<NoteItem> Notes { get; set; } = [];
    public List<FolderItem> Folders { get; set; } = [];
    public string? ActiveNoteId { get; set; }
    public ThemeMode Theme { get; set; } = ThemeMode.Light;
    public EditorMode EditorMode { get; set; } = EditorMode.Split;
    public SortBy SortBy { get; set; } = SortBy.UpdatedAt;
}

public sealed record TagCount(string Tag, int Count);

public sealed record TextStats(int Words, int Characters, int ReadingMinutes);

public sealed record UserSummary(string Id, string Email, string DisplayName);
