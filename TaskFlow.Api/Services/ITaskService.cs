using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface ITaskService
{
    Task<TaskResponse> CreateAsync(int projectId, CreateTaskRequest request);

    Task<PagedResponse<TaskResponse>> ListByProjectAsync(int projectId, TaskListQuery? query = null);

    Task<TaskResponse> GetByIdAsync(int id);

    Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request);

    Task ArchiveAsync(int id);

    Task<TaskResponse> AssignAsync(int id, AssignTaskRequest request);

    Task<TaskResponse> ChangeStatusAsync(int id, ChangeStatusRequest request);
    Task<List<TaskHistoryResponse>> GetHistoryAsync(int id);
}