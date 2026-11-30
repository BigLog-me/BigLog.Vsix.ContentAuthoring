using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.ProjectSystem.Query;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace BigLog.Vsix.ContentAuthoring.Services
{
    public static class MenuHelper
    {
        public static async Task<(string? filePath, string? solutionRoot)> PathAndRootAsync(ITextViewSnapshot textView,
            VisualStudioExtensibility Extensibility, CancellationToken token)
        {
            string filePath = textView.Document.Uri.LocalPath;
            if (!filePath.EndsWith(".help.html", StringComparison.OrdinalIgnoreCase) &&
                !filePath.EndsWith(".content.html", StringComparison.OrdinalIgnoreCase))
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "This command is only available for .help.html and .content.html files.",
                    PromptOptions.OK, token);
                return (null, null);
            }

            IQueryResults<ISolutionSnapshot> solutionResults = await Extensibility.Workspaces().QuerySolutionAsync(
                solution => solution.With(s => s.Path), token);

            string? solutionRoot = Path.GetDirectoryName(solutionResults.FirstOrDefault()?.Path);
            if (string.IsNullOrEmpty(solutionRoot))
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "Please open a Solution (.sln / .slnx) first so help and content files can be scanned.",
                    PromptOptions.OK, token);
                return (null, null);
            }
            return (filePath, solutionRoot);
        }

        public static async Task<List<ProjectNode>> GetProjectNodesAsync(this VisualStudioExtensibility Extensibility, CancellationToken token)
        {
            IQueryResults<IProjectSnapshot> workspaceProjects = await Extensibility.Workspaces().QueryProjectsAsync(
            project => project
                .With(p => p.Path)
                .With(p => p.Name),
            token);

            try
            {
                List<ProjectNode> projectNodes = [..workspaceProjects
                    .Where(p => !string.IsNullOrEmpty(p.Path) && File.Exists(p.Path))
                    .Select(p =>
                    {
                        string csprojPath = p.Path!;
                        string projectDir = ContentGraphService.NormalizeDir(Path.GetDirectoryName(csprojPath)!);

                        XDocument doc = XDocument.Load(csprojPath);
                        string? explicitAssemblyName = doc.Descendants()
                            .FirstOrDefault(e => e.Name.LocalName == "AssemblyName")?.Value.Trim();

                        string assemblyName = !string.IsNullOrWhiteSpace(explicitAssemblyName)
                            ? explicitAssemblyName
                            : (!string.IsNullOrWhiteSpace(p.Name) ? p.Name : Path.GetFileNameWithoutExtension(csprojPath));

                        var refs = doc.Descendants()
                            .Where(e => e.Name.LocalName == "ProjectReference")
                            .Select(e => e.Attribute("Include")?.Value)
                            .Where(inc => !string.IsNullOrWhiteSpace(inc))
                            .Select(inc =>
                            {
                                string resolvedCsproj = Path.GetFullPath(Path.Combine(projectDir, inc!.Trim().Replace('/', Path.DirectorySeparatorChar)));
                                return ContentGraphService.NormalizeDir(Path.GetDirectoryName(resolvedCsproj)!);
                            })
                            .ToList();

                        return new ProjectNode(projectDir, assemblyName, refs);
                    })];
                return projectNodes;
            }
            catch (Exception ex)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    $"Workspace query error: {ex.GetType().Name}: {ex.Message}",
                    PromptOptions.OK, token);
                return [];
            }
        }
    }
}

