// Path: RecentFiles/FileRecentFilesStore.cs
using VecTool.Configuration.Helpers;
using VecTool.Core.Configuration;

namespace VecTool.RecentFiles
{
    /// <summary>
    /// File-based implementation of recent files storage.
    /// </summary>
    public sealed class FileRecentFilesStore : IRecentFilesStore
    {
        private readonly string _jsonPath;

        public FileRecentFilesStore(RecentFilesConfig config)
        {
            _jsonPath = config?.StorageFilePath.ThrowIfNull(nameof(config))!;
        }

        public string? Read()
        {
            try
            {
                return File.Exists(_jsonPath) ? File.ReadAllText(_jsonPath) : null;
            }
            catch (Exception ex)
            {
                throw new IOException($"Failed to read recent files JSON from {_jsonPath}.", ex);
            }
        }

        public void Write(string json)
        {
            try
            {
                var directory = Path.GetDirectoryName(_jsonPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                // Write a temp file in the same folder, then replace: an interrupted write never truncates the list.
                // The process id keeps two apps (WinForms, Studio) off each other's temp file.
                var tempPath = $"{_jsonPath}.{Environment.ProcessId}.tmp";
                try
                {
                    File.WriteAllText(tempPath, json);
                    File.Move(tempPath, _jsonPath, overwrite: true);
                }
                catch
                {
                    TryDelete(tempPath);
                    throw;
                }
            }
            catch (Exception ex)
            {
                throw new IOException($"Failed to write recent files JSON to {_jsonPath}.", ex);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best effort: a leftover temp file is overwritten by the next write of this process.
            }
        }
    }
}