// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using RALE.Server.Models;

namespace RALE.Server.Services;

/// <summary>Implements semantic master-plan decomposition.</summary>
public sealed partial class OrchestrationEngineer
{
    /// <summary>Validates section keys and produces a stable topological order.</summary>
    /// <param name="sections">The semantic sections.</param>
    /// <returns>Sections ordered after their predecessors.</returns>
    private static List<MasterPlanSection> OrderPlanSections(IReadOnlyList<MasterPlanSection> sections)
    {
        var indices = IndexSections(sections);
        var dependents = new List<int>[sections.Count];
        var remaining = new int[sections.Count];
        var ready = new Queue<int>();
        for (var index = 0; index < sections.Count; index++)
        {
            foreach (var dependency in sections[index].DependsOn)
            {
                if (!indices.TryGetValue(dependency, out var predecessor))
                {
                    throw new ArgumentException($"Unknown predecessor for section '{sections[index].Key}'.", nameof(sections));
                }

                (dependents[predecessor] ??= []).Add(index);
                remaining[index]++;
            }

            if (remaining[index] == 0)
            {
                ready.Enqueue(index);
            }
        }

        var ordered = DrainReadySections(sections, dependents, remaining, ready);
        if (ordered.Count != sections.Count)
        {
            throw new ArgumentException("Plan section dependencies contain a cycle.", nameof(sections));
        }

        return ordered;
    }

    /// <summary>Orders sections as their prerequisites are removed from the graph.</summary>
    /// <param name="sections">The submitted sections.</param>
    /// <param name="dependents">The dependents of each section.</param>
    /// <param name="remaining">The remaining prerequisite count per section.</param>
    /// <param name="ready">The frontier of ready section indices.</param>
    /// <returns>Sections in dependency order.</returns>
    private static List<MasterPlanSection> DrainReadySections(IReadOnlyList<MasterPlanSection> sections, List<int>[] dependents, int[] remaining, Queue<int> ready)
    {
        var ordered = new List<MasterPlanSection>(sections.Count);
        while (ready.TryDequeue(out var index))
        {
            ordered.Add(sections[index]);
            if (dependents[index] is not { } successors)
            {
                continue;
            }

            foreach (var dependent in successors)
            {
                remaining[dependent]--;
                if (remaining[dependent] == 0)
                {
                    ready.Enqueue(dependent);
                }
            }
        }

        return ordered;
    }

    /// <summary>Validates and indexes the section keys.</summary>
    /// <param name="sections">The submitted sections.</param>
    /// <returns>The position of each section key in the request.</returns>
    private static Dictionary<string, int> IndexSections(IReadOnlyList<MasterPlanSection> sections)
    {
        var indices = new Dictionary<string, int>(sections.Count, StringComparer.Ordinal);
        for (var index = 0; index < sections.Count; index++)
        {
            var section = sections[index];
            ArgumentNullException.ThrowIfNull(section);
            ArgumentException.ThrowIfNullOrWhiteSpace(section.Key);
            ArgumentException.ThrowIfNullOrWhiteSpace(section.Objective);
            if (!indices.TryAdd(section.Key, index))
            {
                throw new ArgumentException($"Duplicate plan section key '{section.Key}'.", nameof(sections));
            }
        }

        return indices;
    }

    /// <summary>Ranks candidates using policy, capacity fit, and load.</summary>
    /// <param name="candidate">The candidate.</param>
    /// <param name="limit">The plan capacity limit.</param>
    /// <param name="length">The section length.</param>
    /// <returns>The sortable candidate rank.</returns>
    private static (int Violations, int Fragmentation, int Capacity, int Load, Guid Id) CandidateRank(
        (Agent Agent, AgentCapacity Capacity, List<string> Violations) candidate,
        int limit,
        int length)
    {
        var fits = Math.Min(limit, candidate.Capacity.Capacity) >= length;
        return (candidate.Violations.Count, fits ? 0 : 1, fits ? candidate.Capacity.Capacity : -candidate.Capacity.Capacity,
            candidate.Agent.CurrentLoad, candidate.Agent.Id);
    }

    /// <summary>Takes a bounded section fragment while retaining its formatting.</summary>
    /// <param name="objective">The full section prompt.</param>
    /// <param name="offset">The first character of the next fragment.</param>
    /// <param name="limit">The maximum character count for this model.</param>
    /// <returns>The next prompt fragment.</returns>
    private static string TakeSectionPrompt(string objective, ref int offset, int limit)
    {
        var length = Math.Min(objective.Length - offset, limit);
        if (offset + length < objective.Length)
        {
            var boundary = objective.AsSpan(offset, length).LastIndexOfAny(" \t\r\n");
            if (boundary > 0)
            {
                length = boundary + 1;
            }
            else if (char.IsHighSurrogate(objective[offset + length - 1]))
            {
                length--;
            }
        }

        if (length == 0)
        {
            throw new ArgumentException("The assigned capacity is too small to preserve the next Unicode character.", nameof(limit));
        }

        var fragment = objective[offset..(offset + length)];
        offset += length;
        return fragment;
    }

