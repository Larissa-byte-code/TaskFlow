namespace TaskFlow.DTOs;

// Paramètres de pagination communs à toutes les listes.
// Les valeurs aberrantes sont corrigées au lieu de provoquer une erreur.
public class PageQuery
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 50;

    private int _page = 1;
    private int _pageSize = DefaultPageSize;

    public int Page
    {
        get => _page;
        set => _page = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value < 1 ? DefaultPageSize : Math.Min(value, MaxPageSize);
    }
}