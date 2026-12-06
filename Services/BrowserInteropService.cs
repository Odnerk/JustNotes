using System.Text.Json;
using JustNotes.Models;
using Microsoft.JSInterop;

namespace JustNotes.Services;

public sealed class BrowserInteropService(IJSRuntime js)
{
    private const string StorageKey = "justnotes.storage.v1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public async Task<PersistedData> LoadStateAsync()
    {
        try
        {
            var raw = await js.InvokeAsync<string?>("justNotesInterop.loadStorage", StorageKey);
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

    public async Task SaveStateAsync(PersistedData data)
    {
        try
        {
            var json = JsonSerializer.Serialize(data, JsonOptions);
            await js.InvokeVoidAsync("justNotesInterop.saveStorage", StorageKey, json);
        }
        catch
        {
            // Ignore JS disconnected / quota errors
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
