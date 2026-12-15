# VecTool

**Version**: 4.7 (display version `4.7.p0`, set in `Directory.Build.props`)  
**Framework**: .NET 10 Windows (WinForms; Avalonia shell `VecTool.Studio` in preview)  
**License**: Apache 2.0  
**Status**: Production-Ready with Active Development

---

## Overview

VecTool is a modular C# WinForms desktop application designed to export code projects in AI-digestible formats and manage Git-based development workflows. It bridges the gap between local development environments and large language models (LLMs).

### 📚 Documentation

- **[📘 User Guide](.doc/USER_GUIDE.md)** - How to use the features.
- **[🏗️ Architecture](.doc/ARCHITECTURE.md)** - System design and component diagrams.
- **[🧪 Testing Guide](.doc/TESTING.md)** - How to run and add tests.
- **[📝 Change Log](ChangeLog.md)** - Version history.

---

## Key Features

### 1. Single-File Export

Export project hierarchies to optimized **XML-wrapped Markdown** files with:

- **📄 Single-File Export (Ctrl+M)**: Export entire project hierarchies to unified Markdown files optimized for LLM consumption.
- **📦 Repomix Export**: Pack the selected folders into a single XML file with [Repomix](https://github.com/yamadashy/repomix) (`npx repomix` or a global install).
- **🔄 Git Integration (Ctrl+G)**: Generate AI-ready summaries of code changes and Git diffs.
- **📏 File Size Summary**: Report file sizes per folder to see what dominates an export.
- **🧪 Test Automation (Ctrl+T)**: Execute unit tests with progress tracking and EMA-based time estimation.
- **📂 Recent Files Management**: Organize and track generated artifacts with drag-drop support.
- **💬 Prompts Library**: Browse, search and categorize AI prompt files (Prompts tab).
- **🔍 Smart Filtering**: Respect `.gitignore`, `.vtignore`, and [File Markers](.doc/GUIDE-FileMarkers-1.0.md).

---

## 🗄️ Vector Stores

**Current state: an OpenAI vector store client exists as a library, it is not used directly currently.**

- **"Vector store" in the UI is a local profile.** A *vector store* in the UI is a named set of source folders plus
  exclusion settings (`VectorStoreConfig`, persisted in `vectorStoreFolders.json`). It decides *what* gets exported.
  Recent Files can be filtered by the vector store that produced them. The UI does not upload anything.
- **OpenAI vector store access (library only).** The `VectorStore.OpenAI` project (`OpenAIVectorStoreManager`,
  behind the `IVectorStoreProvider` interface, based on the `OpenAI-DotNet` package) can:
  - create a vector store (`CreateVectorStoreAsync(name)` → vector store ID),
  - upload a local file and attach it to a vector store (`UploadFileAsync(vectorStoreId, filePath)`; the file goes
    to the OpenAI Files API with purpose `assistants`, then is added to the store),
  - list the vector stores of the account (`ListVectorStoresAsync()` → ID, name, creation time, file count).

  It needs an OpenAI API key passed to the constructor; there is no API key management or UI for it yet. It was
  removed in 4.5.25 (see [Change Log](ChangeLog.md)) and ported back from branch
  `4-71-restore_docx_PDF_and_OpenAI_functionality`.
- **No chunking in VecTool.** Exports are written as whole files: one Markdown file (Ctrl+M) or one Repomix XML file.
  `UploadFileAsync` sends the file whole and sets no chunking strategy, so OpenAI's default server-side chunking
  applies.
- **Other AI providers.** `Core/AI/Providers/OpenAIProvider.cs` (chat completions) is still a stub that throws
  `NotImplementedException`. The LLM providers (`ILlmProvider`, Perplexity) are used only to generate Git commit
  messages and categorize prompts, not for retrieval.

---

## Technology Stack

| Component | Technology | Version | Purpose |
|-----------|-----------|---------|---------|
| **Framework** | .NET | 8.0+ | Latest runtime |
| **UI** | Windows Forms (`OaiUI`), Avalonia 11 (`VecTool.Studio`, preview) | net10.0-windows | Desktop application |
| **Testing** | NUnit + Shouldly | 4.x | Test framework and assertions |
| **Logging** | LogCtx + NLog | main branch | Structured logging |
| **Git Integration** | GitignoreParserNet | 0.2.0+ | .gitignore compliance |
| **Pattern Matching** | MAB.DotIgnore | 3.0.2+ | Alternative .ignore patterns |
| **DOCX Export** | DocumentFormat.OpenXml | 3.3.0+ | Office document generation |
| **PDF Export** | QuestPDF | 2025.12.1+ | PDF document generation |

---

## Getting Started

### Prerequisites

- **Windows 10 or later** (.NET 10 WinForms)
- **.NET 10 SDK** (or Runtime to only run a published build)
- **Git** (for repository operations)
- **Node.js** (optional, for Repomix export via `npx repomix`)

### Installation

```bash
# Clone repository (LogCtx is a git submodule)
git clone --recurse-submodules https://github.com/zzt108/vectool.git
cd vectool

# Build & Run
dotnet build VecTool.sln -c Release
dotnet run --project OaiUI/Vectool.UI.csproj

# Test
dotnet test UnitTests/UnitTests.csproj
```

To try the Avalonia shell (preview, slices S1+S2: folder profiles, all Actions menu items, recent files):

```bash
dotnet run --project VecTool.Studio/VecTool.Studio.csproj
dotnet test VecTool.Studio.Tests
```

Studio shares profiles (`vectorStoreFolders.json`) and recent files with the WinForms app in `%APPDATA%\VecTool\`.

See [User Guide](.doc/USER_GUIDE.md) for detailed configuration instructions.

---

## 🏗️ Architecture

VecTool follows **SOLID principles** and is split into modular layers:

- **Presentation**: `OaiUI` (WinForms); `VecTool.Studio` (Avalonia, preview) on top of `VecTool.Studio.ViewModels` (UI-agnostic MVVM, covered by `VecTool.Studio.Tests`)
- **Application**: `Handlers` (Logic)
- **Domain**: `Core` (Git, File System)
- **Infrastructure**: `Configuration`, `LogCtx`

See [Architecture Documentation](.doc/ARCHITECTURE.md) for detailed diagrams and design patterns.

---

## 🤝 Contributing

We welcome contributions! Please see the [Architecture Guide](.doc/ARCHITECTURE.md) and [Testing Guide](.doc/TESTING.md) to get started.

1. Fork the repository
2. Create feature branch
3. Submit Pull Request

---

## Support & Community

VecTool is licensed under the **Apache 2.0 License**. See [LICENSE](LICENSE-2.0.txt) file for details.
