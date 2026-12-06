using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories
{
    /// <summary>
    /// Data access contract for stored procedures managing user profiles and role promotions.
    /// </summary>
    public interface IUserRepository
    {
        /// <summary>
        /// Replaces the stored profile picture URL for the specified user.
        /// </summary>
        /// <param name="userId">Unique identifier of the user.</param>
        /// <param name="profilePictureUrl">Public HTTPS URL of the uploaded profile image.</param>
        /// <returns>Task representing the asynchronous profile picture update.</returns>
        Task UpdateProfilePictureAsync(int userId, string profilePictureUrl);

        /// <summary>
        /// Retrieves the profile details of the specified user.
        /// </summary>
        /// <param name="userId">Unique identifier of the user.</param>
        /// <returns>User profile DTO containing contact info, biography, role, and picture URL.</returns>
        Task<UserProfileDto> GetUserProfileAsync(int userId);

        /// <summary>
        /// Updates the editable contact and biographic fields of the specified user's profile.
        /// </summary>
        /// <param name="userId">Unique identifier of the user.</param>
        /// <param name="request">Updated profile fields to persist.</param>
        /// <returns>Task representing the asynchronous profile update.</returns>
        Task UpdateUserProfileAsync(int userId, UpdateUserProfileDto request);

        /// <summary>
        /// Promotes a verified buyer account to the producer role in persistent storage.
        /// </summary>
        /// <param name="userId">Unique identifier of the buyer account to promote.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
        /// <returns>Task representing the asynchronous role promotion.</returns>
        Task PromoteToProducerAsync(int userId, CancellationToken cancellationToken = default);
    }
}