using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class Notification
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        // La personne qui reçoit la notification.
        public int RecipientId { get; set; }
        public User Recipient { get; set; } = null!;

        // La tâche concernée.
        public int TaskItemId { get; set; }
        public TaskItem TaskItem { get; set; } = null!;

        public NotificationType Type { get; set; }

        [MaxLength(500)]
        public required string Message { get; set; }

        // false = non lue (compte dans la pastille rouge), true = lue.
        public bool IsRead { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}