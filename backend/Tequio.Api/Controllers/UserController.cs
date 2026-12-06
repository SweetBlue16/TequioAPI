using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Exposes JWT-protected endpoints to read and update the authenticated user's profile
    /// and request promotion from buyer to producer.
    /// </summary>
    [ApiController]
    [Route("api/v1/users")]
    [Authorize]
    [Produces("application/json")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly ILogger<UserController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserController"/> class.
        /// </summary>
        /// <param name="userService">Domain service handling user profile and role promotion operations.</param>
        /// <param name="logger">Structured logger for user profile updates.</param>
        public UserController(IUserService userService, ILogger<UserController> logger)
        {
            _userService = userService;
            _logger = logger;
        }

        /// <summary>
        /// Retrieves the profile information of the currently authenticated user.
        /// </summary>
        /// <remarks>
        /// Resolves the user identifier exclusively from the validated JWT claims.
        /// </remarks>
        /// <returns>Profile details including name, email, phone, biography, role, and profile picture URL.</returns>
        [HttpGet("me")]
        [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetMyProfile()
        {
            int userId = User.GetUserId();
            var profile = await _userService.GetUserProfileAsync(userId);

            return Ok(profile);
        }

        /// <summary>
        /// Updates the editable contact and biographic fields of the authenticated user's profile.
        /// </summary>
        /// <remarks>
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "Perfil actualizado exitosamente."
        ///     }
        /// </remarks>
        /// <param name="request">Updated profile fields such as full name, phone number, and biography.</param>
        /// <returns>Confirmation message indicating that the profile was updated.</returns>
        [HttpPut("me")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateUserProfileDto request)
        {
            int userId = User.GetUserId();
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("El usuario {UserId} solicitó la actualización de su información de perfil.", userId);
            }

            await _userService.UpdateUserProfileAsync(userId, request);
            return Ok(new
            {
                mensaje = "Perfil actualizado exitosamente."
            });
        }

        /// <summary>
        /// Replaces the profile picture URL of the authenticated user.
        /// </summary>
        /// <remarks>
        /// Typically called after uploading an image via <c>POST /api/v1/files/image</c>.
        ///
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "Foto de perfil actualizada exitosamente."
        ///     }
        /// </remarks>
        /// <param name="request">Payload containing the new HTTPS profile picture URL.</param>
        /// <returns>Confirmation message indicating that the profile picture was updated.</returns>
        [HttpPut("me/profile-picture")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateProfilePicture([FromBody] UpdateProfilePictureDto request)
        {
            int userId = User.GetUserId();
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("El usuario {UserId} solicitó la actualización de su foto de perfil.", userId);
            }

            await _userService.UpdateProfilePictureAsync(userId, request.PictureUrl);
            return Ok(new
            {
                mensaje = "Foto de perfil actualizada exitosamente."
            });
        }

        /// <summary>
        /// Promotes an authenticated buyer account to the producer role so they can publish products and batches.
        /// </summary>
        /// <remarks>
        /// After promotion, the user must sign in again to obtain a refreshed JWT containing the <c>Producer</c> role claim.
        ///
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "Te has registrado como vendedor exitosamente."
        ///     }
        /// </remarks>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Confirmation message indicating that the account was upgraded to producer.</returns>
        [HttpPatch("me/role/producer")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> BecomeProducerAsync(CancellationToken cancellationToken)
        {
            int userId = User.GetUserId();
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("El usuario {UserId} solicitó darse de alta como vendedor.", userId);
            }

            await _userService.PromoteToProducerAsync(userId, cancellationToken);

            return Ok(new
            {
                mensaje = "Te has registrado como vendedor exitosamente."
            });
        }
    }
}