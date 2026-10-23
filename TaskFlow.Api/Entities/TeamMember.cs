
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class TeamMember
    {
        
        
        public  int  TeamId { get; set; }
        public Team Team { get; set; } = null!;
        
        public   int  UserId { get; set; } 
        
        public User User { get; set; } = null!;
        public TeamRole Role { get; set; }
        //Une personne a un seul rôle dans une équipe, pas plusieurs
        public  DateTime JoinedAt { get; set; }
        
       
       
    
 

    }
}
