using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using Xunit;

namespace TaskFlow.Tests;

public class NotificationTests : ServiceTestBase
{
    // ---------- QUI EST NOTIFIÉ ----------

    // TEST 1 : l'affectation prévient le développeur désigné.
    [Fact]
    public async Task L_affectation_notifie_le_developpeur_designe()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateTaskAsync(context, projectId);

        await CreateTaskService(context).AssignAsync(
            taskId, new AssignTaskRequest { AssigneeId = devId });

        var notification = Assert.Single(await GetNotificationsAsync(devId));

        Assert.Equal(NotificationType.TacheAffectee, notification.Type);
        Assert.Equal(taskId, notification.TaskItemId);
        Assert.False(notification.IsRead);
        Assert.Contains("Rasoa", notification.Message);

        // Le chef, lui, n'est pas prévenu de sa propre action.
        Assert.Empty(await GetNotificationsAsync(ChefId));
    }

    // TEST 2 : un chef qui s'affecte la tâche ne se notifie pas lui-même.
    [Fact]
    public async Task S_affecter_une_tache_a_soi_meme_ne_notifie_personne()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var taskId = await CreateTaskAsync(context, projectId);

        await CreateTaskService(context).AssignAsync(
            taskId, new AssignTaskRequest { AssigneeId = ChefId });

        Assert.Empty(await GetNotificationsAsync(ChefId));
    }

    // TEST 3 : un changement de statut par le développeur prévient le chef.
    [Fact]
    public async Task Un_changement_de_statut_par_le_developpeur_notifie_le_chef()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        await ClearNotificationsAsync(context);

        await MoveAsync(
            CreateTaskService(context, devId), taskId, TaskItemStatus.PriseEnMain);

        var notification = Assert.Single(await GetNotificationsAsync(ChefId));

        Assert.Equal(NotificationType.StatutModifie, notification.Type);
        Assert.Contains("Hery", notification.Message);
        Assert.Empty(await GetNotificationsAsync(devId));
    }

    // TEST 4 : un changement de statut par le chef prévient le développeur.
    [Fact]
    public async Task Un_changement_de_statut_par_le_chef_notifie_le_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        await ClearNotificationsAsync(context);

        await MoveAsync(
            CreateTaskService(context), taskId, TaskItemStatus.PriseEnMain);

        var notification = Assert.Single(await GetNotificationsAsync(devId));

        Assert.Equal(NotificationType.StatutModifie, notification.Type);
        Assert.Empty(await GetNotificationsAsync(ChefId));
    }

    // TEST 5 : le renvoi d'une tâche prévient le développeur, avec le motif.
    [Fact]
    public async Task Le_renvoi_d_une_tache_notifie_le_developpeur_avec_le_motif()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        var chefService = CreateTaskService(context);

        await MoveAsync(chefService, taskId, TaskItemStatus.PriseEnMain);
        await MoveAsync(chefService, taskId, TaskItemStatus.TestEnCours);
        await MoveAsync(chefService, taskId, TaskItemStatus.Termine);
        await ClearNotificationsAsync(context);

        await MoveAsync(
            chefService, taskId, TaskItemStatus.PriseEnMain,
            "Le bouton est mal aligné");

        var notification = Assert.Single(await GetNotificationsAsync(devId));

        Assert.Equal(NotificationType.TacheRenvoyee, notification.Type);
        Assert.Contains("Le bouton est mal aligné", notification.Message);
    }

    // TEST 6 : un commentaire du chef prévient le développeur.
    [Fact]
    public async Task Un_commentaire_du_chef_notifie_le_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        await ClearNotificationsAsync(context);

        await CreateCommentService(context).AddAsync(
            taskId,
            new CreateCommentRequest { Content = "Utilise le bleu de la charte." });

        var notification = Assert.Single(await GetNotificationsAsync(devId));

        Assert.Equal(NotificationType.NouveauCommentaire, notification.Type);
        Assert.Contains("a commenté", notification.Message);
        Assert.Empty(await GetNotificationsAsync(ChefId));
    }

    // TEST 7 : une réponse du développeur prévient le chef.
    [Fact]
    public async Task Une_reponse_du_developpeur_notifie_le_chef()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        var first = await CreateCommentService(context).AddAsync(
            taskId,
            new CreateCommentRequest { Content = "Utilise le bleu de la charte." });

        await ClearNotificationsAsync(context);

        await CreateCommentService(context, devId).AddAsync(
            taskId,
            new CreateCommentRequest
            {
                Content = "D'accord.",
                ParentCommentId = first.Id
            });

        var notification = Assert.Single(await GetNotificationsAsync(ChefId));

        Assert.Equal(NotificationType.NouveauCommentaire, notification.Type);
        Assert.Contains("a répondu", notification.Message);
        Assert.Empty(await GetNotificationsAsync(devId));
    }

    // TEST 8 : une action refusée ne crée aucune notification.
    [Fact]
    public async Task Une_action_refusee_ne_cree_aucune_notification()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        var chefService = CreateTaskService(context);

        await MoveAsync(chefService, taskId, TaskItemStatus.PriseEnMain);
        await MoveAsync(chefService, taskId, TaskItemStatus.TestEnCours);
        await MoveAsync(chefService, taskId, TaskItemStatus.Termine);
        await ClearNotificationsAsync(context);

        // Le développeur n'a pas le droit de livrer.
        await Assert.ThrowsAsync<ForbiddenException>(
            () => MoveAsync(
                CreateTaskService(context, devId), taskId, TaskItemStatus.Livre));

        Assert.Empty(await GetNotificationsAsync(ChefId));
        Assert.Empty(await GetNotificationsAsync(devId));
    }

    // ---------- LECTURE ET GESTION ----------

    // TEST 9 : le compteur ne compte que mes notifications non lues.
    [Fact]
    public async Task CountUnreadAsync_ne_compte_que_mes_notifications_non_lues()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await CreateAssignedTaskAsync(context, projectId, devId, "Première tâche");
        await CreateAssignedTaskAsync(context, projectId, devId, "Deuxième tâche");

        var devService = CreateNotificationService(context, devId);

        Assert.Equal(2, await devService.CountUnreadAsync());

        var first = (await GetNotificationsAsync(devId)).First();
        await devService.MarkAsReadAsync(first.Id);

        Assert.Equal(1, await devService.CountUnreadAsync());
        Assert.Equal(0, await CreateNotificationService(context, ChefId).CountUnreadAsync());
    }

    // TEST 10 : la liste est du plus récent au plus ancien, et peut filtrer les non lues.
    // TEST 10 : la liste est du plus récent au plus ancien, et peut filtrer les non lues.
    [Fact]
    public async Task ListAsync_renvoie_mes_notifications_les_plus_recentes_d_abord()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await CreateAssignedTaskAsync(context, projectId, devId, "Première tâche");
        await CreateAssignedTaskAsync(context, projectId, devId, "Deuxième tâche");

        var devService = CreateNotificationService(context, devId);

        var all = (await devService.ListAsync()).Items;

        Assert.Equal(2, all.Count);
        Assert.True(all[0].Id > all[1].Id);

        // On lit la plus récente : il ne reste que l'ancienne parmi les non lues.
        await devService.MarkAsReadAsync(all[0].Id);

        var unread = await devService.ListAsync(
            new NotificationListQuery { UnreadOnly = true });

        var remaining = Assert.Single(unread.Items);
        Assert.Equal(all[1].Id, remaining.Id);

        // Le chef ne voit rien : ce ne sont pas ses notifications.
        Assert.Empty((await CreateNotificationService(context, ChefId).ListAsync()).Items);
    }

    // TEST 11 : on ne peut pas marquer la notification d'un autre.
    [Fact]
    public async Task MarkAsReadAsync_refuse_la_notification_d_un_autre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await CreateAssignedTaskAsync(context, projectId, devId);

        var devNotification = Assert.Single(await GetNotificationsAsync(devId));

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateNotificationService(context, ChefId)
                .MarkAsReadAsync(devNotification.Id));
    }

    // TEST 12 : « tout marquer comme lu » ne touche que mes notifications.
    [Fact]
    public async Task MarkAllAsReadAsync_ne_touche_que_mes_notifications()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var task1 = await CreateAssignedTaskAsync(context, projectId, devId, "Première tâche");
        await CreateAssignedTaskAsync(context, projectId, devId, "Deuxième tâche");

        // Le développeur fait avancer une tâche : le chef reçoit une notification.
        await MoveAsync(
            CreateTaskService(context, devId), task1, TaskItemStatus.PriseEnMain);

        Assert.Equal(1, await CreateNotificationService(context, ChefId).CountUnreadAsync());

        await CreateNotificationService(context, ChefId).MarkAllAsReadAsync();

        // Contexte neuf : on lit ce qui est réellement en base.
        using var verify = NewContext();

        Assert.Equal(0, await CreateNotificationService(verify, ChefId).CountUnreadAsync());
        Assert.Equal(2, await CreateNotificationService(verify, devId).CountUnreadAsync());
    }
}