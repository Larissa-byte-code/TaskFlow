using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using Xunit;

namespace TaskFlow.Tests;

public class NotificationPaginationTests : ServiceTestBase
{
    // Crée un projet et un développeur, puis lui affecte N tâches : il reçoit N notifications.
    private async Task<(int ProjectId, int DevId)> SetupAsync(
        AppDbContext context,
        int notifications)
    {
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        for (var i = 1; i <= notifications; i++)
        {
            await CreateAssignedTaskAsync(context, projectId, devId, $"Tâche {i}");
        }

        return (projectId, devId);
    }

    // TEST 1 : les pages couvrent toutes les notifications, les plus récentes d'abord.
    [Fact]
    public async Task ListAsync_decoupe_en_pages_sans_doublon_ni_oubli()
    {
        using var context = NewContext();
        var (_, devId) = await SetupAsync(context, 5);
        var service = CreateNotificationService(context, devId);

        var page1 = await service.ListAsync(new NotificationListQuery { Page = 1, PageSize = 2 });
        var page2 = await service.ListAsync(new NotificationListQuery { Page = 2, PageSize = 2 });
        var page3 = await service.ListAsync(new NotificationListQuery { Page = 3, PageSize = 2 });

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Single(page3.Items);

        var ids = page1.Items.Concat(page2.Items).Concat(page3.Items)
            .Select(n => n.Id)
            .ToList();

        Assert.Equal(5, ids.Distinct().Count());

        // La première page contient les plus récentes, la dernière la plus ancienne.
        Assert.True(page1.Items[0].Id > page3.Items[0].Id);
    }

    // TEST 2 : le filtre « non lues » se combine avec la pagination.
    [Fact]
    public async Task ListAsync_pagine_les_notifications_non_lues()
    {
        using var context = NewContext();
        var (_, devId) = await SetupAsync(context, 5);
        var service = CreateNotificationService(context, devId);

        var all = (await service.ListAsync(new NotificationListQuery { PageSize = 50 })).Items;

        // On lit les deux plus récentes : il en reste trois non lues.
        await service.MarkAsReadAsync(all[0].Id);
        await service.MarkAsReadAsync(all[1].Id);

        var unread = await service.ListAsync(
            new NotificationListQuery { UnreadOnly = true, Page = 1, PageSize = 2 });

        Assert.Equal(3, unread.TotalCount);
        Assert.Equal(2, unread.TotalPages);
        Assert.Equal(2, unread.Items.Count);
        Assert.All(unread.Items, n => Assert.False(n.IsRead));
    }

    // TEST 3 : chacun ne pagine que ses propres notifications.
     
    [Fact]
    public async Task ListAsync_ne_renvoie_que_mes_notifications()
    {
        using var context = NewContext();
        var (projectId, devId) = await SetupAsync(context, 3);

        // Le développeur fait avancer une tâche : le chef reçoit une notification.
        var devTasks = await CreateTaskService(context, devId).ListByProjectAsync(
            projectId, new TaskListQuery { Mine = true });

        await MoveAsync(
            CreateTaskService(context, devId),
            devTasks.Items[0].Id,
            TaskItemStatus.PriseEnMain);

        var devList = await CreateNotificationService(context, devId).ListAsync();
        var chefList = await CreateNotificationService(context, ChefId).ListAsync();

        Assert.Equal(3, devList.TotalCount);
        Assert.Equal(1, chefList.TotalCount);
    }

    // TEST 4 : une page au-delà de la fin est vide, mais le total reste exact.
    [Fact]
    public async Task ListAsync_renvoie_une_page_vide_au_dela_de_la_fin()
    {
        using var context = NewContext();
        var (_, devId) = await SetupAsync(context, 3);

        var beyond = await CreateNotificationService(context, devId).ListAsync(
            new NotificationListQuery { Page = 5, PageSize = 2 });

        Assert.Empty(beyond.Items);
        Assert.Equal(3, beyond.TotalCount);
        Assert.Equal(2, beyond.TotalPages);
        Assert.Equal(5, beyond.Page);
    }
}