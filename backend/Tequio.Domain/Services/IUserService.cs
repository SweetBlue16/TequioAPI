using Microsoft.Extensions.Logging;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Contract for user profile management and buyer-to-producer role promotion workflows.
    /// </summary>
    public interface IUserService
    {
        /// <summary>
        /// Replaces the stored profile picture URL for the specified user.
        /// </summary>
        /// <param name="userId">Unique identifier of the authenticated user.</param>
        /// <param name="pictureUrl">Public HTTPS URL of the uploaded profile picture.</param>
        /// <returns>Task representing the asynchronous profile picture update.</returns>
        Task UpdateProfilePictureAsync(int userId, string pictureUrl);

        /// <summary>
        /// Retrieves the profile information of the specified user.
        /// </summary>
        /// <param name="userId">Unique identifier of the user.</param>
        /// <returns>User profile DTO containing contact info, biography, role, and profile picture URL.</returns>
        Task<UserProfileDto> GetUserProfileAsync(int userId);

        /// <summary>
        /// Updates the editable contact and biographic fields of the specified user's profile.
        /// </summary>
        /// <param name="userId">Unique identifier of the authenticated user.</param>
        /// <param name="request">Updated profile fields to persist.</param>
        /// <returns>Task representing the asynchronous profile update.</returns>
        Task UpdateUserProfileAsync(int userId, UpdateUserProfileDto request);

        /// <summary>
        /// Promotes an authenticated buyer account to the producer role.
        /// </summary>
        /// <param name="userId">Unique identifier of the target user.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
        /// <returns>Task representing the asynchronous role promotion.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="userId"/> is zero or negative.</exception>
        Task PromoteToProducerAsync(int userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Coordinates user profile queries, updates, and role promotions with <see cref="IUserRepository"/>.
    /// </summary>
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly ILogger<UserService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserService"/> class.
        /// </summary>
        /// <param name="userRepository">Repository executing user profile stored procedures.</param>
        /// <param name="logger">Structured logger for profile and role promotion events.</param>
        public UserService(IUserRepository userRepository, ILogger<UserService> logger)
        {
            _userRepository = userRepository;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<UserProfileDto> GetUserProfileAsync(int userId)
        {
            return await _userRepository.GetUserProfileAsync(userId);
        }

        /// <inheritdoc />
        public async Task UpdateProfilePictureAsync(int userId, string pictureUrl)
        {
            await _userRepository.UpdateProfilePictureAsync(userId, pictureUrl);
        }

        /// <inheritdoc />
        public async Task UpdateUserProfileAsync(int userId, UpdateUserProfileDto request)
        {
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Delegando actualización de perfil del usuario {UserId} al repositorio.", userId);
            }
            await _userRepository.UpdateUserProfileAsync(userId, request);
        }

        /// <inheritdoc />
        public async Task PromoteToProducerAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            if (userId <= 0)
            {
                throw new ArgumentException(ErrorMessages.RecordNotFound);
            }

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Iniciando solicitud para promover al usuario {UserId} a rol de productor.", userId);
            }

            await _userRepository.PromoteToProducerAsync(userId, cancellationToken);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Usuario {UserId} promovido exitosamente a rol de productor.", userId);
            }
        }
    }
}