using BigLog.Localization.Translate;
using BigLog.Vsix.ContentAuthoring.Services;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.Extensibility.Shell;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.Commands
{
    [VisualStudioContribution]
    public class FillMissingLanguagesCommand : Command
    {
        public override CommandConfiguration CommandConfiguration =>
            new("%ContentAuthoring.FillMissingLanguages.DisplayName%")
            {
                // Use this object initializer to set optional parameters for the command. The required parameter,
                // displayName, is set above. DisplayName is localized and references an entry in .vsextension\string-resources.json.
                Icon = new(ImageMoniker.Custom("translate"), IconSettings.IconAndText),
                TooltipText = "%ContentAuthoring.FillMissingLanguages.TooltipText%"
                // Both do not work for Command, simply turn off
                // EnabledWhen = ActivationConstraint.SolutionState(SolutionState.Exists),
                // VisibleWhen = ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.(help|content).html$")
            };

        public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken token)
        {
            try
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

                string? docText = textView.Document.Text.CopyToString();
                int caretOffset = textView.Selection.Extent.Start.Offset;

                MultiLanguageGroup? group = MultiLanguageBlockParser.FindGroupAtOffset(docText, caretOffset);
                if (group is null || group.Blocks.Count == 0)
                {
                    await Extensibility.Shell().ShowPromptAsync(
                        "Place the cursor inside a <multi-language-contents> block containing at least one <language-content>.",
                        PromptOptions.OK, token);
                    return;
                }

                // Collect all existing non-empty language contents as Sources
                Dictionary<string, string> sources = [with(StringComparer.OrdinalIgnoreCase)];
                foreach (var block in group.Blocks)
                {
                    if (!string.IsNullOrWhiteSpace(block.InnerHtml))
                        sources.TryAdd(block.CultureId, block.InnerHtml.Trim());
                }
                ITranslatorBase? translator = ContentAuthoringServices.Translator;
                if (translator is null)
                {
                    await Extensibility.Shell().ShowPromptAsync("Configure translation services in a translator.config.json.", PromptOptions.OK, token);
                    return;
                }
                string[] missingCultures = [.. ContentAuthoringServices.Languages.Where(lang => !sources.ContainsKey(lang)).Cast<string>()];

                if (missingCultures.Length == 0)
                {
                    await Extensibility.Shell().ShowPromptAsync("All configured languages are already present in this block.", PromptOptions.OK, token);
                    return;
                }
                string source = sources.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Value)).Value;
                (bool IsSuccess, string Message, Dictionary<string, string> Texts) =
                    await translator.TranslateEmptyTexts(missingCultures, true, source, token);
                if (!IsSuccess)
                {
                    await Extensibility.Shell().ShowPromptAsync(
                        "Failed to translate the text, probably translate.config.json settings are not set.",
                        PromptOptions.OK, token);
                    return;
                }

                StringBuilder sb = new();
                foreach (KeyValuePair<string, string> TranslatedText in Texts)
                    sb.AppendLine($"    <language-content lang=\"{TranslatedText.Key}\">{TranslatedText.Value}</language-content>");

                await Extensibility.Editor().EditAsync(batch =>
                {
                    var editableDoc = textView.Document.AsEditable(batch);
                    editableDoc.Replace(new TextRange(textView.Document, group.ClosingTagIndex, 0), sb.ToString());
                }, token);
            }
            catch (Exception ex)
            { 
            }
        }
    }
}
