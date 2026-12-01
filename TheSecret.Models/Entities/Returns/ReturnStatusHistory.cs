
namespace TheSecret.API.Models.Returns;

public class ReturnStatusHistory
{
    public int Id { get; set; }

    public int ProductReturnId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public ProductReturn ProductReturn { get; set; } = null!;

    public ReturnStatus? FromStatus { get; set; }
    public ReturnStatus ToStatus { get; set; }

    public string ChangedBy { get; set; } = "";
    public string? Notes { get; set; }

    public DateTime ChangedAt { get; set; }
        = DateTime.UtcNow;
}

