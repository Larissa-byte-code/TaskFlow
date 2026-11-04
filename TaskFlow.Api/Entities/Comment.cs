using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskFlow.Entities
{
    public class Comment
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int TaskItemId { get; set; }
        public TaskItem TaskItem { get; set; } = null!;

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        // Vide pour un commentaire de départ, rempli pour une réponse.
        public int? ParentCommentId { get; set; }
        public Comment? ParentComment { get; set; }
        public List<Comment> Replies { get; set; } = new();

        [MaxLength(2000)]
        public required string Content { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}