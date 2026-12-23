using System.Security.Cryptography;
using Caseline.Web.Encryption;
using Microsoft.Extensions.Configuration;

namespace Caseline.Tests.Unit;

/// <summary>REQ-24: how one value is encrypted, and what makes decryption fail.</summary>
[TestFixture]
[Category("REQ-24")]
public class FieldCipherTests
{
    private const string Column = "Complaints.Narrative";
    private static readonly FieldCipher Cipher = TestKey.Cipher;

    [TestCase("A synthetic narrative.")]
    [TestCase("")]
    [TestCase("Zoë paid €40 \U0001F9FE\r\nand heard nothing.")]
    public void Encrypted_text_decrypts_to_the_same_text(string text)
    {
        var stored = Cipher.Encrypt(text, Column);

        Assert.That(stored, Does.StartWith("v1:"));
        Assert.That(Cipher.Decrypt(stored, Column), Is.EqualTo(text));
    }

    [Test]
    public void The_same_text_is_stored_differently_every_time()
    {
        var stored = Enumerable.Range(0, 100).Select(_ => Cipher.Encrypt("Pat Example", Column)).ToList();

        Assert.That(stored, Is.Unique, "a repeated nonce would break AES-GCM and reveal equal values");
    }

    [Test]
    public void Changing_any_byte_of_the_stored_value_makes_it_unreadable()
    {
        var bytes = Convert.FromBase64String(Cipher.Encrypt("Pat Example", Column)["v1:".Length..]);

        for (var i = 0; i < bytes.Length; i++)
        {
            var changed = (byte[])bytes.Clone();
            changed[i] ^= 1;
            Assert.That(() => Cipher.Decrypt("v1:" + Convert.ToBase64String(changed), Column),
                Throws.InstanceOf<CryptographicException>(), $"byte {i}");
        }
    }

    [Test]
    public void A_value_moved_to_another_column_is_unreadable()
    {
        var stored = Cipher.Encrypt("Pat Example", "Complaints.ComplainantName");

        Assert.That(() => Cipher.Decrypt(stored, Column), Throws.InstanceOf<CryptographicException>());
    }

    [Test]
    public void Another_key_cannot_read_the_value()
    {
        var other = new FieldCipher(RandomNumberGenerator.GetBytes(32));

        Assert.That(() => other.Decrypt(Cipher.Encrypt("Pat Example", Column), Column), Throws.InstanceOf<CryptographicException>());
    }

    [TestCase("Pat Example")]
    [TestCase("")]
    [TestCase("v1:")]
    [TestCase("v1:not base64!")]
    [TestCase("v1:AAAA")]
    public void Text_that_is_not_in_the_encrypted_format_is_refused(string stored)
    {
        Assert.That(() => Cipher.Decrypt(stored, Column), Throws.InstanceOf<CryptographicException>());
    }

    [TestCase(1)]
    [TestCase(20)]
    [TestCase(254)]
    [TestCase(4000)]
    public void The_longest_text_fits_the_column(int maxLength)
    {
        var longest = new string('€', maxLength); // 3 bytes in UTF-8, the most for one character

        Assert.That(Cipher.Encrypt(longest, Column), Has.Length.LessThanOrEqualTo(FieldCipher.StoredLength(maxLength)));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-base64-but-secret!")]
    [TestCase("c2hvcnQta2V5LXNlY3JldA==")] // valid base64, but only 16 bytes
    [Category("REQ-36")]
    public void A_missing_or_invalid_key_stops_the_app_without_repeating_it(string? key)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [FieldCipher.KeySetting] = key }).Build();

        var ex = Assert.Throws<InvalidOperationException>(() => FieldCipher.Load(configuration));
        Assert.That(ex!.Message, Does.Contain("Encryption:FieldKey"));
        if (!string.IsNullOrEmpty(key))
        {
            Assert.That(ex.ToString(), Does.Not.Contain(key));
        }
    }
}
