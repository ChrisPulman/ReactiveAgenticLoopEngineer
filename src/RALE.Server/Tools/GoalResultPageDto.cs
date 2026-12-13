// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace RALE.Server.Tools;

/// <summary>A bounded page of persisted goal results.</summary>
/// <param name="Items">The results in identifier order.</param>
/// <param name="NextCursor">The cursor to request another page, or null at the end.</param>
public sealed record GoalResultPageDto(IReadOnlyList<GoalResultDto> Items, Guid? NextCursor);
