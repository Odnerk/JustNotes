using System.Security.Claims;
using JustNotes.Models;
using JustNotes.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace JustNotes.Api;

public sealed record RegisterRequest(string Email, string Password, string? DisplayName = null);
public sealed record LoginRequest(string Email, string Password);

public static class NotesEndpoints
{
    public static IEndpointRouteBuilder MapNotesApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", () => Results.Ok(new { status = "ok", service = "JustNotes" }));

        // Authentication endpoints
        var auth = api.MapGroup("/auth");

        auth.MapGet("/me", (ClaimsPrincipal user) =>
        {
            var summary = AuthService.GetUserSummary(user);
            return summary is null
                ? Results.Ok(new { authenticated = false })
                : Results.Ok(new { authenticated = true, user = summary });
        });

        auth.MapPost("/register", async (
            RegisterRequest req,
            AuthService authService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var (result, account) = await authService.RegisterAsync(req.Email, req.Password, req.DisplayName, ct);
            if (!result.Success || account is null)
            {
                return Results.BadRequest(new { error = result.Error ?? "Registration failed." });
            }

            await httpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                AuthService.CreatePrincipal(account),
                new AuthenticationProperties { IsPersistent = true });

            return Results.Ok(result);
        });

        auth.MapPost("/login", async (
            LoginRequest req,
            AuthService authService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var account = await authService.AuthenticateAsync(req.Email, req.Password, ct);
            if (account is null)
            {
                return Results.Unauthorized();
            }

            await httpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                AuthService.CreatePrincipal(account),
                new AuthenticationProperties { IsPersistent = true });

            var summary = new UserSummary(account.Id, account.Email, account.DisplayName);
            return Results.Ok(new AuthResult(true, User: summary));
        });

        auth.MapPost("/logout", async (HttpContext httpContext) =>
        {
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Ok(new { ok = true });
        });

        // Authenticated Notes & Folders endpoints
        var secured = api.MapGroup("").RequireAuthorization();

        static string GetUserId(ClaimsPrincipal user) =>
            user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException();

        secured.MapGet("/notes", async (
            ClaimsPrincipal user,
            NotesRepository repo,
            string? filter,
            string? folderId,
            string? tag,
            string? q,
            string? sort,
            CancellationToken ct) =>
        {
            var sidebarFilter = (filter?.ToLowerInvariant()) switch
            {
                "pinned" => new SidebarFilter(SidebarFilterType.Pinned),
                "trash" => new SidebarFilter(SidebarFilterType.Trash),
                "folder" => new SidebarFilter(SidebarFilterType.Folder, FolderId: folderId),
                "tag" => new SidebarFilter(SidebarFilterType.Tag, Tag: tag),
                _ => new SidebarFilter(SidebarFilterType.All)
            };

            var sortBy = (sort?.ToLowerInvariant()) switch
            {
                "createdat" => SortBy.CreatedAt,
                "title" => SortBy.Title,
                _ => SortBy.UpdatedAt
            };

            var notes = await repo.QueryNotesAsync(GetUserId(user), sidebarFilter, q, sortBy, ct);
            return Results.Ok(notes);
        });

        secured.MapGet("/notes/{id}", async (string id, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var note = await repo.GetNoteByIdAsync(GetUserId(user), id, ct);
            return note is null ? Results.NotFound() : Results.Ok(note);
        });

        secured.MapPost("/notes", async (NoteUpsertDto? dto, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var created = await repo.CreateNoteAsync(GetUserId(user), dto, ct);
            return Results.Created($"/api/notes/{created.Id}", created);
        });

        secured.MapPut("/notes/{id}", async (string id, NoteUpsertDto dto, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var updated = await repo.UpdateNoteAsync(GetUserId(user), id, dto, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        secured.MapDelete("/notes/{id}", async (string id, bool? permanent, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            var ok = permanent == true
                ? await repo.DeleteNoteForeverAsync(userId, id, ct)
                : await repo.TrashNoteAsync(userId, id, ct);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        secured.MapPost("/notes/{id}/restore", async (string id, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var ok = await repo.RestoreNoteAsync(GetUserId(user), id, ct);
            return ok ? Results.Ok() : Results.NotFound();
        });

        secured.MapDelete("/notes/trash", async (ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var deletedCount = await repo.EmptyTrashAsync(GetUserId(user), ct);
            return Results.Ok(new { deletedCount });
        });

        secured.MapGet("/folders", async (ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetAllFoldersAsync(GetUserId(user), ct)));

        secured.MapPost("/folders", async (FolderCreateDto dto, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                return Results.BadRequest(new { error = "Folder name is required." });
            }
            var created = await repo.CreateFolderAsync(GetUserId(user), dto.Name, dto.Color, ct);
            return Results.Created($"/api/folders/{created.Id}", created);
        });

        secured.MapDelete("/folders/{id}", async (string id, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            var ok = await repo.DeleteFolderAsync(GetUserId(user), id, ct);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        secured.MapGet("/export", async (ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.ExportAllAsync(GetUserId(user), ct)));

        secured.MapPost("/import", async (BackupPayloadDto payload, bool? merge, ClaimsPrincipal user, NotesRepository repo, CancellationToken ct) =>
        {
            await repo.ImportAllAsync(GetUserId(user), payload, replaceExisting: merge != true, ct);
            return Results.Ok(new { notes = payload.Notes.Count, folders = payload.Folders.Count });
        });

        return app;
    }
}
