using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using System;

namespace BigLog.Vsix.ContentAuthoring.Commands;

public static class SubMenuConfiguration
{
    /// <summary>
    /// CommandPlacement.KnownPlacements only exposes ExtensionsMenu, ToolsMenu, and ViewOtherWindowsMenu. 
    /// To place a command in the Editor Context Menu, VisualStudio.Extensibility uses 
    /// CommandPlacement.VsctParent(...) with the standard Visual Studio Shell command set GUID and 
    /// the editor context menu group ID (0x02B1 / 689)
    /// </summary>
    [VisualStudioContribution]
    public static MenuConfiguration ContextSubMenu => new("%ContentAuthoring.ContextSubMenu.DisplayName%")
    {
        Placements = [
            // 1. HTML (Web Forms) / Legacy HTML Editor Context Menu (shown in your screenshot)
            CommandPlacement.VsctParent(
                new Guid("{D7E8C5E1-BDB8-11D0-9C88-0000F8040A53}"),
                id: 0x0033,
                priority: 0x0100),

                // 2. Modern Web Tools HTML Editor Context Menu
                CommandPlacement.VsctParent(
                    new Guid("{78F03954-2FB8-4087-8CE7-59D71710B3BB}"),
                    id: 0x0101,
                    priority: 0x0100),

                // 3. Standard Text / Code Editor Context Menu
                CommandPlacement.VsctParent(
                    new Guid("{d309f791-903f-11d0-9efc-00a0c911004f}"),
                    id: 0x02B1,
                    priority: 0x0100),

                // 4. Top-level Extensions Menu
                CommandPlacement.KnownPlacements.ExtensionsMenu
        ],
        Children =
        [
            MenuChild.Command<SnippetMultiLanguageCommand>(),
            MenuChild.Command<FillMissingLanguagesCommand>(),
            MenuChild.Command<CompareTranslationsCommand>(),
            MenuChild.Command<SnippetAuthorizeViewCommand>(),
            MenuChild.Command<InsertImportCommand>(),
            MenuChild.Command<SnippetVariablesCommand>(),
            MenuChild.Command<InsertVariableCommand>()
        ],
    };
}


