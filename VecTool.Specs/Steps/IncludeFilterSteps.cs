using System.Xml.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using Shouldly;
using VecTool.Configuration;
using VecTool.Handlers;
using VecTool.Handlers.Traversal;

namespace SpecCatalog
{
    [Binding]
    public sealed class IncludeFilterSteps
    {
        private VectorStoreConfig _config = new();
        private string? _tree;
        private string _mdOutput = "";
        private string _summaryOutput = "";

        [Given("the include patterns are {} and the exclude patterns are {}")]
        public void GivenPatterns(TextArg include, TextArg exclude)
        {
            _config = new VectorStoreConfig
            {
                IncludedFiles = Split(include.Value),
                ExcludedFiles = Split(exclude.Value),
            };
        }

        [Then("the file {string} is exported")]
        public void ThenExported(string file) => Exported(file).ShouldBeTrue();

        [Then("the file {string} is not exported")]
        public void ThenNotExported(string file) => Exported(file).ShouldBeFalse();

        [Given("a temp folder with the files {}")]
        public void GivenTree(TextArg files)
        {
            _tree = Path.Combine(Path.GetTempPath(), "vt-spec-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tree);
            foreach (var name in Split(files.Value))
            {
                File.WriteAllText(Path.Combine(_tree, name), "content of " + name);
            }
        }

        [Given("the profile includes only {}")]
        public void GivenIncludes(TextArg patterns) => _config.IncludedFiles = Split(patterns.Value);

        [When("Convert to Markdown and File size run over the temp folder")]
        public void WhenExports()
        {
            _config.FolderPaths = [_tree!];
            var outputs = Path.Combine(_tree!, "..", Path.GetFileName(_tree!) + "-out");
            Directory.CreateDirectory(outputs);
            _mdOutput = Path.Combine(outputs, "out.md");
            _summaryOutput = Path.Combine(outputs, "summary.md");

            new MDHandler(NullLogger.Instance, null, null).ExportSelectedFolders(_mdOutput, _config);
            new FileSizeSummaryHandler(NullLogger.Instance, null, null)
                .GenerateFileSizeSummary([_tree!], _summaryOutput, _config);
        }

        [Then("the Markdown export contains only the files {}")]
        public void ThenMarkdownFiles(TextArg files)
        {
            var exported = XDocument.Load(_mdOutput).Root!.Elements("file")
                .Select(f => Path.GetFileName(f.Attribute("path")!.Value));
            exported.OrderBy(n => n).ShouldBe(Split(files.Value).OrderBy(n => n));
        }

        [Then("the file size summary counts only the extension {}")]
        public void ThenSummaryExtension(TextArg extension)
        {
            var rows = File.ReadAllLines(_summaryOutput)
                .Where(l => l.StartsWith("| ") && !l.StartsWith("| File Type") && !l.StartsWith("| Total"))
                .Select(l => l.Split('|')[1].Trim())
                .Where(c => c != "**Total**");
            rows.ShouldBe([extension.Value!]);
        }

        [AfterScenario]
        public void CleanUp()
        {
            if (_tree is null)
                return;
            var outputs = _tree + "-out";
            if (Directory.Exists(_tree)) Directory.Delete(_tree, true);
            if (Directory.Exists(outputs)) Directory.Delete(outputs, true);
        }

        // Task 19: goes through the same gate every export uses (FileValidator), so "exclusions win" is tested in production code.
        private bool Exported(string file) => !FileValidator.IsFileExcluded(file, _config);

        // Comma separated; entries are kept exactly as written (no trimming) so the rows can test blank and padded entries.
        private static List<string> Split(string? text) =>
            string.IsNullOrEmpty(text) ? [] : text.Split(',').ToList();
    }
}
