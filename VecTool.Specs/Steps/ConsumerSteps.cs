using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;
using Shouldly;
using VecTool.Configuration;
using VecTool.Configuration.Services;
using VecTool.Core.Configuration;
using VecTool.RecentFiles;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.Seams;

namespace SpecCatalog
{
    /// <summary>Wires the real ViewModels over fake seams to see which exclusion lists the consumers receive.</summary>
    [Binding]
    public sealed class ConsumerSteps(PresetContext ctx)
    {
        private VectorStoreConfig? _exported;
        private IReadOnlyCollection<string>? _scanned;
        private ShellState? _state;

        private FolderProfileViewModel Folders(string name) => Folders(ctx, name);

        /// <summary>Real profile view model over all profiles of the context, with <paramref name="selected"/> selected.</summary>
        internal static FolderProfileViewModel Folders(PresetContext ctx, string selected)
        {
            var store = Substitute.For<IProfileStore>();
            store.LoadAll().Returns(new Dictionary<string, VectorStoreConfig>(ctx.Profiles));
            store.CreateDefault().Returns(_ => new VectorStoreConfig());
            var last = Substitute.For<ILastSelectionService>();
            last.GetLastSelectedVectorStore().Returns(selected);
            return new FolderProfileViewModel(
                store,
                new EffectiveExclusions(ctx.Store, () => ctx.Global),
                last,
                Substitute.For<IDialogService>(),
                NullLogger<FolderProfileViewModel>.Instance);
        }

        private void Capture(NSubstitute.Core.CallInfo ci) =>
            _exported = ci.Args().OfType<VectorStoreConfig>().First();

        [When("the action {} is run for the profile {}")]
        public async Task WhenAction(TextArg action, TextArg name)
        {
            var folders = Folders(name.Value!);
            var dialogs = Substitute.For<IDialogService>();
            dialogs.PickSaveFileAsync(default!, default!, default!).ReturnsForAnyArgs(@"C:\out\x.md");
            dialogs.PickFolderAsync(default!, default!).ReturnsForAnyArgs(@"C:\feature");
            var factory = Substitute.For<IHandlerFactory>();

            var markdown = Substitute.For<IMarkdownExporter>();
            markdown.WhenForAnyArgs(e => e.ExportAsync(default!, default!)).Do(Capture);
            factory.CreateMarkdownExporter().Returns(markdown);

            var git = Substitute.For<IGitChangesExporter>();
            git.WhenForAnyArgs(e => e.ExportAsync(default!, default!, default!)).Do(Capture);
            factory.CreateGitChangesExporter().Returns(git);

            var size = Substitute.For<IFileSizeSummaryExporter>();
            size.WhenForAnyArgs(e => e.ExportAsync(default!, default!)).Do(Capture);
            factory.CreateFileSizeSummaryExporter().Returns(size);

            factory.WhenForAnyArgs(f => f.CreateTestRunner(default!, default!, default!, default!, default!)).Do(Capture);

            var repomix = Substitute.For<IRepomixExporter>();
            repomix.WhenForAnyArgs(e => e.ExportAsync(default!, default!, default!, default!, default)).Do(Capture);
            factory.CreateRepomixExporter().Returns(repomix);

            var service = Substitute.For<IHandoffPackService>();
            service.ResolveRepoRootAsync(default!).ReturnsForAnyArgs(@"C:\r");
            service.WhenForAnyArgs(x => x.BuildAsync(default!, default, default!, default!)).Do(Capture);
            service.WhenForAnyArgs(x => x.BuildOverviewAsync(default!, default!, default!)).Do(Capture);
            factory.CreateHandoffPackService(default!).ReturnsForAnyArgs(service);

            var paths = Substitute.For<IOutputPathSuggester>();
            paths.SuggestAsync(default!, default!, default, default!).ReturnsForAnyArgs(@"C:\out\p.md");
            var solutions = Substitute.For<ISolutionFinder>();
            solutions.Find(default!).ReturnsForAnyArgs(ci =>
            {
                Capture(ci);
                return new[] { @"C:\r\x.sln" };
            });

            var state = _state = new ShellState();
            var runner = new ActionRunner(folders, state, dialogs, NullLogger<ActionRunner>.Instance);
            var vm = new ActionsViewModel(runner, folders, state, dialogs, factory, paths, solutions);
            var command = action.Value switch
            {
                "Convert to Markdown" => vm.ConvertToMarkdownCommand,
                "Git changes" => vm.GetGitChangesCommand,
                "File size" => vm.FileSizeSummaryCommand,
                "Tests" => vm.RunTestsCommand,
                "Repomix" => vm.ExportRepomixCommand,
                "Repomix Lean" => vm.ExportRepomixLeanCommand,
                "Handoff" => vm.LlmHandoffPackCommand,
                "Overview" => vm.LlmProjectOverviewCommand,
                _ => throw new ArgumentException($"Unknown action '{action.Value}'."),
            };
            await command.ExecuteAsync(null);
        }

        [When("the watched folders are scanned")]
        public async Task WhenScanned()
        {
            var files = Substitute.For<IWatchedFileSystem>();
            files.DirectoryExists(Arg.Any<string>()).Returns(true);
            files.EnumerateFiles(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>())
                .Returns(ci =>
                {
                    _scanned = ci.Arg<IReadOnlyCollection<string>>();
                    return Array.Empty<string>();
                });
            var manager = Substitute.For<IRecentFilesManager>();
            manager.GetRecentFiles().Returns(_ => new List<RecentFileInfo>());

            using var service = new WatchedFolderService(
                Substitute.For<IFolderWatcher>(),
                files,
                manager,
                new RecentFilesConfig(200, 30, "unused"),
                new WatchedFileFilter(null),
                TimeProvider.System,
                Folders("p"),
                NullLogger<WatchedFolderService>.Instance);
            service.Start();
            await service.WhenIdleAsync();
        }

        [Then("the status line says {}")]
        public void ThenStatus(TextArg text) => _state!.StatusText.ShouldBe(text.Value);

        [Then("the export received the excluded folders {}")]
        public void ThenExported(TextArg folders) =>
            string.Join(",", _exported!.ExcludedFolders).ShouldBe(folders.Value);

        [Then("the scan was told to skip the folders {}")]
        public void ThenScanned(TextArg folders)
        {
            _scanned.ShouldNotBeNull();
            _scanned.OrderBy(n => n).ShouldBe(ExclusionSteps.Split(folders).OrderBy(n => n));
        }
    }
}
