using BigLog.Vsix.ContentAuthoring.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;
using System;

namespace BigLog.Vsix.ContentAuthoring
{
    /// <summary>
    /// Extension entrypoint for the VisualStudio.Extensibility extension.
    /// </summary>
    [VisualStudioContribution]
    public class ExtensionEntrypoint : Extension
    {
        /// <inheritdoc/>
        public override ExtensionConfiguration ExtensionConfiguration => new()
        {
            Metadata = new(
                    id: "BigLog.Vsix.ContentAuthoring.d0cdf22c-7c30-4721-beb5-29eb8f106dec",
                    version: this.ExtensionAssemblyVersion,
                    publisherName: "BigLog.me",
                    displayName: "BigLog.Vsix.ContentAuthoring",
                    description: "Multi-language translation, import and variable picker for .help.html and .content.html files")
            {
                Icon = "Images/BigLog.png",
                PreviewImage = "Images/BigLog.png",
                MoreInfo = "https://BigLog.me",
                License = "License.txt",
                Tags = ["Help", "Multi-language content", "Translation", "Html"]
            },
        };

        /// <inheritdoc />
        protected override void InitializeServices(IServiceCollection ServiceCollection)
        {
            base.InitializeServices(ServiceCollection);
            // Register HelpDataContext as a singleton so state is shared across dialogs and tool windows
            ServiceCollection.AddSingleton<CompareTranslationsData>();
        }
    }
}
