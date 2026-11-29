namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a closed package belonging to an active batch.
    /// </summary>
    public class BatchPackageResponseDto
    {
        public int PackageId { get; set; }
        public int BatchId { get; set; }
        public string PackageName { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int AvailableQuantity { get; set; }
    }
}