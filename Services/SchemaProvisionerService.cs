using System.IO;

namespace BigLog.Vsix.ContentAuthoring.Services;

public static class SchemaProvisionerService
{
    public static string GlobalSchemaPath => Path.Combine(
        TranslationConfigService.UserConfigDirectory,
        "content.html-data.json");

    public static void EnsureGlobalSchemaExists()
    {
        try
        {
            Directory.CreateDirectory(TranslationConfigService.UserConfigDirectory);

            string bundledJsonPath = Path.Combine(
                TranslationConfigService.ExtensionDirectory,
                "Schemas",
                "content.html-data.json");
            if (!File.Exists(bundledJsonPath))
                return;
            if (!File.Exists(GlobalSchemaPath) ||
                File.GetLastWriteTimeUtc(bundledJsonPath) > File.GetLastWriteTimeUtc(GlobalSchemaPath))
                File.Copy(bundledJsonPath, GlobalSchemaPath, overwrite: true);
        }
        catch
        {
            // Ignore transient file locks
        }
    }
}
