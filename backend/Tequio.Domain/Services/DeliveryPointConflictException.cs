namespace Tequio.Domain.Services;

/// <summary>
/// Exception thrown when a physical delivery point operation violates a uniqueness or association rule,
/// such as duplicating a delivery point name within the same municipality or deactivating a point
/// linked to active batches. Translated to HTTP <c>409 Conflict</c>.
/// </summary>
/// <param name="message">Localized Spanish error message describing the delivery point conflict.</param>
public sealed class DeliveryPointConflictException(string message) : Exception(message);