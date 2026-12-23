using System.Security.Cryptography;
using System.Text;

namespace Caseline.Web.Encryption;

/// <summary>
/// Encrypts one text value before it is stored, and decrypts it when it is read
/// (REQ-24, SC-28(1)). It uses AES-256-GCM, which also detects any change to the
/// stored value: a value that was altered, was encrypted with another key, or was
/// moved from another column fails to decrypt instead of returning wrong text.
/// <para>
/// A stored value is "v1:" followed by base64 of: nonce (12 bytes), encrypted
/// text, tag (16 bytes). The prefix names this format, so that a later version
/// could change the format or the key and still read old values.
/// </para>
/// </summary>
public sealed class FieldCipher
{
    /// <summary>Where the key comes from. A secret, so it is never in appsettings.json.</summary>
    public const string KeySetting = "Encryption:FieldKey";

    public const string Prefix = "v1:";

    private const int KeyBytes = 32;
    private const int NonceBytes = 12;
    private const int TagBytes = 16;

    private readonly byte[] _key;

    public FieldCipher(byte[] key)
    {
        if (key.Length != KeyBytes)
        {
            throw new ArgumentException($"The key must be {KeyBytes} bytes.", nameof(key));
        }

        _key = key;
    }

    /// <summary>Reads the key from configuration. If it is missing or invalid, this throws and the app does not start.</summary>
    public static FieldCipher Load(IConfiguration configuration)
    {
        var key = new byte[KeyBytes];
        if (!Convert.TryFromBase64String(configuration[KeySetting] ?? "", key, out var length) || length != KeyBytes)
        {
            // The message must not repeat the value: it could be a mistyped real key.
            throw new InvalidOperationException(
                $"{KeySetting} is missing or is not {KeyBytes} bytes in base64, so the app will not start. "
                + "Create one with: openssl rand -base64 32");
        }

        return new FieldCipher(key);
    }

    /// <param name="plaintext">The text to encrypt.</param>
    /// <param name="column">Table and column, such as "Complaints.Narrative". The value can only be decrypted as that column.</param>
    public string Encrypt(string plaintext, string column)
    {
        var text = Encoding.UTF8.GetBytes(plaintext);
        var stored = new byte[NonceBytes + text.Length + TagBytes];
        var nonce = stored.AsSpan(0, NonceBytes);

        // A new random nonce every time: GCM is broken if one is reused with the same key.
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagBytes);
        aes.Encrypt(nonce, text, stored.AsSpan(NonceBytes, text.Length), stored.AsSpan(NonceBytes + text.Length), Label(column));
        return Prefix + Convert.ToBase64String(stored);
    }

    /// <exception cref="CryptographicException">The value is not encrypted, was altered, or belongs to another key or column.</exception>
    public string Decrypt(string stored, string column)
    {
        var bytes = new byte[stored.Length];
        if (!IsEncrypted(stored)
            || !Convert.TryFromBase64Chars(stored.AsSpan(Prefix.Length), bytes, out var length)
            || length < NonceBytes + TagBytes)
        {
            throw new CryptographicException($"The value stored in {column} is not in the encrypted format.");
        }

        var text = new byte[length - NonceBytes - TagBytes];
        using var aes = new AesGcm(_key, TagBytes);
        aes.Decrypt(bytes.AsSpan(0, NonceBytes), bytes.AsSpan(NonceBytes, text.Length),
            bytes.AsSpan(NonceBytes + text.Length, TagBytes), text, Label(column));
        return Encoding.UTF8.GetString(text);
    }

    public static bool IsEncrypted(string stored) => stored.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>
    /// The longest stored value for text of up to <paramref name="maxLength"/>
    /// characters: at most 3 bytes a character in UTF-8, and base64 turns every 3 bytes into 4 characters.
    /// </summary>
    public static int StoredLength(int maxLength) =>
        Prefix.Length + (NonceBytes + (maxLength * 3) + TagBytes + 2) / 3 * 4;

    /// <summary>Not secret and not stored, but part of what the tag protects.</summary>
    private static byte[] Label(string column) => Encoding.UTF8.GetBytes(Prefix + column);
}
