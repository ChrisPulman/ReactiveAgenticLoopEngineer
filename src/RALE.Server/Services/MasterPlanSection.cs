// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace RALE.Server.Services;

/// <summary>Defines an independently meaningful unit of a master plan.</summary>
public sealed record MasterPlanSection
{
    /// <summary>Gets the unique section key used by dependencies.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the complete work instruction for this section.</summary>
    public required string Objective { get; init; }

    /// <summary>Gets the task type, or null to inherit the plan task type.</summary>
    public string? TaskType { get; init; }

    /// <summary>Gets section keys that must complete before this section starts.</summary>
    public IReadOnlyList<string> DependsOn { get; init; } = [];
}
