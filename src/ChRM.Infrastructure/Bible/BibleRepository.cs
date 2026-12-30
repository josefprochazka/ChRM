using ChRM.Application.Bible;
using ChRM.Domain.Bible;
using ChRM.Infrastructure.Identity;
using ChRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Bible;

internal sealed class BibleRepository(ChrmDbContext db) : IBibleRepository
{
    public Task<BibleBookmark?> FindBookmarkAsync(Guid userId, CancellationToken cancellationToken) =>
        db.BibleBookmarks.FirstOrDefaultAsync(b => b.UserId == userId, cancellationToken);

    public async Task SaveBookmarkAsync(BibleBookmark bookmark, CancellationToken cancellationToken)
    {
        if (db.Entry(bookmark).State == EntityState.Detached)
        {
            db.BibleBookmarks.Add(bookmark);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (db.Entry(bookmark).State == EntityState.Added)
        {
            // Dvě okna najednou založila záložku současně – ta druhá stačí, příští otevření kapitoly ji posune.
            db.Entry(bookmark).State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyList<string>> ListReadAsync(Guid userId, int year, CancellationToken cancellationToken) =>
        [.. (await db.BibleReadings.AsNoTracking()
            .Where(r => r.UserId == userId && r.Year == year)
            .Select(r => new { r.Book, r.Chapter })
            .ToListAsync(cancellationToken)).Select(r => new ChapterRef(r.Book, r.Chapter).ToString())];

    public async Task MarkReadAsync(Guid userId, int year, IReadOnlyList<string> pieces, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var already = (await ListReadAsync(userId, year, cancellationToken)).ToHashSet();
        db.BibleReadings.AddRange(pieces.Where(p => !already.Contains(p)).Select(p => BibleReading.Create(userId, year, ToRef(p), now)));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkUnreadAsync(Guid userId, int year, IReadOnlyList<string> pieces, CancellationToken cancellationToken)
    {
        var remove = pieces.ToHashSet(StringComparer.Ordinal);
        var rows = await db.BibleReadings.Where(r => r.UserId == userId && r.Year == year).ToListAsync(cancellationToken);
        db.BibleReadings.RemoveRange(rows.Where(r => remove.Contains(new ChapterRef(r.Book, r.Chapter).ToString())));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ChapterRef ToRef(string piece) => ChapterRef.TryParse(piece, out var chapter) ? chapter : throw new ArgumentException(piece, nameof(piece));

    public async Task<IReadOnlyList<BibleComment>> ListCommentsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.BibleComments.AsNoTracking().Where(c => c.UserId == userId && !c.IsDeleted).OrderByDescending(c => c.CreatedAt).Take(500).ToListAsync(cancellationToken);

    public Task<BibleComment?> FindSameCommentAsync(
        Guid userId, string passages, string translation, string length, string language, string? focus, CancellationToken cancellationToken) =>
        db.BibleComments.AsNoTracking()
            .Where(c => c.UserId == userId && !c.IsDeleted && c.Passages == passages && c.Translation == translation && c.Length == length && c.Language == language && c.Focus == focus)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountSharedKeyCommentsAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.BibleComments.CountAsync(c => c.UserId == userId && c.WithSharedKey && c.CreatedAt >= since, cancellationToken);

    public async Task AddCommentAsync(BibleComment comment, CancellationToken cancellationToken)
    {
        db.BibleComments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteCommentAsync(Guid userId, Guid id, DateTimeOffset limitSince, CancellationToken cancellationToken)
    {
        var mine = db.BibleComments.Where(c => c.UserId == userId);
        await mine.Where(c => c.Id == id && c.WithSharedKey && c.CreatedAt >= limitSince).ExecuteUpdateAsync(
            s => s.SetProperty(c => c.IsDeleted, true).SetProperty(c => c.Text, string.Empty).SetProperty(c => c.Focus, (string?)null).SetProperty(c => c.Passages, string.Empty),
            cancellationToken);
        await mine.Where(c => (c.Id == id && !c.IsDeleted) || (c.IsDeleted && c.CreatedAt < limitSince)).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class BibleReadingConfiguration : IEntityTypeConfiguration<BibleReading>
{
    public void Configure(EntityTypeBuilder<BibleReading> builder)
    {
        builder.ToTable("BibleReadings");
        builder.HasKey(r => new { r.UserId, r.Year, r.Book, r.Chapter });
        builder.Property(r => r.Book).HasMaxLength(3);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BibleBookmarkConfiguration : IEntityTypeConfiguration<BibleBookmark>
{
    public void Configure(EntityTypeBuilder<BibleBookmark> builder)
    {
        builder.ToTable("BibleBookmarks");
        builder.HasKey(b => b.UserId);
        builder.Property(b => b.UserId).ValueGeneratedNever();
        builder.Property(b => b.Translation).HasMaxLength(20);
        builder.Property(b => b.LastChapter).HasMaxLength(10);
        builder.HasOne<AppUser>().WithOne().HasForeignKey<BibleBookmark>(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BibleCommentConfiguration : IEntityTypeConfiguration<BibleComment>
{
    public void Configure(EntityTypeBuilder<BibleComment> builder)
    {
        builder.ToTable("BibleComments");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Passages).HasMaxLength(BibleComment.PassagesMaxLength);
        builder.Property(c => c.Translation).HasMaxLength(20);
        builder.Property(c => c.Length).HasMaxLength(10);
        builder.Property(c => c.Language).HasMaxLength(5);
        builder.Property(c => c.Focus).HasMaxLength(BibleComment.FocusMaxLength);
        builder.Property(c => c.Text).HasColumnType("longtext");
        builder.Property(c => c.Provider).HasMaxLength(20);
        builder.HasIndex(c => new { c.UserId, c.CreatedAt });
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
