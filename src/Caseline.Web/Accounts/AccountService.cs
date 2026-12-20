using System.Security.Cryptography;
using Caseline.Domain.Accounts;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;

namespace Caseline.Web.Accounts;

/// <summary>
/// Creates staff accounts. Used by the administrator's "create account" page
/// and by demo seeding, so every account is created the same way.
/// </summary>
public class AccountService(UserManager<ApplicationUser> userManager, CaselineDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Creates an account with exactly one role and MFA switched on. Identity
    /// only asks for a second factor once an authenticator key exists, so a key
    /// is generated now; the user confirms it with their authenticator app at
    /// first sign-in (REQ-02). All steps run in one transaction, and each one
    /// is audited automatically (REQ-12). If it fails, nothing is kept: the
    /// caller's transaction (if any) must not be committed.
    /// </summary>
    public async Task<IdentityResult> CreateAsync(
        string userName, string displayName, UserType userType, string role, string password)
    {
        if (!Roles.All.Contains(role))
        {
            return IdentityResult.Failed(new IdentityError { Description = "Unknown role." });
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            DisplayName = displayName,
            UserType = userType,
            TwoFactorEnabled = true,
            MfaEnrolled = false,
            LockoutEnabled = true,
            CreatedAtUtc = clock.GetUtcNow(),
        };

        // Join the caller's transaction if there is one (the create-account page
        // wraps this and its own audit record in one), otherwise start one.
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync() : null;

        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRoleAsync(user, role);
        }

        if (result.Succeeded)
        {
            result = await userManager.ResetAuthenticatorKeyAsync(user);
        }

        if (result.Succeeded && transaction is not null)
        {
            await transaction.CommitAsync();
        }

        return result;
    }

    /// <summary>A random password that meets the password rules, for a new account.</summary>
    public static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%^&*-_=+";
        const string all = upper + lower + digits + symbols;

        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)],
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)],
        };
        while (chars.Count < 16)
        {
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        }

        var result = chars.ToArray();
        RandomNumberGenerator.Shuffle<char>(result);
        return new string(result);
    }
}
