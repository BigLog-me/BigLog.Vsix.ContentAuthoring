using BigLog.Localization.Translate;
using BigLog.Localization.Translate.Deepl;
using BigLog.Localization.Translate.GoogleTranslate;
using BigLog.Localization.Translate.MicrosoftTranslate;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using static BigLog.Vsix.ContentAuthoring.Services.TranslationConfigService;

namespace BigLog.Vsix.ContentAuthoring.Services;

public static class ContentAuthoringServices
{
    private static readonly Lazy<ServiceProvider> Provider = new(BuildProvider);
    public static List<string> Languages { get; private set; } = [];
    public static ITranslatorBase? Translator => Provider.Value.GetService<ITranslatorBase>();

    public static ServiceProvider BuildProvider()
    {
        ServiceCollection ServiceCollection = new();
        string? pathToRead = EnsureUserConfigExists(ConfigFileName);
        if (string.IsNullOrEmpty(pathToRead))
            throw new Exception("Configuration file translator.config.json does not exist");
        string? json = File.ReadAllText(pathToRead);
        TranslatorSettings Settings = JsonSerializer.Deserialize<TranslatorSettings>(json) ?? new();
        SchemaProvisionerService.EnsureGlobalSchemaExists();
        Languages = Settings.Languages;

        IConfiguration configuration = BuildConfiguration(json);
        ServiceCollection.AddSingleton(configuration);
        ServiceCollection.AddSingleton<IHttpClientFactory, SimpleHttpClientFactory>();

        bool Done = false;
        if (!string.IsNullOrEmpty(Settings.Microsoft?.Translator?.Key))
        { Done = true; ServiceCollection.AddSingleton<IMicrosoftTranslator, MicrosoftTranslator>(); }
        if (!string.IsNullOrEmpty(Settings.Google?.JsonCredentials))
        {
            string? CredentialsPath = EnsureUserConfigExists(Settings.Google.JsonCredentials);
            if (!string.IsNullOrEmpty(CredentialsPath))
            { // credentials
                Done = true;
                ServiceCollection.AddSingleton<IGoogleTranslator, GoogleTranslator>(sp =>
                {
                    IConfiguration config = sp.GetRequiredService<IConfiguration>();
                    return new GoogleTranslator(config, UserConfigDirectory);
                });
            }
            else if (!string.IsNullOrEmpty(Settings.Google?.TranslatorKey)) // api key
                ServiceCollection.AddSingleton<IGoogleTranslator, GoogleTranslator>();
        }
        if (!string.IsNullOrEmpty(Settings.DeepL?.Key))
        { Done = true; ServiceCollection.AddSingleton<IDeeplTranslator, DeeplTranslator>(); }
        if (Done) ServiceCollection.AddSingleton<ITranslatorBase, TranslatorBase>();
        // throw new Exception("There is not any translation service configured.");
        ServiceProvider provider = ServiceCollection.BuildServiceProvider();
        return provider;
    }

    private sealed class SimpleHttpClientFactory : IHttpClientFactory
    {
        private static readonly HttpClient SharedClient = new();
        public HttpClient CreateClient(string name) => SharedClient;
    }

    private static IConfiguration BuildConfiguration(string json)
    {
        Dictionary<string, string?> dict = [with(StringComparer.OrdinalIgnoreCase)];
        using JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        FlattenJsonElement(doc.RootElement, prefix: null, dict);
        return new ConfigurationBuilder()
            .AddInMemoryCollection(dict)
            .Build();
    }

    private static void FlattenJsonElement(JsonElement element, string? prefix, Dictionary<string, string?> target)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    string key = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}:{prop.Name}";
                    FlattenJsonElement(prop.Value, key, target);
                }
                break;

            case JsonValueKind.Array:
                int index = 0;
                foreach (JsonElement item in element.EnumerateArray())
                {
                    string key = $"{prefix}:{index}";
                    FlattenJsonElement(item, key, target);
                    index++;
                }
                break;

            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                if (!string.IsNullOrEmpty(prefix))
                    target[prefix] = null;
                break;

            default:
                if (!string.IsNullOrEmpty(prefix))
                    target[prefix] = element.ToString();
                break;
        }
    }
}