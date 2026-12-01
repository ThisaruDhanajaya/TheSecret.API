
using System.ComponentModel.DataAnnotations;

namespace TheSecret.API.DTOs.GiftBoxes;

public class CreateGiftBoxTemplateDto
{
    [RegularExpression("^(Gift|Chocolate)$")] public string BoxType { get; set; } = "Gift";
    public bool IsActive { get; set; } = true;
    public bool AllowCustomization { get; set; } = true;
    [Required, MaxLength(100)]
    public List<GiftBoxSelectionItemDto> DefaultItems { get; set; } = new();
    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    public string? Description { get; set; }
    public string? ImageUrl { get; set; }

    [Range(1, 10000000)]
    public decimal Budget { get; set; } = 10000;

    [Range(1, 10000000)]
    public decimal SellingPrice { get; set; } = 10000;

    [Range(1, 100)]
    public int MinItems { get; set; } = 1;

    [Range(1, 100)]
    public int MaxItems { get; set; } = 10;

    [Required, MaxLength(1000)]
    public List<int> AllowedProductIds { get; set; } = new();
}

public class GiftBoxSelectionItemDto
{
    public int ProductId { get; set; }

    [Range(1, 100)]
    public int Quantity { get; set; }
}

public class SaveCustomGiftBoxDto
{
    public int GiftBoxTemplateId { get; set; }

    [Required, MinLength(1), MaxLength(100)]
    public List<GiftBoxSelectionItemDto> Items
        { get; set; } = new();

    [MaxLength(1000)]
    public string? GiftMessage { get; set; }
    [MaxLength(150)]
    public string? RecipientName { get; set; }
    [MaxLength(30)]
    public string? RecipientPhone { get; set; }
}
