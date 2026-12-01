
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.ProductVariants;

public class CreateProductVariantDto
{
    [Required, MaxLength(100)]
    public string SKU { get; set; } = "";

    [Range(0, double.MaxValue)]
    public decimal Price { get; set; }

    public decimal? CompareAtPrice { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    // IDs of selected option values:
    // Red ID = 3, Medium ID = 8
    public List<int> OptionValueIds { get; set; } = new();
}

public class UpdateProductVariantDto
    : CreateProductVariantDto
{
}

public class ProductVariantOptionResponseDto
{
    public int OptionId { get; set; }
    public string OptionName { get; set; } = "";

    public int ValueId { get; set; }
    public string Value { get; set; } = "";
    public string? ColorHex { get; set; }
}

public class ProductVariantImageResponseDto
{
    public int Id { get; set; }
    public string ImageUrl { get; set; } = "";
    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
}

public class AddProductVariantImageDto
{
    [Required, MaxLength(2048)]
    public string ImageUrl { get; set; } = "";

    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
}

public class ProductVariantResponseDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }

    public string SKU { get; set; } = "";

    public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }

    public int StockQuantity { get; set; }
    public bool IsActive { get; set; }

    public List<ProductVariantOptionResponseDto> Options
        { get; set; } = new();

    public List<ProductVariantImageResponseDto> Images
        { get; set; } = new();
}
