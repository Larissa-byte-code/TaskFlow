using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class TaskItem
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int ProjectId { get; set; }
        public Project Project { get; set; } = null!;
        [MaxLength(200)]
        public required string Title { get; set; }
        [MaxLength(4000)]
        public string? Description { get; set; }
        public TaskItemStatus Status { get; set; }
        public TaskPriority Priority { get; set; }
        public DateTime? DueDate { get; set; }
        public int CreatedById { get; set; }

        public User CreatedBy { get; set; } = null!;
        public int? AssigneeId { get; set; }
        public User? Assignee { get; set; }
        public required DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
        public List<TaskHistory> History { get; set; } = new();
        public List<Comment> Comments { get; set; } = new();
        public bool IsArchived { get; set; }
    }
}