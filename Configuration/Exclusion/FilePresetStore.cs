using System.Text.Json;
using Microsoft.Extensions.Logging;
using VecTool.Configuration.Logging;

namespace VecTool.Configuration
{
    /// <summary>Presets as <c>&lt;name&gt;.json</c> files in a user folder, seeded from a built-in folder.</summary>
    public sealed class FilePresetStore : IPresetStore
    {
        private static readonly ILogger logger = AppLogger.For<FilePresetStore>();

        private readonly string _userFolder;
        private readonly string _builtInFolder;
        private readonly Func<DateTime> _now;

        public FilePresetStore(string userFolder, string builtInFolder, Func<DateTime>? now = null)
        {
            _userFolder = userFolder;
            _builtInFolder = builtInFolder;
            _now = now ?? (() => DateTime.Now);
        }

        public IReadOnlyList<string> Names()
        {
            if (!Directory.Exists(_userFolder))
            {
                return [];
            }

            var names = new List<string>();
            foreach (var file in Directory.EnumerateFiles(_userFolder, "*.json"))
            {
                names.Add(Path.GetFileNameWithoutExtension(file));
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        public ExclusionPreset? TryLoad(string name, out string? warning)
        {
            if (!IsValidName(name))
            {
                warning = Warn($"Preset name '{name}' is not valid.");
                return null;
            }

            var path = UserPath(name);
            if (!File.Exists(path))
            {
                warning = Warn($"Preset '{name}' not found.");
                return null;
            }

            var preset = Parse(name, path, out warning);
            if (preset is null)
            {
                Warn(warning!);
            }

            return preset;
        }

        public void SeedBuiltIns()
        {
            if (!Directory.Exists(_builtInFolder))
            {
                return;
            }

            Directory.CreateDirectory(_userFolder);
            foreach (var builtIn in Directory.EnumerateFiles(_builtInFolder, "*.json"))
            {
                var target = Path.Combine(_userFolder, Path.GetFileName(builtIn));
                if (!File.Exists(target))
                {
                    File.Copy(builtIn, target);
                }
            }
        }

        public IReadOnlyList<string> UpdatesAvailable()
        {
            if (!Directory.Exists(_builtInFolder))
            {
                return [];
            }

            var updates = new List<string>();
            foreach (var builtIn in Directory.EnumerateFiles(_builtInFolder, "*.json"))
            {
                var name = Path.GetFileNameWithoutExtension(builtIn);
                var userFile = UserPath(name);
                if (!File.Exists(userFile))
                {
                    continue;
                }

                var builtInPreset = Parse(name, builtIn, out _);
                var userVersion = Parse(name, userFile, out _)?.Version ?? 0;
                if (builtInPreset is not null && builtInPreset.Version > userVersion)
                {
                    updates.Add(name);
                }
            }

            updates.Sort(StringComparer.OrdinalIgnoreCase);
            return updates;
        }

        public void Update(string name)
        {
            if (!IsValidName(name))
            {
                throw new ArgumentException($"Preset name '{name}' is not valid.", nameof(name));
            }

            var builtIn = BuiltInPath(name);
            if (!File.Exists(builtIn))
            {
                throw new FileNotFoundException($"No built-in preset '{name}'.", builtIn);
            }

            Directory.CreateDirectory(_userFolder);
            var userFile = UserPath(name);
            if (File.Exists(userFile))
            {
                File.Copy(userFile, UniqueBackupPath(userFile));
            }

            File.Copy(builtIn, userFile, overwrite: true);
        }

        private string UserPath(string name) => Path.Combine(_userFolder, name + ".json");

        private string BuiltInPath(string name) => Path.Combine(_builtInFolder, name + ".json");

        /// <summary>Logs the warning and returns it, so a caller can log and hand it on in one expression.</summary>
        private static string Warn(string warning)
        {
            logger.LogWarning("{Warning}", warning);
            return warning;
        }

        private string UniqueBackupPath(string userFile)
        {
            var baseName = $"{userFile}.bak-{_now():yyyyMMdd-HHmmss}";
            var candidate = baseName;
            for (var i = 2; File.Exists(candidate); i++)
            {
                candidate = $"{baseName}-{i}";
            }

            return candidate;
        }

        private static bool IsValidName(string name) =>
            !string.IsNullOrWhiteSpace(name) && Path.GetFileName(name) == name && name != "." && name != "..";

        private static ExclusionPreset? Parse(string name, string path, out string? warning)
        {
            warning = null;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    warning = $"Preset file '{path}' is invalid: the top level is not an object.";
                    return null;
                }

                var version = 0;
                if (TryGetProperty(root, "version", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var parsed))
                {
                    version = parsed;
                }

                return new ExclusionPreset(
                    name, version,
                    ReadList(root, "excludedFiles"), ReadList(root, "excludedFolders"), ReadList(root, "markers"));
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                warning = $"Preset file '{path}' is invalid: {ex.Message}";
                return null;
            }
        }

        private static IReadOnlyList<string> ReadList(JsonElement root, string property)
        {
            if (!TryGetProperty(root, property, out var element) || element.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return element.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString()!)
                .ToList();
        }

        private static bool TryGetProperty(JsonElement root, string name, out JsonElement value)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }

            value = default;
            return false;
        }
    }
}
