//liste des services proposés.
using TaskFlow.DTOs;

namespace TaskFlow.Services;
//Le mot-clé interface signifie que tu déclares les méthodes 
// que le service doit fournir, mais pas encore leur fonctionnement

public interface IProjectService
{
    Task<ProjectResponse> CreateAsync(CreateProjectRequest request);

    Task<ProjectResponse> GetByIdAsync(int id);

    Task<List<ProjectResponse>> ListAsync();

    Task<ProjectResponse> UpdateAsync( int id,  UpdateProjectRequest request);

    Task ArchiveAsync(int id);
}
