// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RALE.Server.Data.Migrations;

/// <summary>Adds durable execution fencing and goal checkpoint references.</summary>
[DbContext(typeof(RALEContext))]
[Migration("20261213150000_GoalExecutionCheckpoint")]
public sealed class GoalExecutionCheckpoint : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        _ = migrationBuilder.AddColumn<Guid>("ExecutionId", nameof(RALEContext.Goals), nullable: true);
        _ = migrationBuilder.AddColumn<string>("CheckpointReference", nameof(RALEContext.Goals), nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        _ = migrationBuilder.Sql("ALTER TABLE Goals DROP COLUMN CheckpointReference;");
        _ = migrationBuilder.Sql("ALTER TABLE Goals DROP COLUMN ExecutionId;");
    }
}
