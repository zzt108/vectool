using Newtonsoft.Json;

namespace VecTool.Configuration
{
    /// <summary>
    /// Core properties and basic operations for VectorStoreConfig.
    /// </summary>
    public partial class VectorStoreConfig : IVectorStoreConfig
    {
        public List<string> FolderPaths { get; set; } = new List<string>();
        public List<string> ExcludedFiles { get; set; } = new List<string>();
        public List<string> ExcludedFolders { get; set; } = new List<string>();

        private List<string> _watchedFolders = new();

        /// <summary>Folders watched for new or changed files; they are not exported.</summary>
        public List<string> WatchedFolders
        {
            get => _watchedFolders;
            set => _watchedFolders = value ?? new List<string>();
        }
        
        private List<string> _presets = new();

        /// <summary>Names of the exclusion presets this profile uses (files in the user's presets folder).</summary>
        public List<string> Presets
        {
            get => _presets;
            set => _presets = value ?? new List<string>();
        }

        private List<string> _includedFiles = new();

        /// <summary>File-name patterns the export is limited to; empty = every file. Exclusions win.</summary>
        public List<string> IncludedFiles
        {
            get => _includedFiles;
            set => _includedFiles = value ?? new List<string>();
        }

        /// <summary>Solution file Run Tests uses for this profile; null or blank = none remembered.</summary>
        public string? TestSolution { get; set; }

        /// <summary>Profile file schema: 1 = exclusion lists are snapshots of the global list (also when absent in JSON), 2 = lists hold extras only.</summary>
        public int SchemaVersion { get; set; } = 1;

        [JsonConstructor]
        public VectorStoreConfig()
        {
            
        }

        public VectorStoreConfig(params string[] args)
        {
            foreach (var arg in args)
            {
                AddFolderPath(arg);
            }
        }

        /// <summary>
        /// Add a folder path if it doesn't exist.
        /// </summary>
        public bool AddFolderPath(string folderPath)
        {
            if (!FolderPaths.Contains(folderPath))
            {
                FolderPaths.Add(folderPath);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Remove a folder path.
        /// </summary>
        public bool RemoveFolderPath(string folderPath)
        {
            return FolderPaths.Remove(folderPath);
        }

        /// <summary>
        /// Clear all folder paths.
        /// </summary>
        public void ClearFolderPaths()
        {
            FolderPaths.Clear();
        }

        /// <summary>
        /// Create a deep copy of this configuration.
        /// </summary>
        public VectorStoreConfig Clone()
        {
            return new VectorStoreConfig
            {
                FolderPaths = new List<string>(FolderPaths),
                ExcludedFiles = new List<string>(ExcludedFiles),
                ExcludedFolders = new List<string>(ExcludedFolders),
                WatchedFolders = new List<string>(WatchedFolders),
                Presets = new List<string>(Presets),
                IncludedFiles = new List<string>(IncludedFiles),
                TestSolution = TestSolution,
                SchemaVersion = SchemaVersion
            };
        }
    }
}