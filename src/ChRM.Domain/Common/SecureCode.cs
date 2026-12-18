using System.Security.Cryptography;

namespace ChRM.Domain.Common;

/// <summary>Náhodné kódy do odkazů (pozvánka do kostela, odkaz na kalendář) – kryptograficky bezpečné, nedají se uhodnout.</summary>
public static class SecureCode
{
    // Bez znaků, které jdou splést (0/O, 1/l/I) – kód se občas přepisuje ručně.
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789";

    public static string Create(int length) => RandomNumberGenerator.GetString(Alphabet, length);
}
