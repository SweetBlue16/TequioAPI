using System.Security.Claims;
using Tequio.Domain.Constants;

namespace Tequio.Api.Extensions
{
    /// <summary>
    /// Extension methods for ClaimsPrincipal to securely extract identity data from the JWT.
    /// </summary>
    public static class ClaimsPrincipalExtensions
    {
        /// <summary>
        /// Extracts the authenticated user's numeric identifier from JWT claims.
        /// </summary>
        /// <param name="principal">Authenticated claims principal.</param>
        /// <returns>Numeric user identifier.</returns>
        public static int GetUserId(this ClaimsPrincipal principal)
        {
            var claim = principal.FindFirst(ClaimTypes.NameIdentifier);
            if (claim == null || !int.TryParse(claim.Value, out int userId))
            {
                throw new UnauthorizedAccessException(ErrorMessages.InvalidTokenUserId);
            }

            return userId;
        }
    }
}