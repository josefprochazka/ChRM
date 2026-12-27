using System.Text.Json;
using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Audit;
using ChRM.Domain.Songs;
using FluentValidation;

namespace ChRM.Application.Songs;

/// <summary>
/// Píseň v seznamu – i se všemi dny, kdy zazněla (statistiky si z toho spočítá klient, písní je pár set).
/// PlayPositions odpovídá po položkách PlayedOn: kolikátá píseň dne to byla (0 = neznámé).
/// </summary>
public sealed record SongListItemDto(
    Guid Id,
    string Name,
    string? Author,
    string? Key,
    bool HasLyrics,
    bool IsArchived,
    IReadOnlyList<DateOnly> PlayedOn,
    IReadOnlyList<int> PlayPositions,
    bool IsBanned);

public sealed record SongDetailDto(
    Guid Id,
    string Name,
    string? Author,
    string? Key,
    string? Link,
    string? Note,
    string? Lyrics,
    bool IsArchived,
    IReadOnlyList<DateOnly> PlayedOn,
    bool IsBanned);

public sealed record UpsertSongRequest(string Name, string? Author, string? Key, string? Link, string? Note, string? Lyrics);

public sealed record SetSongBannedRequest(bool Banned);

/// <summary>Štítek „Nehrát“ u písně: vidí ho a mění jen Hudebník, Starší, Vikář a Správce (ne Člen, Nečlen ani samotný Služebník).</summary>
internal static class SongBan
{
    public static bool CanSeeSongBans(this ICurrentUser user) =>
        user.Roles.Any(r => r is Domain.Access.Roles.Musician or Domain.Access.Roles.Elder or Domain.Access.Roles.Vicar or Domain.Access.Roles.Admin);
}

/// <summary>Co se v daný den zpívalo – nahradí dosavadní seznam pro ten den. Pořadí SongIds = pořadí písní.</summary>
public sealed record SetPlaysRequest(DateOnly Date, IReadOnlyList<Guid> SongIds);

public sealed record SongImportResultDto(int SongsCreated, int SongsMatched, int PlaysAdded, int PlaysSkipped, int UnknownReferences);

/// <summary>Soubor .cho/.pro z importu.</summary>
public sealed record ChordProUpload(string FileName, string Content);

/// <summary>Výsledek importu textů: kolik písní vzniklo, kolika se doplnil text, které už text měly a které soubory nešly načíst.</summary>
public sealed record ChordProImportResultDto(int Created, int Filled, IReadOnlyList<string> AlreadyHadLyrics, IReadOnlyList<string> Unreadable);

internal sealed class UpsertSongRequestValidator : AbstractValidator<UpsertSongRequest>
{
    public UpsertSongRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Song.NameMaxLength);
        RuleFor(x => x.Author).MaximumLength(Song.AuthorMaxLength);
        RuleFor(x => x.Key).MaximumLength(Song.KeyMaxLength);
        RuleFor(x => x.Link).MaximumLength(Song.LinkMaxLength)
            .Must(link => string.IsNullOrWhiteSpace(link) || (Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            .WithMessage(_ => L.T("Odkaz musí začínat http:// nebo https://.", "The link must start with http:// or https://."));
        RuleFor(x => x.Note).MaximumLength(Song.NoteMaxLength);
        RuleFor(x => x.Lyrics).MaximumLength(Song.LyricsMaxLength);
    }
}

internal sealed class SetPlaysRequestValidator : AbstractValidator<SetPlaysRequest>
{
    public SetPlaysRequestValidator()
    {
        RuleFor(x => x.SongIds).NotNull();
        RuleFor(x => x.SongIds.Count).LessThanOrEqualTo(50);
    }
}

public interface ISongRepository
{
    Task<IReadOnlyList<Song>> ListAsync(CancellationToken cancellationToken);

    Task<Song?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string normalizedName, Guid? exceptId, CancellationToken cancellationToken);

    void Add(Song song);

    Task<IReadOnlyList<SongPlay>> ListPlaysAsync(CancellationToken cancellationToken);

    /// <summary>Všechny zápisy sledované kontextem – změny se uloží.</summary>
    Task<IReadOnlyList<SongPlay>> ListPlaysForUpdateAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SongPlay>> ListPlaysOnAsync(DateOnly date, CancellationToken cancellationToken);

    void AddPlays(IEnumerable<SongPlay> plays);

    void RemovePlays(IEnumerable<SongPlay> plays);
}

public interface ISongService
{
    Task<IReadOnlyList<SongListItemDto>> ListAsync(CancellationToken cancellationToken);

    Task<SongDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid> CreateAsync(UpsertSongRequest request, CancellationToken cancellationToken);

    Task UpdateAsync(Guid id, UpsertSongRequest request, CancellationToken cancellationToken);

    Task SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken);

    Task SetBannedAsync(Guid id, bool banned, CancellationToken cancellationToken);

    Task SetPlaysAsync(SetPlaysRequest request, CancellationToken cancellationToken);

    /// <summary>Import zálohy ze songs-names-analyzer (JSON se songs + history). Dá se pustit opakovaně – nic nezdvojí.</summary>
    Task<SongImportResultDto> ImportSongsAnalyzerAsync(Stream json, CancellationToken cancellationToken);

    /// <summary>Import textů s akordy (ChordPro). Páruje podle názvu, existující text nikdy nepřepíše.</summary>
    Task<ChordProImportResultDto> ImportChordProAsync(IReadOnlyList<ChordProUpload> files, CancellationToken cancellationToken);
}

