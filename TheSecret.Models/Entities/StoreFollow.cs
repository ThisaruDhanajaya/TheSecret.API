namespace TheSecret.Models.Entities;

public class StoreFollow
{
    public int Id { get; set; }
    public int StoreId { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
