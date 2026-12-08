using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Contract for issuing signed JSON Web Tokens (JWT) to decouple token generation from authentication logic.
    /// </summary>
    public interface IJwtProvider
    {
        /// <summary>
        /// Generates a signed HMAC-SHA256 JWT valid for 2 hours containing identity, role, and authorization claims.
        /// </summary>
        /// <param name="userId">String representation of the authenticated user's numeric identifier.</param>
        /// <param name="roleId">
        /// Numeric role identifier mapped to role names: <c>1</c> (Buyer), <c>2</c> (Producer),
        /// <c>3</c> (Admin), and <c>4</c> (MasterAdmin).
        /// </param>
        /// <returns>Serialized JWT bearer token string.</returns>
        string GenerateToken(string userId, string roleId);
    }

    /// <summary>
    /// Issues HMAC-SHA256 signed JWT tokens configured with application issuer, audience,
    /// role claims, and the <c>admin_authorized</c> flag for standard administrators.
    /// </summary>
    public class JwtProvider : IJwtProvider
    {
        private readonly IConfiguration _configuration;

        private readonly JwtSigningKey _signingKey;

        /// <summary>
        /// Initializes a new instance of the <see cref="JwtProvider"/> class.
        /// </summary>
        /// <param name="configuration">Application configuration providing <c>Jwt:Issuer</c> and <c>Jwt:Audience</c>.</param>
        /// <param name="signingKey">Validated symmetric signing key used to sign issued tokens.</param>
        public JwtProvider(IConfiguration configuration, JwtSigningKey signingKey)
        {
            _configuration = configuration;
            _signingKey = signingKey;
        }

        /// <inheritdoc />
        public string GenerateToken(string userId, string roleId)
        {
            string roleName = roleId switch
            {
                "1" => "Buyer",
                "2" => "Producer",
                "3" => "Admin",
                "4" => "MasterAdmin",
                _ => "Buyer"
            };

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim("roleId", roleId),
                new Claim(ClaimTypes.Role, roleName),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim("admin_authorized", roleId == "3" ? "true" : "false")
            };

            if (roleId == "4")
            {
                claims.Add(new Claim("master_2fa", "true"));
            }

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddHours(2),
                signingCredentials: _signingKey.CreateCredentials());

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}