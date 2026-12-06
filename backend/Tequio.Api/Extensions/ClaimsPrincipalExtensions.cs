using System.Security.Claims;
using Tequio.Domain.Constants;

namespace Tequio.Api.Extensions
{
    /// <summary>
    /// Provides extension methods for <see cref="ClaimsPrincipal"/> to extract authenticated user
    /// identity claims from validated JWT tokens.
    /// </summary>
    public static class ClaimsPrincipalExtensions
    {
        /// <summary>
        /// Extracts and parses the authenticated user's numeric identifier from the <see cref="ClaimTypes.NameIdentifier"/> claim.
        /// </summary>
        /// <param name="principal">Authenticated claims principal associated with the current HTTP request.</param>
        /// <returns>Numeric user identifier parsed from the JWT subject claim.</returns>
        /// <exception cref="UnauthorizedAccessException">
        /// Thrown when the <see cref="ClaimTypes.NameIdentifier"/> claim is missing or cannot be parsed as an integer.
        /// </exception>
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