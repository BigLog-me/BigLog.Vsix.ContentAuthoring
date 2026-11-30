# Html Editor Extention

This Visual Studio extension intended to speed up writing of multi-language software help and documentation both for AI and human usage.
It works with *".content.html"* and *".help.html"* files and adds a few tags to distinguish 
multi-language content, to import subordinated content, to manage variables and to filter authorization policy
restricted content.
When the translation services attached, this extension allows to fill automatically multi-language content for a few 
target cultures from one source; or to get translations from a few source languages 
to one target to select the best translation or to compile it from a few sources.


Import tag allows to include the content of subordinated files. 
```
<import src="..." />
```
Use standard ASP.NET Core/Blazor paths. 
For the same project: '<import src="Help/Shared/Header.help.html" />', or ProjectName/Help/Shared/Header.help.html.
For library project in the same solution: '<import src="_content/MyLibrary.Name/Help/Shared/Block.help.html" />'.
Import tag selector supports both `{ProjectFolder}/...` and `_content/{AssemblyName}/...` virtual paths across all projects in solutionRoot, 
including wwwroot/ inside Razor Class Libraries). Normalizes every imported src="..." path and avoids cycles. Enforces same-type imports -
.help.html files only list .help.html candidates; .content.html files only list .content.html candidates.



Add `variables` to edited file and its imported subordinates with the block below. Use them with double figure brackets {{..}}.
```
<variables>
  <var name="ModuleName" value="Billing &amp; Invoices" />
  <var name="MaxRetentionDays" value="90" />
  <var name="SupportEmail" value="billing@example.com" />
</variables>
```


Add `authorize-view` tag to make content unavailable for unauthorized users.
Use it with `policy` attribute to filter content depending on user's role and claims.
```
<authorize-view></authorize-view>
<authorize-view policy="..."></authorize-view>
```


Use the `multi-language-contents` block to provide multi-language content:
```
<multi-language-contents fallback="en">
  <language-content lang="en">
    ...
  </language-content>
  <language-content lang="es">
    ...
  </language-content>
  <language-content lang="fr">
    ...
  </language-content>
  <language-content lang="uk">
    ...
  </language-content>
</multi-language-contents>
```


Provide the language list and translation settings in *translator.config.json* and *googlecredentials.json*, the last could be renamed:
```
{
  "Languages": ["en", "es"...],
  "Google": {
    "JsonCredentials": "googlecredentials.json",
    "TranslatorKey": ""
  },
  "Microsoft": {
    "Translator": {
      "Key": "",
      "Key1": "",
      "Region": "westeurope",
      "Endpoint": "https://api.cognitive.microsofttranslator.com/"
    }
  },
  "Deepl": {
    "Key": ""
  }
}
```
It is allowed to provide Translator key or *googlecredentials.json* for Google translator on your choice.


To fill multi-language content for a few target cultures from one source right-click anywhere inside `multi-language-contents` tag
and choose *Fill missing languages* menu command.
To get translations from a few source languages right-click inside target `language-content` and click
the *Show translation variants* command. Select one best translation, or compile text from a few sources.



When extension is just installed, verify that it is enabled and restart the Visual Studio. 
Ensure that the HTML Editor is selected as default for html files.
Find the installed extension in C:\Program Files\Microsoft Visual Studio\<Number>\<Edition>\Common7\IDE\VSExtensions\. Open
some newest randomly named folder (e.g., abc123de.fgh) and check that BigLog.Vsix.ContentAuthoring.dll exists. 
Update translator.config.json and copy your jsoncredentials.json to the same directory if needed.




