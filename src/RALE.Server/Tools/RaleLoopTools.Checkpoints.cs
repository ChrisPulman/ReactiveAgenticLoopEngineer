// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using ModelContextProtocol.Server;
using RALE.Server.Services;

namespace RALE.Server.Tools;

/// <summary>Provides MCP tools for loop interruption and checkpoints.</summary>
public static partial class RaleLoopTools
{
    /// <summary>Pauses dispatch after the orchestrator has stopped its workers.</summary>
    /// <param name="loopEngineer">The loop lifecycle service.</param>
    /// <param name="loopId">The loop identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The loop state after the pause.</returns>
    [McpServerTool(Name = "rale_pause_loop", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Pauses a loop and requeues interrupted attempts. Checkpoint and stop workers before calling this tool.")]
    public static async Task<LoopDto?> PauseLoop(ILoopEngineer loopEngineer, Guid loopId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loopEngineer);

        return (await loopEngineer.PauseLoopAsync(loopId, cancellationToken).ConfigureAwait(false))?.ToDto();
    }

    /// <summary>Resumes dispatch for a paused loop.</summary>
    /// <param name="loopEngineer">The loop lifecycle service.</param>
    /// <param name="loopId">The loop identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The loop state after resuming.</returns>
    [McpServerTool(Name = "rale_resume_loop", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Resumes dispatch for a paused loop. Use each dispatched goal's checkpoint reference to restore context in a fresh worker.")]
    public static async Task<LoopDto?> ResumeLoop(ILoopEngineer loopEngineer, Guid loopId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loopEngineer);

        return (await loopEngineer.ResumeLoopAsync(loopId, cancellationToken).ConfigureAwait(false))?.ToDto();
    }

    /// <summary>Records a durable memory reference for later dispatch.</summary>
    /// <param name="loopEngineer">The loop lifecycle service.</param>
    /// <param name="goalId">The goal identifier.</param>
    /// <param name="executionId">The identifier returned by dispatch for this attempt.</param>
    /// <param name="checkpointReference">The ReactiveMemory drawer identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The checkpointed goal, if its attempt is active.</returns>
    [McpServerTool(Name = "rale_checkpoint_goal", Destructive = false, OpenWorld = false)]
    [Description("Records the ReactiveMemory drawer ID for the current goal execution, so a fresh worker can reload compact context after interruption.")]
    public static async Task<GoalDto?> CheckpointGoal(
        ILoopEngineer loopEngineer,
        Guid goalId,
        Guid? executionId,
        string checkpointReference,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loopEngineer);

        var goal = await loopEngineer.CheckpointGoalAsync(goalId, executionId, checkpointReference, cancellationToken).ConfigureAwait(false);
        return goal?.ToDto();
    }

    /// <summary>Records a failed execution attempt after the worker has shut down.</summary>
    /// <param name="loopEngineer">The loop lifecycle service.</param>
    /// <param name="goalId">The goal identifier.</param>
    /// <param name="executionId">The identifier returned by dispatch for this attempt.</param>
    /// <param name="reason">The failure reason for the audit trail.</param>
    /// <param name="retry">Whether to attempt the work again within its retry limit.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The updated goal, if its attempt is active.</returns>
    [McpServerTool(Name = "rale_fail_goal", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Records a failed attempt. If retry is requested and the retry budget permits, the goal becomes available to a fresh worker.")]
    public static async Task<GoalDto?> FailGoal(
        ILoopEngineer loopEngineer,
        Guid goalId,
        Guid? executionId,
        string reason,
        bool retry,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loopEngineer);

        var goal = await loopEngineer.FailGoalAsync(goalId, reason, executionId, retry, cancellationToken).ConfigureAwait(false);
        return goal?.ToDto();
    }
}
