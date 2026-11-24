namespace TaskFlow.DTOs;

// Les paramètres de la liste des notifications : la pagination (héritée) et le filtre « non lues ».
public class NotificationListQuery : PageQuery
{
    // Seulement les notifications non lues.
    public bool UnreadOnly { get; set; }
}