using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.Services;

public record VariableItem(string Name, string Value, string SourceFile)
{
    public string DisplayLabel => $"{Name} = {Value}   [{SourceFile}]";
}
public record ProjectNode(
    string ProjectDir,
    string AssemblyName,
    List<string> ReferencedProjectDirs);
public static partial class ContentGraphService
{
    /// <summary>
    /// This service scans the open Visual Studio solution directory for all *.help.html and *.content.html files, 
    /// maps them to your {ProjectName}/{RelativePath} virtual format, and 
    /// uses a Depth-First Search (DFS) on the existing <Import src="..." /> graph 
    /// to filter out any file that would create a cycle if imported into the currently active file.
    /// </summary>
    private static readonly Regex ImportRegex = GetImportRegex();
    [GeneratedRegex(@"<import\s+[^>]*src\s*=\s*[""'](?<src>[^""']+)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GetImportRegex();
    private static readonly Regex VariablesBlockRegex = GetVariablesBlockRegex();
    [GeneratedRegex(@"<variables\b[^>]*>(?<inner>[\s\S]*?)</variables>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GetVariablesBlockRegex();
    private static readonly Regex VarTagRegex = GetVarTagRegex();
    [GeneratedRegex(@"<var\b(?<attrs>[^>]*?)/?>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GetVarTagRegex();
    private static readonly Regex VarAttrRegex = GetVarAttrRegex();
    [GeneratedRegex(@"\b(?<key>name|value)\s*=\s*[""'](?<val>[^""']*)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GetVarAttrRegex();
    [GeneratedRegex(@"<AssemblyName>\s*([^<]+?)\s*</AssemblyName>", RegexOptions.IgnoreCase)]
    public static partial Regex AssemblyRegex();

    private static IEnumerable<string> AllFiles(IReadOnlyList<ProjectNode> projects) =>
        projects
            .Select(p => p.ProjectDir)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(Directory.Exists)
            .SelectMany(dir => Directory.EnumerateFiles(dir, "*.html", SearchOption.AllDirectories))
            .Where(p => (p.EndsWith(".help.html", StringComparison.OrdinalIgnoreCase)
              || p.EndsWith(".content.html", StringComparison.OrdinalIgnoreCase))
              && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
              && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
              && !p.Contains($"{Path.DirectorySeparatorChar}Help{Path.DirectorySeparatorChar}YourApp", StringComparison.OrdinalIgnoreCase)
              && !p.Contains($"{Path.DirectorySeparatorChar}Content{Path.DirectorySeparatorChar}YourApp", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private sealed record SolutionGraph(
        Dictionary<string, string> VirtualToPhysical,
        Dictionary<string, string> PhysicalToCanonical,
        Dictionary<string, List<string>> ChildrenOf,
        Dictionary<string, List<string>> ParentsOf);

    private static SolutionGraph BuildSolutionGraph(IReadOnlyList<ProjectNode> projects)
    {
        Dictionary<string, string> virtualToPhysical = [with(StringComparer.OrdinalIgnoreCase)];
        Dictionary<string, string> physicalToCanonical = [with(StringComparer.OrdinalIgnoreCase)];

        // Order projects by longest ProjectDir first so nested project folders match accurately
        List<ProjectNode> orderedProjects = [..projects
            .OrderByDescending(p => p.ProjectDir.Length)];

        foreach (string rawFile in AllFiles(orderedProjects))
        {
            string file = Path.GetFullPath(rawFile);
            ProjectNode? owner = orderedProjects.FirstOrDefault(p =>
                file.StartsWith(p.ProjectDir, StringComparison.OrdinalIgnoreCase));
            if (owner is null)
                continue;

            string relToProject = Path.GetRelativePath(owner.ProjectDir, file).Replace('\\', '/');
            string projectPrefixedPath = $"{owner.AssemblyName}/{relToProject}";
            virtualToPhysical[projectPrefixedPath] = file;

            string webRelPath = relToProject.StartsWith("wwwroot/", StringComparison.OrdinalIgnoreCase)
                ? relToProject["wwwroot/".Length..] : relToProject;

            string rclVirtualPath = $"_content/{owner.AssemblyName}/{webRelPath}";
            virtualToPhysical[rclVirtualPath] = file;

            // If the project is referenced by another project in the solution, use _content/{AssemblyName}/...
            // otherwise (host/root app) use {AssemblyName}/{RelPath}
            bool isReferencedLibrary = orderedProjects.Any(other =>
                other.ReferencedProjectDirs.Contains(owner.ProjectDir, StringComparer.OrdinalIgnoreCase));

            physicalToCanonical[file] = isReferencedLibrary ? rclVirtualPath : projectPrefixedPath;
        }

        Dictionary<string, List<string>> childrenOf = [with(StringComparer.OrdinalIgnoreCase)];
        Dictionary<string, List<string>> parentsOf = [with(StringComparer.OrdinalIgnoreCase)];

        foreach ((string physicalFile, string parentCanonical) in physicalToCanonical)
        {
            string content = File.ReadAllText(physicalFile);
            List<string> resolvedChildren = [];

            foreach (Match m in ImportRegex.Matches(content))
            {
                string childCanonical = ResolveImportTarget(m.Groups["src"].Value,
                    physicalFile, virtualToPhysical, physicalToCanonical);
                if (string.IsNullOrWhiteSpace(childCanonical))
                    continue;

                resolvedChildren.Add(childCanonical);
                if (!parentsOf.TryGetValue(childCanonical, out List<string>? parentList))
                {
                    parentList = [];
                    parentsOf[childCanonical] = parentList;
                }
                if (!parentList.Contains(parentCanonical, StringComparer.OrdinalIgnoreCase))
                    parentList.Add(parentCanonical);
            }
            childrenOf[parentCanonical] = [..resolvedChildren.Distinct(StringComparer.OrdinalIgnoreCase)];
        }
        return new SolutionGraph(virtualToPhysical, physicalToCanonical, childrenOf, parentsOf);
    }

    private static string ResolveImportTarget(string rawSrc, string importingPhysicalFile,
        Dictionary<string, string> virtualToPhysical, Dictionary<string, string> physicalToCanonical)
    {
        string trimmed = rawSrc.Trim().Replace('\\', '/');
        if (string.IsNullOrEmpty(trimmed)) return string.Empty;
        string withoutLeadingSlash = trimmed.TrimStart('/');
        if (virtualToPhysical.TryGetValue(withoutLeadingSlash, out string? physical) &&
            physicalToCanonical.TryGetValue(physical, out string? canonical))
            return canonical;
        string? importingDir = Path.GetDirectoryName(importingPhysicalFile);
        if (!string.IsNullOrEmpty(importingDir))
        {
            string candidatePhysical = Path.GetFullPath(Path.Combine(importingDir, trimmed));
            if (physicalToCanonical.TryGetValue(candidatePhysical, out string? relCanonical))
                return relCanonical;
        }
        return withoutLeadingSlash;
    }

    public static List<string> GetSafeImportCandidates( IReadOnlyList<ProjectNode> projects, string currentFilePath)
    {
        SolutionGraph graph = BuildSolutionGraph(projects);
        string normalizedCurrentPhysical = Path.GetFullPath(currentFilePath).Replace('/', Path.DirectorySeparatorChar);
        string currentCanonical = graph.PhysicalToCanonical.TryGetValue(normalizedCurrentPhysical, out var found)
            ? found : string.Empty;
        string requiredSuffix = normalizedCurrentPhysical.EndsWith(".help.html", StringComparison.OrdinalIgnoreCase)
            ? ".help.html" : ".content.html";

        HashSet<string> allowedProjectDirs = GetReachableProjectDirs(projects, normalizedCurrentPhysical);
        List<string> safeCandidates = [];
        foreach (string candidate in graph.PhysicalToCanonical.Values.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k))
        {
            if (!candidate.EndsWith(requiredSuffix, StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(candidate, currentCanonical, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!graph.VirtualToPhysical.TryGetValue(candidate, out string? candidatePhysical))
                continue;
            string fullCandidatePhysical = Path.GetFullPath(candidatePhysical).Replace('/', Path.DirectorySeparatorChar);
            // Exclude self
            if (string.Equals(fullCandidatePhysical, normalizedCurrentPhysical, StringComparison.OrdinalIgnoreCase))
                continue;
            // Enforce project dependency direction: only allow files in the current project or referenced libraries
            if (!allowedProjectDirs.Any(dir => fullCandidatePhysical.StartsWith(dir, StringComparison.OrdinalIgnoreCase)))
                continue;
            // Block direct and multi-hop circular imports
            if (!CanReach(candidate, currentCanonical, graph.ChildrenOf, [with(StringComparer.OrdinalIgnoreCase)]))
                safeCandidates.Add(candidate);
        }
        return safeCandidates;
    }

    public static async Task<List<VariableItem>> GetAvailableVariablesAsync(
    IReadOnlyList<ProjectNode> projects, string currentFilePath, string activeEditorContent, CancellationToken token = default)
    {
        SolutionGraph graph = BuildSolutionGraph(projects);
        string normalizedCurrentPhysical = Path.GetFullPath(currentFilePath).Replace('/', Path.DirectorySeparatorChar);
        string currentCanonical = graph.PhysicalToCanonical.TryGetValue(normalizedCurrentPhysical, out var found)
            ? found : string.Empty;

        Dictionary<string, VariableItem> collected = [with(StringComparer.OrdinalIgnoreCase)];
        ExtractVarsFromHtml(activeEditorContent, "Current File", collected);

        // Walk UPWARD through parent & root files (Grandchild <- LibA <- Root)
        HashSet<string> visitedUp = [with(StringComparer.OrdinalIgnoreCase), currentCanonical];
        Queue<string> upQueue = new();
        if (graph.ParentsOf.TryGetValue(currentCanonical, out List<string>? directParents))
            foreach (string p in directParents) upQueue.Enqueue(p);

        while (upQueue.Count > 0)
        {
            string parentCanonical = upQueue.Dequeue();
            if (!visitedUp.Add(parentCanonical)) continue;
            if (graph.VirtualToPhysical.TryGetValue(parentCanonical, out string? physicalPath))
                ExtractVarsFromHtml(await File.ReadAllTextAsync(physicalPath, token), parentCanonical, collected);
            if (graph.ParentsOf.TryGetValue(parentCanonical, out List<string>? grandParents))
                foreach (string gp in grandParents) upQueue.Enqueue(gp);
        }

        // Walk DOWNWARD through child & grandchild libraries (Root -> LibA -> LibB)
        HashSet<string> visitedDown = [with(StringComparer.OrdinalIgnoreCase), currentCanonical];
        Queue<string> downQueue = new();
        foreach (Match m in ImportRegex.Matches(activeEditorContent))
        {
            string childCanonical = ResolveImportTarget(m.Groups["src"].Value, normalizedCurrentPhysical, graph.VirtualToPhysical, graph.PhysicalToCanonical);
            if (!string.IsNullOrWhiteSpace(childCanonical)) downQueue.Enqueue(childCanonical);
        }

        while (downQueue.Count > 0)
        {
            string childCanonical = downQueue.Dequeue();
            if (!visitedDown.Add(childCanonical)) continue;
            if (graph.VirtualToPhysical.TryGetValue(childCanonical, out string? physicalPath))
                ExtractVarsFromHtml(await File.ReadAllTextAsync(physicalPath, token), childCanonical, collected);
            if (graph.ChildrenOf.TryGetValue(childCanonical, out List<string>? grandChildren))
                foreach (string gc in grandChildren) downQueue.Enqueue(gc);
        }
        return [.. collected.Values
        .OrderBy(v => v.SourceFile != "Current File")
        .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private static bool CanReach(string startNode, string targetNode, Dictionary<string, List<string>> graph,
        HashSet<string> visited)
    {
        if (!visited.Add(startNode)) return false;
        if (!graph.TryGetValue(startNode, out List<string>? neighbors)) return false;
        foreach (string neighbor in neighbors)
        {
            if (string.Equals(neighbor, targetNode, StringComparison.OrdinalIgnoreCase))
                return true;
            if (CanReach(neighbor, targetNode, graph, visited))
                return true;
        }
        return false;
    }

    private static void ExtractVarsFromHtml(string html, string sourceLabel, Dictionary<string, VariableItem> target)
    {
        foreach ((string name, string value) in ExtractVariables(html))
        {
            string trimmedName = name.Trim();
            if (!string.IsNullOrWhiteSpace(trimmedName))
                target.TryAdd(trimmedName, new VariableItem(trimmedName, value, sourceLabel));
        }
    }

    private static IEnumerable<(string Name, string Value)> ExtractVariables(string htmlContent)
    {
        foreach (Match blockMatch in VariablesBlockRegex.Matches(htmlContent))
        {
            string innerHtml = blockMatch.Groups["inner"].Value;
            foreach (Match tagMatch in VarTagRegex.Matches(innerHtml))
            {
                string? name = null;
                string value = string.Empty;
                foreach (Match attr in VarAttrRegex.Matches(tagMatch.Groups["attrs"].Value))
                {
                    string key = attr.Groups["key"].Value;
                    if (key.Equals("name", StringComparison.OrdinalIgnoreCase))
                        name = attr.Groups["val"].Value;
                    else if (key.Equals("value", StringComparison.OrdinalIgnoreCase))
                        value = attr.Groups["val"].Value;
                }
                if (!string.IsNullOrWhiteSpace(name))
                    yield return (name, value);
            }
        }
    }

    public static string NormalizeDir(string path) =>
        Path.GetFullPath(path).Replace('/', Path.DirectorySeparatorChar)
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

    private static HashSet<string> GetReachableProjectDirs(IReadOnlyList<ProjectNode> projects,
        string currentFilePath)
    {
        Dictionary<string, List<string>> refMap = projects
            .ToDictionary(p => p.ProjectDir, p => p.ReferencedProjectDirs, StringComparer.OrdinalIgnoreCase);
        string normalizedFile = Path.GetFullPath(currentFilePath).Replace('/', Path.DirectorySeparatorChar);
        string? ownerProjectDir = refMap.Keys
            .Where(dir => normalizedFile.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(dir => dir.Length).FirstOrDefault();

        HashSet<string> allowedDirs = [with(StringComparer.OrdinalIgnoreCase)];
        if (string.IsNullOrEmpty(ownerProjectDir))
            return allowedDirs;

        Queue<string> queue = new();
        queue.Enqueue(ownerProjectDir);

        while (queue.Count > 0)
        {
            string dir = queue.Dequeue();
            if (!allowedDirs.Add(dir))
                continue;
            if (refMap.TryGetValue(dir, out List<string>? deps))
            {
                foreach (string dep in deps)
                    queue.Enqueue(dep);
            }
        }

        return allowedDirs;
    }
}
