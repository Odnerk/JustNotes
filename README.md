# JustNotes

A calm, local-first Markdown notekeeping web application built with **.NET 10 Blazor Web App** (`InteractiveServer`).

## Features
- **Three-Pane Workspace**: Collapsible sidebar, filterable/sortable note list, and distraction-free Markdown editor.
- **Markdown & Interactive Checklists**: `Write`, `Split`, and `Preview` modes with clickable `- [ ]` / `- [x]` task items, formatting toolbar, and live word/character/reading-time stats.
- **Organization**: Color-coded folders, `#tags`, pinned notes, and Trash with restore / permanent delete.
- **Quick Search (`Ctrl+K` / `⌘+K`)**: Instant search across titles, content, and tags with keyboard navigation (`Ctrl+N` / `⌘+N` for a new note).
- **Local Persistence & Portability**: Auto-saves to `localStorage`, exports individual notes as `.md`, and supports full `.json` backup/restore.
- **Light & Dark Themes**: Persisted theme toggle.

## Running Locally

```bash
dotnet restore
dotnet run
```
