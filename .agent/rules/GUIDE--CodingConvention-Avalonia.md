# C# Coding Conventions & Standards for Avalonia UI Applications (LogCtx)

---

## Document History

- **1.0** (2026-01-06): Initial Avalonia coding standards based on GUIDE-2.0-CodingConvention-WinForms.md
- **1.1** (2026-01-07): Relaxed naming conventions (no underscore preservation), removed cross-platform overreach, clarified Windows-only scope

---

## Purpose & Scope

This guide defines language, testing, logging, versioning, and architecture conventions for Avalonia UI applications in the VecTool ecosystem. It extends the core conventions from the WinForms guide with Avalonia-specific patterns, MVVM architecture, and **Windows-only** development focus.

**Target Platform:** Avalonia UI applications targeting Windows desktop with LogCtx logging framework.

**Development Scope:** Windows only (cross-platform testing aspirational for future phases).

**Migration Context:** For teams migrating from WinForms, this guide includes upgrade best practices and pattern comparisons.

---

## Windows-Only Development Note

**Current Scope:** This project targets Windows desktop exclusively at this phase.

Cross-platform features (Linux/macOS) in earlier Avalonia documentation are **aspirational** and not currently tested or required. Focus on Windows-specific patterns and behaviors.

**When cross-platform support is required** (future phases), this guide will be expanded with platform detection, file path handling, and CI/CD testing for multiple OS targets.

---

## Language & Framework

- **Language:** C#, all code identifiers and comments in English.
- **Target framework:** .NET 8.0 or later, prefer latest LTS-compatible features when available.
- **UI Framework:** Avalonia UI 11.x or later (use latest stable version).
- **MVVM Library:** CommunityToolkit.Mvvm (preferred) or ReactiveUI (optional).
- **SOLID:** Design for testability and change; apply dependency inversion for external resources (filesystem, git, services).

---

## Testing Standards

- **Framework:** NUnit.
- **Assertions:** Shouldly.
- **Mocking:** NSubstitute.
- **Strategy:** 
  - Unit tests for ViewModels, business logic, and services
  - Integration tests for external dependencies
  - Headless UI tests using Avalonia's `Headless` platform for critical flows
  - **Migration note:** WinForms tests remain frozen during transition; new Avalonia tests added incrementally
- **Tests must run headless** in CI without window manager dependencies (when applicable).

**Required imports template for examples:**

```csharp
using NUnit.Framework;
using Shouldly;
using NSubstitute;
using System;
using Avalonia.Headless.NUnit;
```

### Testing ViewModels

```csharp
[TestFixture]
public class MainViewModelTests
{
    private IUserService _mockUserService;

    [SetUp]
    public void Setup()
    {
        _mockUserService = Substitute.For<IUserService>();
    }

    [Test]
    public async Task LoadUsers_ShouldPopulateUsers()
    {
        // Arrange
        _mockUserService.GetUsersAsync().Returns(new[] { "Alice", "Bob" });
        var viewModel = new MainViewModel(_mockUserService);

        // Act
        await viewModel.LoadUsersCommand.ExecuteAsync(null);

        // Assert
        viewModel.Users.Count.ShouldBe(2);
    }
}
```

---

## Logging Standards

> **See:** [PROMPT--FRAGMENT-Logging.md](PROMPT--FRAGMENT-Logging.md) for unified LogCtx patterns and examples.

### Avalonia-Specific Notes

- Use `ILogger<T>` dependency injection (LogCtx NEW API) in ViewModels and services
- **OLD LogCtx** (`CtxLogger` instance pattern) is deprecated
- **Migration guide:** `LogCtx/.doc/MIGRATION.md`
- For Windows-specific logging paths, use standard `Path.Combine()` with app data directories
- Use structured properties for UI events (`ViewName`, `CommandName`, `Action`)
- Log platform-specific behavior with context (optional, since Windows-only)

### ViewModel Logging Example

