---
name: rale
description: Use Reactive Agentic Loop Engineer from Codex, Claude Code, or GitHub Copilot for durable goal loops, capacity-fit planning, ReactiveMemory checkpoints, and audit.
---

# RALE MCP Server

Use this skill when an agent needs to operate or extend the Reactive Agentic Loop Engineer MCP server.

The MCP server ships this skill and publishes the same Markdown as `rale://skills/rale/SKILL.md`. For a task that spans sessions, recover the existing RALE loop and companion session before planning new work.

## Required Companion MCP Servers

Configure these companion servers in the orchestrating MCP host:

- Use `CP.ReactiveMemory.Mcp.Server` to search durable memory before planning and to store compact decisions, corrections, checkpoints, and verified outcomes for reuse across sessions, projects, and chats.
- Use `CP.Reactive.Multi.Agent.MCP.Server` to create or resume the durable multi-agent session, select specialists, manage named sub-agents, record checkpoints/results/heartbeats, apply recovery policy, and close every completed or failed sub-agent.

Each package runs as its own MCP server. RALE owns persisted goal-loop state and audit history. One orchestrator coordinates all three servers and owns user authorization and worker lifecycle.

## Bounded Completion Loop

1. Search Reactive Memory for the objective, project, and prior loop/session identifiers. Resume the matching RALE loop and Reactive Multi-Agent session instead of creating duplicates.
2. Inspect `rale_get_loop` with `includeGoals: false` and `rale_list_goals` with `pageSize` and `afterSequence` for large plans. Check dependencies, policy/approval state, retry count and limit, deadline, constraints, and required artifacts before selecting work.
3. Claim a simple-loop goal or assign a master-plan goal using the mutually exclusive workflows below. Execute the smallest useful unit with local tools or a meaningful specialist sub-agent.
4. Record heartbeats and checkpoints while useful work is active. Send the `executionId` returned by claim or assignment with each worker update. Close the worker after it returns, verify its deliverable, and record a compact result or failure in RALE.
5. For interruption, save a compact ReactiveMemory drawer first. Attach its ID with `rale_checkpoint_goal`, stop the worker, and call `rale_pause_loop` or `rale_pause_goal`. After resuming, pass the drawer and relevant prerequisite results to a fresh worker. Inspect `rale_list_loop_events` and `rale_list_goal_results` to recover or audit the history.

The MCP host schedules and stops workers, verifies deadlines and artifacts, and decides when stale work can safely be retried. Call `rale_fail_goal` with `retry: true` for retryable failures within the persisted limit.

## Single-Executor Workflow

1. For one executor, send the objective as `primaryPrompt` to `rale_create_loop` with a conservative `tokenLimit`. Use a master plan when work needs explicit task types, dependencies, artifacts, or approval gates.
2. Treat `tokenLimit` as a hard prompt-length ceiling. RALE must never emit a goal whose `Prompt.Length` exceeds that limit.
3. Inspect the persisted contract with `rale_get_loop` and `rale_list_goals`; do not infer a goal's ownership, dependency state, or approval state from local conversation alone.
4. Claim a single ready goal with `rale_claim_next_goal` immediately before executing it. If no goal is returned, inspect the persisted statuses and dependencies before deciding whether to wait, resume, or finish.
5. Record `rale_record_goal_heartbeat` while a claimed goal runs long enough that another executor could mistake it for abandoned work.
6. Pause with `rale_pause_goal` before an intentional interruption and resume only with `rale_resume_goal`. Do not complete paused, unclaimed, or partially verified work.
7. Complete verified work with `rale_complete_goal`, including concise output and structured metadata that reconstructs decisions, artifacts, and downstream dependencies.

## Execution Contract

- Use RALE as the durable source of truth for a loop while keeping user authorization, tool permissions, and repository safety rules in force.
- For a simple loop created with `rale_create_loop`, execute one claimed goal at a time. For a master plan, do not call `rale_claim_next_goal`; use the assigned-goal workflow below. Always use the goal IDs returned by RALE, never locally invented IDs.
- Before any irreversible or external action, inspect the goal's policy and approval state. If RALE blocks it for human approval, use `rale_approve_goal` only when that approval has actually been obtained.
- Report evidence in completion metadata: files changed, commands/tests run, external effects, and unresolved risks. Keep secrets and raw credentials out of prompts, metadata, and loop events.
- When capacity no longer fits, record the handoff, close the worker, and call `rale_resplit_goal` with a concrete reason, a smaller `capacityLimit`, and the `executionId` if the attempt is active.
- Prefer a local tool or process for local coordination. If work only needs an interval wait, use a bounded local timer/process monitor, report periodic progress, and wake for the next persisted-state inspection; do not spend an AI-agent request merely sleeping.
- Use sub-agents for meaningful independent tasks, not trivial commands. Give every build or potentially long process a hard timeout that the orchestrator can cancel, record its result, and close the sub-agent after success or failure.

## Multi-Agent Orchestration Workflow

1. Register the model profiles available to the host with `rale_register_agent`. Include task types, trust, tool scopes, concurrency, and the character capacity available for prompts after reserving context for memory and output.
2. Create a capacity-fit plan with `rale_create_master_plan`. Provide semantic `sections` with unique keys, objectives, task types, and dependency keys. Choose `parallel` for independent sections and `serial` for an ordered plan. For large plans set `includeGoals: false`.
3. Call `rale_assign_next_task(loopId, agentId)` and start one fresh worker for the returned goal using the model associated with that profile. Pass a focused work packet with the goal, required evidence, and selected memory references. Include the worker session and model in the heartbeat or result metadata.
4. Assignment enforces dependencies, agent load, policy state, and human approval gates. Clear a human gate with `rale_approve_goal` only after that approval has been obtained; policy violations remain auditable.
5. When the worker returns, close it immediately. Record verified work with `rale_complete_goal` and a durable ReactiveMemory handoff reference. Use `rale_fail_goal` for a failed attempt and use a fresh worker on retry.
6. Use `rale_resplit_goal` when an agent reports capacity mismatch. Re-splitting is bounded by the goal iteration limit, preserves downstream dependencies, and records audit events.
7. Reconcile RALE with Reactive Multi-Agent checkpoints and ReactiveMemory. Confirm successful delivery when the loop is `Complete`. If the loop is `Failed`, report the blocking goal and use audit pages to reconstruct attempts and results.

## Operational Rules

- Keep MCP transport on stdio and logs on stderr.
- Use ReactiveMemory drawers for intermediate handoffs, `GoalResults` for verified results, and `LoopEvents` for audit history.
- Split prompts early when accounting is uncertain.
- Sanitize prompts and restrict tool scope before delegating goal execution.
- Treat agent endpoints as open-world calls. Use cached capacity and human approval gates when discovery fails or trust/tool-scope checks are not satisfied.
- Treat heartbeats as persisted liveness evidence, not proof of completion or automatic recovery. Apply retries, reassignment, re-splitting, or escalation only when the persisted policy and user authorization permit them.
- Governance is persisted dispatch policy, not hard authentication or authorization. Continue to enforce MCP host credentials, operating-system permissions, secrets boundaries, and user approvals outside RALE.
- Prefer TUnit tests and TUnit assertions when changing decomposition, goal status transitions, or persistence behavior.
