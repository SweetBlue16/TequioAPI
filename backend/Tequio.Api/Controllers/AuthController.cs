using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers;

/// <summary>
/// Manages user registration, JWT authentication, email verification, password recovery,
/// and administrator account provisioning workflows.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthController"/> class.
    /// </summary>
    /// <param name="authService">Domain service handling authentication and account lifecycle rules.</param>
    /// <param name="logger">Structured logger for authentication audit events.</param>
    public AuthController(IAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// Registers a new buyer account and sends a six-digit verification code by email.
    /// </summary>
    /// <remarks>
    /// The account remains inactive until the user confirms ownership of the email address
    /// through <c>POST /api/v1/auth/verify</c>.
    ///
    /// Ejemplo de respuesta exitosa (201 Created):
    ///
    ///     {
    ///         "mensaje": "Usuario registrado exitosamente. Revisa tu correo e ingresa el código de verificación."
    ///     }
    ///
    /// Ejemplo de error por conflicto (409 Conflict):
    ///
    ///     {
    ///         "error": "El correo electrónico ya está registrado."
    ///     }
    /// </remarks>
    /// <param name="request">Registration payload containing full name, email, phone, and password.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message instructing the user to verify their email address.</returns>
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Intento de registro en proceso para el correo: {Email}", request.Email);
        }

        await _authService.RegisterUserAsync(request, cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            new
            {
                mensaje = "Usuario registrado exitosamente. Revisa tu correo e ingresa el código de verificación."
            });
    }

    /// <summary>
    /// Authenticates a verified user and issues a signed HMAC-SHA256 JWT access token.
    /// </summary>
    /// <remarks>
    /// Rejects accounts whose email has not been verified or standard administrator accounts
    /// pending approval from the master administrator.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Inicio de sesión exitoso.",
    ///         "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
    ///     }
    ///
    /// Ejemplo de credenciales inválidas (401 Unauthorized):
    ///
    ///     {
    ///         "error": "Correo electrónico o contraseña incorrectos."
    ///     }
    /// </remarks>
    /// <param name="request">User credentials consisting of email address and password.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message and the signed JWT token for subsequent authorized requests.</returns>
    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Intento de inicio de sesión recibido para el correo: {Email}", request.Email);
        }

        string token;
        try
        {
            token = await _authService.AuthenticateUserAsync(request, cancellationToken);
        }
        catch (MasterLoginChallengeException challenge)
        {
            return Accepted(new { challengeId = challenge.ChallengeId, mensaje = challenge.Message });
        }

        return Ok(new
        {
            mensaje = "Inicio de sesión exitoso.",
            token
        });
    }

    /// <summary>
    /// Activates a newly registered user account by validating the six-digit OTP code sent by email.
    /// </summary>
    /// <remarks>
    /// The verification code is single-use and expires after its configured validity window.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Tu cuenta fue verificada exitosamente."
    ///     }
    /// </remarks>
    /// <param name="request">Target email address and six-digit verification code.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message indicating that the account is now active.</returns>
    [HttpPost("verify")]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Verify(
        [FromBody] VerifyAccountRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Intento de verificación de cuenta recibido para el correo: {Email}",
                request.Email);
        }

        await _authService.VerifyAccountAsync(request, cancellationToken);
        return Ok(new { mensaje = "Tu cuenta fue verificada exitosamente." });
    }

    /// <summary>
    /// Issues a new email verification code when the account exists and is still unverified.
    /// </summary>
    /// <remarks>
    /// Always returns an identical confirmation message regardless of whether the email exists,
    /// preventing account enumeration attacks. Rate limits apply between consecutive requests.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Si la cuenta existe y está pendiente de verificación, recibirás un nuevo código por correo."
    ///     }
    /// </remarks>
    /// <param name="request">Email address associated with the pending account.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Generic confirmation message without revealing account existence.</returns>
    [HttpPost("resend-verification-code")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResendVerificationCode(
        [FromBody] EmailAddressRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Solicitud de reenvío de código de verificación recibida para el correo: {Email}",
                request.Email);
        }

        await _authService.ResendVerificationCodeAsync(request.Email, cancellationToken);

        return Ok(new
        {
            mensaje = "Si la cuenta existe y está pendiente de verificación, recibirás un nuevo código por correo."
        });
    }

    /// <summary>
    /// Initiates the password recovery workflow by emailing a temporary security code if the account exists.
    /// </summary>
    /// <remarks>
    /// Returns a generic confirmation message to prevent attackers from enumerating registered email addresses.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Si existe una cuenta asociada, recibirás un código para recuperar tu cuenta."
    ///     }
    /// </remarks>
    /// <param name="request">Email address requesting password recovery.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Generic confirmation message indicating that recovery instructions were dispatched if applicable.</returns>
    [HttpPost("recover")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Recover(
        [FromBody] EmailAddressRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Solicitud de recuperación de contraseña recibida para el correo: {Email}",
                request.Email);
        }

        await _authService.SendPasswordRecoveryCodeAsync(request.Email, cancellationToken);

        return Ok(new
        {
            mensaje = "Si existe una cuenta asociada, recibirás un código para recuperar tu cuenta."
        });
    }

    /// <summary>
    /// Replaces a user's password after validating the single-use recovery code sent by email.
    /// </summary>
    /// <remarks>
    /// The new password must satisfy the platform password complexity rules and cannot reuse an invalid or expired OTP.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Tu contraseña ha sido restablecida exitosamente."
    ///     }
    /// </remarks>
    /// <param name="request">Payload containing the email, recovery OTP code, and new password.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message indicating that the password has been updated.</returns>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Intento de restablecimiento de contraseña para el correo: {Email}",
                request.Email);
        }

        await _authService.ResetPasswordAsync(request, cancellationToken);

        return Ok(new
        {
            mensaje = "Tu contraseña ha sido restablecida exitosamente."
        });
    }

    /// <summary>
    /// Retrieves all standard administrator accounts for supervision by the master administrator.
    /// </summary>
    /// <remarks>
    /// Requires a valid Bearer JWT belonging to a user with the <c>MasterAdmin</c> role.
    /// </remarks>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Collection of standard administrator account summaries.</returns>
    [HttpGet("admins")]
    [Authorize(Roles = "MasterAdmin")]
    [ProducesResponseType(typeof(IEnumerable<AdminUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAdmins(CancellationToken cancellationToken)
    {
        int masterAdminId = User.GetUserId();
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "El Administrador Maestro {MasterAdminId} consultó la lista de administradores.",
                masterAdminId);
        }

        var admins = await _authService.GetAdminsAsync(cancellationToken);
        return Ok(admins);
    }

    /// <summary>
    /// Permanently removes a standard administrator account identified by its numeric ID.
    /// </summary>
    /// <remarks>
    /// Restricted to <c>MasterAdmin</c>. Master administrator accounts cannot be deleted through this endpoint.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Administrador eliminado exitosamente."
    ///     }
    /// </remarks>
    /// <param name="adminId">Unique identifier of the standard administrator to delete.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message indicating that the administrator account was removed.</returns>
    [HttpDelete("admins/{adminId:int}")]
    [Authorize(Roles = "MasterAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAdmin([FromRoute] int adminId, CancellationToken cancellationToken)
    {
        int masterAdminId = User.GetUserId();
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "El Administrador Maestro {MasterAdminId} solicitó eliminar al administrador {AdminId}.",
                masterAdminId,
                adminId);
        }

        await _authService.DeleteAdminAsync(adminId, cancellationToken);
        return Ok(new
        {
            mensaje = "Administrador eliminado exitosamente."
        });
    }

    /// <summary>
    /// Creates a pending standard administrator account and emails an authorization OTP code to the master admin.
    /// </summary>
    /// <remarks>
    /// The new administrator cannot sign in until the master administrator confirms the code via
    /// <c>POST /api/v1/auth/authorize-admin</c>.
    ///
    /// Ejemplo de respuesta exitosa (201 Created):
    ///
    ///     {
    ///         "mensaje": "Hemos enviado un código de autorización a tu correo electrónico. Por favor revisa tu bandeja de entrada, es posible que tengas que revisar tu bandeja de spam."
    ///     }
    /// </remarks>
    /// <param name="request">Registration details for the prospective administrator account.</param>
    /// <param name="userService">Service used to resolve the authenticated master administrator's email.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message notifying that the authorization code was emailed to the master admin.</returns>
    [HttpPost("register-admin")]
    [Authorize(Roles = "MasterAdmin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterAdmin(
        RegisterRequestDto request,
        [FromServices] IUserService userService,
        CancellationToken cancellationToken)
    {
        int masterAdminId = User.GetUserId();
        var masterAdminProfile = await userService.GetUserProfileAsync(masterAdminId);
        string masterAdminEmail = masterAdminProfile.Email;
        if (string.IsNullOrWhiteSpace(masterAdminEmail))
        {
            throw new UnauthorizedAccessException(ErrorMessages.MasterAdminEmailUnavailable);
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "El Administrador Maestro {MasterId} inició el registro del administrador {NewAdminEmail}.",
                masterAdminId,
                request.Email);
        }

        await _authService.RegisterAdminAsync(request, masterAdminEmail, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new
        {
            mensaje = "Hemos enviado un código de autorización a tu correo electrónico. " +
                      "Por favor revisa tu bandeja de entrada, es posible que tengas que revisar tu bandeja de spam."
        });
    }

    /// <summary>
    /// Resends a fresh authorization OTP code to the master administrator for an already pending admin account.
    /// </summary>
    /// <remarks>
    /// Reuses the existing pending administrator record without creating duplicate accounts.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Se envió un nuevo código al correo del administrador maestro."
    ///     }
    /// </remarks>
    /// <param name="request">Email address of the pending administrator awaiting authorization.</param>
    /// <param name="userService">Service used to resolve the authenticated master administrator's email.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message indicating that a new authorization code was dispatched.</returns>
    [HttpPost("resend-admin-authorization")]
    [Authorize(Roles = "MasterAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResendAdminAuthorization(
        [FromBody] EmailAddressRequestDto request,
        [FromServices] IUserService userService,
        CancellationToken cancellationToken)
    {
        var masterAdmin = await userService.GetUserProfileAsync(User.GetUserId());
        await _authService.ResendAdminAuthorizationAsync(request.Email, masterAdmin.Email, cancellationToken);
        return Ok(new { mensaje = "Se envió un nuevo código al correo del administrador maestro." });
    }

    /// <summary>
    /// Approves and activates a pending standard administrator account using the OTP code sent to the master admin.
    /// </summary>
    /// <remarks>
    /// Once authorized, the new administrator can authenticate and receive tokens with the
    /// <c>admin_authorized</c> claim enabled.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Se ha creado la cuenta de administrador."
    ///     }
    /// </remarks>
    /// <param name="request">Pending administrator email and the six-digit authorization code.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
    /// <returns>Confirmation message indicating that the administrator account is now authorized.</returns>
    [HttpPost("authorize-admin")]
    [Authorize(Roles = "MasterAdmin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AuthorizeAdmin(
        [FromBody] AuthorizeAdminRequestDto request,
        CancellationToken cancellationToken)
    {
        int masterAdminId = User.GetUserId();

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "El Administrador Maestro con ID {UserId} está ingresando el código para autorizar a {NewAdminEmail}.",
                masterAdminId,
                request.NewAdminEmail);
        }

        await _authService.AuthorizeAdminAsync(request, cancellationToken);

        return Ok(new
        {
            mensaje = "Se ha creado la cuenta de administrador."
        });
    }
}