// Copyright (c) 2023-2026 Chris Pulman and Contributors. All rights reserved.
// Chris Pulman and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using ModelContextProtocol.Server;

namespace RALE.Server.Skills;

/// <summary>Exposes the exact bundled skill to MCP clients.</summary>
[McpServerResourceType]
public static class RaleSkillResource
{
    /// <summary>The resource identifier advertised to clients at initialization.</summary>
    private const string ResourceUri = "rale://skills/rale/SKILL.md";

    /// <summary>Gets the URI of the distributed skill.</summary>
    public static string Uri => ResourceUri;

    /// <summary>Reads the installed package's RALE instructions.</summary>
    /// <param name="cancellationToken">A token that cancels the read.</param>
    /// <returns>The skill Markdown.</returns>
    [McpServerResource(UriTemplate = ResourceUri, Name = "rale-skill", MimeType = "text/markdown")]
    [Description("RALE skill for planning, dispatch, checkpoints, and audit.")]
    public static Task<string> ReadSkill(CancellationToken cancellationToken) => File.ReadAllTextAsync(SkillInstaller.SkillFile, cancellationToken);
}
