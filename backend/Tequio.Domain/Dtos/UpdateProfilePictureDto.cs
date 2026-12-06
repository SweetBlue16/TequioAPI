using System.ComponentModel.DataAnnotations;
using Tequio.Domain.Constants;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload used to update the authenticated user's profile picture URL.
    /// </summary>
    public class UpdateProfilePictureDto
    {
        /// <summary>
        /// Gets or sets the public HTTPS URL of the uploaded profile image.
        /// </summary>
        [Required(ErrorMessage = ErrorMessages.RequiredImageUrl)]
        [Url(ErrorMessage = ErrorMessages.InvalidUrl)]
        public string PictureUrl { get; set; } = string.Empty;
    }
}