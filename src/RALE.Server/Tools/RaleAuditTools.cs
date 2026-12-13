// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using RALE.Server.Data;

namespace RALE.Server.Tools;

/// <summary>Reads bounded pages of persisted loop history.</summary>
[McpServerToolType]
public static class RaleAuditTools
{
    /// <summary>The maximum number of rows returned by a single request.</summary>
    private const int MaximumPageSize = 100;

    /// <summary>Reads loop events in persistence order.</summary>
    /// <param name="contextFactory">The persisted database context factory.</param>
    /// <param name="loopId">The loop whose events are requested.</param>
    /// <param name="pageSize">Maximum number of events to return, from 1 to 100.</param>
    /// <param name="afterId">The next cursor from the preceding page, or null for the first page.</param>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>The event page and optional continuation cursor.</returns>
    [McpServerTool(Name = "rale_list_loop_events", Title = "List RALE Loop Events", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads a bounded page of persisted loop audit events in persistence order. Pass nextCursor as afterId to continue.")]
    public static async Task<LoopEventPageDto> ListLoopEvents(
        IDbContextFactory<RALEContext> contextFactory,
        [Description("Loop identifier.")] Guid loopId,
        [Description("Maximum entries per page, between 1 and 100.")] int pageSize,
        [Description("Continuation cursor returned by the preceding page, or null for the first page.")] Guid? afterId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);
        ValidatePageSize(pageSize);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var take = pageSize + 1;
        var query = afterId is { } cursor
            ? context.LoopEvents.FromSqlInterpolated($"""
                SELECT * FROM LoopEvents WHERE LoopId = {loopId}
                AND rowid > (SELECT rowid FROM LoopEvents WHERE Id = {cursor} AND LoopId = {loopId})
                ORDER BY rowid LIMIT {take}
                """)
            : context.LoopEvents.FromSqlInterpolated($"SELECT * FROM LoopEvents WHERE LoopId = {loopId} ORDER BY rowid LIMIT {take}");
        var rows = await query.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var count = Math.Min(rows.Count, pageSize);
        var items = new LoopEventDto[count];
        for (var index = 0; index < count; index++)
        {
            var row = rows[index];
            items[index] = new(row.Id, row.LoopId, row.GoalId, row.Type.ToString(), row.Detail, row.CreatedAt);
        }

        return new(items, rows.Count > pageSize ? rows[count - 1].Id : null);
    }

    /// <summary>Reads persisted results for a goal in persistence order.</summary>
    /// <param name="contextFactory">The persisted database context factory.</param>
    /// <param name="goalId">The goal whose results are requested.</param>
    /// <param name="pageSize">Maximum number of results to return, from 1 to 100.</param>
    /// <param name="afterId">The next cursor from the preceding page, or null for the first page.</param>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>The result page and optional continuation cursor.</returns>
    [McpServerTool(Name = "rale_list_goal_results", Title = "List RALE Goal Results", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads a bounded page of persisted results for one goal in persistence order. Pass nextCursor as afterId to continue.")]
    public static async Task<GoalResultPageDto> ListGoalResults(
        IDbContextFactory<RALEContext> contextFactory,
        [Description("Goal identifier.")] Guid goalId,
        [Description("Maximum entries per page, between 1 and 100.")] int pageSize,
        [Description("Continuation cursor returned by the preceding page, or null for the first page.")] Guid? afterId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);
        ValidatePageSize(pageSize);
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var take = pageSize + 1;
        var query = afterId is { } cursor
            ? context.GoalResults.FromSqlInterpolated($"""
                SELECT * FROM GoalResults WHERE GoalId = {goalId}
                AND rowid > (SELECT rowid FROM GoalResults WHERE Id = {cursor} AND GoalId = {goalId})
                ORDER BY rowid LIMIT {take}
                """)
            : context.GoalResults.FromSqlInterpolated($"SELECT * FROM GoalResults WHERE GoalId = {goalId} ORDER BY rowid LIMIT {take}");
        var rows = await query.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var count = Math.Min(rows.Count, pageSize);
        var items = new GoalResultDto[count];
        for (var index = 0; index < count; index++)
        {
            items[index] = rows[index].ToDto();
        }

        return new(items, rows.Count > pageSize ? rows[count - 1].Id : null);
    }

    /// <summary>Checks that a request has a bounded, positive page size.</summary>
    /// <param name="pageSize">The requested page size.</param>
    private static void ValidatePageSize(int pageSize)
    {
        if (pageSize is < 1 or > MaximumPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "Page size must be between 1 and 100.");
        }
    }
}
