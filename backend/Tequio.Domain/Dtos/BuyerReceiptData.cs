namespace Tequio.Domain.Dtos;

/// <summary>Persisted purchase details available to the owner of an eligible receipt.</summary>
public sealed record BuyerReceiptData(int OrderId, string BatchName, decimal TotalPaid, DateTime TransactionDate);
