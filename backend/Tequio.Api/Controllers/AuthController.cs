using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers;

/// <summary>
/// Manages user authentication, registration, verification, and password-recovery requests.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthController"/> class.
    /// </summary>
    /// <param name="authService">Authentication service.</param>
    /// <param name="logger">Logger instance.</param>
    public AuthController(IAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// Registers a new user and sends an account-verification code.
    /// </summary>
    /// <param name="request">User registration data.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A confirmation message requiring email verification.</returns>
    [HttpPost("register")]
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
    /// Authenticates a user and generates a JWT session token.
    /// </summary>
    /// <param name="request">User login credentials.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A JWT token if authentication is successful.</returns>
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Intento de inicio de sesión recibido para el correo: {Email}", request.Email);
        }

        string token = await _authService.AuthenticateUserAsync(request, cancellationToken);

        return Ok(new
        {
            mensaje = "Inicio de sesión exitoso.",
            token
        });
    }

    /// <summary>
    /// Verifies a user account with a six-digit code.
    /// </summary>
    /// <param name="request">Email and verification code.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A confirmation message.</returns>
    [HttpPost("verify")]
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
    /// Sends a new account-verification code when appropriate.
    /// </summary>
    /// <param name="request">Email address associated with the account.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A generic confirmation message that prevents account enumeration.</returns>
    [HttpPost("resend-verification-code")]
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
    /// Starts password recovery by sending a security code when the account exists.
    /// </summary>
    /// <param name="request">Email address associated with the account.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A generic confirmation message that prevents account enumeration.</returns>
    [HttpPost("recover")]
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
    /// Resets the account password after verifying the security OTP code.
    /// </summary>
    /// <param name="request">Password reset payload.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A confirmation message.</returns>
    [HttpPost("reset-password")]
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
    /// Retrieves all standard administrator accounts for master administrator management.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>List of registered administrators.</returns>
    [HttpGet("admins")]
    [Authorize(Roles = "MasterAdmin")]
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
    /// Deletes a standard administrator account by its identifier.
    /// </summary>
    /// <param name="adminId">Unique identifier of the administrator to delete.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A confirmation message.</returns>
    [HttpDelete("admins/{adminId:int}")]
    [Authorize(Roles = "MasterAdmin")]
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
    /// Initiates registration of a new administrator account and sends an authorization code to the master admin.
    /// </summary>
    [HttpPost("register-admin")]
    [Authorize(Roles = "MasterAdmin")]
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
    /// Continues an existing Admin request without creating another account.
    /// </summary>
    [HttpPost("resend-admin-authorization")]
    [Authorize(Roles = "MasterAdmin")]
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
    /// Authorizes a pending administrator account using the security code sent to the master admin.
    /// </summary>
    [HttpPost("authorize-admin")]
    [Authorize(Roles = "MasterAdmin")]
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