
using System.ComponentModel.DataAnnotations;

namespace TheSecret.Models.DTOs.Support;

public sealed class CreateOrderQuestionRequest
{
    public int? OrderItemId { get; set; }

    [Required, StringLength(2000, MinimumLength = 1)]
    public string Question { get; set; } = "";
}

public sealed class CreateQuestionReplyRequest
{
    public bool IsInternal { get; set; }
    [Required, StringLength(4000, MinimumLength = 1)]
    public string Message { get; set; }

    public CreateQuestionReplyRequest()
    {
        Message = "";
    }
}

public sealed class AssignVendorRequest
{
    [Range(1, int.MaxValue)]
    public int VendorId { get; set; }
}

public sealed class UpdateQuestionStatusRequest
{
    [Required]
    public string Status { get; set; } = "";
}

public sealed class SaveFaqRequest
{
    [Required, MaxLength(100)]
    public string Category { get; set; } = "General";

    [Required, MaxLength(500)]
    public string Question { get; set; } = "";

    [Required, MaxLength(4000)]
    public string Answer { get; set; } = "";

    public bool IsPublished { get; set; } = true;
    public int DisplayOrder { get; set; }
}

public sealed class QuestionReplyResponse
{
    public int Id { get; set; }
    public int SenderId { get; set; }
    public string SenderRole { get; set; } = "";
    public string Message { get; set; } = "";
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class OrderQuestionResponse
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? OrderItemId { get; set; }
    public int CustomerId { get; set; }
    public string Question { get; set; } = "";
    public string Status { get; set; } = "";
    public int? AssignedVendorId { get; set; }
    public DateTime CreatedAt { get; set; }

    public List<QuestionReplyResponse> Replies { get; set; } = new();
}
