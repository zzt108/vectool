using System.Text.Json;
using Microsoft.Extensions.Logging;
using VecTool.Configuration.Logging;

namespace VecTool.Configuration
{
    /// <summary>
    /// The profiles file (<c>vectorStoreFolders.json</c>): loads it, migrates old schemas once, and backs the file up
    /// as <c>&lt;file&gt;.bak-yyyyMMdd-HHmmss</c> before the first save that could lose data (a migration, or an
    /// existing file that could not be parsed). Not thread-safe; UI thread only.
    /// </summary>
    public sealed class ProfileFile
    {
        private static readonly ILogger logger = AppLogger.For<ProfileFile>();

        private readonly string? _path;
        private readonly Func<VectorStoreConfig> _global;
        private readonly Func<DateTime> _now;
        private bool _backupBeforeSave;

        /// <param name="path">Null = the configured path (<see cref="VectorStoreConfig.ResolveConfigPath(string?)"/>).</param>
        public ProfileFile(string? path = null, Func<VectorStoreConfig>? global = null, Func<DateTime>? now = null)
        {
            _path = path;
            _global = global ?? VectorStoreConfig.FromAppConfig;
            _now = now ?? (() => DateTime.Now);
        }

        private string FilePath => VectorStoreConfig.ResolveConfigPath(_path);

        public Dictionary<string, VectorStoreConfig> LoadAll()
        {
            var all = VectorStoreConfig.LoadAll(_path);

            if (all.Count == 0 && ExistsButUnreadable())
            {
                logger.LogWarning("Profile file {FilePath} could not be parsed; it is backed up before the next save.", FilePath);
                _backupBeforeSave = true;
                return all;
            }

            if (ProfileMigration.Migrate(all, _global()))
            {
                _backupBeforeSave = true;
                try
                {
                    SaveAll(all);
                    logger.LogInformation("Migrated the profile file {FilePath} to schema {Schema}.", FilePath, ProfileMigration.CurrentSchemaVersion);
                }
                catch (Exception ex)
                {
                    // The migrated lists stay in memory; the file is migrated again at the next start.
                    logger.LogError(ex, "Could not save the migrated profile file {FilePath}", FilePath);
                }
            }

            return all;
        }

        /// <summary>Saves all profiles; throws on failure (also when the backup cannot be made).</summary>
        public void SaveAll(Dictionary<string, VectorStoreConfig> profiles)
        {
            if (_backupBeforeSave)
            {
                BackUp();
                _backupBeforeSave = false;
            }

            VectorStoreConfig.SaveAllOrThrow(profiles, _path);
        }

        private bool ExistsButUnreadable()
        {
            if (!File.Exists(FilePath))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(FilePath));
                return doc.RootElement.ValueKind != JsonValueKind.Object;
            }
            catch (Exception)
            {
                return true;
            }
        }

        private void BackUp()
        {
            if (!File.Exists(FilePath))
            {
                return;
            }

            var backup = $"{FilePath}.bak-{_now():yyyyMMdd-HHmmss}";
            File.Copy(FilePath, backup, overwrite: false);
            logger.LogInformation("Backed up the profile file to {Backup}", backup);
        }
    }
}
