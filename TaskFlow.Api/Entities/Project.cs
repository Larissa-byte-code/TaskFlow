
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class Project
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public  required string Name { get; set; }
        public   string ? Description { get; set; } 
        public  DateTime ? StartDate { get; set; }
        public DateTime ? DueDate { get; set; }
        public bool IsArchived { get; set; }
        public DateTime CreatedAt { get; set; }
        public int CreatedById { get; set; }
        public User CreatedBy { get; set; } = null!;
        public List <TaskItem > Tasks {get; set;}=new();
       
    
 

    }
}
