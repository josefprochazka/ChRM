using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using ChRM.Application.Abstractions;
using ChRM.Application.Common;
using ChRM.Application.Push;
using ChRM.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace ChRM.Infrastructure.Push;

internal sealed class PushSubscriptions(
    ChrmDbContext db, PushKeys keys, ICurrentUser currentUser, IAppClock clock, IValidator<PushSubscriptionRequest> validator) : IPushSubscriptions
{
    /// <summary>Víc zařízení nikdo nemá; nejstarší se zahodí.</summary>
    private const int MaxDevices = 10;

    public async Task<PushKeyDto> GetKeyAsync(CancellationToken cancellationToken) => new((await keys.GetAsync(cancellationToken)).Public);

    public async Task SubscribeAsync(PushSubscriptionRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var id = IdOf(request.Endpoint);
        var device = await db.PushDevices.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (device is null)
        {
            var old = await db.PushDevices.Where(d => d.UserId == currentUser.UserId)
                .OrderByDescending(d => d.CreatedAt).Skip(MaxDevices - 1).ToListAsync(cancellationToken);
            db.PushDevices.RemoveRange(old);
            device = new PushDevice { Id = id, Endpoint = request.Endpoint, P256dh = request.P256dh, Auth = request.Auth, CreatedAt = clock.Now };
            db.PushDevices.Add(device);
        }

        // Na stejném telefonu se může přihlásit někdo jiný – oznámení pak patří jemu.
        device.UserId = currentUser.UserId;
        device.P256dh = request.P256dh;
        device.Auth = request.Auth;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnsubscribeAsync(PushUnsubscribeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = IdOf(request.Endpoint ?? string.Empty);
        await db.PushDevices.Where(d => d.Id == id && d.UserId == currentUser.UserId).ExecuteDeleteAsync(cancellationToken);
    }

    private static string IdOf(string endpoint) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));
}

internal sealed class PushKeys(ChrmDbContext db, IDataProtectionProvider dataProtection)
{
    private readonly IDataProtector _protector = dataProtection.CreateProtector("ChRM.PushKey.v1");

    public async Task<(string Public, string Private)> GetAsync(CancellationToken cancellationToken)
    {
        var stored = await db.PushKeys.FirstOrDefaultAsync(cancellationToken);
        if (stored is not null)
        {
            try
            {
                return (stored.PublicKey, _protector.Unprotect(stored.PrivateKeyProtected));
            }
            catch (CryptographicException)
            {
                // Databáze obnovená na jiném serveru: starý klíč nejde přečíst a odběry jsou na něj vázané. Zařízení se přihlásí znovu sama.
                await db.PushDevices.ExecuteDeleteAsync(cancellationToken);
                db.PushKeys.Remove(stored);
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        // Ukázka: pár klíčů na eliptické křivce P-256 vestavěnou kryptografií .NET.
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = ecdsa.ExportParameters(includePrivateParameters: true);
        var publicKey = Base64Url.EncodeToString([4, .. parameters.Q.X!, .. parameters.Q.Y!]);
        var privateKey = Base64Url.EncodeToString(parameters.D!);
        db.PushKeys.Add(new PushKey { PublicKey = publicKey, PrivateKeyProtected = _protector.Protect(privateKey) });
        await db.SaveChangesAsync(cancellationToken);
        return (publicKey, privateKey);
    }
}
