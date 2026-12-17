using System.Text.Json;
using Reqnroll;
using Shouldly;
using VecTool.Configuration;

namespace SpecCatalog
{
    /// <summary>Temp folders and the store under test, one per scenario.</summary>
    public sealed class PresetContext : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), $"vt-specs-{Guid.NewGuid():N}");
        public string UserFolder => Path.Combine(Root, "user");
        public string BuiltInFolder => Path.Combine(Root, "builtin");
        public FilePresetStore Store => new(UserFolder, BuiltInFolder);

        /// <summary>The global exclusion layer (App.config stand-in) shared by the steps of one scenario.</summary>
        public VectorStoreConfig Global { get; set; } = new();

        /// <summary>The profiles of the scenario, by name, as stated by the "the profiles:" step.</summary>
        public Dictionary<string, VectorStoreConfig> Profiles { get; } = new();

        public PresetContext()
        {
            Directory.CreateDirectory(UserFolder);
            Directory.CreateDirectory(BuiltInFolder);
        }

        public static string Write(string folder, string name, int version, string folders)
        {
            var path = Path.Combine(folder, name + ".json");
            var json = JsonSerializer.Serialize(new
            {
                version,
                excludedFiles = Array.Empty<string>(),
                excludedFolders = folders.Split(',', StringSplitOptions.RemoveEmptyEntries),
                markers = Array.Empty<string>(),
            });
            File.WriteAllText(path, json);
            return path;
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(Root, true);
            }
        }
    }

    [Binding]
    public sealed class ProfileTableSteps(PresetContext ctx)
    {
        private static string Cell(string raw) =>
            raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"' ? raw[1..^1] : raw;

        private static List<string> List(string raw) =>
            Cell(raw).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

        /// <summary>Columns: name, presets, files, folders (comma-separated lists), optional schema, root, watched.</summary>
        [Given("the profiles:")]
        public void GivenProfiles(DataTable table)
        {
            foreach (var row in table.Rows)
            {
                var profile = new VectorStoreConfig();
                if (table.Header.Contains("presets")) profile.Presets = List(row["presets"]);
                if (table.Header.Contains("files")) profile.ExcludedFiles = List(row["files"]);
                if (table.Header.Contains("folders")) profile.ExcludedFolders = List(row["folders"]);
                if (table.Header.Contains("include")) profile.IncludedFiles = Cell(row["include"]).Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
                if (table.Header.Contains("solution")) profile.TestSolution = Cell(row["solution"]) is { Length: > 0 } s ? s : null;
                if (table.Header.Contains("schema")) profile.SchemaVersion = int.Parse(row["schema"]);
                if (table.Header.Contains("root")) profile.FolderPaths = [Cell(row["root"])];
                if (table.Header.Contains("watched")) profile.WatchedFolders = [Cell(row["watched"])];
                ctx.Profiles[Cell(row["name"])] = profile;
            }
        }
    }

    [Binding]
    public sealed class PresetSteps(PresetContext ctx)
    {
        [Given("a built-in preset {} with version {int} and folders {}")]
        public void GivenBuiltIn(TextArg name, int version, TextArg folders) =>
            PresetContext.Write(ctx.BuiltInFolder, name.Value!, version, folders.Value!);

        [Given("a user preset {} with version {int} and folders {}")]
        public void GivenUser(TextArg name, int version, TextArg folders) =>
            PresetContext.Write(ctx.UserFolder, name.Value!, version, folders.Value!);

        [Given("no user preset {}")]
        public void GivenNoUser(TextArg name) =>
            File.Delete(Path.Combine(ctx.UserFolder, name.Value! + ".json"));

        [When("the built-in presets are seeded")]
        public void WhenSeeded() => ctx.Store.SeedBuiltIns();

        [When("the preset {} is updated")]
        public void WhenUpdated(TextArg name) => ctx.Store.Update(name.Value!);

        [Then("the user preset {} has version {int} and folders {}")]
        public void ThenUserPreset(TextArg name, int version, TextArg folders)
        {
            var preset = ctx.Store.TryLoad(name.Value!, out var warning);
            warning.ShouldBeNull();
            preset.ShouldNotBeNull();
            preset.Version.ShouldBe(version);
            string.Join(",", preset.ExcludedFolders).ShouldBe(folders.Value);
        }

        [Then("the updates available are {}")]
        public void ThenUpdates(TextArg names) =>
            string.Join(",", ctx.Store.UpdatesAvailable()).ShouldBe(names.Value);

        [Then("the backup of the user preset {} has folders {}")]
        public void ThenBackup(TextArg name, TextArg folders)
        {
            var backups = Directory.GetFiles(ctx.UserFolder, name.Value! + ".json.bak*");
            backups.Length.ShouldBe(1);
            using var doc = JsonDocument.Parse(File.ReadAllText(backups[0]));
            string.Join(",", doc.RootElement.GetProperty("excludedFolders").EnumerateArray().Select(e => e.GetString()))
                .ShouldBe(folders.Value);
        }
    }
}

