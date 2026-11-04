namespace TaskFlow.DTOs;

public class CommentResponse
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public int? ParentCommentId { get; set; }
    public string Content { get; set; } = "";
    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}