// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace RALE.Server.Skills;

/// <summary>Installs the bundled workflow into supported hosts' personal skill directories.</summary>
internal static partial class SkillInstaller
{
    /// <summary>The command option for installing the packaged skill without running the server.</summary>
    internal const string InstallOption = "--install-skill";

    /// <summary>The explicit option for replacing an existing skill.</summary>
    private const string ForceOption = "--force";

    /// <summary>The supported hosts and their personal configuration directories.</summary>
    private static readonly (string Name, string EnvironmentVariable, string DefaultState, string DefaultSkillRoot)[] Hosts =
    [
        ("codex", "CODEX_HOME", ".codex", ".agents"),
        ("claude", "CLAUDE_CONFIG_DIR", ".claude", ".claude"),
        ("copilot", "COPILOT_HOME", ".copilot", ".copilot"),
    ];

    /// <summary>Gets the path resolved from the installed tool payload.</summary>
    internal static string SkillFile { get; } = Path.Combine(AppContext.BaseDirectory, "skills", "RALE", "SKILL.md");

    /// <summary>Installs the skill for local hosts already configured on this account.</summary>
    /// <param name="logger">The logger used for setup diagnostics.</param>
    internal static void InstallForConfiguredHosts(ILogger logger)
    {
        foreach (var host in Hosts)
        {
            _ = TryInstall(host, false, true, logger);
        }
    }

    /// <summary>Runs explicit skill setup for the selected host.</summary>
    /// <param name="args">The command line starting with the installation option.</param>
    /// <param name="logger">The logger used for setup diagnostics.</param>
    /// <returns>The process exit code.</returns>
    internal static int InstallFromCommand(string[] args, ILogger logger)
    {
        if (args is [InstallOption, _] or [InstallOption, _, ForceOption])
        {
            foreach (var host in Hosts)
            {
                if (string.Equals(host.Name, args[1], StringComparison.Ordinal))
                {
                    return TryInstall(host, args[^1] == ForceOption, false, logger) ? 0 : 1;
                }
            }
        }

        LogUsage(logger);
        return 1;
    }

    /// <summary>Resolves the destination root from an explicit override or personal profile.</summary>
    /// <param name="host">The host configuration defaults.</param>
    /// <param name="automatic">Whether the host must already be configured.</param>
    /// <returns>The destination root, or null when none is appropriate.</returns>
    private static string? GetDestinationRoot((string Name, string EnvironmentVariable, string DefaultState, string DefaultSkillRoot) host, bool automatic)
    {
        var configuredHome = Environment.GetEnvironmentVariable(host.EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configuredHome))
        {
            return configuredHome;
        }

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(profile))
        {
            return null;
        }

        var root = Path.Combine(profile, host.DefaultSkillRoot);
        return automatic && !Directory.Exists(Path.Combine(profile, host.DefaultState)) && !Directory.Exists(root) ? null : root;
    }

    /// <summary>Resolves the host configuration and installs the skill when appropriate.</summary>
    /// <param name="host">The host's name, environment override, and default directories.</param>
    /// <param name="overwrite">Whether to replace an existing copy.</param>
    /// <param name="automatic">Whether setup requires an existing host configuration.</param>
    /// <param name="logger">The logger used for setup diagnostics.</param>
    /// <returns>Whether setup completed or was unnecessary.</returns>
    private static bool TryInstall((string Name, string EnvironmentVariable, string DefaultState, string DefaultSkillRoot) host, bool overwrite, bool automatic, ILogger logger)
    {
        try
        {
            var configuredHome = GetDestinationRoot(host, automatic);
            if (configuredHome is null)
            {
                if (!automatic)
                {
                    LogSetupFailed(logger, host.Name, "The host home or user profile could not be resolved.");
                }

                return automatic;
            }

            var target = Path.Combine(Path.GetFullPath(configuredHome), "skills", "rale", "SKILL.md");
            var installed = Install(target, overwrite);
            if (!automatic)
            {
                var status = installed ? "Installed" : "Already present";
                LogInstalled(logger, status, target);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            LogSetupFailed(logger, host.Name, exception.Message);
            return false;
        }
    }

    /// <summary>Copies the published skill into place atomically.</summary>
    /// <param name="target">The final skill path.</param>
    /// <param name="overwrite">Whether to explicitly replace an existing copy.</param>
    /// <returns>Whether this invocation installed the skill.</returns>
    private static bool Install(string target, bool overwrite)
    {
        if (!overwrite && File.Exists(target))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(target) ?? throw new InvalidOperationException("The skill path must include a directory.");
        _ = Directory.CreateDirectory(directory);
        var temporaryFile = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.Copy(SkillFile, temporaryFile);
            File.Move(temporaryFile, target, overwrite);
            return true;
        }
        catch (IOException) when (!overwrite && File.Exists(target))
        {
            return false;
        }
        finally
        {
            File.Delete(temporaryFile);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Usage: reactive-agentic-loop-engineer-mcp-server --install-skill <codex|claude|copilot> [--force]")]
    private static partial void LogUsage(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "{Status}: {Target}")]
    private static partial void LogInstalled(ILogger logger, string status, string target);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "RALE skill setup for {HostName} could not complete: {Reason}")]
    private static partial void LogSetupFailed(ILogger logger, string hostName, string reason);
}
