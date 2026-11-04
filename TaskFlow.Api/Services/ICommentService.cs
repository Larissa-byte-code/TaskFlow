using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface ICommentService
{
    Task<CommentResponse> AddAsync(int taskId, CreateCommentRequest request);

    Task<List<CommentResponse>> ListByTaskAsync(int taskId);
}