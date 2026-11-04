using System.ComponentModel.DataAnnotations;

namespace TaskFlow.DTOs;

public class CreateCommentRequest
{
    [Required, MaxLength(2000)]
    public string Content { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int? ParentCommentId { get; set; }
}