    /// <summary>Creates capacity-fit tasks without crossing semantic section boundaries.</summary>
    /// <param name="loop">The containing loop.</param>
    /// <param name="request">The plan governance.</param>
    /// <param name="sections">The validated section order.</param>
    /// <param name="agents">Candidate execution agents.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The complete goal graph.</returns>
    private async Task<List<Goal>> BuildSectionGoalsAsync(
        Loop loop,
        MasterPlanRequest request,
        List<MasterPlanSection> sections,
        List<Agent> agents,
        CancellationToken cancellationToken)
    {
        var goals = new List<Goal>();
        var terminalGoals = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var capacitiesByTaskType = new Dictionary<string, Task<List<(Agent Agent, AgentCapacity Capacity, List<string> Violations)>>>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in sections)
        {
            var sectionRequest = request with
            {
                PrimaryObjective = section.Objective,
                TaskType = Normalize(section.TaskType ?? request.TaskType, "general"),
                ExecutionPattern = "serial"
            };
            var candidates = await FindSectionCandidatesAsync(sectionRequest, agents, capacitiesByTaskType, cancellationToken).ConfigureAwait(false);

            // Prefer policy compliance, then the smallest capacity that preserves the whole section.
            // When every capacity is smaller, the largest reduces the required fragmentation.
            var sectionLength = section.Objective.AsSpan().Trim().Length;
            var candidate = candidates[0];
            var bestRank = CandidateRank(candidate, request.TokenLimit, sectionLength);
            foreach (var alternate in candidates)
            {
                var rank = CandidateRank(alternate, request.TokenLimit, sectionLength);
                if (rank.CompareTo(bestRank) < 0)
                {
                    candidate = alternate;
                    bestRank = rank;
                }
            }

            var sectionGoals = BuildCapacityFitGoals(loop, sectionRequest, [candidate], true);
            var predecessors = new HashSet<Guid>();
            foreach (var key in section.DependsOn) _ = predecessors.Add(terminalGoals[key]);
            if (loop.ExecutionPattern == "serial" && goals.Count > 0) _ = predecessors.Add(goals[^1].Id);
            sectionGoals[0].DependsOnJson = Serialize(predecessors);
            foreach (var goal in sectionGoals)
            {
                goal.Sequence = goals.Count + 1;
                goal.Description = $"Section {section.Key}, task {goal.Sequence}: {CreatePreview(goal.Prompt)}";
                goals.Add(goal);
            }

            terminalGoals.Add(section.Key, sectionGoals[^1].Id);
        }

        return goals;
    }

    /// <summary>Shares one capacity and policy observation per agent and task type.</summary>
    /// <param name="request">The section's task type and governance.</param>
    /// <param name="agents">Candidate execution profiles.</param>
    /// <param name="observations">The discoveries already made for this plan.</param>
    /// <param name="cancellationToken">A token that cancels the lookups.</param>
    /// <returns>The candidate observations.</returns>
    private Task<List<(Agent Agent, AgentCapacity Capacity, List<string> Violations)>> FindSectionCandidatesAsync(
        MasterPlanRequest request,
        List<Agent> agents,
        Dictionary<string, Task<List<(Agent Agent, AgentCapacity Capacity, List<string> Violations)>>> observations,
        CancellationToken cancellationToken)
    {
        ref var observation = ref CollectionsMarshal.GetValueRefOrAddDefault(observations, request.TaskType, out _);
        return observation ??= DiscoverCandidatesAsync(request, agents, cancellationToken);
    }

    /// <summary>Discovers available capacity and policy for one task type.</summary>
    /// <param name="request">The section's task type and governance.</param>
    /// <param name="agents">Candidate execution profiles.</param>
    /// <param name="cancellationToken">A token that cancels the lookups.</param>
    /// <returns>The candidate observations.</returns>
    private async Task<List<(Agent Agent, AgentCapacity Capacity, List<string> Violations)>> DiscoverCandidatesAsync(
        MasterPlanRequest request,
        List<Agent> agents,
        CancellationToken cancellationToken)
    {
        var candidates = new List<(Agent Agent, AgentCapacity Capacity, List<string> Violations)>(agents.Count);
        foreach (var agent in agents)
        {
            var capacity = await DiscoverCapacityAsync(agent.Id, request.TaskType, cancellationToken).ConfigureAwait(false);
            candidates.Add((agent, capacity, EvaluatePolicy(agent, request)));
        }

        return candidates;
    }
}
