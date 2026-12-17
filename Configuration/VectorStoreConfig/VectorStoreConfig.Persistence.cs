using Microsoft.Extensions.Logging;
using System.Configuration;
using System.Text.Json;
using VecTool.Configuration.Helpers;
using VecTool.Configuration.Logging;

namespace VecTool.Configuration
{
    /// <summary>
    /// Persistence operations for VectorStoreConfig (JSON, app.config).
    /// </summary>
    public partial class VectorStoreConfig
    {
        private static readonly ILogger logger = AppLogger.For<VectorStoreConfig>();

        /// <summary>
        /// Create a VectorStoreConfig from app.config settings.
        /// </summary>
        public static VectorStoreConfig FromAppConfig()
        {
            var config = new VectorStoreConfig();
            config.LoadExcludedFilesConfig();
            config.LoadExcludedFoldersConfig();
            return config;
        }

        /// <summary>
        /// A new profile: no extras, no presets, current schema (the global list applies through the effective lists).
        /// </summary>
        public static VectorStoreConfig CreateEmptyProfile() => new() { SchemaVersion = 2 };

        /// <summary>
        /// Load excluded files from app.config.
        /// </summary>
        public void LoadExcludedFilesConfig()
        {
            string? excludedFilesConfig = ConfigurationManager.AppSettings["excludedFiles"];
            if (!string.IsNullOrEmpty(excludedFilesConfig))
            {
                ExcludedFiles = excludedFilesConfig.Split(',').Select(f => f.Trim()).ToList();
            }
        }

        /// <summary>
        /// Load excluded folders from app.config.
        /// </summary>
        public void LoadExcludedFoldersConfig()
        {
            string? excludedFoldersConfig = ConfigurationManager.AppSettings["excludedFolders"];
            if (!string.IsNullOrEmpty(excludedFoldersConfig))
            {
                ExcludedFolders = excludedFoldersConfig.Split(',').Select(f => f.Trim()).ToList();
            }
        }

        private const string DefaultConfigPath = @"..\..\..\..\..\vectorStoreFolders.json";

        /// <summary>
        /// Path of vectorStoreFolders.json: explicit argument, else the expanded appSettings value, else the legacy default.
        /// </summary>
        public static string ResolveConfigPath(string? configPath, string? configuredValue) =>
            configPath ?? ConfiguredPath.Resolve(configuredValue) ?? DefaultConfigPath;

        /// <inheritdoc cref="ResolveConfigPath(string?, string?)"/>
        public static string ResolveConfigPath(string? configPath = null) =>
            ResolveConfigPath(configPath, ConfigurationManager.AppSettings["vectorStoreFoldersPath"]);

        /// <summary>
        /// Load all vector store configurations from JSON.
        /// </summary>
        public static Dictionary<string, VectorStoreConfig> LoadAll(string? configPath = null)
        {
            string vectorStoreFoldersPath = ResolveConfigPath(configPath);

            Dictionary<string, VectorStoreConfig> configs = new();

            if (File.Exists(vectorStoreFoldersPath))
            {
                try
                {
                    string json = File.ReadAllText(vectorStoreFoldersPath);
                    var deserializedConfigs = JsonSerializer.Deserialize<Dictionary<string, VectorStoreConfig>>(json);
                    if (deserializedConfigs != null)
                    {
                        configs = deserializedConfigs;
                    }
                    logger.LogDebug($"Loaded {configs.Count} vector store configurations");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, $"LogError loading vector store configurations from {vectorStoreFoldersPath}");
                }
            }

            return configs;
        }

        /// <summary>
        /// Save all vector store configurations to JSON.
        /// </summary>
        public static void SaveAll(Dictionary<string, VectorStoreConfig> configs, string? configPath = null)
        {
            string vectorStoreFoldersPath = ResolveConfigPath(configPath);

            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(configs, options);
                File.WriteAllText(vectorStoreFoldersPath, json);
                logger.LogDebug($"Saved {configs.Count} vector store configurations to {vectorStoreFoldersPath}");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, $"LogError saving vector store configurations to {vectorStoreFoldersPath}");
            }
        }

        /// <summary>
        /// Like <see cref="SaveAll"/>, but creates the parent folder and lets failures propagate.
        /// </summary>
        public static void SaveAllOrThrow(Dictionary<string, VectorStoreConfig> configs, string? configPath = null)
        {
            string vectorStoreFoldersPath = ResolveConfigPath(configPath);

            var dir = Path.GetDirectoryName(Path.GetFullPath(vectorStoreFoldersPath));
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(vectorStoreFoldersPath, JsonSerializer.Serialize(configs, options));
            logger.LogDebug($"Saved {configs.Count} vector store configurations to {vectorStoreFoldersPath}");
        }
    }
}