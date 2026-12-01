using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheSecret.Models.Entities;

public class CatalogAttribute
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public int? SubCategoryId { get; set; }
    public int? ProductTypeId { get; set; }
    public string Name { get; set; } = "";
    [JsonIgnore] public string ValuesJson { get; set; } = "[]";
    [NotMapped] public List<string> Values
    {
        get => JsonSerializer.Deserialize<List<string>>(ValuesJson) ?? [];
        set => ValuesJson = JsonSerializer.Serialize(value);
    }
    public bool UseForVariants { get; set; }
    public bool IsFilterable { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
}

public class ProductAttributeValue
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int AttributeId { get; set; }
    public string Value { get; set; } = "";
}
