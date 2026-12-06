# JustNotes

A calm, Markdown notekeeping web application built with **.NET 10 Blazor Web App** (`InteractiveServer`), **EF Core PostgreSQL (Supabase)**, and a **REST API**, with support for both **Guest Mode** (local browser storage) and **User Accounts**.

## Features
- **Guest Mode & User Accounts**:
  - **Guest Mode**: Notes and folders are stored locally in `localStorage` (`justnotes.guest.v1`) with no login required.
  - **Accounts**: Register or sign in with email & password (PBKDF2 hashing + `HttpOnly` cookie auth) to persist notes per user in PostgreSQL, with an option to copy local guest notes into your account.
- **Three-Pane Workspace**: Collapsible sidebar, filterable/sortable note list, and distraction-free Markdown editor.
- **Markdown & Interactive Checklists**: `Write`, `Split`, and `Preview` modes with clickable `- [ ]` / `- [x]` task items, formatting toolbar, and live word/character/reading-time stats.
- **Organization & Search**: Color-coded folders, `#tags`, pinned notes, Trash with restore/delete, and `Ctrl+K` (`⌘+K`) quick search.
- **Portability & Themes**: Export notes as `.md`, full `.json` backup/import, and Light/Dark theme toggle.

## Setup

1. Copy `.env.example` to `.env` and set your database password:
   ```env
   DB_PASSWORD=your_supabase_database_password
   ```
2. Update `ConnectionStrings:DefaultConnection` in `appsettings.json` if using a different PostgreSQL host.
3. Run the application:
   ```bash
   dotnet restore
   dotnet run
   ```

## REST API
- `GET /api/health` — Health check
- `POST /api/auth/register`, `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`
- `GET /api/notes`, `GET /api/notes/{id}`, `POST /api/notes`, `PUT /api/notes/{id}`, `DELETE /api/notes/{id}`, `POST /api/notes/{id}/restore`, `DELETE /api/notes/trash`
- `GET /api/folders`, `POST /api/folders`, `DELETE /api/folders/{id}`
- `GET /api/export`, `POST /api/import`
