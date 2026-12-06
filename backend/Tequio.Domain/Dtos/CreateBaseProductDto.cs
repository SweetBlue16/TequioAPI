using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos;

/// <summary>
/// Request payload for registering a new base product in a producer's catalog.
/// </summary>
public class CreateBaseProductDto
{
    /// <summary>
    /// Gets or sets the identifier of the product category (must be a positive integer).
    /// </summary>
    [Required(ErrorMessage = "La categoría es obligatoria.")]
    [Range(1, int.MaxValue, ErrorMessage = "El identificador de categoría no es válido.")]
    public int CategoryId { get; set; }

    /// <summary>
    /// Gets or sets the base product name (between 2 and 150 characters; unique among active products per producer).
    /// </summary>
    [Required(ErrorMessage = "El nombre del producto es obligatorio.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 150 caracteres.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a concise summary of the product's origin or artisanal characteristics (5 to 255 characters).
    /// </summary>
    [Required(ErrorMessage = "La descripción corta es obligatoria.")]
    [StringLength(255, MinimumLength = 5, ErrorMessage = "La descripción no debe exceder 255 caracteres.")]
    public string ShortDescription { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the optional public HTTPS URL of the product photograph (maximum 500 characters).
    /// </summary>
    [Url(ErrorMessage = "La URL de la imagen no tiene un formato válido.")]
    [StringLength(500, ErrorMessage = "La URL no puede exceder 500 caracteres.")]
    public string? ImageUrl { get; set; }

    /// <summary>
    /// Gets or sets the measurement unit used to sell the product (for example, kg, litro, or pieza; up to 50 characters).
    /// </summary>
    [Required(ErrorMessage = "La unidad de medida es obligatoria.")]
    [StringLength(50, MinimumLength = 1, ErrorMessage = "La unidad de medida no debe exceder 50 caracteres.")]
    public string MeasurementUnit { get; set; } = string.Empty;
}