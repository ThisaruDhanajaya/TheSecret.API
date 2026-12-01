
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.ProductVariants;

public class CreateProductOptionDto
{
    [Required, MaxLength(60)]
    public string Name { get; set; } = "";

    public bool IsRequired { get; set; } = true;
    public int DisplayOrder { get; set; }
}

public class UpdateProductOptionDto : CreateProductOptionDto
{
}

public class CreateProductOptionValueDto
{
    [Required, MaxLength(100)]
    public string Value { get; set; } = "";

    public string? ColorHex { get; set; }
    public string? ImageUrl { get; set; }

    public int DisplayOrder { get; set; }
}

public class UpdateProductOptionValueDto
    : CreateProductOptionValueDto
{
}

public class ProductOptionValueResponseDto
{
    public int Id { get; set; }
    public string Value { get; set; } = "";
    public string? ColorHex { get; set; }
    public string? ImageUrl { get; set; }
    public int DisplayOrder { get; set; }
}

public class ProductOptionResponseDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }

    public string Name { get; set; } = "";

    public bool IsRequired { get; set; }
    public int DisplayOrder { get; set; }

    public List<ProductOptionValueResponseDto> Values
        { get; set; } = new();
}
