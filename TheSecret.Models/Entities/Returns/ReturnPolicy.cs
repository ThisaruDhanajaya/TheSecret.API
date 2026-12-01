
using System.ComponentModel.DataAnnotations;

namespace TheSecret.API.Models.Returns;

public enum ReturnPolicyScope
{
    Store = 0,
    Category = 1,
    Subcategory = 2,
    Product = 3
}

public class ReturnPolicy
{
    public int Id { get; set; }

    public ReturnPolicyScope Scope { get; set; }

    // 0 = store policy; otherwise related entity ID
    public int TargetId { get; set; }

    public bool IsReturnable { get; set; } = true;

    [Range(0, 365)]
    public int ReturnDays { get; set; } = 14;

    public bool AllowDamaged { get; set; } = true;
    public bool AllowWrongItem { get; set; } = true;
    public bool AllowDefective { get; set; } = true;
    public bool AllowChangeOfMind { get; set; } = false;

    public bool RequiresImages { get; set; } = true;
    public bool RequiresPickup { get; set; } = false;
    public bool AllowReplacement { get; set; } = true;
    public bool AllowPartialRefund { get; set; } = true;

    public string? PolicyDescription { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
