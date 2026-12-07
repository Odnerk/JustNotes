# JustNotes

A calm, local-first and cloud-synced Markdown notekeeping web application built with **.NET 10 Blazor (`InteractiveServer`)**, **Entity Framework Core**, and **Supabase PostgreSQL**.

**Live Demo:** [https://justnotes-42fg.onrender.com/](https://justnotes-42fg.onrender.com/)

---

## Features

- **Dual Storage Modes (Guest + Account)**
  - **Guest Mode:** Start writing immediately with zero sign-up. Notes and folders are stored locally in browser `localStorage` (`justnotes.guest.v1`).
  - **Account System:** Register or sign in with email and password (`HttpOnly` cookie auth + PBKDF2 password hashing) to persist notes per user in PostgreSQL. Optionally merge custom local guest notes (excluding untouched sample notes) into your account on sign-in.
- **Three-Pane Responsive Workspace**
  - Collapsible sidebar (with a slide-over drawer on mobile), filterable/sortable note list, and distraction-free Markdown editor.
- **Markdown & Interactive Checklists**
  - `Write`, `Split`, and `Preview` modes with a formatting toolbar, clickable `- [ ]` / `- [x]` task checkboxes in Preview, and live word, character, and reading-time stats.
- **Organization & Quick Search**
  - Color-coded folders, `#tags`, pinned notes, Trash with restore/permanent delete, and a `Ctrl+K` (`⌘+K`) quick search palette.
- **Themes & Portability**
  - Auto-detects browser dark mode (`prefers-color-scheme: dark`) with a persistent Light/Dark toggle, individual `.md` note export, and full `.json` backup/import.

---

## Tech Stack

- **Front-End / UI:** .NET 10 Blazor Web App (`InteractiveServer`), custom CSS (`wwwroot/app.css`)
- **Back-End & API:** ASP.NET Core Minimal APIs (`Api/NotesEndpoints.cs`), Cookie Authentication
- **Database:** PostgreSQL (Supabase) via Entity Framework Core 10 (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Deployment:** Multi-stage `Dockerfile` hosted on Render

---

## Project Structure

```text
├── Api/
│   └── NotesEndpoints.cs          # Minimal API routes (/api/auth/*, /api/notes/*, /api/folders/*)
├── Components/
│   ├── Layout/
│   │   ├── MainLayout.razor       # Root layout
│   │   └── ReconnectModal.razor   # Blurred SignalR reconnection overlay
│   ├── Pages/
│   │   └── Home.razor             # Main 3-pane workspace & state orchestration
│   ├── Shared/
│   │   ├── AuthModal.razor        # Sign In / Create Account modal
│   │   ├── Icon.razor             # Inline SVG icon library
│   │   ├── NoteEditor.razor       # Markdown editor, toolbar, & interactive preview
│   │   ├── NoteList.razor         # Searchable, sortable note list
│   │   ├── SearchPalette.razor    # Ctrl+K quick search modal
│   │   └── Sidebar.razor          # Library views, folders, tags, & account card
│   └── App.razor                  # Document shell & zero-flash theme initialization
├── Data/
│   └── JustNotesDbContext.cs      # EF Core DbContext & PostgreSQL schema setup
├── Models/
│   └── NoteModels.cs              # UserAccount, FolderItem, NoteItem, & UI enums
├── Services/
│   ├── AuthService.cs             # Registration, PBKDF2 password hashing, & claims principal
│   ├── BrowserInteropService.cs   # JS interop for localStorage, theme, clipboard, & downloads
│   ├── MarkdownService.cs         # Markdown-to-HTML renderer, task toggling, & text stats
│   ├── NoteHelpers.cs             # Filtering, sorting, tag counts, & starter seed data
│   └── NotesRepository.cs         # User-scoped PostgreSQL CRUD operations
├── wwwroot/
│   ├── app.css                    # Light/Dark themes & responsive layout styles
│   ├── favicon.svg                # Custom JustNotes SVG favicon
│   └── js/justnotes.js            # Browser interop helpers & keyboard shortcuts
├── Dockerfile                     # Multi-stage .NET 10 SDK -> ASP.NET runtime build
└── Program.cs                     # DI, .env loader, auth, EF Core, & endpoint mapping
```

---

## Database Schema

- **`Users`**: `Id` (PK), `Email` (unique index), `DisplayName`, `PasswordHash`, `CreatedAt`
- **`Folders`**: `Id` (PK), `UserId` (indexed), `Name`, `Color`, `CreatedAt`
- **`Notes`**: `Id` (PK), `UserId` (indexed), `Title`, `Content`, `FolderId` (FK → `Folders.Id`, `ON DELETE SET NULL`), `Tags` (`text[]`), `Pinned`, `Trashed` (indexed), `CreatedAt`, `UpdatedAt` (indexed)

---

## Local Setup

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A PostgreSQL database (e.g., [Supabase](https://supabase.com))

### Steps
1. **Clone the repository:**
   ```bash
   git clone https://github.com/Odnerk/JustNotes.git
   cd JustNotes
   ```
2. **Configure environment variables:**
   Create a `.env` file in the project root (excluded from git via `.gitignore`):
   ```env
   DB_PASSWORD=your_supabase_database_password
   ```
   Update `ConnectionStrings:DefaultConnection` in `appsettings.json` if using a different PostgreSQL host.
3. **Restore and run:**
   ```bash
   dotnet restore
   dotnet run
   ```

---

## Docker Deployment

```bash
docker build -t justnotes .
docker run -p 8080:8080 -e DB_PASSWORD=your_supabase_database_password justnotes
```

When deploying to **Render** or **Railway**, connect the GitHub repository using the `Dockerfile` and set `DB_PASSWORD` in the platform's environment variables.

---

## REST API Reference

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/health` | Public | Service health check |
| `POST` | `/api/auth/register` | Public | Create account, seed starter notes, set auth cookie |
| `POST` | `/api/auth/login` | Public | Authenticate user and set auth cookie |
| `POST` | `/api/auth/logout` | Public | Clear authentication cookie |
| `GET` | `/api/auth/me` | Public | Get current authentication state |
| `GET` | `/api/notes` | Required | List notes (`filter`, `folderId`, `tag`, `q`, `sort`) |
| `GET` | `/api/notes/{id}` | Required | Get a single note |
| `POST` | `/api/notes` | Required | Create a note |
| `PUT` | `/api/notes/{id}` | Required | Update a note |
| `DELETE` | `/api/notes/{id}` | Required | Move to Trash (or `?permanent=true` to delete) |
| `POST` | `/api/notes/{id}/restore` | Required | Restore a trashed note |
| `DELETE` | `/api/notes/trash` | Required | Empty Trash |
| `GET` | `/api/folders` | Required | List folders |
| `POST` | `/api/folders` | Required | Create a folder |
| `DELETE` | `/api/folders/{id}` | Required | Delete a folder (unlinks notes) |
| `GET` | `/api/export` | Required | Export all user notes and folders as JSON |
| `POST` | `/api/import` | Required | Import JSON backup (`?merge=true` to append) |

---

## Keyboard Shortcuts

- `Ctrl + K` / `⌘ + K` — Open Quick Search palette
- `Ctrl + N` / `⌘ + N` — Create a new note
- `Esc` — Close open search modal
