using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Caseline.Web.Encryption;

/// <summary>
/// Marks a database column as encrypted (REQ-24). Code that uses the entity sees
/// plain text; the database only ever sees the encrypted value.
/// <para>
/// An encrypted column cannot be searched in SQL: the same text is stored
/// differently every time, so a Where on it finds nothing. Load the rows first.
/// </para>
/// </summary>
public static class EncryptedColumns
{
    public const string UnreadableDetails = "[These details could not be decrypted. The stored value was changed, or the key is wrong.]";

    /// <summary>For a column that must always be encrypted (no value stays NULL). Reading anything else fails.</summary>
    public static void IsEncrypted(this PropertyBuilder property, FieldCipher cipher, string column) =>
        property.HasConversion(new ValueConverter<string, string>(
            text => cipher.Encrypt(text, column),
            stored => cipher.Decrypt(stored, column)));

    /// <summary>
    /// For audit details. Two differences: records written before encryption was
    /// added are shown as they are, because audit records are never updated
    /// (REQ-17); and a value that fails to decrypt is shown as such, so that one
    /// altered record cannot stop an auditor from reading the rest.
    /// </summary>
    public static void IsEncryptedAuditText(this PropertyBuilder property, FieldCipher cipher, string column) =>
        property.HasConversion(new ValueConverter<string, string>(
            text => cipher.Encrypt(text, column),
            stored => ReadAuditText(cipher, stored, column)));

    private static string ReadAuditText(FieldCipher cipher, string stored, string column)
    {
        if (!FieldCipher.IsEncrypted(stored))
        {
            return stored;
        }

        try
        {
            return cipher.Decrypt(stored, column);
        }
        catch (CryptographicException)
        {
            return UnreadableDetails;
        }
    }
}
