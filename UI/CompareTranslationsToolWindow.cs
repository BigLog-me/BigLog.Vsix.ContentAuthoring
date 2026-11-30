using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.UI
{
    [VisualStudioContribution]
    internal class CompareTranslationsToolWindow : ToolWindow
    {
        private readonly CompareTranslationsData DataContext;

        public CompareTranslationsToolWindow(VisualStudioExtensibility extensibility, CompareTranslationsData dataContext)
            : base(extensibility)
        {
            this.Title = "Translation Options";
            this.DataContext = dataContext;
        }

        public override ToolWindowConfiguration ToolWindowConfiguration => new()
        {
            // Opens as a tab in the main editor area, or use ToolWindowPlacement.Floating
            Placement = ToolWindowPlacement.Floating,
            DockDirection = Dock.Bottom,
            AllowAutoCreation = true,
            // Hangs on Experimental Instance
            //VisibleWhen = ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName,
            //    @"\.(content|help)\.html$"),
        };

        public override Task<IRemoteUserControl> GetContentAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IRemoteUserControl>(new CompareTranslationsControl(DataContext));
    }
}
