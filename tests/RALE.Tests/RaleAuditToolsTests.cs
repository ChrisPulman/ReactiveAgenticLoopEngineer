// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using RALE.Server.Data;
using RALE.Server.Models;
using RALE.Server.Tools;

namespace RALE.Tests;

/// <summary>Verifies bounded reads of persisted audit history.</summary>
public sealed class RaleAuditToolsTests
{
    /// <summary>The expected number of records after the first page.</summary>
    private const int RemainingRows = 2;

    /// <summary>Pages remain scoped and stable across database reopening and concurrent insertion.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Audit_pages_read_persisted_scoped_rows_without_duplicates()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rale-audit-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<RALEContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            var factory = new TestFactory(options);
            var loop = new Loop { PrimaryObjective = "audit" };
            var otherLoop = new Loop { PrimaryObjective = "other" };
            var goal = new Goal { LoopId = loop.Id, Sequence = 1 };
            var otherGoal = new Goal { LoopId = otherLoop.Id, Sequence = 1 };
            var firstId = Guid.Parse("10000000-0000-0000-0000-000000000000");
            var appendedId = Guid.Parse("00000000-0000-0000-0000-000000000001");
            var lastId = Guid.Parse("30000000-0000-0000-0000-000000000000");
            var timestamp = DateTimeOffset.Parse("2026-01-01T00:00:00+00:00", System.Globalization.CultureInfo.InvariantCulture);
            await using (var context = factory.CreateDbContext())
            {
                await context.Database.EnsureCreatedAsync();
                await context.Loops.AddRangeAsync(loop, otherLoop);
                await context.Goals.AddRangeAsync(goal, otherGoal);
                await context.LoopEvents.AddRangeAsync(
                    new LoopEvent { Id = firstId, LoopId = loop.Id, GoalId = goal.Id, Type = LoopEventType.GoalCreated, CreatedAt = timestamp },
                    new LoopEvent { Id = lastId, LoopId = loop.Id, GoalId = goal.Id, Type = LoopEventType.GoalCompleted, CreatedAt = timestamp },
                    new LoopEvent { LoopId = otherLoop.Id, Type = LoopEventType.LoopCreated, CreatedAt = timestamp });
                await context.GoalResults.AddRangeAsync(
                    new GoalResult { Id = firstId, GoalId = goal.Id, Output = "first", CompletedAt = timestamp },
                    new GoalResult { Id = lastId, GoalId = goal.Id, Output = "last", CompletedAt = timestamp },
                    new GoalResult { GoalId = otherGoal.Id, Output = "other", CompletedAt = timestamp });
                await context.SaveChangesAsync();
            }

            var firstEvents = await RaleAuditTools.ListLoopEvents(factory, loop.Id, 1, null, CancellationToken.None);
            var firstResults = await RaleAuditTools.ListGoalResults(factory, goal.Id, 1, null, CancellationToken.None);
            await Assert.That(firstEvents.Items[0].Id).IsEqualTo(firstId);
            await Assert.That(firstResults.Items[0].Output).IsEqualTo("first");
            await Assert.That(firstEvents.NextCursor).IsEqualTo(firstId);
            await Assert.That(firstResults.NextCursor).IsEqualTo(firstId);

            // Reopen the database and insert a row after the cursor before requesting the next page.
            var reopened = new TestFactory(new DbContextOptionsBuilder<RALEContext>().UseSqlite($"Data Source={path};Pooling=False").Options);
            await using (var context = reopened.CreateDbContext())
            {
                _ = await context.LoopEvents.AddAsync(new LoopEvent { Id = appendedId, LoopId = loop.Id, Type = LoopEventType.GoalHeartbeat, CreatedAt = timestamp });
                _ = await context.GoalResults.AddAsync(new GoalResult { Id = appendedId, GoalId = goal.Id, Output = "appended", CompletedAt = timestamp });
                await context.SaveChangesAsync();
            }

            var remainingEvents = await RaleAuditTools.ListLoopEvents(reopened, loop.Id, RemainingRows, firstEvents.NextCursor, CancellationToken.None);
            var remainingResults = await RaleAuditTools.ListGoalResults(reopened, goal.Id, RemainingRows, firstResults.NextCursor, CancellationToken.None);
            await Assert.That(remainingEvents.Items.Count).IsEqualTo(RemainingRows);
            await Assert.That(remainingEvents.Items[0].Id).IsEqualTo(lastId);
            await Assert.That(remainingEvents.Items[1].Id).IsEqualTo(appendedId);
            await Assert.That(remainingEvents.NextCursor).IsNull();
            await Assert.That(remainingResults.Items.Count).IsEqualTo(RemainingRows);
            await Assert.That(remainingResults.Items[0].Output).IsEqualTo("last");
            await Assert.That(remainingResults.Items[1].Output).IsEqualTo("appended");
            await Assert.That(remainingResults.NextCursor).IsNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Creates database contexts with the supplied options.</summary>
    /// <param name="options">Options for each context.</param>
    private sealed class TestFactory(DbContextOptions<RALEContext> options) : IDbContextFactory<RALEContext>
    {
        /// <summary>Creates a new database context.</summary>
        /// <returns>The context.</returns>
        public RALEContext CreateDbContext() => new(options, TimeProvider.System);
    }
}
