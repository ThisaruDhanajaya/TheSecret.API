
using TheSecret.Models.DTOs.ProductVariants;

namespace TheSecret.Services.Interfaces;

public interface IProductVariantService
{
    Task<List<ProductOptionResponseDto>> GetOptionsAsync(
        int productId);

    Task<ProductOptionResponseDto> CreateOptionAsync(
        int productId,
        CreateProductOptionDto dto);

    Task<ProductOptionResponseDto> UpdateOptionAsync(
        int optionId,
        UpdateProductOptionDto dto);

    Task DeleteOptionAsync(int optionId);

    Task<ProductOptionValueResponseDto> AddOptionValueAsync(
        int optionId,
        CreateProductOptionValueDto dto);

    Task<ProductOptionValueResponseDto> UpdateOptionValueAsync(
        int valueId,
        UpdateProductOptionValueDto dto);

    Task DeleteOptionValueAsync(int valueId);

    Task<List<ProductVariantResponseDto>> GetVariantsAsync(
        int productId,
        bool activeOnly = false);

    Task<ProductVariantResponseDto> CreateVariantAsync(
        int productId,
        CreateProductVariantDto dto);

    Task<ProductVariantResponseDto> UpdateVariantAsync(
        int variantId,
        UpdateProductVariantDto dto);

    Task DeleteVariantAsync(int variantId);

    Task<ProductVariantImageResponseDto> AddImageAsync(
        int variantId,
        AddProductVariantImageDto dto);

    Task DeleteImageAsync(int imageId);

    Task SetVariantsEnabledAsync(
        int productId,
        bool enabled);
}