```csharp
public class MainViewModel : ViewModelBase
{
    private readonly ILogger<MainViewModel> _logger;

    public MainViewModel(ILogger<MainViewModel> logger)
    {
        _logger = logger;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        _logger.LogInformation("Save command initiated", new { ViewName = nameof(MainViewModel) });
        // ... save logic
    }
}
```

---

## Code Modification Format

> **See:** [PROMPT--FRAGMENT-CodeChanges.md](PROMPT--FRAGMENT-CodeChanges.md) for code change presentation standards.

**Quick reference:** ✅ NEW, ❌ REMOVE, 🔄 MODIFY

---

## Assembly Versioning Standards

Same as WinForms guide. Separate binding identity from diagnostics and UI to keep upgrades safe and traceable.

**Mapping:**
- **AssemblyVersion:** `Major.0.0.0` (CLR binding identity; change Major only on breaking public API).
- **FileVersion:** `Major.PlanId.Build.Revision` (numeric; changes each build).
- **InformationalVersion:** `Major.PlanId.pPhase+yyyyMMddHHmm.commit` (free-form string for diagnostics with timestamp and optional commit).
- **ApplicationDisplayVersion:** `Major.PlanId.pPhase` (human-readable label used in About dialogs).

**Build encoding:**
- **Build:** `PlanPhase * 1000 + DayOfYear`.
- **Revision:** `HHmm`.

**CI checks:**
- VersionConsistencyTests must assert consistent Major and PlanId across `.csproj` files and packaging manifests.

---

## Source Link & Reproducibility

- Enable Source Link in release builds; ensure deterministic builds and path mapping for symbol servers.
- Include commit hash in InformationalVersion for traceability; gate release on valid Source Link and symbol publishing.

---

## Naming Conventions

### General Rules

- **Projects:** PascalCase suffix by role (e.g., `VecTool.Avalonia`, `VecTool.ViewModels`, `VecTool.Views`, `VecTool.Core`).
- **Namespaces:** `Company.Product.Layer.Component`; keep shallow and cohesive.
- **Classes/Interfaces:** PascalCase; interfaces prefixed with `I`.
- **Methods/Properties/Events:** PascalCase; fields private `camelCase` or `_camelCase` (consistent within project); constants `PascalCase`.
- **Async methods:** end with `Async`.
- **ViewModels:** Suffix with `ViewModel` (e.g., `MainViewModel`, `SettingsViewModel`).
- **Views:** Suffix with `View` or `Window` (e.g., `MainView`, `SettingsWindow`).

### Avalonia-Specific: Relaxed Underscore Rules

**Unlike WinForms**, Avalonia does NOT use designer-generated event handlers with string-literal bindings. This means you can follow standard C# naming without underscore preservation worries.

- **Commands:** PascalCase (e.g., `SaveCommand`, `LoadUsersCommand`)
  - Generated automatically from `[RelayCommand]` methods
  - No runtime binding to `_Click` event handlers
- **Properties:** PascalCase (e.g., `UserName`, `StatusMessage`)
  - Never need underscores for designer compatibility
- **No designer event handler ceremony** - Commands bind via XAML `{Binding SaveCommand}`

**Migration Guidance:**

When converting WinForms code to Avalonia:
- Rename `Button1_Click` → `SaveCommand`
- Rename `UserNameTextBox_TextChanged` → `[ObservableProperty] string _userName` with `partial void OnUserNameChanged()`
- Eliminate underscore-suffixed event handlers entirely

---

## Method Design

- **Single responsibility** and small public surface; prefer small cohesive types and explicit interfaces.
- **Parameters:** prefer value objects/records for multi-parameter cohesion; avoid optional booleans that hide behavior branches.
- **Return types:** No tuple return types; prefer value objects for clarity and evolvability.
- **Commands:** Use `[RelayCommand]` for all user-triggered actions; never call command methods directly from Views.

---

## Error Handling

