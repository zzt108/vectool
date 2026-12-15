using System.Reflection;

namespace VecTool.Handlers
{
    /// <summary>Fixed instruction texts embedded in the Handlers assembly.</summary>
    internal static class HandoffResources
    {
        public static string HandoffInstructions => Load("handoff-instructions.md");
        public static string OverviewInstructions => Load("overview-instructions.md");

        private static string Load(string fileName)
        {
            var assembly = typeof(HandoffResources).Assembly;
            var name = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"Embedded resource not found: {fileName}");
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
