using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using Microsoft.Extensions.Options;
using TimeManager.Services.Options;

namespace TimeManager.Services.Security;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

/// <summary>
/// Хеширование паролей с помощью Argon2id и уникальной случайной соли.
/// Формат: $argon2id$m={memoryKb},t={iterations},p={parallelism}${saltBase64}${hashBase64}
/// </summary>
public sealed class Argon2idPasswordHasher : IPasswordHasher
{
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;

    private readonly SecurityOptions _options;

    public Argon2idPasswordHasher(IOptions<SecurityOptions> options)
    {
        _options = options.Value;
    }

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = ComputeHash(password, salt, _options.Argon2MemorySizeKb, _options.Argon2Iterations, _options.Argon2DegreeOfParallelism);

        return $"$argon2id$m={_options.Argon2MemorySizeKb},t={_options.Argon2Iterations},p={_options.Argon2DegreeOfParallelism}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        var parts = storedHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4 || parts[0] != "argon2id")
        {
            return false;
        }

        if (!TryParseParameters(parts[1], out var memoryKb, out var iterations, out var parallelism))
        {
            return false;
        }

        byte[] salt;
        byte[] expectedHash;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expectedHash = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        var actualHash = ComputeHash(password, salt, memoryKb, iterations, parallelism, expectedHash.Length);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    private static byte[] ComputeHash(
        string password,
        byte[] salt,
        int memorySizeKb,
        int iterations,
        int degreeOfParallelism,
        int hashLength = HashSizeBytes)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            MemorySize = memorySizeKb,
            Iterations = iterations,
            DegreeOfParallelism = degreeOfParallelism
        };

        return argon2.GetBytes(hashLength);
    }

    private static bool TryParseParameters(string segment, out int memoryKb, out int iterations, out int parallelism)
    {
        memoryKb = 0;
        iterations = 0;
        parallelism = 0;

        foreach (var kv in segment.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = kv.Split('=', 2);
            if (pair.Length != 2 || !int.TryParse(pair[1], out var value) || value <= 0)
            {
                return false;
            }

            switch (pair[0])
            {
                case "m":
                    memoryKb = value;
                    break;
                case "t":
                    iterations = value;
                    break;
                case "p":
                    parallelism = value;
                    break;
                default:
                    return false;
            }
        }

        return memoryKb > 0 && iterations > 0 && parallelism > 0;
    }
}
