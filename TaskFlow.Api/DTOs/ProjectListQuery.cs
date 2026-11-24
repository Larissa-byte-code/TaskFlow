namespace TaskFlow.DTOs;

// Les paramètres de la liste des projets : la pagination (héritée), la recherche et le tri.
public class ProjectListQuery : PageQuery
{
    // Texte cherché dans le nom du projet.
    public string? Search { get; set; }

    // Les projets archivés sont exclus par défaut.
    public bool IncludeArchived { get; set; }

    // createdAt (par défaut), name ou dueDate.
    public string? SortBy { get; set; }

    // Du plus grand au plus petit (par défaut) ; desc=false pour l'ordre inverse.
    public bool Desc { get; set; } = true;
}