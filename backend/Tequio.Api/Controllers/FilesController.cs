using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Domain.Constants;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Handles authenticated multimedia uploads to cloud storage for user profiles and product catalogs.
    /// </summary>
    [ApiController]
    [Route("api/v1/files")]
    [Authorize]
    [Produces("application/json")]
    public class FilesController : ControllerBase
    {
        private readonly IFileService _fileService;
        private readonly ILogger<FilesController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="FilesController"/> class.
        /// </summary>
        /// <param name="fileService">Domain service validating image format/size and delegating cloud upload.</param>
        /// <param name="logger">Structured logger for file upload operations.</param>
        public FilesController(IFileService fileService, ILogger<FilesController> logger)
        {
            _fileService = fileService;
            _logger = logger;
        }

        /// <summary>
        /// Validates and uploads an image file to Cloudinary, returning its publicly accessible HTTPS URL.
        /// </summary>
        /// <remarks>
        /// Accepts <c>multipart/form-data</c>. Rejects empty files, unsupported image extensions,
        /// or payloads exceeding the configured maximum file size.
        ///
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "Archivo subido exitosamente.",
        ///         "url": "https://res.cloudinary.com/tequio/image/upload/v1700000000/sample.jpg"
        ///     }
        /// </remarks>
        /// <param name="file">Image file sent as multipart form data.</param>
        /// <returns>Confirmation message along with the public URL of the stored image.</returns>
        [HttpPost("image")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> UploadImage(IFormFile file)
        {
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Petición de subida de archivo recibida: {FileName}, Tamaño: {Size} bytes.",
                    file?.FileName,
                    file?.Length);
            }

            if (file == null || file.Length == 0)
            {
                return BadRequest(new { error = ErrorMessages.InvalidImageFile });
            }

            using var stream = file.OpenReadStream();
            string url = await _fileService.UploadImageAsync(stream, file.FileName);

            return Ok(new
            {
                mensaje = "Archivo subido exitosamente.",
                url = url
            });
        }
    }
}