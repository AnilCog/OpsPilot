using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OpsPilot.Api.Data;
namespace OpsPilot.Api.Tests;
public sealed class MigrationTests
{
    [Fact]
    public async Task Existing_tasks_survive_upgrade_with_timestamps_and_without_invented_permissions()
    {
        var database = "OpsPilot_UpgradeTests_" + Guid.NewGuid().ToString("N");
        await using var db = new OpsPilotDbContext(new DbContextOptionsBuilder<OpsPilotDbContext>()
            .UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database={database};Integrated Security=true;TrustServerCertificate=true").Options);
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261027103028_AddIdentityAndSessions");
            await db.Database.OpenConnectionAsync();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "INSERT INTO Projects (Name,Description,OwnerName,Status,CreatedAtUtc) OUTPUT INSERTED.Id VALUES ('Legacy project','','Display name','Active','2026-01-01')";
            var projectId = Convert.ToInt32(await command.ExecuteScalarAsync());
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Tasks (ProjectItemId,Title,Description,Status,Priority,CreatedAtUtc) VALUES ({projectId},'Legacy task','Keep me','To Do','Medium','2026-01-02')");
            await db.Database.CloseConnectionAsync();
            await db.Database.MigrateAsync();
            var task = await db.Tasks.AsNoTracking().SingleAsync();
            Assert.Equal("Keep me", task.Description); Assert.Equal(new DateTime(2026, 1, 2), task.CreatedAtUtc);
            Assert.Equal(task.CreatedAtUtc, task.UpdatedAtUtc); Assert.Null(task.CreatedByUserId);
            Assert.Equal(8, task.RowVersion.Length); Assert.False(task.IsArchived);
            Assert.Empty(await db.ProjectMembers.ToListAsync());
            Assert.Empty(await db.Issues.ToListAsync());
            Assert.Empty(await db.Risks.ToListAsync());
            Assert.Empty(await db.GovernanceReviews.ToListAsync());
            Assert.Empty(await db.GovernanceHistory.ToListAsync());
            Assert.Empty(await db.Releases.ToListAsync());
            Assert.Empty(await db.ReleaseApprovals.ToListAsync());
        }
        finally
        {
            if (db.Database.GetDbConnection().Database != database || !database.StartsWith("OpsPilot_UpgradeTests_")) throw new InvalidOperationException("Unexpected upgrade test database");
            await db.Database.EnsureDeletedAsync();
        }
    }
}



