using BigLog.Vsix.ContentAuthoring.UI;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.Commands
{
    [VisualStudioContribution]
    public class CompareTranslationsCommand : Command
    {
        private readonly CompareTranslationsData DataContext;

        public CompareTranslationsCommand(VisualStudioExtensibility extensibility, CompareTranslationsData dataContext)
            : base(extensibility)
        {
            DataContext = dataContext;
        }

        public override CommandConfiguration CommandConfiguration =>
            new("%ContentAuthoring.CompareTranslations.DisplayName%")
            {
                // Use this object initializer to set optional parameters for the command. The required parameter,
                // displayName, is set above. DisplayName is localized and references an entry in .vsextension\string-resources.json.
                Icon = new(ImageMoniker.Custom("translate"), IconSettings.IconAndText),
                TooltipText = "%ContentAuthoring.CompareTranslations.TooltipText%",
                // Both do not work for Command, simply turn off
                // EnabledWhen = ActivationConstraint.SolutionState(SolutionState.Exists),
                // VisibleWhen = ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.(help|content).html$")
            };

        public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken token)
        {
            await DataContext.SetTranslateOptionsAsync(context, token);

            await Extensibility.Shell()
                .ShowToolWindowAsync<CompareTranslationsToolWindow>(activate: true, token);
        }
    } 
}
