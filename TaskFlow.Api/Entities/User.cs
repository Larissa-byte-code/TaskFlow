
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
     public class User
     {
          [Key]
          [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
          public int Id { get; set; }

          public required string Email { get; set; }
          public required string DisplayName { get; set; }
          public required string PasswordHash { get; set; }
          public DateTime CreatedAt { get; set; }
          public List<TaskItem> CreatedTasks { get; set; } = new();
          public List<TaskItem> AssignedTasks { get; set; } = new();


     }
}
