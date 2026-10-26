
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class TaskHistory
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
         public int TaskItemId { get; set; }
        public TaskItem TaskItem { get; set; } = null!;
        public int ChangedById { get; set; }
        public User ChangedBy { get; set; } = null!;
        public TaskItemStatus FromStatus  { get; set; }
        public TaskItemStatus ToStatus  { get; set; }
        [MaxLength(1000)]
        public  string? Reason { get; set; }
        public DateTime ChangedAt { get; set; }




    }
}
