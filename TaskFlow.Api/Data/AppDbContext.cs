using Microsoft.EntityFrameworkCore;
using TaskFlow.Entities;

namespace TaskFlow.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Project> Projects => Set<Project>();
        public DbSet<TaskItem> TaskItems => Set<TaskItem>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // une tâche a UN créateur ; un utilisateur a PLUSIEURS tâches créées
            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.CreatedBy)
                .WithMany(u => u.CreatedTasks)
                .HasForeignKey(t => t.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            // une tâche a UN assigné (facultatif) ; un utilisateur a PLUSIEURS tâches assignées
            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.Assignee)
                .WithMany(u => u.AssignedTasks)
                .HasForeignKey(t => t.AssigneeId)
                .OnDelete(DeleteBehavior.Restrict);

            // un projet a UN créateur ; l'utilisateur n'a pas de liste de projets (WithMany vide)
            modelBuilder.Entity<Project>()
                .HasOne(p => p.CreatedBy)
                .WithMany()
                .HasForeignKey(p => p.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
            //Pour l’entité User, crée un index sur Email, qui doit être unique. »
             modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();
            //Clé composé TeamMember qui fait que soit un cle primaire ici
             modelBuilder.Entity<TeamMember>()
                .HasKey(x => new { x.TeamId, x.UserId });
                
                
        }
    }
}