using System.Security.Claims;
using JustNotes.Data;
using JustNotes.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JustNotes.Services;

public sealed record AuthResult(bool Success, string? Error = null, UserSummary? User = null);

public sealed class AuthService(IDbContextFactory<JustNotesDbContext> dbFactory)
{
    private readonly PasswordHasher<UserAccount> _hasher = new();

    public async Task<(AuthResult Result, UserAccount? Account)> RegisterAsync(
        string email,
        string password,
        string? displayName,
        CancellationToken ct = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || !normalizedEmail.Contains('@'))
        {
            return (new AuthResult(false, "Please enter a valid email address."), null);
        }

        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            return (new AuthResult(false, "Password must be at least 6 characters."), null);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.Users.AnyAsync(u => u.Email == normalizedEmail, ct))
        {
            return (new AuthResult(false, "An account with this email already exists."), null);
        }

        var name = string.IsNullOrWhiteSpace(displayName)
            ? normalizedEmail.Split('@')[0]
            : displayName.Trim();

        var account = new UserAccount
        {
            Id = NoteHelpers.CreateId("usr"),
            Email = normalizedEmail,
            DisplayName = name,
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
        account.PasswordHash = _hasher.HashPassword(account, password);

        db.Users.Add(account);

        // Seed starter folders and welcome note for new account
        var seed = NoteHelpers.GetSeedData();
        foreach (var folder in seed.Folders)
        {
            folder.Id = NoteHelpers.CreateId("fld");
            folder.UserId = account.Id;
        }
        var personalFolderId = seed.Folders[0].Id;
        var workFolderId = seed.Folders[1].Id;
        var ideasFolderId = seed.Folders[2].Id;

        for (var i = 0; i < seed.Notes.Count; i++)
        {
            var note = seed.Notes[i];
            note.Id = NoteHelpers.CreateId("note");
            note.UserId = account.Id;
            note.FolderId = i switch
            {
                0 => personalFolderId,
                1 => workFolderId,
                _ => ideasFolderId
            };
        }

        db.Folders.AddRange(seed.Folders);
        db.Notes.AddRange(seed.Notes);
        await db.SaveChangesAsync(ct);

        var summary = new UserSummary(account.Id, account.Email, account.DisplayName);
        return (new AuthResult(true, User: summary), account);
    }

    public async Task<UserAccount?> AuthenticateAsync(
        string email,
        string password,
        CancellationToken ct = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var account = await db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);
        if (account is null) return null;

        var verification = _hasher.VerifyHashedPassword(account, account.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            account.PasswordHash = _hasher.HashPassword(account, password);
            await db.SaveChangesAsync(ct);
        }

        return account;
    }

    public static ClaimsPrincipal CreatePrincipal(UserAccount account)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id),
            new(ClaimTypes.Email, account.Email),
            new(ClaimTypes.Name, account.DisplayName)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    public static UserSummary? GetUserSummary(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true) return null;
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = principal.FindFirstValue(ClaimTypes.Email);
        var name = principal.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(email)) return null;
        return new UserSummary(id, email, name ?? email);
    }
}