- **Fail fast** for programmer errors; validate inputs early with clear exceptions.
- **Catch at boundaries** (ViewModels, Services), attach contextual properties to log events.
- **Never swallow exceptions silently;** never log-and-forget critical errors without propagation or user-visible feedback.
- **User-facing errors:** Expose error messages via ViewModel properties bound to UI; use dialog services for critical errors.

```csharp
[ObservableProperty]
private string _errorMessage = string.Empty;

[RelayCommand]
private async Task SaveUserAsync()
{
    try
    {
        ErrorMessage = string.Empty;
        await _userService.SaveUserAsync(UserName);
    }
    catch (ValidationException ex)
    {
        _logger.LogWarning(ex, "Validation failed", new { UserName });
        ErrorMessage = ex.Message;
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Save failed", new { UserName });
        ErrorMessage = "An unexpected error occurred. Please try again.";
    }
}
```

---

## Dependency Management

- Use **constructor injection** for domain/services/ViewModels; avoid service locator patterns.
- **Abstract external dependencies** (filesystem, git, network) with ports/adapters; keep side effects at the edges.
- Keep third-party SDKs **localized behind interfaces** for test seams.
- **Platform-specific code:** Use Avalonia's platform detection or dependency injection for platform-specific implementations (future, when multi-platform).

---

## Threading & Async (Avalonia)

- Prefer **async/await all the way;** avoid blocking waits on the UI thread.
- Use **Dispatcher.UIThread.InvokeAsync** for UI thread marshaling when needed (rare in proper MVVM).
- Ensure **responsiveness:** long operations must be cancellable and report progress via ViewModel properties.
- For cross-thread logging, ensure logger instances are thread-safe (LogCtx is thread-safe).
- Commands automatically run on UI thread; async command methods (`[RelayCommand]` with `async Task`) are supported.

```csharp
[RelayCommand]
private async Task LoadLargeDatasetAsync(CancellationToken cancellationToken)
{
    IsLoading = true;
    try
    {
        var data = await _dataService.LoadDataAsync(cancellationToken);
        // Update properties (already on UI thread via command infrastructure)
        DataItems = new ObservableCollection<DataModel>(data);
    }
    finally
    {
        IsLoading = false;
    }
}
```

---

## Coding Style

- **Files:** One public type per file; internal helpers co-located when tightly coupled.
- **Braces:** All blocks must have braces; never inline single-statement conditionals.
- **Nullability:** Enable nullable reference types; annotate external boundaries.
- **Linters:** Adopt EditorConfig with warnings-as-errors for style violations in non-UI projects.
- **XAML formatting:** Consistent indentation (2 or 4 spaces); one attribute per line for complex controls.

---

## Code Organization (Regions)

Use `#region` / `#endregion` directives to group related members semantically. Same principles as WinForms guide.

### Core Principles