namespace SpecCatalog
{
    [Binding]
    public sealed class ExclusionSteps(PresetContext ctx)
    {
        private EffectiveExclusionSet? _result;

        internal static List<string> Split(TextArg text) =>
            (text.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

        [Given("the global exclusions are folders {} and files {}")]
        public void GivenGlobal(TextArg folders, TextArg files) =>
            ctx.Global = new VectorStoreConfig { ExcludedFolders = Split(folders), ExcludedFiles = Split(files) };

        [Given("a user preset file {} containing {}")]
        public void GivenUserPresetFile(TextArg name, TextArg content) =>
            File.WriteAllText(Path.Combine(ctx.UserFolder, name.Value! + ".json"), content.Value);

        [When("the effective exclusions are resolved")]
        public void WhenResolved() =>
            _result = new EffectiveExclusions(ctx.Store, () => ctx.Global).Resolve(ctx.Profiles.Values.Single());

        [Then("the effective folders are {}")]
        public void ThenFolders(TextArg expected) =>
            string.Join(",", _result!.Folders.Select(e => e.Pattern)).ShouldBe(expected.Value);

        [Then("the effective files are {}")]
        public void ThenFiles(TextArg expected) =>
            string.Join(",", _result!.Files.Select(e => e.Pattern)).ShouldBe(expected.Value);

        [Then("the folder {} comes from {}")]
        public void ThenFolderSource(TextArg pattern, TextArg source) =>
            _result!.Folders.Single(e => e.Pattern == pattern.Value).Source.ShouldBe(source.Value);

        [Then("the warnings are {}")]
        public void ThenWarnings(TextArg expected) =>
            string.Join("|", _result!.Warnings).ShouldBe(expected.Value);

        [Then("a warning mentions {}")]
        public void ThenWarningMentions(TextArg text) =>
            _result!.Warnings.ShouldContain(w => w.Contains(text.Value!));
    }
}

namespace SpecCatalog
{
    [Binding]
    public sealed class DetectionSteps(PresetContext ctx)
    {
        private List<ExclusionPreset> _presets = [];
        private IReadOnlyList<string> _suggested = [];
        private readonly VectorStoreConfig _profile = new();

        private string ProjectFolder => Path.Combine(ctx.Root, "project");

        [Given("the presets with markers:")]
        public void GivenPresets(DataTable table) =>
            _presets = table.Rows
                .Select(r => new ExclusionPreset(r["name"], 1, [], [], r["markers"].Split(',')))
                .ToList();

        [Given("a project folder with the file {}")]
        public void GivenProjectFile(TextArg relativePath)
        {
            var path = Path.Combine(ProjectFolder, relativePath.Value!.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }

        [Given("the saved presets of the profile are {}")]
        public void GivenSavedPresets(TextArg presets) =>
            _profile.Presets = (presets.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

        [When("presets are detected for the project folder")]
        public void WhenDetected() => _suggested = PresetDetector.Suggest([ProjectFolder], _presets);

        [Then("the suggested presets are {}")]
        public void ThenSuggested(TextArg names) => string.Join(",", _suggested).ShouldBe(names.Value);

        [Then("the saved presets of the profile are {}")]
        public void ThenSavedPresets(TextArg presets) => string.Join(",", _profile.Presets).ShouldBe(presets.Value);
    }
}

namespace SpecCatalog
{
    [Binding]
    public sealed class ProfileMigrationSteps(PresetContext ctx)
    {
        private Dictionary<string, VectorStoreConfig> _profiles => ctx.Profiles;
        private bool _changed;

