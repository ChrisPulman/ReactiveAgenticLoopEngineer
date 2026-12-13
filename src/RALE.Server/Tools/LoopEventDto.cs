// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace RALE.Server.Tools;

/// <summary>A persisted audit event.</summary>
/// <param name="Id">The event identifier.</param>
/// <param name="LoopId">The affected loop identifier.</param>
/// <param name="GoalId">The affected goal identifier, if any.</param>
/// <param name="Type">The event type.</param>
/// <param name="Detail">The recorded event detail.</param>
/// <param name="CreatedAt">When the event was recorded.</param>
public sealed record LoopEventDto(Guid Id, Guid LoopId, Guid? GoalId, string Type, string Detail, DateTimeOffset CreatedAt);
