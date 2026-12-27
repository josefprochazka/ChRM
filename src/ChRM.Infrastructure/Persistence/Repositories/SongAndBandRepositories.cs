using ChRM.Application.Bands;
using ChRM.Application.Songs;
using ChRM.Domain.Bands;
using ChRM.Domain.Songs;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Persistence.Repositories;

internal sealed class SongRepository(ChrmDbContext db) : ISongRepository
{
    public async Task<IReadOnlyList<Song>> ListAsync(CancellationToken cancellationToken) =>
        await db.Songs.OrderBy(s => s.Name).ToListAsync(cancellationToken);

    public Task<Song?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Songs.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Songs.AnyAsync(s => s.NormalizedName == normalizedName && s.Id != exceptId, cancellationToken);

    public void Add(Song song) => db.Songs.Add(song);

    public async Task<IReadOnlyList<SongPlay>> ListPlaysAsync(CancellationToken cancellationToken) =>
        await db.SongPlays.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SongPlay>> ListPlaysForUpdateAsync(CancellationToken cancellationToken) =>
        await db.SongPlays.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SongPlay>> ListPlaysOnAsync(DateOnly date, CancellationToken cancellationToken) =>
        await db.SongPlays.Where(p => p.PlayedOn == date).ToListAsync(cancellationToken);

    public void AddPlays(IEnumerable<SongPlay> plays) => db.SongPlays.AddRange(plays);

    public void RemovePlays(IEnumerable<SongPlay> plays) => db.SongPlays.RemoveRange(plays);
}

internal sealed class BandRepository(ChrmDbContext db) : IBandRepository
{
    public Task<Band?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Bands.Include(b => b.Members).FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public void Add(Band band) => db.Bands.Add(band);

    public void Remove(Band band) => db.Bands.Remove(band);

    public async Task<IReadOnlyList<BandDto>> ListAsync(CancellationToken cancellationToken)
    {
        var bands = await db.Bands.AsNoTracking().OrderBy(b => b.Name).ToListAsync(cancellationToken);
        var members = await db.BandMembers.AsNoTracking()
            .Join(db.People, m => m.PersonId, p => p.Id, (m, p) => new { m.BandId, Member = new BandMemberDto(p.Id, p.FirstName, p.LastName, m.Instrument, m.IsLeader, p.ShowNickname ? p.Nickname : null) })
            .ToListAsync(cancellationToken);
        var byBand = members.ToLookup(m => m.BandId, m => m.Member);
        return [.. bands.Select(b => new BandDto(
            b.Id,
            b.Name,
            b.Note,
            [.. byBand[b.Id].OrderByDescending(m => m.IsLeader).ThenBy(m => m.FirstName, StringComparer.CurrentCulture).ThenBy(m => m.LastName, StringComparer.CurrentCulture)]))];
    }
}
