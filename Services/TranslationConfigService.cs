using BigLog.Localization.Translate;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;

namespace BigLog.Vsix.ContentAuthoring.Services;
public static class TranslationConfigService
{
    public class TranslatorSettings
    {
        [JsonPropertyName("Google")]
        public GoogleTranslatorSettings? Google { get; set; }
        [JsonPropertyName("Microsoft")]
        public MicrosoftSettings? Microsoft { get; set; }
        [JsonPropertyName("Deepl")]
        public DeeplSettings? DeepL { get; set; } = new();
        [JsonPropertyName("Languages")]
        public List<string> Languages { get; set; } = [];
    }

    public class MicrosoftSettings
    {
        [JsonPropertyName("Translator")]
        public MicrosoftTranslatorSettings? Translator { get; set; }
    }

    public static string ExtensionDirectory =>
        Path.GetDirectoryName(typeof(TranslationConfigService).Assembly.Location) ?? AppContext.BaseDirectory;
    public static string UserConfigDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ContentAuthoring");
    public static readonly string ConfigFileName = "translator.config.json";

    /// <summary>
    /// Ensure a user-editable config exists in %AppData%\HelpAuthoring so keys survive VSIX updates
    /// </summary>
    public static string? EnsureUserConfigExists(string fileName)
    {
        string bundledPath = Path.Combine(ExtensionDirectory, fileName);
        string targetPath = Path.Combine(UserConfigDirectory, fileName);
        if (!File.Exists(bundledPath))
            return File.Exists(targetPath) ? targetPath : null;
        if (!File.Exists(targetPath))
        {
            Directory.CreateDirectory(UserConfigDirectory);
            File.Copy(bundledPath, targetPath);
        }
        else if (File.GetLastWriteTimeUtc(bundledPath) > File.GetLastWriteTimeUtc(targetPath))
            File.Copy(bundledPath, targetPath, overwrite: true);
        return targetPath;
    }
}
