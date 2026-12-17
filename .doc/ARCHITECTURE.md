# VecTool Architecture

## Overview

VecTool allows developers to export their codebase into AI-ready formats. The architecture follows strict **SOLID principles**, ensuring modularity, testability, and ease of extension.

## High-Level Design

The application is layered into Presentation (Avalonia), Application (Handlers), Domain (Core), and Infrastructure capabilities.

![Architecture](https://www.plantuml.com/plantuml/png/RLB1RXen4BtxAonES4WEFVOG1K6Jh4G4WaGzL3cCpE1Qx8vNzcmBQlll7UyQC14tUzxRzzw-yMDa2DmrjOfxHoq4QBJnJUi9YJTyh54B-AL0Mp1xi3XW0Gq3sHgLodCzMWMCI0piFEa5736Cz1-bzOybkFTAZxyxslhVKJ_vqCJ9XuQetwk4huAtycrS0M7Tpq-JXAxHYEgJgx4W34Frhx2VjctjJE6knoz0snf3d0n173667HWXLqalmwCaMELBSdo5i9UazEtG-i0Pw6rVvmNjsV7i9v35M59aMd3UCFAw8y9GSj8qtwz-OUuRSEVqCnzmaYjCSJV7oDYy1VY58MQbV3i5obwd86auTJDFZ0T-Ha60_O1EgnaVXdfRl_2c1wx2LBGB43bqXhk0EOTexPpjGbzpBpHCCXOPYED7kYsy5OUU8aVho2PrUGVtzm_djlLNFSSQBJ0cfQQHSSoah2oKDS8sfbPynshO_2t2Yulimr6fyvRqtTtVYvcIHcu3ie_RoBNMmwLkCTqOeAZxTtdD6heLHdhem7r5ZCJ9lwJ9DMNlHCNAqUJVBzCKlF6oJPr3hSsmpubIEKxcVQgZikG3YduAA1g9arSXf7IAUjdYiCger2FIjclg_m00)

```plantuml
@startuml
skinparam componentStyle uml2
skinparam packageStyle rectangle

package "Presentation Layer" {
  [VecTool.Studio (Avalonia)] as UI
  [VecTool.Studio.ViewModels] as VM
}

package "Application Layer (Handlers)" {
  interface "IFileHandler" as IHandler
  [MarkdownExportHandler] as MDHandler
  [GitChangesHandler] as GitHandler
  [TestRunnerHandler] as TestHandler
}

package "Domain Layer (Core)" {
  [FileSystemTraverser] as Traverser
  [GitRunner] as Git
  [AiContextGenerator] as AICtx
  [RepoLocator]
}

package "Infrastructure" {
  [Configuration] as Config
  [Constants]
  [LogCtx] as Logging
}

UI ..> IHandler : Delegates Commands
UI ..> Config : Reads Layout
UI ..> VM : Binds

MDHandler --|> IHandler
GitHandler --|> IHandler
TestHandler --|> IHandler

MDHandler --> Traverser : Scans Files
MDHandler --> AICtx : Formats Content
GitHandler --> Git : Runs git commands
TestHandler --> Git : (Optional context)

Traverser --> Config : Reads Ignore Rules
Git --> Logging : Logs Operations

@enduml
```

## detailed Components

### 1. Presentation Layer (`VecTool.Studio`, Avalonia)

The former WinForms UI (`OaiUI`) was removed on 2026-12-17; it remains in git history.

- **VecTool.Studio** (`net10.0-windows`): views, Avalonia implementations of the seams (`AvaloniaDialogService`, `AvaloniaAppShell`, `HandlerFactory`, `ProfileStore`), DI composition root. The only project that references Avalonia.
- **VecTool.Studio.ViewModels** (`net10.0`): `MainWindowViewModel`, `FolderProfileViewModel`, `ShellState`, `ShellUiSink` and the seam interfaces (`IDialogService`, `IHandlerFactory`, `IMarkdownExporter`, `IProfileStore`, `IAppShell`, `IOutputPathSuggester`). No UI reference.
- **Layered exclusions (S3a)**: `Configuration` resolves the effective lists (`IEffectiveExclusions`: global `App.config` + presets from `IPresetStore`/`FilePresetStore` + profile extras, each entry with its source) and migrates old profile files (`ProfileMigration`, `ProfileFile`: backup before the first migrating or post-parse-error save). `FolderProfileViewModel.EffectiveConfig` is the single seam every action and `WatchedFolderService` read; `CurrentConfig` stays raw and is used by the Settings tab (`ExclusionSettingsViewModel`) only. `Handlers/Repomix/RepomixIgnoreBuilder` turns the lists and the folder's `.vtignore` into Repomix `--ignore` globs; the handoff and overview builders pass the effective config to Repomix. Built-in presets ship in `VecTool.Studio/Presets/*.json`.
- **Include filter and test solution (S3b)**: `VectorStoreConfig.IncludedFiles` / `TestSolution` (optional JSON fields, no schema bump). Per file the filter order is: `.gitignore`/`.vtignore` matcher → `FileValidator.IsFileExcluded` (excluded lists, then `IsFileIncluded`, one shared matcher) → validity (empty, binary) → Layer 2 marker. Folders are never pruned by the include list. `RepomixIncludeBuilder` maps the list to `--include` globs (only when `RepomixOptions.Include` is null, so the handoff keeps its own list). `ActionsViewModel.RunTestsAsync` resolves the solution: remembered file (`ISolutionFinder.Exists`) → single hit → picker, and saves the pick through `FolderProfileViewModel.UpdateTestSolutionAsync`.
- **Handler → UI channel**: handlers call `IUserInterface` (`AvaloniaUserInterface`, which posts once to the UI thread and forwards to `ShellUiSink`, which updates `ShellState`).
- Tests: `VecTool.Studio.Tests` (ViewModels only, NSubstitute for the seams); `VecTool.Specs` (Reqnroll feature files: the rules of S3a, catalog in `.doc/rules-overview.md`).

### 2. Application Layer (`Handlers`)

- **Pattern**: Command / Strategy Pattern.
- **FileHandlerBase**: Abstract base class that standardizes execution flow (validation -> execution -> logging).
- **Handlers**:
  - `MarkdownExportHandler`: Orchestrates the file scan and markdown generation.
  - `GitChangesHandler`: Captures git status/diff and formats it.
  - `TestRunnerHandler`: Executes `dotnet test` and parses output.

### 3. Domain Layer (`Core`)

- **FileSystemTraverser**: A robust, exclusion-aware file scanner. It uses `IGitignoreParser` to respect `.gitignore` and `.vtignore` files.
- **GitRunner**: A wrapper around the `git` CLI process. Handles timeouts, cancellation, and output parsing.
- **AiContextGenerator**: Responsible for reading file content and wrapping it in XML-style tags with metadata (TOKENS, LOC).

### 4. Infrastructure

- **Configuration**:
  - `ISettingsStore`: Abstraction for `app.config` vs `InMemory` (for tests).
  - `VectorStoreConfig`: Manages mappings between logical "Vector Stores" and physical folders.
- **Logging**: Uses `LogCtx` (NLog wrapper) for structured logging.

## Design Patterns

- **Dependency Injection**: Dependencies are injected into Handlers (though currently via constructor manually in `MainForm`, designed for DI container adoption).
- **Observer**: Progress updates are pushed to the UI via `IProgress<T>`.
- **Template Method**: `FileHandlerBase` defines the skeleton of an operation.