/// <summary>Modul Písně: zpěvník kostela a co se kdy zpívalo (nástupce appky songs-names-analyzer).</summary>
internal sealed class SongService(
    ISongRepository songs,
    IScheduleRepository schedule,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpsertSongRequest> upsertValidator,
    IValidator<SetPlaysRequest> playsValidator) : ISongService
{
    private static readonly TimeZoneInfo Prague = FindPrague();

    public async Task<IReadOnlyList<SongListItemDto>> ListAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsRead);
        var all = await songs.ListAsync(cancellationToken);
        var plays = (await songs.ListPlaysAsync(cancellationToken)).ToLookup(p => p.SongId);
        var canSeeBans = currentUser.CanSeeSongBans();
        return [.. all.Select(s =>
        {
            var played = plays[s.Id].OrderBy(p => p.PlayedOn).ToList();
            return new SongListItemDto(
                s.Id, s.Name, s.Author, s.Key, !string.IsNullOrWhiteSpace(s.Lyrics), s.ArchivedAt is not null,
                [.. played.Select(p => p.PlayedOn)], [.. played.Select(p => p.Position)],
                s.IsBanned && canSeeBans);
        })];
    }

    public async Task<SongDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsRead);
        var song = await LoadAsync(id, cancellationToken);
        var plays = (await songs.ListPlaysAsync(cancellationToken)).Where(p => p.SongId == id).Select(p => p.PlayedOn).Order().ToList();
        return new SongDetailDto(song.Id, song.Name, song.Author, song.Key, song.Link, song.Note, song.Lyrics, song.ArchivedAt is not null, plays,
            song.IsBanned && currentUser.CanSeeSongBans());
    }

    public async Task<Guid> CreateAsync(UpsertSongRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsEdit);
        await upsertValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureUniqueAsync(request.Name, null, cancellationToken);

        var song = Song.Create(request.Name, clock.Now);
        song.SetDetails(request.Author, request.Key, request.Link, request.Note, request.Lyrics);
        songs.Add(song);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return song.Id;
    }

    public async Task UpdateAsync(Guid id, UpsertSongRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsEdit);
        await upsertValidator.ValidateAndThrowAsync(request, cancellationToken);
        var song = await LoadAsync(id, cancellationToken);
        await EnsureUniqueAsync(request.Name, id, cancellationToken);

        song.Rename(request.Name);
        song.SetDetails(request.Author, request.Key, request.Link, request.Note, request.Lyrics);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetBannedAsync(Guid id, bool banned, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsRead);
        if (!currentUser.CanSeeSongBans())
        {
            throw new ForbiddenAccessException();
        }

        (await LoadAsync(id, cancellationToken)).SetBanned(banned);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsEdit);
        var song = await LoadAsync(id, cancellationToken);
        if (archived)
        {
            song.Archive(clock.Now);
        }
        else
        {
            song.Restore();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetPlaysAsync(SetPlaysRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsEdit);
        await playsValidator.ValidateAndThrowAsync(request, cancellationToken);

        var known = (await songs.ListAsync(cancellationToken)).Select(s => s.Id).ToHashSet();
        var desired = request.SongIds.Distinct().ToList();
        if (desired.FirstOrDefault(id => !known.Contains(id)) is var unknown && unknown != Guid.Empty)
        {
            throw new NotFoundException(L.T("Píseň", "Song"), unknown);
        }

        var existing = await songs.ListPlaysOnAsync(request.Date, cancellationToken);
        songs.RemovePlays(existing.Where(p => !desired.Contains(p.SongId)));
        var existingBySong = existing.ToDictionary(p => p.SongId);
        var added = new List<SongPlay>();
        for (var i = 0; i < desired.Count; i++)
        {
            if (existingBySong.TryGetValue(desired[i], out var play))
            {
                play.MoveTo(i + 1);
            }
            else
            {
                added.Add(SongPlay.Create(desired[i], request.Date, i + 1));
            }
        }

        songs.AddPlays(added);

        // Seznam písní dne je teď úplný – plán z tabulky (text) by v rozpisu jinak zůstal v prázdných sloupcích.
        if (await schedule.GetDayAsync(request.Date, cancellationToken) is { } day)
        {
            foreach (var column in (await schedule.GetColumnsAsync(cancellationToken)).Where(c => c.SongSlot is not null))
            {
                if (day.FindEntry(column.Id) is { } entry)
                {
                    day.RemoveEntry(entry);
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<SongImportResultDto> ImportSongsAnalyzerAsync(Stream json, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsEdit);

        SongsAnalyzerBackup? backup;
        try
        {
            backup = await JsonSerializer.DeserializeAsync<SongsAnalyzerBackup>(json, JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            backup = null;
        }

        if (backup?.Songs is null || backup.History is null)
        {
            throw new DomainException(L.T(
                "Soubor nevypadá jako záloha ze songs-names-analyzer (chybí songs nebo history).",
                "The file does not look like a songs-names-analyzer backup (songs or history missing)."));
        }

        var byName = (await songs.ListAsync(cancellationToken)).ToDictionary(s => s.NormalizedName, StringComparer.Ordinal);
        var created = 0;
        var matched = 0;
        var idMap = new Dictionary<int, Guid>();
        foreach (var source in backup.Songs.Where(s => !string.IsNullOrWhiteSpace(s.Name)))
        {
            var name = source.Name!.Trim();
            if (name.Length > Song.NameMaxLength)
            {
                continue;
            }

            var normalized = Song.NormalizeName(name);
            if (!byName.TryGetValue(normalized, out var song))
            {
                song = Song.Create(name, clock.Now);
                songs.Add(song);
                byName[normalized] = song;
                created++;
            }
            else
            {
                matched++;
            }

            idMap[source.Id] = song.Id;
        }

        var plays = (await songs.ListPlaysForUpdateAsync(cancellationToken)).ToDictionary(p => (p.SongId, p.PlayedOn));
        var positions = new Dictionary<DateOnly, int>();
        var added = 0;
        var skipped = 0;
        var unknownRefs = 0;
        var newPlays = new List<SongPlay>();
        // Původní appka drží pořadí písní v rámci dne jen pořadím záznamů (Id).
        foreach (var row in backup.History.OrderBy(h => h.Id))
        {
            if (!idMap.TryGetValue(row.SongId, out var songId))
            {
                unknownRefs++;
                continue;
            }

            var date = ToLocalDate(row.Date);
            var position = positions[date] = positions.GetValueOrDefault(date) + 1;
            if (plays.TryGetValue((songId, date), out var existing))
            {
                // Dřívější import pořadí neukládal – doplnit; pořadí zadané v appce nepřepisovat.
                if (existing.Position == 0)
                {
                    existing.MoveTo(position);
                }

                skipped++;
                continue;
            }

            var play = SongPlay.Create(songId, date, position);
            plays[(songId, date)] = play;
            newPlays.Add(play);
            added++;
        }

        songs.AddPlays(newPlays);
        auditLog.Add(AuditLogEntry.Create(
            AuditAction.SongsImported, currentUser.PersonId, null, $"+{created} / {added}", clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SongImportResultDto(created, matched, added, skipped, unknownRefs);
    }

    public async Task<ChordProImportResultDto> ImportChordProAsync(IReadOnlyList<ChordProUpload> files, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.SongsEdit);

        var byKey = new Dictionary<string, Song>(StringComparer.Ordinal);
        foreach (var song in await songs.ListAsync(cancellationToken))
        {
            byKey.TryAdd(Song.MatchKey(song.Name), song);
        }

        var created = 0;
        var filled = 0;
        var alreadyHadLyrics = new List<string>();
        var unreadable = new List<string>();
        foreach (var upload in files)
        {
            var file = ChordPro.Parse(upload.Content);
            if (file.Title is not { Length: <= Song.NameMaxLength } title || file.Lyrics is not { Length: <= Song.LyricsMaxLength }
                || file.Artist?.Length > Song.AuthorMaxLength || file.Key?.Length > Song.KeyMaxLength
                || Song.MatchKey(title).Length == 0)
            {
                unreadable.Add(upload.FileName);
                continue;
            }

            if (!byKey.TryGetValue(Song.MatchKey(title), out var song))
            {
                song = Song.Create(title, clock.Now);
                songs.Add(song);
                byKey[Song.MatchKey(title)] = song;
                created++;
            }
            else if (song.Lyrics is not null)
            {
                alreadyHadLyrics.Add(song.Name);
                continue;
            }
            else
            {
                filled++;
            }

            song.FillMissing(file);
        }

        auditLog.Add(AuditLogEntry.Create(
            AuditAction.SongsImported, currentUser.PersonId, null, $"ChordPro: +{created} / {filled}", clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ChordProImportResultDto(created, filled, alreadyHadLyrics, unreadable);
    }

    /// <summary>songs-names-analyzer ukládá půlnoc českého času v UTC („2023-09-16T22:00Z“ = 17. 9.).</summary>
    internal static DateOnly ToLocalDate(DateTimeOffset value) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, Prague).DateTime);

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static TimeZoneInfo FindPrague()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Central Europe Standard Time");
        }
    }

    private async Task EnsureUniqueAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await songs.NameExistsAsync(Song.NormalizeName(name), exceptId, cancellationToken))
        {
            throw new ConflictException(L.T($"Píseň „{name.Trim()}“ už v seznamu je.", $"The song “{name.Trim()}” is already in the list."));
        }
    }

    private async Task<Song> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await songs.GetAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Píseň", "Song"), id);

    private sealed record SongsAnalyzerBackup(List<SongsAnalyzerSong>? Songs, List<SongsAnalyzerPlay>? History);

    private sealed record SongsAnalyzerSong(int Id, string? Name);

    private sealed record SongsAnalyzerPlay(int Id, DateTimeOffset Date, int SongId);
}
