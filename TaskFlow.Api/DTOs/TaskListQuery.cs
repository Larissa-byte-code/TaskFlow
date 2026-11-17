using TaskFlow.Entities;

namespace TaskFlow.DTOs;

// Les paramètres de la liste des tâches : la pagination (héritée), les filtres et le tri.
public class TaskListQuery : PageQuery
{
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }

    // Tâches affectées à cette personne.
    public int? AssigneeId { get; set; }

    // Raccourci : seulement mes tâches.
    public bool Mine { get; set; }

    // Texte cherché dans le titre.
    public string? Search { get; set; }

    // Les tâches archivées sont incluses par défaut, comme avant.
    public bool IncludeArchived { get; set; } = true;

    // Critère de tri : createdAt (par défaut), dueDate, priority ou title.
    public string? SortBy { get; set; }

    // Du plus grand au plus petit (par défaut) ; desc=false pour l'ordre inverse.
    public bool Desc { get; set; } = true;
}