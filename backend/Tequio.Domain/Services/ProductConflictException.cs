namespace Tequio.Domain.Services;

/// <summary>
/// Exception thrown when a base product operation violates a uniqueness or lifecycle constraint,
/// such as registering a duplicate active product name or deactivating a product linked to active batches.
/// Translated to HTTP <c>409 Conflict</c>.
/// </summary>
/// <param name="message">Localized Spanish error message describing the product conflict.</param>
public sealed class ProductConflictException(string message) : InvalidOperationException(message);

/// <summary>
/// Exception thrown when an authenticated producer attempts to modify or deactivate a base product
/// owned by a different producer. Translated to HTTP <c>403 Forbidden</c>.
/// </summary>
/// <param name="message">Localized Spanish error message indicating forbidden product access.</param>
public sealed class ProductOwnershipException(string message) : UnauthorizedAccessException(message);