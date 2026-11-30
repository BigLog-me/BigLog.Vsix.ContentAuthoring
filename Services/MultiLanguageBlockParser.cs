using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BigLog.Vsix.ContentAuthoring.Services;

public record LanguageBlock(string CultureId, string InnerHtml, int StartIndex, int Length, int InnerStartIndex, int InnerLength);
public record MultiLanguageGroup(int StartIndex, int Length, int ClosingTagIndex, List<LanguageBlock> Blocks);

public static partial class MultiLanguageBlockParser
{
    [GeneratedRegex(@"<multi-language-contents\b[^>]*>(?<inner>[\s\S]*?)</multi-language-contents>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GetGroupRegex();
    private static readonly Regex GroupRegex = GetGroupRegex();

    [GeneratedRegex(@"<language-content\b[^>]*?\blang\s*=\s*[""'](?<lang>[^""']+)[""'][^>]*>(?<content>[\s\S]*?)</language-content>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GetLangBlockRegex();
    private static readonly Regex LangBlockRegex = GetLangBlockRegex();

    public static MultiLanguageGroup? FindGroupAtOffset(string documentText, int caretOffset)
    {
        foreach (Match groupMatch in GroupRegex.Matches(documentText))
        {
            if (caretOffset < groupMatch.Index || caretOffset > groupMatch.Index + groupMatch.Length)
                continue;
            Group? innerGroup = groupMatch.Groups["inner"];
            List<LanguageBlock> blocks = [];
            foreach (Match langMatch in LangBlockRegex.Matches(innerGroup.Value))
            {
                Group contentGroup = langMatch.Groups["content"];
                blocks.Add(new LanguageBlock(
                    CultureId: langMatch.Groups["lang"].Value.Trim(),
                    InnerHtml: contentGroup.Value,
                    StartIndex: innerGroup.Index + langMatch.Index,
                    Length: langMatch.Length,
                    InnerStartIndex: innerGroup.Index + contentGroup.Index,
                    InnerLength: contentGroup.Length));
            }
            int closingTagIndex = groupMatch.Index + groupMatch.Value.LastIndexOf("</multi-language-contents>", StringComparison.OrdinalIgnoreCase);
            return new MultiLanguageGroup(groupMatch.Index, groupMatch.Length, closingTagIndex, blocks);
        }
        return null;
    }
}