- **Group by purpose,** not by access modifier (don't do "Public Methods" / "Private Methods").
- **Collapse complexity:** Use regions in classes >200 lines or with >10 public members.
- **Name regions clearly:** Use descriptive, role-based names (max 4-5 words).
- **Avoid over-nesting:** Max one level of nesting; flat is better than deeply nested regions.

### Common Region Patterns (Avalonia ViewModels)

```csharp
#region Properties
[ObservableProperty]
private string _userName = string.Empty;

[ObservableProperty]
private ObservableCollection<UserModel> _users = new();
#endregion

#region Commands
[RelayCommand]
private async Task LoadUsersAsync() { }

[RelayCommand(CanExecute = nameof(CanSaveUser))]
private async Task SaveUserAsync() { }
#endregion

#region Validation
private bool CanSaveUser() => !string.IsNullOrWhiteSpace(UserName);

partial void OnUserNameChanged(string value)
{
    SaveUserCommand.NotifyCanExecuteChanged();
}
#endregion

#region Lifecycle
public override async Task InitializeAsync()
{
    await LoadUsersAsync();
}
#endregion
```

### When NOT to Use Regions

- Small ViewModels (<150 lines, <8 properties/commands); natural order is clearer.
- Single-responsibility classes; good SRP shouldn't need regions.
- Instead of refactoring; if you need 10 regions, consider splitting into multiple ViewModels.

---

## MVVM Architecture (Mandatory)

Avalonia applications **must** follow MVVM pattern for maintainability, testability, and cross-platform compatibility.

### Project Structure

```
VecTool.Avalonia/
├── Views/
│   ├── MainView.axaml
│   ├── MainView.axaml.cs
│   ├── SettingsView.axaml
│   └── SettingsView.axaml.cs
├── ViewModels/
│   ├── ViewModelBase.cs
│   ├── MainViewModel.cs
│   └── SettingsViewModel.cs
├── Models/
│   └── UserModel.cs
├── Services/
│   ├── IUserService.cs
│   └── UserService.cs
└── App.axaml / App.axaml.cs
```

### View Responsibilities

Views (XAML + code-behind) should:
- Define UI structure and styling
- Use data binding to connect to ViewModels
- Contain **zero business logic**
- Handle only view-specific concerns (animations, focus management, platform-specific UI adjustments)
- Use `{Binding}` for data binding (compiled bindings preferred for performance)

**Code-behind should be minimal:**

```csharp
public partial class MainView : UserControl
{
    public MainView()
    {
        InitializeComponent();
    }
}
```

### ViewModel Responsibilities

ViewModels should:
- Expose properties for data binding (`[ObservableProperty]`)
- Expose commands for user actions (`[RelayCommand]`)
- Contain presentation logic
- Orchestrate calls to services/models
- Implement `INotifyPropertyChanged` via base class or source generators
- Be **UI-framework agnostic** (no Avalonia types except for dialog services)
- Be fully unit testable without UI

**Example:**

```csharp
public partial class MainViewModel : ViewModelBase
{
    private readonly ILogger<MainViewModel> _logger;
    private readonly IUserService _userService;

    [ObservableProperty]
    private string _userName = string.Empty;

    [ObservableProperty]
    private ObservableCollection<UserModel> _users = new();

    public MainViewModel(ILogger<MainViewModel> logger, IUserService userService)
    {
        _logger = logger;
        _userService = userService;
    }

    [RelayCommand]
    private async Task LoadUsersAsync()
    {
        _logger.LogInformation("Loading users", new { Action = "LoadUsers" });
        var users = await _userService.GetUsersAsync();
        Users = new ObservableCollection<UserModel>(users);
    }

    [RelayCommand(CanExecute = nameof(CanSaveUser))]
    private async Task SaveUserAsync()
    {
        _logger.LogInformation("Saving user", new { UserName });
        await _userService.SaveUserAsync(UserName);
    }

    private bool CanSaveUser() => !string.IsNullOrWhiteSpace(UserName);
}
```

### ViewModelBase Pattern

All ViewModels should inherit from a common base:

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

public abstract class ViewModelBase : ObservableObject
{
    // Common ViewModel functionality
}
```

---

## Data Binding Best Practices

### Use Compiled Bindings

Prefer compiled bindings for type safety and performance:

```xml
<UserControl xmlns:vm="using:VecTool.ViewModels"
             x:DataType="vm:MainViewModel">
    <TextBlock Text="{Binding UserName}" />
    <Button Content="Save" Command="{Binding SaveUserCommand}" />
</UserControl>
```

### Binding Performance

- Always specify `x:DataType` for compiled bindings
- Use `{CompiledBinding}` explicitly when mixing compiled and reflection-based bindings
- Avoid complex binding expressions; move logic to ViewModel properties
- Use `OneWay` binding when data only flows from ViewModel to View
- Use `TwoWay` binding for editable fields

```xml
<!-- Prefer this -->
<TextBlock Text="{Binding FullName}" />

<!-- Not this -->
<TextBlock Text="{Binding FirstName + ' ' + LastName}" />
```

---

## Dependency Injection

Use Microsoft.Extensions.DependencyInjection for IoC:

```csharp
public class App : Application
{
    public IServiceProvider Services { get; private set; } = null!;

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();

        // Register logging
        services.AddLogging(builder => { /* LogCtx setup */ });

        // Register services
        services.AddSingleton<IUserService, UserService>();

        // Register ViewModels
        services.AddTransient<MainViewModel>();
        services.AddTransient<SettingsViewModel>();

        // Register Views
        services.AddTransient<MainView>();
        services.AddTransient<SettingsView>();

        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Services.GetRequiredService<MainViewModel>()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
```

---

## XAML Best Practices

### Styles and Resources

Define reusable styles in `App.axaml` or dedicated resource dictionaries:

```xml
<Application.Styles>
    <FluentTheme />
    <StyleInclude Source="avares://VecTool.Avalonia/Styles/CustomStyles.axaml" />
</Application.Styles>
```

### Control Templates

Use control templates for consistent UI patterns:

```xml
<Application.Resources>
    <ControlTheme x:Key="PrimaryButton" TargetType="Button">
        <Setter Property="Background" Value="{DynamicResource SystemAccentColor}" />
        <Setter Property="Foreground" Value="White" />
    </ControlTheme>
</Application.Resources>
```

### Avoid Code-Behind UI Logic

**Wrong:**

```csharp
// In View code-behind
private void Button_Click(object sender, RoutedEventArgs e)
{
    var user = new User { Name = NameTextBox.Text };
    _userService.SaveUser(user);
}
```

**Correct:**

```xml
<!-- In View XAML -->
<Button Content="Save" Command="{Binding SaveUserCommand}" />
```

```csharp
// In ViewModel
[RelayCommand]
private async Task SaveUserAsync()
{
    await _userService.SaveUserAsync(new User { Name = UserName });
}
```

---

## CI/CD Expectations

- **All checks green:** unit, integration, analyzers, style, version consistency, packaging validation.
- **Windows builds only** (for this phase) - cross-platform testing future phase.
- **Produce artifacts** with symbols and Source Link validation; publish to internal feeds with immutable versioning.
- **Headless testing:** Use `Avalonia.Headless.NUnit` for UI tests in CI.

---

## Appendix: Quick Checklists

### PRs

- [ ] Tests added/updated (ViewModels unit tested)
- [ ] Logs use structured patterns (see PROMPT--FRAGMENT-Logging.md)
- [ ] Exceptions carry context
- [ ] Version bump per plan
- [ ] Async operations properly handled
- [ ] ViewModels are UI-framework agnostic
- [ ] Views use compiled bindings (`x:DataType`)
- [ ] Code-behind is minimal
- [ ] Regions used in large ViewModels for navigation
- [ ] Code format follows PROMPT--FRAGMENT-CodeChanges.md
- [ ] Command names PascalCase (no underscores needed)
- [ ] Tested on Windows

### Releases

- [ ] Version map validated
- [ ] Source Link OK
- [ ] Seq dashboard queries updated
- [ ] Smoke tests pass on Windows

### Migration from WinForms

- [ ] Business logic extracted to services
- [ ] MVVM pattern applied
- [ ] Event handlers converted to commands
- [ ] Direct control access replaced with data binding
- [ ] Validation migrated to attributes/`INotifyDataErrorInfo`
- [ ] Dialogs use services
- [ ] Event handler underscores removed (e.g., `Button1_Click` → `SaveCommand`)
- [ ] Tested on Windows

---

## Additional Resources

- **Avalonia Docs:** https://docs.avaloniaui.net
- **CommunityToolkit.Mvvm:** https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/
- **Migration Guide:** See `WinFormsAvaloniaControlHost` for incremental migration
- **LogCtx Documentation:** See `LogCtx/.doc/`
- **Base Conventions:** See `GUIDE--CodingConvention-WinForms.md` for shared patterns

---

**Mantra: MVVM, testable, Windows-focused. Keep it clean and binding-driven.** 🚀
