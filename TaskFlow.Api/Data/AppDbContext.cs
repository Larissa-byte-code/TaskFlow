using Microsoft.EntityFrameworkCore;
using TaskFlow.Entities;

namespace TaskFlow.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // ---------- LES TABLES ----------
        // Un DbSet = une table. Le nom de la propriété devient le nom de la table dans SQL Server.
        public DbSet<User> Users => Set<User>();
        public DbSet<Project> Projects => Set<Project>();
        public DbSet<TaskItem> TaskItems => Set<TaskItem>();
        public DbSet<Team> Teams => Set<Team>();
        public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
        public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
        public DbSet<TaskHistory> TaskHistories => Set<TaskHistory>();
        public DbSet<Comment> Comments => Set<Comment>();
        public DbSet<Notification> Notifications => Set<Notification>();

        // ---------- LES RÈGLES QUE LES PROPRIÉTÉS NE PEUVENT PAS EXPRIMER ----------
        // Comment lire un bloc de relation :
        //   HasOne(...)       "cette entité a UN ..."
        //   WithMany(...)     "... qui, de l'autre côté, en a PLUSIEURS" (vide si l'autre côté n'a pas de liste)
        //   HasForeignKey(..) "le numéro de ce lien est stocké dans cette colonne"
        //   OnDelete(..)      "que se passe-t-il si on supprime l'élément de l'autre côté ?"
        //                      Restrict = la suppression est REFUSÉE tant qu'il reste des lignes liées
        // Non écrits ici (reconnus automatiquement, suppression en cascade par défaut) :
        //   TeamMember -> Team, ProjectMember -> Project, TaskItem -> Project, TaskHistory -> TaskItem,
        //   Comment -> TaskItem
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // ===== TÂCHES =====

            // 1. Tâche -> créateur.
            //    Une tâche a UN créateur (CreatedBy) ; un utilisateur a PLUSIEURS tâches créées (CreatedTasks).
            //    Restrict : on ne peut pas supprimer un utilisateur qui a créé des tâches.
            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.CreatedBy)
                .WithMany(u => u.CreatedTasks)
                .HasForeignKey(t => t.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            // 2. Tâche -> personne assignée.
            //    Une tâche a UN assigné, facultatif (AssigneeId peut être vide) ;
            //    un utilisateur a PLUSIEURS tâches assignées (AssignedTasks).
            //    Ce bloc et le précédent doivent exister tous les deux : EF Core ne peut pas deviner
            //    quelle liste de User correspond à quel lien.
            modelBuilder.Entity<TaskItem>()
                .HasOne(t => t.Assignee)
                .WithMany(u => u.AssignedTasks)
                .HasForeignKey(t => t.AssigneeId)
                .OnDelete(DeleteBehavior.Restrict);

            // 11. Historique -> auteur du changement.
            //     Une ligne d'historique a UN auteur (ChangedBy). User n'a pas de liste d'historiques,
            //     donc WithMany() reste vide. Restrict : on garde la trace même si on voulait supprimer le compte.
            modelBuilder.Entity<TaskHistory>()
                .HasOne(th => th.ChangedBy)
                .WithMany()
                .HasForeignKey(th => th.ChangedById)
                .OnDelete(DeleteBehavior.Restrict);

            // ===== COMMENTAIRES =====

            // 12. Commentaire -> auteur.
            //     Un commentaire a UN auteur ; User n'a pas de liste de commentaires, donc WithMany() reste vide.
            //     Restrict : on ne peut pas supprimer un utilisateur qui a écrit des commentaires.
            //     Sans cette ligne, SQL Server refuserait la base (plusieurs chemins de suppression en cascade).
            modelBuilder.Entity<Comment>()
                .HasOne(c => c.Author)
                .WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // 13. Commentaire -> commentaire parent (la réponse pointe vers le message auquel elle répond).
            //     Un commentaire a UN parent, facultatif (vide pour un commentaire de départ) ;
            //     un commentaire a PLUSIEURS réponses (Replies).
            //     Restrict : on ne peut pas supprimer un commentaire qui a encore des réponses.
            modelBuilder.Entity<Comment>()
                .HasOne(c => c.ParentComment)
                .WithMany(c => c.Replies)
                .HasForeignKey(c => c.ParentCommentId)
                .OnDelete(DeleteBehavior.Restrict);
                        // ===== NOTIFICATIONS =====

            // 14. Notification -> destinataire.
            //     Une notification a UN destinataire ; User n'a pas de liste de notifications, donc WithMany() reste vide.
            //     Restrict : on ne peut pas supprimer un utilisateur qui a encore des notifications.
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Recipient)
                .WithMany()
                .HasForeignKey(n => n.RecipientId)
                .OnDelete(DeleteBehavior.Restrict);

            // 15. Index sur (destinataire, lu ou non).
            //     La question la plus fréquente sera « combien de notifications non lues pour cette personne ? » :
            //     cet index permet à SQL Server d'y répondre sans parcourir toute la table.
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.RecipientId, n.IsRead });

            // ===== UTILISATEURS =====

            // 4. Un seul compte par adresse e-mail.
            //    Un index accélère la recherche par e-mail ; IsUnique() refuse les doublons.
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // ===== PROJETS =====

            // 3. Projet -> créateur.
            //    Un projet a UN créateur ; User n'a pas de liste de projets créés, donc WithMany() reste vide.
            modelBuilder.Entity<Project>()
                .HasOne(p => p.CreatedBy)
                .WithMany()
                .HasForeignKey(p => p.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            // 10. Projet -> équipe.
            //     Un projet appartient à UNE équipe ; une équipe a PLUSIEURS projets (Projects).
            //     Restrict : on ne peut pas supprimer une équipe qui a encore des projets.
            modelBuilder.Entity<Project>()
                .HasOne(p => p.Team)
                .WithMany(t => t.Projects)
                .HasForeignKey(p => p.TeamId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===== ÉQUIPES =====

            // 9. Équipe -> créateur.
            //    Une équipe a UN créateur ; User n'a pas de liste d'équipes créées, donc WithMany() reste vide.
            modelBuilder.Entity<Team>()
                .HasOne(t => t.CreatedBy)
                .WithMany()
                .HasForeignKey(t => t.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            // 5. TeamMember : clé composée.
            //    Il n'y a pas de colonne Id : la PAIRE (TeamId, UserId) identifie la ligne.
            //    Conséquence : une même personne ne peut figurer qu'UNE fois dans une même équipe.
            modelBuilder.Entity<TeamMember>()
                .HasKey(tm => new { tm.TeamId, tm.UserId });

            // 6. TeamMember -> utilisateur.
            //    Un TeamMember a UN utilisateur ; l'utilisateur a PLUSIEURS appartenances (TeamMemberships).
            //    Restrict : on ne peut pas supprimer un utilisateur qui est encore membre d'une équipe.
            modelBuilder.Entity<TeamMember>()
                .HasOne(tm => tm.User)
                .WithMany(u => u.TeamMemberships)
                .HasForeignKey(tm => tm.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===== MEMBRES DE PROJET =====

            // 7. ProjectMember : clé composée.
            //    La PAIRE (ProjectId, UserId) identifie la ligne : une personne ne peut figurer
            //    qu'UNE fois sur un même projet (avec un seul rôle).
            modelBuilder.Entity<ProjectMember>()
                .HasKey(pm => new { pm.ProjectId, pm.UserId });

            // 8. ProjectMember -> utilisateur.
            //    Un ProjectMember a UN utilisateur ; l'utilisateur a PLUSIEURS participations (ProjectMemberships).
            //    Restrict : on ne peut pas supprimer un utilisateur qui participe encore à un projet.
            modelBuilder.Entity<ProjectMember>()
                .HasOne(pm => pm.User)
                .WithMany(u => u.ProjectMemberships)
                .HasForeignKey(pm => pm.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}