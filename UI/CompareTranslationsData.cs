using BigLog.Localization.Translate;
using BigLog.Vsix.ContentAuthoring.Services;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.Extensibility.UI;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace BigLog.Vsix.ContentAuthoring.UI;

[DataContract]
public class TranslationCandidateItem : NotifyPropertyChangedObject
{
    [DataMember]
    public string Text { get; set; } = string.Empty;

    [DataMember]
    public string SourcesDisplay { get; set; } = string.Empty;

    [DataMember]
    public string ScoreDisplay { get; set; } = string.Empty;
}

[DataContract]
public class CompareTranslationsData : NotifyPropertyChangedObject
{  
    private readonly VisualStudioExtensibility Extensibility;

    public CompareTranslationsData(VisualStudioExtensibility extensibility)
    {
        this.Extensibility = extensibility;
        this.ApplyOptionCommand = new AsyncCommand(this.OnApplyOptionAsync);
        this.ShowOptionsCommand = new AsyncCommand((_, context, token) => SetTranslateOptionsAsync(context, token));
        this.Candidates.CollectionChanged += this.OnAvailableOptionsChanged;
    }
    [DataMember]
    public LanguageBlock? ActiveBlock { get; set; }

    [DataMember]
    public string TargetCultureText
    {
        get => targetCultureText;
        set => SetProperty(ref targetCultureText, value);
    }
    private string targetCultureText = "Point the language-content tag to get translation options.";

    [DataMember]
    public ObservableList<TranslationCandidateItem> Candidates { get; set; } = [];

    [DataMember]
    public TranslationCandidateItem? SelectedCandidate
    {
        get => selectedCandidate;
        set => SetProperty(ref selectedCandidate, value);
    }
    private TranslationCandidateItem? selectedCandidate;

    [DataMember]
    public bool CanApplyOption
    {
        get => canApplyOption;
        set => SetProperty(ref canApplyOption, value);
    }
    private bool canApplyOption;

    [DataMember]
    public bool IsNotBusy
    {
        get => !isBusy;
        set => SetProperty(ref isBusy, !value);
    }
    private bool isBusy;

    [DataMember]
    public Visibility SpinnerVisibility
    {
        get => spinnerVisibility;
        set => SetProperty(ref spinnerVisibility, value);
    }
    private Visibility spinnerVisibility = Visibility.Collapsed;

    [DataMember]
    public IAsyncCommand ApplyOptionCommand { get; }
    [DataMember]
    public IAsyncCommand ShowOptionsCommand { get; }

    private void OnAvailableOptionsChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        CanApplyOption = this.Candidates.Count > 0;

    private async Task OnApplyOptionAsync(object? commandParameter, IClientContext context, CancellationToken token)
    {
        // Use commandParameter if passed from XAML, otherwise read this.SelectedOption
        TranslationCandidateItem? optionToApply = commandParameter as TranslationCandidateItem ?? SelectedCandidate;
        if (optionToApply is null || ActiveBlock == null) return;
        using ITextViewSnapshot? textView = await context.GetActiveTextViewAsync(token);
        if (textView is null)
        {
            await Extensibility.Shell().ShowPromptAsync(
                "Open the .content.html or .help.html file in a Html Editor",
                PromptOptions.OK, token);
            return;
        }
        await Extensibility.Editor().EditAsync(batch =>
            {
                ITextDocumentEditor editableDoc = textView.Document.AsEditable(batch);
                editableDoc.Replace(new TextRange(textView.Document, ActiveBlock.InnerStartIndex, ActiveBlock.InnerLength),
                    optionToApply.Text);
            }, token);
    }


    public async Task SetTranslateOptionsAsync(IClientContext context, CancellationToken token)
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
            string docText = textView.Document.Text.CopyToString();
            int caretOffset = textView.Selection.Extent.Start.Offset;

            MultiLanguageGroup? group = MultiLanguageBlockParser.FindGroupAtOffset(docText, caretOffset);
            LanguageBlock? activeBlock = group?.Blocks.FirstOrDefault(b =>
                caretOffset >= b.StartIndex && caretOffset <= b.StartIndex + b.Length);

            this.ActiveBlock = activeBlock;
            TargetCultureText = string.IsNullOrEmpty(activeBlock?.CultureId) ?
                "Point the language-content tag to get translation options." :
                string.Format("Translations for [{0}], sorted by score:", activeBlock.CultureId);

            if (group is null || activeBlock is null)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "Place the cursor inside a specific <language-content lang=\"...\"> block to compare translations.",
                    PromptOptions.OK, token);
                return;
            }
            // Gather all other languages in the same group as Sources
            Dictionary<string, string> sources = [with(StringComparer.OrdinalIgnoreCase)];
            foreach (LanguageBlock sibling in group.Blocks)
            {
                if (!sibling.CultureId.Equals(activeBlock.CultureId, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(sibling.InnerHtml))
                    sources.TryAdd(sibling.CultureId, sibling.InnerHtml.Trim());
            }

            if (sources.Count == 0)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "At least one other <language-content> block is required as a translation source.",
                    PromptOptions.OK, token);
                return;
            }
            IsNotBusy = false;
            SpinnerVisibility = Visibility.Visible;
            this.Candidates.Clear();
            ITranslatorBase? translator = ContentAuthoringServices.Translator;
            if (translator is null)
            {
                await Extensibility.Shell().ShowPromptAsync("Configure translation services in a translator.config.json.", PromptOptions.OK, token);
                return;
            }
            List<TranslateResult> results = await translator.MultiLanguageTranslate(activeBlock.CultureId, IsHtmlAllowed: true, sources, token);
            SpinnerVisibility = Visibility.Collapsed;
            IsNotBusy = true;
            if (results.Count == 0)
            {
                await Extensibility.Shell().ShowPromptAsync(
                    "Translation options were not found or translate.config.json settings are not set.",
                    PromptOptions.OK, token);
                return;
            }

            this.Candidates.AddRange(results.OrderByDescending(r => r.Score)
                    .Select(r => new TranslationCandidateItem
                    {
                        Text = r.Text,
                        ScoreDisplay = $"Score: {r.Score:0.##}",
                        SourcesDisplay = string.Join(", ", r.Sources)
                    }));
            this.SelectedCandidate = Candidates.FirstOrDefault();
        }
        catch (Exception ex)
        { }
    }
}