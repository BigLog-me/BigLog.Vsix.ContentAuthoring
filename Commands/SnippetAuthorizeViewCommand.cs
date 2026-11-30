using BigLog.Vsix.ContentAuthoring.Services;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.Commands
{
    [VisualStudioContribution]
    public class SnippetAuthorizeViewCommand : Command
    {
        public override CommandConfiguration CommandConfiguration =>
            new("%ContentAuthoring.SnippetAuthorizeView.DisplayName%")
            {
                // Use this object initializer to set optional parameters for the command. The required parameter,
                // displayName, is set above. DisplayName is localized and references an entry in .vsextension\string-resources.json.
                Icon = new(ImageMoniker.Custom("auth"), IconSettings.IconAndText),
                TooltipText = "%ContentAuthoring.SnippetAuthorizeView.TooltipText%"
                // Both do not work for Command, simply turn off
                // EnabledWhen = ActivationConstraint.SolutionState(SolutionState.Exists),
                // VisibleWhen = ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.(help|content).html$")
            };

        public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken token) =>
                await HtmlInsertHelper.InsertTagAsync(Extensibility, context,
                    "<authorize-view policy=\"Admin, Accountant\">\r\n", "\r\n</authorize-view>\r\n", token);
    }
}
