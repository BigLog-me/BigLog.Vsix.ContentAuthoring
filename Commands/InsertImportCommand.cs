using BigLog.Vsix.ContentAuthoring.Services;
using BigLog.Vsix.ContentAuthoring.UI;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.RpcContracts.Notifications;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.Commands
{
    [VisualStudioContribution]
    public class InsertImportCommand : Command
    {
        public override CommandConfiguration CommandConfiguration => new("%ContentAuthoring.InsertImport.DisplayName%")
        {
            // Use this object initializer to set optional parameters for the command. The required parameter,
            // displayName, is set above. DisplayName is localized and references an entry in .vsextension\string-resources.json.
            Icon = new(ImageMoniker.Custom("import"), IconSettings.IconAndText),
            TooltipText = "%ContentAuthoring.InsertImport.TooltipText%"
            // Both do not work for Command, simply turn off
            // EnabledWhen = ActivationConstraint.SolutionState(SolutionState.Exists),
            // VisibleWhen = ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.(help|content).html$")
        };

        public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken token)
        {
            using ITextViewSnapshot? textView = await context.GetActiveTextViewAsync(token);
            if (textView is null)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "Open the .content.html or .help.html file in a Html Editor",
                    PromptOptions.OK, token);
                return;
            }
            (string? filePath, string? solutionRoot) = await MenuHelper.PathAndRootAsync(textView, Extensibility, token);
            if (filePath == null || solutionRoot == null) return;

            List<ProjectNode> projectNodes = await Extensibility.GetProjectNodesAsync(token);
            if (projectNodes.Count == 0)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "Failed to get project nodes.",
                    PromptOptions.OK, token);
                return;
            }

            List<string> candidates = ContentGraphService.GetSafeImportCandidates(projectNodes, filePath);
            if (candidates.Count == 0)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "No importable files were found in this project or its referenced libraries.",
                    PromptOptions.OK, token);
                return;
            }

            ImportPickerData dataContext = new(candidates)
            {
                SelectedCandidate = candidates.FirstOrDefault()
            };
            ImportPickerControl dialogControl = new(dataContext);
            DialogResult result = await Extensibility.Shell().ShowDialogAsync(
                dialogControl, title: "Insert content <import>", DialogOption.OKCancel, token);

            if (result == DialogResult.OK && !string.IsNullOrWhiteSpace(dataContext.SelectedCandidate))
            {
                string importTag = $"<import src=\"{dataContext.SelectedCandidate}\" />";
                TextRange selection = textView.Selection.Extent;
                await Extensibility.Editor().EditAsync(batch =>
                {
                    var editableDoc = textView.Document.AsEditable(batch);
                    editableDoc.Replace(selection, importTag);
                }, token);
            }
        }
    }
}
