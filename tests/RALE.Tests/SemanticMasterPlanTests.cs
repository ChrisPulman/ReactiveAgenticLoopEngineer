// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RALE.Server.Data;
using RALE.Server.Models;
using RALE.Server.Services;

namespace RALE.Tests;

/// <summary>Verifies semantic section boundaries and goal dependencies.</summary>
public sealed class SemanticMasterPlanTests
{
    /// <summary>The character capacity used for each test agent.</summary>
    private const int AgentCapacityLimit = 100;

    /// <summary>The expected number of independently routed sections.</summary>
    private const int SectionCount = 2;

    /// <summary>Verifies forward references, specialization, and whole-section capacity fit.</summary>
    /// <returns>The asynchronous test operation.</returns>
    [Test]
    public async Task Sections_preserve_instructions_and_resolve_forward_dependencies()
    {
        var settings = new SqliteConnectionStringBuilder { DataSource = ":memory:" };
        await using var connection = new SqliteConnection(settings.ToString());
        await connection.OpenAsync();
        var factory = new ContextFactory(new DbContextOptionsBuilder<RALEContext>().UseSqlite(connection).Options);
        await using var context = factory.CreateDbContext();
        await context.Database.EnsureCreatedAsync();
        var implementer = new Agent { Name = "arbitrary implementation worker", MaxTokenCapacity = AgentCapacityLimit, SupportedTaskTypesJson = "[\"implementation\"]" };
        var tester = new Agent { Name = "arbitrary verification worker", MaxTokenCapacity = AgentCapacityLimit, SupportedTaskTypesJson = "[\"verification\"]" };
        await context.Agents.AddRangeAsync(implementer, tester);
        await context.SaveChangesAsync();
        var service = new OrchestrationEngineer(factory, new CapacityClient(), TimeProvider.System, NullLogger<OrchestrationEngineer>.Instance);
        const string implementationPrompt = "Implement the complete feature.\n    Preserve this indentation.";
        var loop = await service.CreateMasterPlanAsync(Request([implementer.Id, tester.Id]) with
        {
            Sections =
            [
                new() { Key = "verify", Objective = "Verify the resulting artifact", TaskType = "verification", DependsOn = ["build"] },
                new() { Key = "build", Objective = implementationPrompt, TaskType = "implementation" }
            ]
        });

        await Assert.That(loop.Goals.Count).IsEqualTo(SectionCount);
        await Assert.That(loop.Goals[0].Prompt).IsEqualTo(implementationPrompt);
        await Assert.That(loop.Goals[0].AssignedAgentId).IsEqualTo(implementer.Id);
        await Assert.That(loop.Goals[1].AssignedAgentId).IsEqualTo(tester.Id);
        await Assert.That(loop.Goals[1].DependsOnJson.Contains(loop.Goals[0].Id.ToString(), StringComparison.Ordinal)).IsTrue();
        await Assert.That(loop.Goals[1].TaskType).IsEqualTo("verification");

        var execution = await service.AssignNextGoalAsync(loop.Id, implementer.Id) ?? throw new InvalidOperationException("Missing assignment.");
        await Assert.That(execution.ExecutionId).IsNotNull();
        await Assert.That(await service.AssignNextGoalAsync(loop.Id, tester.Id)).IsNull();
        var lifecycle = new LoopEngineer(factory, TimeProvider.System, NullLogger<LoopEngineer>.Instance);
        _ = await lifecycle.CompleteGoalAsync(execution.Id, "implemented", null, execution.ExecutionId);
        var verify = await service.AssignNextGoalAsync(loop.Id, tester.Id);
        await Assert.That(verify?.Id).IsEqualTo(loop.Goals[1].Id);
    }

    /// <summary>Verifies cyclic dependencies fail before database access.</summary>
    /// <returns>The asynchronous test operation.</returns>
    [Test]
    public async Task Sections_reject_cycles_before_persistence()
    {
        var factory = new ContextFactory(new DbContextOptionsBuilder<RALEContext>().Options);
        var service = new OrchestrationEngineer(factory, new CapacityClient(), TimeProvider.System, NullLogger<OrchestrationEngineer>.Instance);
        var request = Request([Guid.NewGuid()]) with
        {
            Sections =
            [
                new() { Key = "a", Objective = "First", DependsOn = ["b"] },
                new() { Key = "b", Objective = "Second", DependsOn = ["a"] }
            ]
        };
        await Assert.That(async () => await service.CreateMasterPlanAsync(request)).Throws<ArgumentException>();
    }

    /// <summary>Creates common planning governance.</summary>
    /// <param name="agentIds">The candidate agents.</param>
    /// <returns>The planning request.</returns>
    private static MasterPlanRequest Request(Guid[] agentIds) => new()
    {
        PrimaryObjective = "Deliver a verified feature", AgentIds = agentIds, TokenLimit = AgentCapacityLimit,
        TaskType = "general", ExecutionPattern = "parallel", RequiredArtifacts = [], ConstraintsJson = "{}",
        Priority = 0, ApprovalRequired = false, MinTrustLevel = 0, ToolScopes = [], IterationLimit = 1, RetryLimit = 0
    };

    /// <summary>Creates contexts sharing an in-memory connection.</summary>
    /// <param name="options">The context options.</param>
    private sealed class ContextFactory(DbContextOptions<RALEContext> options) : IDbContextFactory<RALEContext>
    {
        /// <inheritdoc />
        public RALEContext CreateDbContext() => new(options, TimeProvider.System);
    }

    /// <summary>Uses registered profile capacity.</summary>
    private sealed class CapacityClient : IAgentCapacityClient
    {
        /// <inheritdoc />
        public Task<AgentCapacity?> QueryCapacityAsync(Agent agent, string taskProfile, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgentCapacity?>(null);
    }
}
