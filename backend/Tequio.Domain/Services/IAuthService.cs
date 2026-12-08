using Microsoft.Extensions.Logging;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Domain.Repositories;
using Tequio.Domain.VerificationCodes;

namespace Tequio.Domain.Services;

/// <summary>
/// Contract for user registration, credential authentication, OTP verification,
/// password recovery, and master-administrator provisioning workflows.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Registers a public buyer or producer account, hashes the password with BCrypt,
    /// and dispatches a six-digit account verification code by email.
    /// </summary>
    /// <param name="request">User registration payload (only role IDs 1 and 2 are permitted).</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Numeric identifier of the newly registered user.</returns>
    /// <exception cref="ArgumentException">Thrown when a role other than Buyer (1) or Producer (2) is requested.</exception>
    Task<int> RegisterUserAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies credentials and account activation status, returning a signed JWT on success.
    /// </summary>
    /// <param name="request">Email and plaintext password submitted for login.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Signed JWT access token valid for the authenticated user.</returns>
    /// <exception cref="UnauthorizedAccessException">
    /// Thrown when credentials are invalid, the email is unverified, or an admin account is pending approval.
    /// </exception>
    Task<string> AuthenticateUserAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates a six-digit account verification OTP code and activates the buyer or producer account.
    /// </summary>
    /// <param name="request">Email address and verification code submitted by the user.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous verification operation.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the account does not exist, belongs to an administrator role, or the OTP code is invalid.
    /// </exception>
    Task VerifyAccountAsync(
        VerifyAccountRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Issues and emails a fresh verification code when the account exists, is unverified,
    /// and does not hold an administrator role. Silently succeeds otherwise to prevent account enumeration.
    /// </summary>
    /// <param name="email">Target user email address.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous resend operation.</returns>
    Task ResendVerificationCodeAsync(
        string email,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Issues and emails a password recovery OTP code when the email matches a registered account.
    /// Silently succeeds otherwise to prevent account enumeration.
    /// </summary>
    /// <param name="email">Target user email address.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous recovery dispatch.</returns>
    Task SendPasswordRecoveryCodeAsync(
        string email,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the password recovery OTP code and replaces the stored password hash with a new BCrypt hash.
    /// </summary>
    /// <param name="request">Payload containing email address, recovery OTP code, and new password.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous password reset.</returns>
    /// <exception cref="ArgumentException">Thrown when the account does not exist or the OTP code is invalid.</exception>
    Task ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves all registered standard administrator accounts.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Collection of standard administrator account summaries.</returns>
    Task<IEnumerable<AdminUserDto>> GetAdminsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently removes a standard administrator account identified by its numeric ID.
    /// </summary>
    /// <param name="adminId">Unique identifier of the standard administrator to delete.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous deletion operation.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="adminId"/> is zero or negative.</exception>
    Task DeleteAdminAsync(int adminId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a pending standard administrator account (or reuses an existing pending request)
    /// and emails an authorization OTP code to the master administrator.
    /// </summary>
    /// <param name="request">Registration details for the prospective standard administrator.</param>
    /// <param name="masterAdminEmail">Email address of the master administrator who must approve the account.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous admin registration workflow.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the email already belongs to a verified account or a non-administrator user.
    /// </exception>
    Task RegisterAdminAsync(
        RegisterRequestDto request,
        string masterAdminEmail,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reissues an authorization OTP code to the master administrator for an already pending admin account.
    /// </summary>
    /// <param name="adminEmail">Email address of the pending standard administrator.</param>
    /// <param name="masterAdminEmail">Email address of the master administrator receiving the code.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous resend operation.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when no pending administrator request exists or the account is already authorized.
    /// </exception>
    Task ResendAdminAuthorizationAsync(
        string adminEmail,
        string masterAdminEmail,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the master administrator's OTP code and activates the pending standard administrator account.
    /// </summary>
    /// <param name="request">Pending administrator email and six-digit authorization code.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous authorization operation.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when no pending administrator request exists, the account is already authorized, or the code is invalid.
    /// </exception>
    Task AuthorizeAdminAsync(
        AuthorizeAdminRequestDto request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Orchestrates authentication, BCrypt password hashing, OTP code generation and validation,
/// JWT issuance, and asynchronous security email delivery.
/// </summary>
public class AuthService : IAuthService
{
    private const int VerificationCodeExpirationMinutes = 15;
    private const string DefaultLanguageCode = "es";

    private readonly IAuthRepository _authRepository;
    private readonly IJwtProvider _jwtProvider;
    private readonly IVerificationCodeGenerator _verificationCodeGenerator;
    private readonly IVerificationCodeRepository _verificationCodeRepository;
    private readonly IEmailService _emailService;
    private readonly ILogger<AuthService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthService"/> class.
    /// </summary>
    /// <param name="authRepository">Repository handling user and administrator persistence.</param>
    /// <param name="jwtProvider">Provider generating signed JWT session tokens.</param>
    /// <param name="verificationCodeGenerator">Cryptographic six-digit OTP code generator.</param>
    /// <param name="verificationCodeRepository">Repository storing and validating OTP security codes.</param>
    /// <param name="emailService">Service delivering security code emails asynchronously.</param>
    /// <param name="logger">Structured logger for authentication audit events.</param>
    public AuthService(
        IAuthRepository authRepository,
        IJwtProvider jwtProvider,
        IVerificationCodeGenerator verificationCodeGenerator,
        IVerificationCodeRepository verificationCodeRepository,
        IEmailService emailService,
        ILogger<AuthService> logger)
    {
        _authRepository = authRepository;
        _jwtProvider = jwtProvider;
        _verificationCodeGenerator = verificationCodeGenerator;
        _verificationCodeRepository = verificationCodeRepository;
        _emailService = emailService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<int> RegisterUserAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.RoleId is not (1 or 2))
        {
            throw new ArgumentException("El registro público solo admite comprador o productor.");
        }
        string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        int userId = await _authRepository.CreateUserAsync(request, passwordHash, cancellationToken);

        await GeneratePersistAndSendCodeAsync(
            userId,
            request.Email,
            request.FirstName,
            SecurityCodeEmailType.AccountVerification,
            cancellationToken);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Usuario {Email} registrado exitosamente en el sistema.", request.Email);
        }
        return userId;
    }

    /// <inheritdoc />
    public async Task<string> AuthenticateUserAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var authData = await _authRepository.GetUserAuthDataAsync(request.Email, cancellationToken);

        if (string.IsNullOrEmpty(authData.PasswordHash) ||
            !BCrypt.Net.BCrypt.Verify(request.Password, authData.PasswordHash))
        {
            throw new UnauthorizedAccessException(ErrorMessages.InvalidCredentials);
        }

        if (!authData.IsVerified)
        {
            string message = authData.RoleId == "3"
                ? "La cuenta está pendiente de autorización por el administrador maestro."
                : "Verifica tu correo electrónico antes de iniciar sesión.";
            throw new UnauthorizedAccessException(message);
        }

        if (authData.RoleId == "4")
        {
            int userId = int.Parse(authData.UserId!, System.Globalization.CultureInfo.InvariantCulture);
            if (request.ChallengeId is Guid challenge && request.VerificationCode is not null)
            {
                await _verificationCodeRepository.ValidateMasterChallengeAsync(userId, request.VerificationCode, challenge, cancellationToken);
            }
            else if (request.ChallengeId is null && request.VerificationCode is null)
            {
                var challengeId = Guid.NewGuid();
                string code = _verificationCodeGenerator.GenerateCode();
                using var notification = BeginNotificationTransaction();
                await _verificationCodeRepository.SaveMasterChallengeAsync(userId, code, challengeId, cancellationToken);
                await _emailService.SendSecurityCodeAsync(new SecurityCodeEmailRequest
                {
                    UserId = userId, RecipientEmail = request.Email, VerificationCode = code,
                    Type = SecurityCodeEmailType.MasterLogin
                }, cancellationToken);
                notification.Complete();
                throw new MasterLoginChallengeException(challengeId);
            }
            else
            {
                throw new ArgumentException(ErrorMessages.OtpInvalid);
            }
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Inicio de sesión exitoso y token generado para el usuario {UserId}.", authData.UserId);
        }
        return _jwtProvider.GenerateToken(authData.UserId!, authData.RoleId!);
    }

    /// <inheritdoc />
    public async Task VerifyAccountAsync(
        VerifyAccountRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _authRepository.GetUserVerificationDataAsync(request.Email, cancellationToken);

        if (user is null || user.RoleId is 3 or 4)
        {
            throw new ArgumentException(ErrorMessages.OtpInvalid);
        }

        if (user.IsVerified)
        {
            return;
        }

        await _verificationCodeRepository.ValidateAsync(
            user.UserId,
            request.VerificationCode,
            SecurityCodeEmailType.AccountVerification,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task ResendVerificationCodeAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var user = await _authRepository.GetUserVerificationDataAsync(email, cancellationToken);

        if (user is null || user.IsVerified || user.RoleId is 3 or 4)
        {
            return;
        }

        await GeneratePersistAndSendCodeAsync(
            user.UserId,
            email,
            user.FirstName,
            SecurityCodeEmailType.AccountVerification,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task SendPasswordRecoveryCodeAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var user = await _authRepository.GetUserVerificationDataAsync(email, cancellationToken);

        if (user is null)
        {
            return;
        }

        await GeneratePersistAndSendCodeAsync(
            user.UserId,
            email,
            user.FirstName,
            SecurityCodeEmailType.PasswordRecovery,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _authRepository.GetUserVerificationDataAsync(request.Email, cancellationToken);

        if (user is null)
        {
            throw new ArgumentException(ErrorMessages.OtpInvalid);
        }

        await _verificationCodeRepository.ValidateAsync(
            user.UserId,
            request.Code,
            SecurityCodeEmailType.PasswordRecovery,
            cancellationToken);

        string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);

        await _authRepository.UpdatePasswordAsync(user.UserId, newPasswordHash, cancellationToken);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Contraseña restablecida exitosamente para el usuario {Email}.", request.Email);
        }
    }

    /// <inheritdoc />
    public async Task RegisterAdminAsync(RegisterRequestDto request, string masterAdminEmail, CancellationToken cancellationToken = default)
    {
        var existing = await _authRepository.GetUserVerificationDataAsync(request.Email, cancellationToken);
        if (existing is not null)
        {
            if (existing.RoleId == 3 && !existing.IsVerified)
            {
                await ResendAdminAuthorizationAsync(request.Email, masterAdminEmail, cancellationToken);
                return;
            }
            throw new ArgumentException(ErrorMessages.EmailAlreadyRegistered);
        }

        string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        request.RoleId = 3;

        int newAdminId = await _authRepository.CreateUserAsync(request, passwordHash, cancellationToken);

        await GeneratePersistAndSendCodeAsync(
            newAdminId,
            masterAdminEmail,
            "Master Admin",
            SecurityCodeEmailType.AdminAuthorization,
            cancellationToken);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("El Administrador Maestro solicitó la creación del administrador {NewAdminEmail}.", request.Email);
        }
    }

    /// <inheritdoc />
    public async Task ResendAdminAuthorizationAsync(string adminEmail, string masterAdminEmail,
        CancellationToken cancellationToken = default)
    {
        var admin = await _authRepository.GetUserVerificationDataAsync(adminEmail, cancellationToken);
        if (admin is null || admin.RoleId != 3)
        {
            throw new ArgumentException("No se encontró una solicitud pendiente de administrador.");
        }
        if (admin.IsVerified)
        {
            throw new ArgumentException("La cuenta de administrador ya está autorizada.");
        }
        await GeneratePersistAndSendCodeAsync(admin.UserId, masterAdminEmail, "Administrador maestro",
            SecurityCodeEmailType.AdminAuthorization, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<AdminUserDto>> GetAdminsAsync(CancellationToken cancellationToken = default)
    {
        return await _authRepository.GetAdminsAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAdminAsync(int adminId, CancellationToken cancellationToken = default)
    {
        if (adminId <= 0)
        {
            throw new ArgumentException(ErrorMessages.AdminNotFound);
        }

        await _authRepository.DeleteAdminAsync(adminId, cancellationToken);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("El Administrador Maestro eliminó la cuenta del administrador con ID {AdminId}.", adminId);
        }
    }

    /// <inheritdoc />
    public async Task AuthorizeAdminAsync(AuthorizeAdminRequestDto request, CancellationToken cancellationToken = default)
    {
        var user = await _authRepository.GetUserVerificationDataAsync(request.NewAdminEmail, cancellationToken);
        if (user is null || user.RoleId != 3)
        {
            throw new ArgumentException("No se encontró una solicitud de registro para este correo.");
        }

        if (user.IsVerified)
        {
            throw new ArgumentException("Esta cuenta de administrador ya ha sido autorizada.");
        }

        await _verificationCodeRepository.ValidateAsync(
            user.UserId,
            request.VerificationCode,
            SecurityCodeEmailType.AdminAuthorization,
            cancellationToken);

        // Authorization itself is committed atomically by SQL. Do not send a fabricated OTP as a receipt.
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("El Administrador Maestro autorizó la cuenta del nuevo administrador {NewAdminEmail}.", request.NewAdminEmail);
        }
    }

    private static System.Transactions.TransactionScope BeginNotificationTransaction() =>
        new(System.Transactions.TransactionScopeOption.Required,
            new System.Transactions.TransactionOptions { IsolationLevel = System.Transactions.IsolationLevel.ReadCommitted },
            System.Transactions.TransactionScopeAsyncFlowOption.Enabled);

    private async Task GeneratePersistAndSendCodeAsync(
        int userId,
        string recipientEmail,
        string recipientName,
        SecurityCodeEmailType type,
        CancellationToken cancellationToken)
    {
        string verificationCode = _verificationCodeGenerator.GenerateCode();

        using var notification = BeginNotificationTransaction();
        await _verificationCodeRepository.SaveAsync(
            userId,
            verificationCode,
            type,
            cancellationToken);

        await _emailService.SendSecurityCodeAsync(
            new SecurityCodeEmailRequest
            {
                UserId = userId,
                RecipientEmail = recipientEmail,
                RecipientName = recipientName,
                VerificationCode = verificationCode,
                Type = type,
                LanguageCode = DefaultLanguageCode,
                ExpirationMinutes = VerificationCodeExpirationMinutes
            },
            cancellationToken);

        notification.Complete();
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Código de seguridad registrado para {Purpose}.", type);
        }
    }
}