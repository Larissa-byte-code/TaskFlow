
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class ProjectMember
    {


        public int ProjectId { get; set; }
        public Project Project { get; set; } = null!;

        public int UserId { get; set; }

        public User User { get; set; } = null!;
        public ProjectRole Role { get; set; }

        public DateTime JoinedAt { get; set; }






    }
}
