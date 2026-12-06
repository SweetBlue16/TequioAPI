using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Api.Validators;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Exposes REST endpoints to browse, register, and logically deactivate producer base products.
    /// </summary>
    /// <param name="productService">Domain service handling base product catalog rules.</param>
    /// <param name="logger">Structured logger for product catalog events.</param>
    [ApiController]
    [Route("api/v1/products")]
    [Produces("application/json")]
    public class ProductController(IProductService productService, ILogger<ProductController> logger)
        : ControllerBase
    {
        /// <summary>
        /// Retrieves a paginated list of active base products belonging to a specific producer.
        /// </summary>
        /// <param name="producerId">Numeric user identifier of the producer.</param>
        /// <param name="pageIndex">One-based page index provided as query parameter.</param>
        /// <param name="pageSize">Maximum number of products returned per page.</param>
        /// <returns>Paginated collection of base products owned by the specified producer.</returns>
        [HttpGet("producers/{producerId}")]
        [ProducesResponseType(typeof(ProductPageDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetProductsFromProducerAsync(
            [FromRoute] string producerId,
            [FromQuery] string pageIndex,
            [FromQuery] string pageSize)
        {
            var id = StringConverter.ToInt(producerId, "producerId");
            var index = StringConverter.ToInt(pageIndex, "pageIndex");
            var size = StringConverter.ToInt(pageSize, "pageSize");

            NumberValidator.ValidateGreaterOrEqualToZero(id, "producerId");
            PageValidator.ValidatePageArguments(index, size);

            // Traduce la paginación base 1 del cliente a base 0 para el Stored Procedure
            var dbPageIndex = index - 1;

            var page = await productService.GetProductsFromProducer(id, dbPageIndex, size);
            return Ok(page);
        }

        /// <summary>
        /// Retrieves a paginated list of active base products filtered by product category.
        /// </summary>
        /// <param name="categoryId">Numeric identifier of the product category.</param>
        /// <param name="pageIndex">One-based page index provided as query parameter.</param>
        /// <param name="pageSize">Maximum number of products returned per page.</param>
        /// <returns>Paginated collection of base products matching the specified category.</returns>
        [HttpGet("category/{categoryId}")]
        [ProducesResponseType(typeof(ProductPageDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetProductsByCategoryAsync(
            [FromRoute] string categoryId,
            [FromQuery] string pageIndex,
            [FromQuery] string pageSize)
        {
            var id = StringConverter.ToInt(categoryId, "categoryId");
            var index = StringConverter.ToInt(pageIndex, "pageIndex");
            var size = StringConverter.ToInt(pageSize, "pageSize");

            NumberValidator.ValidateGreaterOrEqualToZero(id, "categoryId");
            PageValidator.ValidatePageArguments(index, size);

            // Traduce la paginación base 1 del cliente a base 0 para el Stored Procedure
            var dbPageIndex = index - 1;

            var page = await productService.GetProductsByCategory(id, dbPageIndex, size);
            return Ok(page);
        }

        /// <summary>
        /// Registers a new base product in the authenticated producer's catalog.
        /// </summary>
        /// <remarks>
        /// Requires the <c>Producer</c> role. Rejects invalid category references or duplicate product names
        /// for the same producer.
        ///
        /// Ejemplo de respuesta exitosa (201 Created):
        ///
        ///     {
        ///         "mensaje": "Producto registrado exitosamente.",
        ///         "productId": 15
        ///     }
        /// </remarks>
        /// <param name="dto">Base product name, description, unit of measure, category, and image URL.</param>
        /// <returns>Confirmation message and identifier of the newly created base product.</returns>
        [HttpPost]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateBaseProductAsync([FromBody] CreateBaseProductDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            int producerId = User.GetUserId();
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "El productor {ProducerId} solicitó el registro del producto base '{ProductName}'.",
                    producerId,
                    dto.Name);
            }

            int createdProductId = await productService.CreateBaseProductAsync(producerId, dto);

            return StatusCode(
                StatusCodes.Status201Created,
                new
                {
                    mensaje = "Producto registrado exitosamente.",
                    productId = createdProductId
                });
        }

        /// <summary>
        /// Logically deactivates a base product owned by the authenticated producer.
        /// </summary>
        /// <remarks>
        /// Deactivation is rejected with <c>409 Conflict</c> if the base product is currently associated
        /// with one or more active crowd-buying batches.
        ///
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "Producto desactivado exitosamente."
        ///     }
        /// </remarks>
        /// <param name="productId">Numeric identifier of the base product to deactivate.</param>
        /// <returns>Confirmation message indicating that the product was logically deactivated.</returns>
        [HttpPatch("{productId}/deactive")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> DeactivateBaseProductAsync([FromRoute] string productId)
        {
            var id = StringConverter.ToInt(productId, "productId");
            NumberValidator.ValidateGreaterOrEqualToZero(id, "productId");

            int producerId = User.GetUserId();
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "El productor {ProducerId} solicitó la desactivación del producto base {ProductId}.",
                    producerId,
                    id);
            }

            await productService.DeactivateBaseProductAsync(id, producerId);

            return Ok(new
            {
                mensaje = "Producto desactivado exitosamente."
            });
        }
    }
}