using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using ChRM.Application.Chat;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Application.Push;
using ChRM.Domain.Chat;
using ChRM.Domain.People;
using ChRM.Infrastructure.Persistence;
using ChRM.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChRM.Infrastructure.Push;

public sealed class PushOptions
{
    /// <summary>Kolik počkat, než se oznámení pošle. Kdo má chat zrovna otevřený, mezitím zprávu přečte a nic mu nepípne.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.FromSeconds(12);
}

// Ukázka: fronta v paměti (Channel) a BackgroundService – oznámení se posílají mimo požadavek, odeslání zprávy na nic nečeká.
internal sealed partial class ChatPushSender(IServiceScopeFactory scopes, IOptions<PushOptions> options, ILogger<ChatPushSender> logger)
    : BackgroundService, IChatNotifier
{
    private const int PreviewLength = 140;

    private readonly Channel<(Guid OrganizationId, Guid MessageId, long SentAt)> _queue =
        Channel.CreateBounded<(Guid, Guid, long)>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

    public void MessageSent(Guid organizationId, Guid messageId) => _queue.Writer.TryWrite((organizationId, messageId, Environment.TickCount64));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (organizationId, messageId, sentAt) in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            var wait = options.Value.Delay - TimeSpan.FromMilliseconds(Environment.TickCount64 - sentAt);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, stoppingToken);
            }

            try
            {
                await SendAsync(organizationId, messageId, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                // Oznámení je jen navíc; chyba u jedné zprávy nesmí zastavit další.
                LogFailed(logger, e, messageId);
            }
        }
    }

    private async Task SendAsync(Guid organizationId, Guid messageId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(organizationId);
        var db = scope.ServiceProvider.GetRequiredService<ChrmDbContext>();

        var message = await db.ChatMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        if (message is null)
        {
            return;
        }

        // Kdo zprávu už viděl, ztratil přístup nebo ji sám napsal, nedostane nic.
        var recipients = await (
            from device in db.PushDevices.AsNoTracking()
            join person in db.People on device.UserId equals person.UserId
            join user in db.Users on device.UserId equals user.Id
            where person.HasAccess && person.ArchivedAt == null && person.Id != message.AuthorPersonId
                && ((message.AboutBible ? person.BibleChatSeenAt : person.ChatSeenAt) ?? person.CreatedAt) < message.CreatedAt
            select new { Device = device, PersonId = person.Id, user.Language }).ToListAsync(cancellationToken);
        if (recipients.Count == 0)
        {
            return;
        }

        var chat = scope.ServiceProvider.GetRequiredService<IChatRepository>();
        var (author, text) = await DescribeAsync(db, message, cancellationToken);
        var mentioned = (message.Mentions ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToHashSet();
        var notes = new List<(PushDevice Device, PushNote Note)>();
        foreach (var person in recipients.GroupBy(r => r.PersonId))
        {
            var unread = (await chat.CountUnreadAsync(false, person.Key, cancellationToken)).Count
                + (await chat.CountUnreadAsync(true, person.Key, cancellationToken)).Count;
            notes.AddRange(person.Select(r => (r.Device, Note(message, author, text, mentioned.Contains(person.Key), unread, r.Language))));
        }

        var keys = await scope.ServiceProvider.GetRequiredService<PushKeys>().GetAsync(cancellationToken);
        var transport = scope.ServiceProvider.GetRequiredService<IPushTransport>();
        var gone = new System.Collections.Concurrent.ConcurrentBag<string>();
        await Parallel.ForEachAsync(notes, new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = cancellationToken }, async (item, token) =>
        {
            try
            {
                if (!await transport.SendAsync(item.Device, item.Note, keys, token))
                {
                    gone.Add(item.Device.Id);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException || !token.IsCancellationRequested)
            {
                LogFailed(logger, e, messageId);
            }
        });

        if (!gone.IsEmpty)
        {
            var ids = gone.ToList();
            await db.PushDevices.Where(d => ids.Contains(d.Id)).ExecuteDeleteAsync(cancellationToken);
        }
    }

    private static async Task<(string Author, string Text)> DescribeAsync(ChrmDbContext db, ChatMessage message, CancellationToken cancellationToken)
    {
        var ids = ChatMessage.MentionedIn(message.Body).Append(message.AuthorPersonId).ToList();
        var names = (await db.People.AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new PersonRefDto(p.Id, p.FirstName, p.LastName, p.ShowNickname ? p.Nickname : null))
                .ToListAsync(cancellationToken))
            .ToDictionary(p => p.Id, p => p.ShownAs ?? $"{p.FirstName} {p.LastName}".Trim());
        var text = ChatMessage.ReplaceMentions(message.Body, id => "@" + names.GetValueOrDefault(id, "?"));
        return (names.GetValueOrDefault(message.AuthorPersonId, "?"), text.Length > PreviewLength ? string.Concat(text.AsSpan(0, PreviewLength), "…") : text);
    }

    private static PushNote Note(ChatMessage message, string author, string text, bool mentioned, int unread, string language)
    {
        var english = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
        var chat = message.AboutBible ? (english ? "Bible reading" : "Čtení Bible") : english ? "Solomon’s Portico" : "Šalomounovo sloupoví";
        var tag = message.AboutBible ? "bible" : "chat";
        var json = JsonSerializer.Serialize(new
        {
            title = mentioned ? string.Create(CultureInfo.InvariantCulture, $"{author} {(english ? "mentioned you" : "ti píše")}") : chat,
            body = mentioned ? text : $"{author}: {text}",
            url = message.AboutBible ? "/reading/chat" : "/forum",
            tag,
            mentioned,
            unread,
        });
        return new PushNote(json, mentioned, mentioned ? null : tag);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Oznámení o zprávě {MessageId} se nepodařilo poslat.")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid messageId);
}
