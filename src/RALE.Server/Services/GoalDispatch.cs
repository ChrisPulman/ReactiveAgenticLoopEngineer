// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using RALE.Server.Data;
using RALE.Server.Models;

namespace RALE.Server.Services;

/// <summary>Shares dispatch eligibility and slot accounting across goal transitions.</summary>
internal static class GoalDispatch
{
    /// <summary>Finds one eligible goal without loading the loop or its dependency graph.</summary>
    /// <param name="context">The dispatch database context.</param>
    /// <param name="loopId">The requested loop.</param>
    /// <param name="agentId">The agent profile for assigned execution, if any.</param>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>The highest-priority eligible goal, if one exists.</returns>
    internal static Task<Goal?> FindReadyAsync(RALEContext context, Guid loopId, Guid? agentId, CancellationToken cancellationToken) =>
        context.Goals.FromSqlInterpolated($"""
            SELECT candidate.* FROM Goals AS candidate
            JOIN Loops AS loop ON loop.Id = candidate.LoopId
            WHERE candidate.LoopId = {loopId} AND loop.Status = 'Running'
                AND candidate.Status = 'Pending' AND candidate.PolicyState = 'Allowed'
                AND (candidate.ApprovalRequired = 0 OR candidate.ApprovalState = 'Approved')
                AND (candidate.AssignedAgentId IS NULL OR candidate.AssignedAgentId = {agentId})
                AND NOT EXISTS (
                    SELECT 1 FROM json_each(COALESCE(NULLIF(candidate.DependsOnJson, ''), '[]')) AS required
                    LEFT JOIN Goals AS predecessor ON predecessor.Id = UPPER(required.value)
                    WHERE predecessor.Id IS NULL OR predecessor.Status <> 'Complete'
                )
            ORDER BY candidate.Priority DESC, candidate.Sequence LIMIT 1
            """).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Checks whether the goal is pending and clears dispatch policy.</summary>
    /// <param name="goal">The goal being evaluated.</param>
    /// <returns>Whether the goal is eligible.</returns>
    internal static bool IsEligible(Goal goal) => goal.Status == GoalStatus.Pending
        && goal.PolicyState == "Allowed"
        && (!goal.ApprovalRequired || goal.ApprovalState == "Approved");

    /// <summary>Checks the active attempt before accepting worker updates.</summary>
    /// <param name="goal">The goal being evaluated.</param>
    /// <param name="executionId">The identifier returned by dispatch for this attempt.</param>
    /// <returns>Whether the identifiers match.</returns>
    internal static bool OwnsExecution(Goal goal, Guid? executionId) => goal.ExecutionId == executionId;

    /// <summary>Releases an active assignment while retaining its planned agent.</summary>
    /// <param name="context">The current database context.</param>
    /// <param name="goal">The goal being evaluated.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task representing the slot release.</returns>
    internal static async Task ReleaseAsync(RALEContext context, Goal goal, CancellationToken cancellationToken)
    {
        if (goal.Status != GoalStatus.InProgress || goal.AssignedAgentId is not { } agentId)
        {
            return;
        }

        var agent = await context.Agents.FindAsync([agentId], cancellationToken).ConfigureAwait(false);
        if (agent is null)
        {
            return;
        }

        agent.CurrentLoad = Math.Max(0, agent.CurrentLoad - 1);
        if (agent.AssignedGoalId == goal.Id)
        {
            agent.AssignedGoalId = null;
        }

        agent.Version++;
    }
}
