using JustNotes.Data;
using JustNotes.Models;
using Microsoft.EntityFrameworkCore;

namespace JustNotes.Services;

public sealed record NoteUpsertDto(
    string? Title,
    string? Content,
    string? FolderId,
    List<string>? Tags,
    bool? Pinned,
    bool? Trashed
);

public sealed record FolderCreateDto(string Name, string? Color = null);

public sealed record BackupPayloadDto(
    List<NoteItem> Notes,
    List<FolderItem> Folders,
    string? ExportedAt = null
);

public sealed class NotesRepository(IDbContextFactory<JustNotesDbContext> dbFactory)
{
    public async Task<List<NoteItem>> GetAllNotesAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Notes
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .ToListAsync(ct);
    }

    public async Task<List<NoteItem>> QueryNotesAsync(
        string userId,
        SidebarFilter filter,
        string? query = null,
        SortBy sortBy = SortBy.UpdatedAt,
        CancellationToken ct = default)
    {
        var all = await GetAllNotesAsync(userId, ct);
        var filtered = NoteHelpers.FilterNotes(all, filter, query);
        return NoteHelpers.SortNotes(filtered, sortBy, filter.Type != SidebarFilterType.Trash);
    }

    public async Task<NoteItem?> GetNoteByIdAsync(string userId, string id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Notes
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct);
    }

    public async Task<NoteItem> CreateNoteAsync(string userId, NoteUpsertDto? dto = null, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var note = new NoteItem
        {
            Id = NoteHelpers.CreateId("note"),
            UserId = userId,
            Title = dto?.Title ?? "",
            Content = dto?.Content ?? "",
            FolderId = string.IsNullOrWhiteSpace(dto?.FolderId) ? null : dto.FolderId,
            Tags = dto?.Tags?.Select(NoteHelpers.NormalizeTag).Where(t => t.Length > 0).Distinct().ToList() ?? [],
            Pinned = dto?.Pinned ?? false,
            Trashed = dto?.Trashed ?? false,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);
        return note;
    }

    public async Task<NoteItem?> UpdateNoteAsync(string userId, string id, NoteUpsertDto dto, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.Notes.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct);
        if (existing is null) return null;

        if (dto.Title is not null) existing.Title = dto.Title;
        if (dto.Content is not null) existing.Content = dto.Content;
        if (dto.FolderId is not null)
        {
            existing.FolderId = string.IsNullOrWhiteSpace(dto.FolderId) ? null : dto.FolderId;
        }
        if (dto.Tags is not null)
        {
            existing.Tags = dto.Tags
                .Select(NoteHelpers.NormalizeTag)
                .Where(t => t.Length > 0)
                .Distinct()
                .ToList();
        }
        if (dto.Pinned.HasValue) existing.Pinned = dto.Pinned.Value;
        if (dto.Trashed.HasValue)
        {
            existing.Trashed = dto.Trashed.Value;
            if (existing.Trashed) existing.Pinned = false;
        }

        existing.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task SaveNoteEntityAsync(string userId, NoteItem note, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.Notes.FirstOrDefaultAsync(n => n.Id == note.Id && n.UserId == userId, ct);
        if (existing is null)
        {
            note.UserId = userId;
            db.Notes.Add(note);
        }
        else
        {
            existing.Title = note.Title;
            existing.Content = note.Content;
            existing.FolderId = note.FolderId;
            existing.Tags = [.. note.Tags];
            existing.Pinned = note.Pinned;
            existing.Trashed = note.Trashed;
            existing.UpdatedAt = note.UpdatedAt;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> TrashNoteAsync(string userId, string id, CancellationToken ct = default)
    {
        var updated = await UpdateNoteAsync(userId, id, new NoteUpsertDto(null, null, null, null, false, true), ct);
        return updated is not null;
    }

    public async Task<bool> RestoreNoteAsync(string userId, string id, CancellationToken ct = default)
    {
        var updated = await UpdateNoteAsync(userId, id, new NoteUpsertDto(null, null, null, null, null, false), ct);
        return updated is not null;
    }

    public async Task<bool> DeleteNoteForeverAsync(string userId, string id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var deleted = await db.Notes.Where(n => n.Id == id && n.UserId == userId).ExecuteDeleteAsync(ct);
        return deleted > 0;
    }

    public async Task<int> EmptyTrashAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Notes.Where(n => n.UserId == userId && n.Trashed).ExecuteDeleteAsync(ct);
    }

    public async Task<List<FolderItem>> GetAllFoldersAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Folders
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderBy(f => f.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<FolderItem> CreateFolderAsync(string userId, string name, string? color = null, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var count = await db.Folders.CountAsync(f => f.UserId == userId, ct);
        var folder = new FolderItem
        {
            Id = NoteHelpers.CreateId("fld"),
            UserId = userId,
            Name = name.Trim(),
            Color = string.IsNullOrWhiteSpace(color)
                ? NoteHelpers.FolderColors[count % NoteHelpers.FolderColors.Length]
                : color,
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        db.Folders.Add(folder);
        await db.SaveChangesAsync(ct);
        return folder;
    }

    public async Task<bool> DeleteFolderAsync(string userId, string id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Notes
            .Where(n => n.UserId == userId && n.FolderId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.FolderId, (string?)null), ct);
        var deleted = await db.Folders.Where(f => f.Id == id && f.UserId == userId).ExecuteDeleteAsync(ct);
        return deleted > 0;
    }

    public async Task<BackupPayloadDto> ExportAllAsync(string userId, CancellationToken ct = default)
    {
        var notes = await GetAllNotesAsync(userId, ct);
        var folders = await GetAllFoldersAsync(userId, ct);
        return new BackupPayloadDto(notes, folders, DateTime.UtcNow.ToString("O"));
    }

    public async Task ImportAllAsync(string userId, BackupPayloadDto payload, bool replaceExisting = true, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (replaceExisting)
        {
            await db.Notes.Where(n => n.UserId == userId).ExecuteDeleteAsync(ct);
            await db.Folders.Where(f => f.UserId == userId).ExecuteDeleteAsync(ct);
        }

        var folderIdMap = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var f in payload.Folders)
        {
            var newFolderId = NoteHelpers.CreateId("fld");
            folderIdMap[f.Id] = newFolderId;
            db.Folders.Add(new FolderItem
            {
                Id = newFolderId,
                UserId = userId,
                Name = f.Name,
                Color = f.Color,
                CreatedAt = f.CreatedAt
            });
        }

        foreach (var n in payload.Notes)
        {
            var mappedFolderId = n.FolderId is not null && folderIdMap.TryGetValue(n.FolderId, out var fid)
                ? fid
                : null;
            db.Notes.Add(new NoteItem
            {
                Id = NoteHelpers.CreateId("note"),
                UserId = userId,
                Title = n.Title,
                Content = n.Content,
                FolderId = mappedFolderId,
                Tags = [.. n.Tags],
                Pinned = n.Pinned,
                Trashed = n.Trashed,
                CreatedAt = n.CreatedAt,
                UpdatedAt = n.UpdatedAt
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
