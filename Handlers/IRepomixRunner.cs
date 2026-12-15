using VecTool.Configuration;

namespace VecTool.Handlers
{
    /// <summary>Seam over the Repomix process wrapper, so callers can be tested without a process.</summary>
    public interface IRepomixRunner
    {
        Task<RepomixResult?> RunRepomixAsync(
            string targetDirectory,
            string outputPath,
            VectorStoreConfig? vectorStoreConfig = null,
            RepomixOptions? options = null,
            CancellationToken cancellationToken = default);
    }
}
