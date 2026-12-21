using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using SkyCD.SDK.FileFormats.DataLoss;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

internal sealed class LegacyPathCaseCollisions
{
    private long blankAncestorAffected;
    private long affected;
    private long normalizedAffected;
    private long fileFolderAffected;

    internal static bool SupportsFormat(string formatId) =>
        formatId.ToLowerInvariant() is "legacy-scd" or "legacy-cscd" or "legacy-scd-binary";

    public void AddPart(IReadOnlyList<LegacyRowEntry> projected, string formatId,
        CancellationToken cancellationToken)
    {
        List<LegacyDecodedPath> paths;
        try
        {
            paths = LegacyDecodedPaths.Read(projected, formatId, cancellationToken).ToList();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            // Leave an invalid hierarchy to the writer's existing error path.
            return;
        }

        foreach (var row in projected.Where(row => row.HasBlankAncestor))
        {
            cancellationToken.ThrowIfCancellationRequested();
            blankAncestorAffected++;
        }

        var byComponent = new Dictionary<(PathNode? Parent, string FoldedName), PathNode>();
        var nodes = new List<PathNode>();
        var leaves = new List<(PathNode Node, int SourceIndex, string? FilePath)>(paths.Count);
        var exactTerminals = new Dictionary<(PathNode Node, string Spelling), HashSet<int>>();
        foreach (var row in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PathNode? parent = null;
            var components = GetIdentityParts(row.Path.Trim()).ToArray();
            foreach (var (spelling, identity) in components)
            {
                if (parent is not null)
                {
                    parent.HasChildren = true;
                }

                var key = (parent, identity);
                if (!byComponent.TryGetValue(key, out var node))
                {
                    node = new PathNode(parent, spelling);
                    byComponent.Add(key, node);
                    nodes.Add(node);
                }
                else if (!string.Equals(node.Spelling, spelling, StringComparison.Ordinal))
                {
                    node.IsAliased = true;
                }

                parent = node;
            }

            if (parent is not null && row.SourceIndex is { } sourceIndex)
            {
                var source = projected[sourceIndex];
                var filePath = !source.IsDirectory && (!row.IsDirectory || source.SizeBytes is >= 0) &&
                    !LegacyImportPathIdentity.TryGetHttpsUri(row.Path.Trim(), out _)
                    ? source.Path : null;
                leaves.Add((parent, sourceIndex, filePath));
                // Filesystem components contain no slash. HTTPS always has one canonical
                // resource component below its canonical host.
                var exactPath = string.Join('/', components.Select(component => component.Spelling));
                var terminal = (parent, exactPath);
                if (!exactTerminals.TryGetValue(terminal, out var sources))
                {
                    sources = [];
                    exactTerminals.Add(terminal, sources);
                }

                sources.Add(sourceIndex);
            }
        }

        // Parents appear before children. This also marks entries whose own names differ but
        // whose reconstructed ancestors collapse together.
        foreach (var node in nodes)
        {
            node.IsAliased |= node.Parent?.IsAliased == true;
        }

        var normalizedSources = new HashSet<int>();
        foreach (var sources in exactTerminals.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sources.Count > 1)
            {
                normalizedSources.UnionWith(sources);
            }
        }

        var fileFolderSources = new HashSet<int>();
        foreach (var leaf in leaves)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (leaf.Node.HasChildren && leaf.FilePath is not null)
            {
                fileFolderSources.Add(leaf.SourceIndex);
            }
        }

        fileFolderAffected += fileFolderSources.Count;
        normalizedAffected += normalizedSources.Count;
        affected += leaves.Where(leaf => leaf.Node.IsAliased && !normalizedSources.Contains(leaf.SourceIndex))
            .Select(leaf => leaf.SourceIndex).Distinct().Count();
    }

    public FileFormatDataLossCollection CreateLossItems()
    {
        var items = new FileFormatDataLossCollection();
        if (affected > 0) items.Add(LegacyLossReasons.PathCaseCollision, affected);
        if (normalizedAffected > 0) items.Add(LegacyLossReasons.NormalizedPathCollision, normalizedAffected);
        if (fileFolderAffected > 0) items.Add(LegacyLossReasons.FileFolderConflict, fileFolderAffected);
        if (blankAncestorAffected > 0) items.Add(LegacyLossReasons.BlankAncestor, blankAncestorAffected);
        return items;
    }

    private static IEnumerable<(string Spelling, string Identity)> GetIdentityParts(string path)
    {
        if (LegacyImportPathIdentity.TryGetHttpsUri(path, out var uri))
        {
            yield return (uri.Host, LegacyImportPathIdentity.Fold(uri.Host));
            // The desktop uses a case-sensitive resource key below the canonical hostname.
            yield return (uri.AbsoluteUri, uri.AbsoluteUri);
            yield break;
        }

        foreach (var segment in LegacyImportPathIdentity.SplitFileSystemPath(path))
        {
            yield return (segment, segment);
        }
    }

    private sealed class PathNode(PathNode? parent, string spelling)
    {
        public PathNode? Parent { get; } = parent;
        public string Spelling { get; } = spelling;
        public bool IsAliased { get; set; }
        public bool HasChildren { get; set; }
    }
}
