// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using RALE.Server.Models;

namespace RALE.Server.Services;

/// <summary>Coordinates loop interruption and durable checkpoint references.</summary>
public sealed partial class LoopEngineer
{
    /// <summary>The maximum length of a stored checkpoint reference.</summary>
    private const int CheckpointReferenceLimit = 512;

    /// <inheritdoc />
    public Task<Loop?> PauseLoopAsync(Guid loopId, CancellationToken cancellationToken) =>
        ChangeLoopStatusAsync(loopId, LoopStatus.Running, LoopStatus.Paused, cancellationToken);

    /// <inheritdoc />
    public Task<Loop?> ResumeLoopAsync(Guid loopId, CancellationToken cancellationToken) =>
        ChangeLoopStatusAsync(loopId, LoopStatus.Paused, LoopStatus.Running, cancellationToken);

    /// <inheritdoc />
    public async Task<Goal?> CheckpointGoalAsync(Guid goalId, Guid? executionId, string checkpointReference, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(checkpointReference);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(checkpointReference.Length, CheckpointReferenceLimit);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var goal = await context.Goals.FindAsync([goalId], cancellationToken).ConfigureAwait(false);
        if (goal is null || goal.Status != GoalStatus.InProgress || !GoalDispatch.OwnsExecution(goal, executionId))
        {
            return null;
        }

        goal.CheckpointReference = checkpointReference.Trim();
        goal.LastHeartbeatAt = timeProvider.GetUtcNow();
        goal.Version++;
        _ = await context.LoopEvents.AddAsync(
            new LoopEvent { LoopId = goal.LoopId, GoalId = goalId, Type = LoopEventType.GoalCheckpointed, Detail = goal.CheckpointReference },
            cancellationToken).ConfigureAwait(false);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return goal;
    }

    /// <summary>Changes loop state and releases active execution slots when pausing.</summary>
    /// <param name="loopId">The loop identifier.</param>
    /// <param name="from">The expected loop status.</param>
    /// <param name="to">The updated loop status.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The current loop state, if found.</returns>
    private async Task<Loop?> ChangeLoopStatusAsync(Guid loopId, LoopStatus from, LoopStatus to, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var loop = await context.Loops.FindAsync([loopId], cancellationToken).ConfigureAwait(false);
        if (loop is null || loop.Status != from)
        {
            return loop;
        }

        if (to == LoopStatus.Paused)
        {
            await InterruptActiveGoalsAsync(context, loopId, GoalStatus.Pending, cancellationToken).ConfigureAwait(false);
        }

        loop.Status = to;
        loop.Version++;
        var eventType = to == LoopStatus.Paused ? LoopEventType.LoopPaused : LoopEventType.LoopResumed;
        var detail = to == LoopStatus.Paused ? "Loop paused and active attempts requeued." : "Loop dispatch resumed.";
        _ = await context.LoopEvents.AddAsync(
            new LoopEvent { LoopId = loopId, Type = eventType, Detail = detail },
            cancellationToken).ConfigureAwait(false);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        if (to == LoopStatus.Running)
        {
            await EmitReadyGoalsAsync(loopId, cancellationToken).ConfigureAwait(false);
        }

        return loop;
    }
}
