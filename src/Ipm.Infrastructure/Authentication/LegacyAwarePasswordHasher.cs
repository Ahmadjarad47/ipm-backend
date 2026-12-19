using Ipm.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Ipm.Infrastructure.Authentication;

/// <summary>
/// Spec 14 (import from OpenProject): the accounts brought over from OpenProject keep their password. Their stored hash is a standard bcrypt
/// hash (<c>$2a$…</c>), which this hasher verifies; a correct password answers <see cref="PasswordVerificationResult.SuccessRehashNeeded"/>,
/// so Identity replaces it with its own format at that first sign-in. Every other hash goes to the default Identity hasher, and new
/// passwords are always hashed the Identity way.
/// </summary>
internal sealed class LegacyAwarePasswordHasher(IOptions<PasswordHasherOptions> options) : IPasswordHasher<User>
{
    private readonly PasswordHasher<User> inner = new(options);

    public string HashPassword(User user, string password) => inner.HashPassword(user, password);

    public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
    {
        if (!IsBcrypt(hashedPassword))
        {
            return inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return PasswordVerificationResult.Failed;
        }
    }

    /// <summary>The bcrypt prefixes ($2a$, $2b$, $2y$); Identity's own hashes are base64 and never start with '$'.</summary>
    public static bool IsBcrypt(string? hash) =>
        hash is { Length: 60 } && (hash.StartsWith("$2a$", StringComparison.Ordinal) || hash.StartsWith("$2b$", StringComparison.Ordinal) || hash.StartsWith("$2y$", StringComparison.Ordinal));
}
