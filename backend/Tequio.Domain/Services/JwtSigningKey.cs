using Microsoft.IdentityModel.Tokens;
using Tequio.Domain.Constants;

namespace Tequio.Domain.Services;

/// <summary>
/// Encapsulates the validated symmetric signing key shared by JWT issuance and token validation.
/// </summary>
public sealed class JwtSigningKey
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JwtSigningKey"/> class from secret key material
    /// supplied by environment variables or development user secrets.
    /// </summary>
    /// <param name="secret">Byte array containing at least 32 bytes (256 bits) of signing key material.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="secret"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="secret"/> contains fewer than 32 bytes.</exception>
    public JwtSigningKey(byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.Length < 32)
        {
            throw new ArgumentException(ErrorMessages.JwtSigningKeyTooShort, nameof(secret));
        }

        Key = new SymmetricSecurityKey(secret);
    }

    /// <summary>
    /// Gets the symmetric security key consumed by JWT bearer validation and token issuance.
    /// </summary>
    public SymmetricSecurityKey Key { get; }

    /// <summary>
    /// Creates HMAC-SHA256 signing credentials backed by <see cref="Key"/>.
    /// </summary>
    /// <returns>Configured <see cref="SigningCredentials"/> instance using <see cref="SecurityAlgorithms.HmacSha256"/>.</returns>
    public SigningCredentials CreateCredentials()
    {
        return new SigningCredentials(Key, SecurityAlgorithms.HmacSha256);
    }
}