using JustNotes.Models;
using Microsoft.EntityFrameworkCore;

namespace JustNotes.Data;

public sealed class JustNotesDbContext(DbContextOptions<JustNotesDbContext> options)
    : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<NoteItem> Notes => Set<NoteItem>();
    public DbSet<FolderItem> Folders => Set<FolderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasMaxLength(64);
            entity.Property(u => u.Email).IsRequired().HasMaxLength(256);
            entity.Property(u => u.DisplayName).IsRequired().HasMaxLength(120);
            entity.Property(u => u.PasswordHash).IsRequired();
            entity.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<FolderItem>(entity =>
        {
            entity.ToTable("Folders");
            entity.HasKey(f => f.Id);
            entity.Property(f => f.Id).HasMaxLength(64);
            entity.Property(f => f.UserId).IsRequired().HasMaxLength(64);
            entity.Property(f => f.Name).IsRequired().HasMaxLength(120);
            entity.Property(f => f.Color).IsRequired().HasMaxLength(32);
            entity.HasIndex(f => f.UserId);
        });

        modelBuilder.Entity<NoteItem>(entity =>
        {
            entity.ToTable("Notes");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).HasMaxLength(64);
            entity.Property(n => n.UserId).IsRequired().HasMaxLength(64);
            entity.Property(n => n.Title).HasMaxLength(500);
            entity.Property(n => n.FolderId).HasMaxLength(64);
            entity.HasIndex(n => n.UserId);
            entity.HasIndex(n => n.UpdatedAt);
            entity.HasIndex(n => n.Trashed);

            entity.HasOne<FolderItem>()
                .WithMany()
                .HasForeignKey(n => n.FolderId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    public static async Task EnsureDatabaseReadyAsync(
        IDbContextFactory<JustNotesDbContext> factory,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        const string ddl = """
            CREATE TABLE IF NOT EXISTS "Users" (
                "Id" character varying(64) NOT NULL,
                "Email" character varying(256) NOT NULL,
                "DisplayName" character varying(120) NOT NULL,
                "PasswordHash" text NOT NULL,
                "CreatedAt" bigint NOT NULL,
                CONSTRAINT "PK_Users" PRIMARY KEY ("Id")
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email" ON "Users" ("Email");

            CREATE TABLE IF NOT EXISTS "Folders" (
                "Id" character varying(64) NOT NULL,
                "UserId" character varying(64) NOT NULL,
                "Name" character varying(120) NOT NULL,
                "Color" character varying(32) NOT NULL,
                "CreatedAt" bigint NOT NULL,
                CONSTRAINT "PK_Folders" PRIMARY KEY ("Id")
            );
            CREATE INDEX IF NOT EXISTS "IX_Folders_UserId" ON "Folders" ("UserId");

            CREATE TABLE IF NOT EXISTS "Notes" (
                "Id" character varying(64) NOT NULL,
                "UserId" character varying(64) NOT NULL,
                "Title" character varying(500) NOT NULL,
                "Content" text NOT NULL,
                "FolderId" character varying(64) NULL,
                "Tags" text[] NOT NULL DEFAULT ARRAY[]::text[],
                "Pinned" boolean NOT NULL,
                "Trashed" boolean NOT NULL,
                "CreatedAt" bigint NOT NULL,
                "UpdatedAt" bigint NOT NULL,
                CONSTRAINT "PK_Notes" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_Notes_Folders_FolderId" FOREIGN KEY ("FolderId") REFERENCES "Folders" ("Id") ON DELETE SET NULL
            );
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'Notes' AND column_name = 'Tags' AND data_type = 'text'
                ) THEN
                    ALTER TABLE "Notes" ALTER COLUMN "Tags" TYPE text[] USING ARRAY[]::text[];
                END IF;
            END $$;
            CREATE INDEX IF NOT EXISTS "IX_Notes_FolderId" ON "Notes" ("FolderId");
            CREATE INDEX IF NOT EXISTS "IX_Notes_Trashed" ON "Notes" ("Trashed");
            CREATE INDEX IF NOT EXISTS "IX_Notes_UpdatedAt" ON "Notes" ("UpdatedAt");
            CREATE INDEX IF NOT EXISTS "IX_Notes_UserId" ON "Notes" ("UserId");
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }
}
