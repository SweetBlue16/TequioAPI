using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers;

/// <summary>
/// Manages the shared catalog of physical delivery points where buyers pick up batch orders.
/// Read endpoints are publicly accessible, while creation, updates, and status changes are restricted
/// to administrators.
/// </summary>
/// <param name="service">Domain service encapsulating delivery point validation and persistence rules.</param>
[ApiController]
[Route("api/v1/delivery-points")]
[Produces("application/json")]
public sealed class DeliveryPointController(IDeliveryPointService service) : ControllerBase
{
    /// <summary>
    /// Retrieves a paginated list of physical delivery points from the shared catalog.
    /// </summary>
    /// <param name="pageIndex">One-based page number to retrieve (defaults to 1).</param>
    /// <param name="pageSize">Maximum number of delivery points per page (defaults to 10).</param>
    /// <returns>Paginated collection of delivery points and total record metadata.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync(int pageIndex = 1, int pageSize = 10)
    {
        return Ok(await service.ListAsync(pageIndex, pageSize));
    }

    /// <summary>
    /// Retrieves the full details and coordinates of a specific physical delivery point.
    /// </summary>
    /// <param name="id">Unique identifier of the delivery point.</param>
    /// <returns>Delivery point details including address, operating schedule, and coordinates.</returns>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(int id)
    {
        return Ok(await service.GetAsync(id));
    }

    /// <summary>
    /// Registers a new physical delivery point in the shared catalog.
    /// </summary>
    /// <remarks>
    /// Restricted to users with the <c>Admin</c> role. Rejects duplicate names or invalid geographic coordinates.
    ///
    /// Ejemplo de respuesta exitosa (201 Created):
    ///
    ///     {
    ///         "id": 7,
    ///         "mensaje": "Punto de entrega registrado."
    ///     }
    /// </remarks>
    /// <param name="dto">Delivery point name, address, reference notes, schedule, and latitude/longitude.</param>
    /// <returns>Identifier of the newly created delivery point and confirmation message.</returns>
    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync(SaveDeliveryPointDto dto)
    {
        int id = await service.SaveAsync(null, dto);
        return Created($"/api/v1/delivery-points/{id}", new { id, mensaje = "Punto de entrega registrado." });
    }

    /// <summary>
    /// Updates editable metadata of an existing physical delivery point without altering its active status.
    /// </summary>
    /// <remarks>
    /// Restricted to users with the <c>Admin</c> role.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Punto de entrega actualizado."
    ///     }
    /// </remarks>
    /// <param name="id">Unique identifier of the delivery point to update.</param>
    /// <param name="dto">Updated delivery point fields and coordinates.</param>
    /// <returns>Confirmation message indicating that the delivery point was updated.</returns>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAsync(int id, SaveDeliveryPointDto dto)
    {
        await service.SaveAsync(id, dto);
        return Ok(new { mensaje = "Punto de entrega actualizado." });
    }

    /// <summary>
    /// Logically deactivates a physical delivery point so it can no longer be assigned to new batches.
    /// </summary>
    /// <remarks>
    /// Deactivation is blocked with <c>409 Conflict</c> if the delivery point is currently linked to
    /// active batches or pending physical deliveries.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Punto de entrega desactivado."
    ///     }
    /// </remarks>
    /// <param name="id">Unique identifier of the delivery point to deactivate.</param>
    /// <returns>Confirmation message indicating that the delivery point was deactivated.</returns>
    [HttpPatch("{id:int}/deactive")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeactivateAsync(int id)
    {
        await service.SetStatusAsync(id, false);
        return Ok(new { mensaje = "Punto de entrega desactivado." });
    }

    /// <summary>
    /// Reactivates a previously deactivated delivery point without affecting historical batch associations.
    /// </summary>
    /// <remarks>
    /// Restricted to users with the <c>Admin</c> role.
    ///
    /// Ejemplo de respuesta exitosa (200 OK):
    ///
    ///     {
    ///         "mensaje": "Punto de entrega activado."
    ///     }
    /// </remarks>
    /// <param name="id">Unique identifier of the delivery point to activate.</param>
    /// <returns>Confirmation message indicating that the delivery point is active again.</returns>
    [HttpPatch("{id:int}/active")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateAsync(int id)
    {
        await service.SetStatusAsync(id, true);
        return Ok(new { mensaje = "Punto de entrega activado." });
    }
}