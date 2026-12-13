// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RALE.Server.Skills;

namespace RALE.Server;

/// <summary>Provides the RALE MCP server application entry point.</summary>
internal static class Program
{
    /// <summary>Runs the RALE MCP server until its stdio transport is closed.</summary>
    /// <param name="args">The host command-line arguments.</param>
    /// <returns>The exit code after setup or the server lifetime.</returns>
    internal static async Task<int> Main(string[] args)
    {
        if (args is [SkillInstaller.InstallOption, ..])
        {
            using var loggerFactory = LoggerFactory.Create(static logging =>
                logging.AddConsole(static options => options.LogToStandardErrorThreshold = LogLevel.Trace));
            return SkillInstaller.InstallFromCommand(args, loggerFactory.CreateLogger(nameof(SkillInstaller)));
        }

        using var host = RaleMcpServerHostExtensions.CreateHost(args);
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SkillInstaller));
        SkillInstaller.InstallForConfiguredHosts(logger);
        await host.RunAsync().ConfigureAwait(false);
        return 0;
    }
}
