
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
     public class User
     {
          [Key]
          [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
          public int Id { get; set; }
          [MaxLength(256)]
          public required string Email { get; set; }
          [MaxLength(100)]
          public required string DisplayName { get; set; }
          [MaxLength(256)]
          public required string PasswordHash { get; set; }
          public DateTime CreatedAt { get; set; }
          public List<TaskItem> CreatedTasks { get; set; } = new();
          public List<TaskItem> AssignedTasks { get; set; } = new();
          //dans quelles équipes suis-je ?
          public List<TeamMember> TeamMemberships { get; set; } = new();
          public List<ProjectMember> ProjectMemberships { get; set; } = new();
          



     }
}
