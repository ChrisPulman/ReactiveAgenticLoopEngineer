<p align="center">
  <img src="images/rale-package-icon.png" alt="RALE logo" width="500">
</p>

# Reactive Agentic Loop Engineer

<!-- mcp-name: io.github.chrispulman/reactive-agentic-loop-engineer-mcp-server -->

Reactive Agentic Loop Engineer (RALE) is a production-oriented C# Model Context Protocol server for decomposing large prompts into persisted, goal-bounded work loops that an agent can pause, resume, audit, and drive to completion.

The server targets .NET 10 and uses `ModelContextProtocol`, `ReactiveUI.Primitives`, EF Core SQLite, and TUnit on Microsoft.Testing.Platform.

## Quick Install

Click to install in your preferred environment:

[![VS Code - Install RALE MCP](https://img.shields.io/badge/VS_Code-Install_RALE_MCP-0098FF?style=flat-square&logo=visualstudiocode&logoColor=white)](https://vscode.dev/redirect/mcp/install?name=reactive-agentic-loop-engineer-mcp-server&config=%7B%22type%22%3A%22stdio%22%2C%22command%22%3A%22dnx%22%2C%22args%22%3A%5B%22CP.Reactive.Agentic.Loop.Engineer.MCP.Server%401.*%22%2C%22--yes%22%5D%7D)
[![VS Code Insiders - Install RALE MCP](https://img.shields.io/badge/VS_Code_Insiders-Install_RALE_MCP-24bfa5?style=flat-square&logo=visualstudiocode&logoColor=white)](https://insiders.vscode.dev/redirect/mcp/install?name=reactive-agentic-loop-engineer-mcp-server&config=%7B%22type%22%3A%22stdio%22%2C%22command%22%3A%22dnx%22%2C%22args%22%3A%5B%22CP.Reactive.Agentic.Loop.Engineer.MCP.Server%401.*%22%2C%22--yes%22%5D%7D&quality=insiders)
[![Visual Studio - Install RALE MCP](https://img.shields.io/badge/Visual_Studio-Install_RALE_MCP-5C2D91?style=flat-square&logo=visualstudio&logoColor=white)](https://vs-open.link/mcp-install?%7B%22name%22%3A%22CP.Reactive.Agentic.Loop.Engineer.MCP.Server%22%2C%22type%22%3A%22stdio%22%2C%22command%22%3A%22dnx%22%2C%22args%22%3A%5B%22CP.Reactive.Agentic.Loop.Engineer.MCP.Server%401.*%22%2C%22--yes%22%5D%7D)

> **Note:** These install links are prepared for the intended NuGet package identity `CP.Reactive.Agentic.Loop.Engineer.MCP.Server`.
> If the latest package has not been published yet, use the manual source-build configuration below.

## What RALE Provides

- Persisted loops, goals, agents, goal results, and append-only loop events.
- A reactive `Signal<Goal>` pipeline for ready-goal emission.
- Prompt decomposition that never emits a goal whose `Prompt.Length` exceeds the configured limit.
- Agent-card registration with capabilities, capacity profile, trust posture, task types, SLA, endpoint, and least-privilege tool scopes.
- On-demand capacity discovery through agent endpoints with TTL-based cache/profile fallback.
- Master-plan decomposition into capacity-fit subtasks assigned to candidate agents with serial or parallel dependency graphs.
- Governance gates for trust level, task type support, required tool scopes, and human approval.
- Bounded reactive-loop recovery through heartbeats, iteration limits, and capacity-mismatch re-splitting.
- Optimistic database concurrency for goal claiming so duplicate execution is rejected.
- Goal pause/resume and complete/fail transitions.
- MCP tools for loop creation, agent registration, capacity discovery, master-plan creation, dispatch, approval, completion, pause, resume, heartbeat, and re-splitting.
- TUnit tests covering decomposition, persistence, ready-goal emission, claiming, completion, pause/resume, capacity fallback, governance, dispatch, and re-splitting.

RALE persists orchestration state and exposes the lifecycle primitives used by an agent-side orchestrator. It does not currently run a hosted autonomous scheduler, expire heartbeats, retry failed work by itself, or execute arbitrary agent tools in the background. Retry limits, deadlines, constraints, and required artifacts remain visible in the persisted contract so the orchestrating agent can enforce them. RALE governance is auditable dispatch policy; it does not replace MCP host authentication, operating-system permissions, or user approval.

## Companion MCP Servers

Configure both companion servers alongside RALE in an MCP host that can start one-shot sub-agents:

- `CP.ReactiveMemory.Mcp.Server` is the durable memory layer. Search it before planning, then store compact decisions and verified outcomes so later sessions, projects, chats, and resumed tasks can reuse them.
- `CP.Reactive.Multi.Agent.MCP.Server` owns durable multi-agent sessions, specialist selection, named sub-agent lifecycle, checkpoints, results, heartbeats, and recovery policy.

Each package runs as its own MCP server. RALE owns SQLite goal and audit state. One host-side orchestrator coordinates planning, model selection, worker shutdown, and authorized tool use. The same workflow applies to OpenAI Codex, Anthropic Claude Code, and GitHub Copilot. Use the host's model catalog and sub-agent controls. [Codex MCP](https://developers.openai.com/codex/mcp) · [Claude Code MCP](https://code.claude.com/docs/en/mcp) · [GitHub Copilot MCP](https://code.visualstudio.com/docs/agent-customization/mcp-servers)

## Repository Layout

```text
src/RALE.Server/
  Program.cs
  Data/
    RALEContext.cs
    RaleDatabaseInitializer.cs
    Migrations/
  Models/
  Services/
    LoopEngineer.cs
    AgentExecutor.cs
    OrchestrationEngineer.cs
    HttpAgentCapacityClient.cs
    PromptDecomposer.cs
  Tools/
    RaleLoopTools.cs
    RaleOrchestrationTools.cs
    LoopDto.cs
    GoalDto.cs
    AgentDto.cs
    RaleDtoExtensions.cs
tests/RALE.Tests/
images/
  rale-image.ico
  rale-image.png
  rale-package-icon.png
.mcp/server.json
skills/RALE/SKILL.md
```

## MCP Tools

| Tool | Purpose |
| --- | --- |
| `rale_create_loop` | Create a loop and decompose the primary prompt into ordered goals. |
| `rale_get_loop` | Fetch a loop and its goals. |
| `rale_list_goals` | List ordered goals for a loop. |
| `rale_claim_next_goal` | Claim the next ready goal with optimistic concurrency. |
| `rale_complete_goal` | Persist a result, complete a goal, and emit dependent goals. |
| `rale_pause_goal` | Pause a pending or in-progress goal. |
| `rale_resume_goal` | Resume a paused goal and re-emit when ready. |
| `rale_register_agent` | Register an agent card with capabilities, capacity, trust, task types, endpoint, and tool scopes. |
| `rale_list_agents` | List registered agents with load and cached capacity metadata. |
| `rale_discover_agent_capacity` | Query live agent capacity and fall back to cached/profile capacity when needed. |
| `rale_create_master_plan` | Create a capacity-fit multi-agent plan with serial or parallel dependencies and governance metadata. |
| `rale_assign_next_task` | Assign the next ready task for an agent while enforcing load, dependency, policy, and approval gates. |
| `rale_approve_goal` | Approve or reject a goal blocked by a human approval gate. |
| `rale_record_goal_heartbeat` | Persist execution heartbeat/provenance for long-running agent loops. |
| `rale_resplit_goal` | Replace a capacity-mismatched goal with smaller dependency-preserving subtasks. |
| `rale_checkpoint_goal` | Attach a ReactiveMemory drawer reference to the active attempt. |
| `rale_pause_loop` / `rale_resume_loop` | Stop or restart dispatch for a whole loop while retaining checkpoints. |
| `rale_fail_goal` | Report failure and optionally dispatch a fresh attempt within the retry limit. |
| `rale_list_loop_events` / `rale_list_goal_results` | Read paginated audit history and verified results. |

### Orchestrator workflow

1. Recall relevant ReactiveMemory drawers, including any existing RALE loop and Reactive Multi-Agent session IDs. Register host-accessible worker profiles with their actual task types, tool scopes, and usable input capacities after reserving context for tools, memory, and output. Profiles can represent any provider or model available to the host.
2. Have the orchestrator identify self-contained sections and subsections with concrete deliverables. Submit them as `sections` to `rale_create_master_plan` with unique `key`, `objective`, optional `taskType`, and predecessor keys in `dependsOn`. Sections can run in parallel when independent. Oversized sections form a serial chain of bounded fragments. `tokenLimit` and the registered capacity are expressed as character ceilings. Use `includeGoals: false` on create/get and `pageSize` and `afterSequence` with `rale_list_goals` to inspect large plans in pages.
3. For a master plan, the orchestrator calls `rale_assign_next_task` and starts one fresh sub-agent for the returned goal. Map the registered profile to an available host model, provide only the goal's prompt and relevant handoffs, and use the `executionId` to correlate the worker with the attempt. Use `rale_claim_next_goal` for a simple loop. Record the provider, model, worker session, and useful progress with `rale_record_goal_heartbeat`.
4. Have the worker return its result, then close that worker. Verify the deliverable, write a compact ReactiveMemory handoff, and call `rale_complete_goal` with its reference in the result metadata and the dispatched `executionId` when present. For failed attempts use `rale_fail_goal` after shutdown. The next dispatch creates a fresh attempt.
5. To pause, first save the active goal's compact progress in ReactiveMemory and attach the drawer with `rale_checkpoint_goal`. Stop the worker, then pause the goal or loop in RALE. On resume, retrieve the saved drawer and relevant prerequisite results before dispatching a new worker. Use `rale_list_loop_events` and `rale_list_goal_results` for audit and recovery. For an abandoned attempt, confirm the old worker has stopped before requeuing it.

Prefer local execution for local coordination. For example, an interval-based wait should use a bounded local timer or process monitor that reports progress and wakes the orchestrator for the next state inspection; it should not allocate an AI agent merely to sleep. Use sub-agents only for meaningful independent work and always close them after completion or failure.

## Database Schema

SQLite tables:

- `Loops`: primary objective, status, token limit, execution pattern, constraints, artifacts, priority, deadline, iteration limit, optimistic version.
- `Goals`: sequence, description, bounded prompt, JSON dependencies, assigned agent, task type, artifacts, approval state, policy state, retry and iteration limits, status, optimistic version.
- `Agents`: agent card metadata, endpoint, current load, trust level, tool scopes, capacity cache, optional assigned goal.
- `AgentEvents`: append-only audit trail for registration, capacity discovery, and capacity fallback.
- `GoalResults`: output, JSON metadata, completion time.
- `LoopEvents`: append-only audit trail for loop and goal transitions.

The schema is initialized through EF Core migrations at server startup.

## Installation

### Requirements

- .NET 10 SDK
- An MCP-capable client such as VS Code, Visual Studio, Claude Desktop, or another MCP 1.x host

### Install as a .NET tool

Once the NuGet package is published:

```powershell
dotnet tool install -g CP.Reactive.Agentic.Loop.Engineer.MCP.Server
```

Then configure your MCP client:

```json
{
  "type": "stdio",
  "command": "reactive-agentic-loop-engineer-mcp-server"
}
```

### Install the RALE skill

The NuGet package includes `skills/RALE/SKILL.md` in the tool payload. On the first server launch, including launches through `dnx`, RALE installs it for local hosts with existing configuration directories. An existing skill copy is preserved.

To install the skill before opening a new session, run the installed tool with the host name:

```powershell
reactive-agentic-loop-engineer-mcp-server --install-skill codex
```

Use `claude` for Claude Code or `copilot` for GitHub Copilot CLI. Add `--force` to replace the installed RALE skill with the copy bundled in your current package. Start a new host session so it can discover the skill.

| Host | Default personal skill file | Configuration override |
| --- | --- | --- |
| Codex | `~/.agents/skills/rale/SKILL.md` | `$CODEX_HOME/skills/rale/SKILL.md` |
| Claude Code | `~/.claude/skills/rale/SKILL.md` | `$CLAUDE_CONFIG_DIR/skills/rale/SKILL.md` |
| GitHub Copilot CLI | `~/.copilot/skills/rale/SKILL.md` | `$COPILOT_HOME/skills/rale/SKILL.md` |

MCP clients with resource support can also read the bundled skill at `rale://skills/rale/SKILL.md`.

### Install via `dnx`

Use the badge links at the top of this file, or configure manually:

```json
{
  "type": "stdio",
  "command": "dnx",
  "args": ["CP.Reactive.Agentic.Loop.Engineer.MCP.Server@1.*", "--yes"]
}
```

### Manual configuration from source

Clone the repository and configure your MCP client to launch the server from source:

```json
{
  "name": "reactive-agentic-loop-engineer-mcp-server",
  "type": "stdio",
  "command": "dotnet",
  "args": [
    "run",
    "--project",
    "/path/to/ReactiveAgenticLoopEngineer/src/RALE.Server/RALE.Server.csproj"
  ]
}
```

### Run from source

```powershell
dotnet run --project src/RALE.Server/RALE.Server.csproj
```

By default RALE stores SQLite data at:

```text
src/RALE.Server/bin/<Configuration>/net10.0/data/rale.db
```

Override it with configuration key `ConnectionStrings:RALE`.

## Test

```powershell
dotnet test --solution src/ReactiveAgenticLoopEngineer.slnx --configuration Debug
```

Coverage with Microsoft.Testing.Platform:

```powershell
dotnet test --solution src/ReactiveAgenticLoopEngineer.slnx --configuration Debug --results-directory TestResults -- --coverage --coverage-output TestResults/coverage.cobertura.xml --coverage-output-format cobertura
```

## CI and Release Bounds

`BuildOnly.yml` runs the NUKE `Test` target once. Its local PowerShell monitor reports activity every 30 seconds, terminates the process tree after 20 minutes, and is contained by a 25-minute GitHub job timeout. `BuildDeploy.yml` gives build-and-pack the same 20-minute command limit inside a 30-minute release job; signing and NuGet publishing also have job and command bounds.

Release jobs use the protected `release` environment. A job shown by GitHub as **Waiting for approval** has not entered the build command and is not a build hang; an authorized reviewer must approve the environment before its runner work can start.

For a major release, CI derives the new major from the computed package version and rewrites exactly the three URL-encoded install references plus the one plain `dnx` reference in this README. It commits the resulting `major.*` update to the selected remote branch before packaging, then uses that new commit as the GitHub release/tag target. Major releases reject tag and SHA sources because those refs cannot safely persist the README update. Patch and minor releases leave the four references unchanged.

## Operational Notes

- Keep logs on stderr for stdio MCP transport.
- Treat MCP tool inputs as untrusted; tool methods validate required values and use `McpException` for client-visible validation errors.
- Keep `tokenLimit` conservative. RALE currently treats the limit as a character ceiling and exposes `EstimateTokens` for a conservative 4-chars-per-token estimate.
- Subscribers may receive the same pending goal event more than once; executors must claim before executing. Only one claim succeeds.
- Persisted results and loop events allow crash recovery and audit inspection.
- Register agents before creating a master plan. RALE requests live capacity from `GET /agents/{id}/capacity?taskProfile=...` when an endpoint is configured, then falls back to fresh cached capacity or the registered profile.
- Use `rale_create_master_plan` for multi-agent work. It stores policy violations on each generated goal and blocks assignment until `rale_approve_goal` clears human approval gates.
- Use `rale_record_goal_heartbeat` for long-running agent loops and `rale_resplit_goal` when an agent reports capacity mismatch. Re-splitting is bounded by each goal's iteration limit.
- For host-driven work, use RALE as the execution record, ReactiveMemory for cross-session recall, and Reactive Multi-Agent for durable sub-agent orchestration. An assigned execution needs its dispatch identifier on heartbeat, checkpoint, failure, and completion calls.
- Pause a goal before an intentional stop and resume from persisted state later. Heartbeats are liveness evidence, not automatic recovery; the agent-side orchestrator decides when policy permits retry, re-splitting, reassignment, or escalation.
