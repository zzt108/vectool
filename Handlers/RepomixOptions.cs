namespace VecTool.Handlers
{
    /// <summary>Optional Repomix switches. All defaults reproduce the plain export.</summary>
    public sealed record RepomixOptions(
        bool Compress = false,
        bool RemoveComments = false,
        bool RemoveEmptyLines = false,
        IReadOnlyList<string>? Include = null,
        bool IncludeDiffs = false,
        string? InstructionFilePath = null,
        string? ConfigFilePath = null)
    {
        /// <summary>Token-lean export: signatures only, no comments, no empty lines.</summary>
        public static RepomixOptions Lean => new(Compress: true, RemoveComments: true, RemoveEmptyLines: true);
    }

    /// <summary>Outcome of a successful Repomix run.</summary>
    /// <param name="OutputPath">Path of the written file.</param>
    /// <param name="TotalTokens">Token count reported by Repomix, or null if it could not be read.</param>
    public sealed record RepomixResult(string OutputPath, int? TotalTokens);
}