        [Given("the profile file contains:")]
        public void GivenProfileFile(string json)
        {
            ctx.Profiles.Clear();
            foreach (var (name, profile) in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, VectorStoreConfig>>(json)!)
            {
                ctx.Profiles[name] = profile;
            }
        }

        [When("the profiles are migrated")]
        public void WhenMigrated() => _changed = ProfileMigration.Migrate(_profiles, ctx.Global);

        [Then("the profile {} has folders {} and schema version {int}")]
        public void ThenFolders(TextArg name, TextArg folders, int schemaVersion)
        {
            var profile = _profiles[name.Value!];
            string.Join(",", profile.ExcludedFolders).ShouldBe(folders.Value);
            profile.SchemaVersion.ShouldBe(schemaVersion);
        }

        [Then("the profile {} has files {} and schema version {int}")]
        public void ThenFiles(TextArg name, TextArg files, int schemaVersion)
        {
            var profile = _profiles[name.Value!];
            string.Join(",", profile.ExcludedFiles).ShouldBe(files.Value);
            profile.SchemaVersion.ShouldBe(schemaVersion);
        }

        [Then("the migration reports a change")]
        public void ThenChanged() => _changed.ShouldBeTrue();

        [Then("the migration reports no change")]
        public void ThenNoChange() => _changed.ShouldBeFalse();

        [Then("the effective files of the profile {} are {}")]
        public void ThenEffectiveFiles(TextArg name, TextArg files)
        {
            var set = new EffectiveExclusions(ctx.Store, () => ctx.Global).Resolve(_profiles[name.Value!]);
            string.Join(",", set.Files.Select(e => e.Pattern)).ShouldBe(files.Value);
        }
    }
}

namespace SpecCatalog
{
    [Binding]
    public sealed class ProfileFileSteps(PresetContext ctx)
    {
        private string _original = "";
        private Dictionary<string, VectorStoreConfig> _loaded = new();
        private ProfileFile _file = null!;

        private string FilePath => Path.Combine(ctx.Root, "vectorStoreFolders.json");

        [Given("the profile file on disk contains:")]
        public void GivenFile(string json)
        {
            _original = json;
            File.WriteAllText(FilePath, json);
        }

        [Given("the profile file on disk is read-only")]
        public void GivenReadOnly() => File.SetAttributes(FilePath, FileAttributes.ReadOnly);

        [Then("the loaded profile {} has folders {}")]
        public void ThenLoaded(TextArg name, TextArg folders) =>
            string.Join(",", _loaded[name.Value!].ExcludedFolders).ShouldBe(folders.Value);

        [When("the profile file is loaded from disk")]
        public void WhenLoaded()
        {
            _file = new ProfileFile(FilePath, () => ctx.Global, () => new DateTime(2026, 12, 17, 10, 30, 0));
            _loaded = _file.LoadAll();
        }

        [When("a profile {} is saved")]
        public void WhenSaved(TextArg name)
        {
            _loaded[name.Value!] = VectorStoreConfig.CreateEmptyProfile();
            _file.SaveAll(_loaded);
        }

        private string[] Backups() => Directory.GetFiles(ctx.Root, "vectorStoreFolders.json.bak-*");

        [Then("a backup of the profile file exists with the original content")]
        public void ThenBackup()
        {
            var backups = Backups();
            backups.Length.ShouldBe(1);
            Path.GetFileName(backups[0]).ShouldBe("vectorStoreFolders.json.bak-20261217-103000");
            File.ReadAllText(backups[0]).ShouldBe(_original);
        }

        [Then("no backup of the profile file exists")]
        public void ThenNoBackup() => Backups().ShouldBeEmpty();

        [Then("the profile file on disk holds the profile {} with folders {} and schema version {int}")]
        public void ThenOnDisk(TextArg name, TextArg folders, int schemaVersion)
        {
            var onDisk = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, VectorStoreConfig>>(File.ReadAllText(FilePath))!;
            string.Join(",", onDisk[name.Value!].ExcludedFolders).ShouldBe(folders.Value);
            onDisk[name.Value!].SchemaVersion.ShouldBe(schemaVersion);
        }
    }
}
