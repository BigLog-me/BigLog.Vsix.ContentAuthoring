using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.Extensibility.Shell;
using System.Threading;
using System.Threading.Tasks;

namespace BigLog.Vsix.ContentAuthoring.Services
{
    internal static class HtmlInsertHelper
    {
        public static async Task InsertTagAsync(VisualStudioExtensibility Extensibility,
            IClientContext context, string openingTag, string closingTag, CancellationToken token)
        {
            using ITextViewSnapshot? textView = await context.GetActiveTextViewAsync(token);
            if (textView is null)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "Open the .content.html or .help.html file in a Html Editor",
                    PromptOptions.OK, token);
                return;
            }
            // Capture any currently selected text so the tag can wrap around it
            var selection = textView.Selection.Extent;
            string selectedText = selection.CopyToString();
            string replacement = $"{openingTag}{selectedText}{closingTag}";

            // Calculate where the cursor should land after insertion (right after openingTag)
            int newCaretOffset = selection.Start.Offset + openingTag.Length + selectedText.Length;

            await Extensibility.Editor().EditAsync(batch =>
            {
                ITextDocumentEditor editableDoc = textView.Document.AsEditable(batch);
                editableDoc.Replace(selection, replacement);
                // Create TextPosition from the original ITextDocumentSnapshot (textView.Document)
                TextPosition newCaretPosition = new(textView.Document, newCaretOffset);
                // Position the caret inside the inserted tag
                ITextViewEditor editableView = textView.AsEditable(batch);
                editableView.SetSelections([new Selection(newCaretPosition, newCaretPosition, newCaretPosition)]);
            }, token);
        }
    }
}
