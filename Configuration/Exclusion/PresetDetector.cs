using System.IO.Enumeration;

namespace VecTool.Configuration
{
    /// <summary>Suggests presets from marker files in a folder's root or one level below. Suggestions are never saved.</summary>
    public static class PresetDetector
    {
        /// <returns>Names of the presets with at least one marker matching a file, in the order of <paramref name="presets"/>.</returns>
        public static IReadOnlyList<string> Suggest(IEnumerable<string> folders, IEnumerable<ExclusionPreset> presets)
        {
            var fileNames = new List<string>();
            foreach (var folder in folders)
            {
                if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                {
                    CollectFileNames(folder, fileNames);
                    foreach (var sub in SafeDirectories(folder))
                    {
                        CollectFileNames(sub, fileNames);
                    }
                }
            }

            return presets
                .Where(p => p.Markers.Any(marker => fileNames.Any(f => FileSystemName.MatchesSimpleExpression(marker, f, ignoreCase: true))))
                .Select(p => p.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void CollectFileNames(string directory, List<string> into)
        {
            try
            {
                into.AddRange(Directory.EnumerateFiles(directory).Select(f => Path.GetFileName(f)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // unreadable folder: no markers from it
            }
        }

        private static IEnumerable<string> SafeDirectories(string directory)
        {
            try
            {
                return Directory.EnumerateDirectories(directory).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [];
            }
        }
    }
}
