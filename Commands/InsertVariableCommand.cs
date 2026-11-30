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

namespace BigLog.Vsix.ContentAuthoring.Commands;

[VisualStudioContribution]
public class InsertVariableCommand : Command
{
    public override CommandConfiguration CommandConfiguration =>
        new("%ContentAuthoring.InsertVariable.DisplayName%")
        {
            Icon = new(ImageMoniker.Custom("variable"), IconSettings.IconAndText),
            TooltipText = "%ContentAuthoring.InsertVariable.TooltipText%"
            //VisibleWhen = ActivationConstraint.Or(
            //    ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.help\.html$"),
            //    ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.content\.html$"))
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

        string activeEditorContent = textView.Document.Text.CopyToString();
        List<VariableItem> variables = await ContentGraphService.GetAvailableVariablesAsync(projectNodes,
            filePath, activeEditorContent, token);

        if (variables.Count == 0)
        {
            await Extensibility.Shell().ShowPromptAsync(
                "No variables were found in the current file or any connected parent/library files.",
                PromptOptions.OK, token);
            return;
        }

        IEnumerable<VariableItemData> variableItemsData = variables
                .Select(v => new VariableItemData(v.Name, v.Value, v.SourceFile));

        VariablePickerData dataContext = new (variableItemsData)
        {
            SelectedVariable = variableItemsData.FirstOrDefault()
        };
        VariablePickerControl dialogControl = new (dataContext);
        DialogResult result = await Extensibility.Shell().ShowDialogAsync(
            dialogControl, title: "Insert variable", DialogOption.OKCancel, token);

        if (result == DialogResult.OK && dataContext.SelectedVariable is not null)
        {
            string placeholder = $"{{{{{dataContext.SelectedVariable.Name}}}}}";
            TextRange selection = textView.Selection.Extent;
            await Extensibility.Editor().EditAsync(batch =>
            {
                ITextDocumentEditor editableDoc = textView.Document.AsEditable(batch);
                editableDoc.Replace(selection, placeholder);
            }, token);
        }
    }
}
