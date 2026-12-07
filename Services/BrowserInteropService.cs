using System.Text.Json;
using JustNotes.Models;
using Microsoft.JSInterop;

namespace JustNotes.Services;

public sealed class UiPreferences
{
    public string? ActiveNoteId { get; set; }
    public ThemeMode? Theme { get; set; }
    public EditorMode EditorMode { get; set; } = EditorMode.Split;
    public SortBy SortBy { get; set; } = SortBy.UpdatedAt;
}

public sealed class AuthFetchResult
{
    public bool Ok { get; set; }
    public int Status { get; set; }
    public string? Error { get; set; }
}

public sealed class BrowserInteropService(IJSRuntime js)
{
    private const string PreferencesKey = "justnotes.prefs.v1";
    private const string GuestStorageKey = "justnotes.guest.v1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public async Task<UiPreferences> LoadPreferencesAsync()
    {
        try
        {
            var raw = await js.InvokeAsync<string?>("justNotesInterop.loadStorage", PreferencesKey);
            if (string.IsNullOrWhiteSpace(raw)) return new UiPreferences();
            return JsonSerializer.Deserialize<UiPreferences>(raw, JsonOptions) ?? new UiPreferences();
        }
        catch
        {
            return new UiPreferences();
        }
    }

    public async Task SavePreferencesAsync(UiPreferences prefs)
    {
        try
        {
            var json = JsonSerializer.Serialize(prefs, JsonOptions);
            await js.InvokeVoidAsync("justNotesInterop.saveStorage", PreferencesKey, json);
        }
        catch
        {
            // Ignore JS disconnected / quota errors
        }
    }

    public async Task<PersistedData> LoadGuestStateAsync()
    {
        try
        {
            var raw = await js.InvokeAsync<string?>("justNotesInterop.loadStorage", GuestStorageKey);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return NoteHelpers.GetSeedData();
            }

            var parsed = JsonSerializer.Deserialize<PersistedData>(raw, JsonOptions);
            if (parsed?.Notes is null || parsed.Folders is null)
            {
                return NoteHelpers.GetSeedData();
            }

            parsed.ActiveNoteId ??= parsed.Notes.FirstOrDefault()?.Id;
            return parsed;
        }
        catch
        {
            return NoteHelpers.GetSeedData();
        }
    }

    public async Task SaveGuestStateAsync(PersistedData data)
    {
        try
        {
            var json = JsonSerializer.Serialize(data, JsonOptions);
            await js.InvokeVoidAsync("justNotesInterop.saveStorage", GuestStorageKey, json);
        }
        catch
        {
            // Ignore JS disconnected / quota errors
        }
    }

    public ValueTask<AuthFetchResult> AuthPostAsync(string url, object? payload = null) =>
        js.InvokeAsync<AuthFetchResult>("justNotesInterop.authRequest", url, payload);

    public async Task<ThemeMode> GetSystemThemeAsync()
    {
        try
        {
            var isDark = await js.InvokeAsync<bool>("justNotesInterop.isSystemDarkMode");
            return isDark ? ThemeMode.Dark : ThemeMode.Light;
        }
        catch
        {
            return ThemeMode.Light;
        }
    }

    public ValueTask SetThemeAsync(ThemeMode theme) =>
        js.InvokeVoidAsync("justNotesInterop.setTheme", theme == ThemeMode.Dark ? "dark" : "light");

    public ValueTask DownloadFileAsync(string filename, string content, string mime = "text/markdown;charset=utf-8") =>
        js.InvokeVoidAsync("justNotesInterop.downloadTextFile", filename, content, mime);

    public ValueTask<bool> CopyToClipboardAsync(string text) =>
        js.InvokeAsync<bool>("justNotesInterop.copyToClipboard", text);

    public ValueTask<string?> WrapSelectionAsync(string elementId, string prefix, string suffix, string placeholder) =>
        js.InvokeAsync<string?>("justNotesInterop.wrapSelection", elementId, prefix, suffix, placeholder);

    public ValueTask<string?> PrefixLineAsync(string elementId, string linePrefix) =>
        js.InvokeAsync<string?>("justNotesInterop.prefixLine", elementId, linePrefix);
}
