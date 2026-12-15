# PROMPT-1-0-FRAGMENT-CodeChanges.md
## Unified Code Change Representation Format

**Version:** 1.0  
**Date:** 2025-12-13  
**Status:** ACTIVE  
**Source:** SPACE-1.0-YI.md evolution  

---

## Core Rules

### File Version Markers

**Full Files:**
✅ FULL FILE VERSION [FileName.cs]
```markdown

\`\`\`csharp
// Complete file content
\`\`\`
```

**Partial Snippets:**
```csharp
#error "⚠️ PARTIAL CODE SNIPPET [FileName.cs]"

// Context lines before change
public void MethodName()
{
    // Changed code here
}
// Context lines after change
```

### Change Type Markers (Emojis)

- ✅ **NEW** - Newly added code/file
- ❌ **REMOVE** - Code to be deleted
- 🔄 **MODIFY** - Changed/updated code

**Usage in code:**
```csharp
public class MyClass
{
    // ✅ NEW - Add this method
    public void NewMethod() { }

    // ❌ REMOVE - Delete this line
    // private int oldField;

    // 🔄 MODIFY - Change this method
    public void ExistingMethod() 
    {
        // Updated implementation
    }
}
```

---

**Rules:**
- Full files: `// ✅ FULL FILE VERSION` (use outside of fenced code)
- Partial: `#error "⚠️ PARTIAL CODE SNIPPET"` (use inside of fenced code)
- Emoji markers: ✅ NEW, ❌ REMOVE, 🔄 MODIFY

## Response Structure

### 1. Challenge Analysis
**Format:** 2-3 sentences explaining the problem and approach.

**Example:**
```markdown
## Challenge Analysis

The current implementation mixes business logic with UI code, making testing difficult. 
We need to extract the validation logic into a separate service and inject it via DI. 
This change affects 3 files: MainPage.xaml.cs, ValidationService.cs (new), and tests.
```

### 2. Change Summary Table

```markdown
## Change Summary

| # | File | Method | Type | Why |
|---|------|--------|------|-----|
| 1 | MainPage.xaml.cs | OnSaveClicked | 🔄 MODIFY | Extract validation to service |
| 2 | ValidationService.cs | ValidateOrder | ✅ NEW | Separate business logic |
| 3 | MainPageTests.cs | TestValidation | 🔄 MODIFY | Use mocked service |
```

### 3. Individual Changes

**Format:** 5-10 lines of context + "Search for:" anchor

**Example:**
```markdown
### Change 1: Extract Validation Logic

**File:** MainPage.xaml.cs  
**Method:** OnSaveClicked  
**Type:** 🔄 MODIFY  

Search for:
\`\`\`csharp
private void OnSaveClicked(object sender, EventArgs e)
\`\`\`

**Before:**
\`\`\`csharp
private void OnSaveClicked(object sender, EventArgs e)
{
    if (string.IsNullOrEmpty(NameEntry.Text)) // ❌ REMOVE
    {
        DisplayAlert("Error", "Name required", "OK");
        return;
    }
    SaveOrder();
}
\`\`\`

**After:**
\`\`\`csharp
private void OnSaveClicked(object sender, EventArgs e)
{
    // ✅ NEW - Use injected validation service
    var validationResult = _validationService.ValidateOrder(NameEntry.Text);
    if (!validationResult.IsValid)
    {
        DisplayAlert("Error", validationResult.Message, "OK");
        return;
    }
    SaveOrder();
}
\`\`\`
```

---

## Response End Section

**Always conclude with:**

```markdown
---

### 📄 Full File Versions and Artifacts available

**Modified files and Artifacts:**
1. MainPage.xaml.cs [Class: MainPage]
2. ValidationService.cs [Class: ValidationService] ✅ NEW
3. MainPageTests.cs [Class: MainPageTests]

**Reply with:**
- **number(s)** - e.g., "1,3" for specific files
- **"all"** - for complete versions of all files
- **"list"** - for numbered Modified files list
- **"git"** - for a git commit message of the changes

**Phase completion:**
When Phase Major.FeatId.PhaseId Step x implementation is complete, use:
\`\`\`
complete Major.FeatId.PhaseId Step x
\`\`\`
```

---

## Multi-Change Strategy

**Show changes incrementally:**
1. Start with change summary table
2. Show individual changes with context
3. User requests full files when ready to apply
4. Avoid dumping full files upfront (token efficiency)

**For large changes:**
- Group related changes together
- Use clear section headers
- Provide navigation with "Search for:" patterns

---

## Examples

### Example 1: New File

```markdown
### ✅ NEW - ValidationService.cs

**What:** Extract validation logic into separate service  
**Why:** Improve testability and separation of concerns

✅ FULL FILE VERSION [ValidationService.cs]

\`\`\`csharp
using System;

namespace MyApp.Services
{
    public class ValidationService
    {
        public ValidationResult ValidateOrder(string name)
        {
            if (string.IsNullOrEmpty(name))
                return ValidationResult.Failure("Name required");

            return ValidationResult.Success();
        }
    }

    public class ValidationResult
    {
        public bool IsValid { get; init; }
        public string Message { get; init; }

        public static ValidationResult Success() => 
            new() { IsValid = true };

        public static ValidationResult Failure(string message) => 
            new() { IsValid = false, Message = message };
    }
}
\`\`\`
```

### Example 2: Modify Existing

```markdown
### 🔄 MODIFY - MainPage.xaml.cs

**What:** Inject ValidationService via constructor  
**Why:** Enable dependency injection and testing

Search for:
\`\`\`csharp
public MainPage()
\`\`\`

**Changes:**

\`\`\`csharp
#error "⚠️ PARTIAL CODE SNIPPET [MainPage.xaml.cs]"

public partial class MainPage : ContentPage
{
    // ✅ NEW - Add field
    private readonly ValidationService _validationService;

    // 🔄 MODIFY - Add parameter
    public MainPage(ValidationService validationService)
    {
        InitializeComponent();
        _validationService = validationService; // ✅ NEW
    }
}
\`\`\`
```

### Example 3: Remove Code

```markdown
### ❌ REMOVE - Obsolete method

**What:** Remove unused helper method  
**Why:** No longer needed after refactoring

Search for:
\`\`\`csharp
private bool ValidateInput(string input)
\`\`\`

**Action:** Delete entire method (lines 45-52)

\`\`\`csharp
// ❌ REMOVE - This entire method
// private bool ValidateInput(string input)
// {
//     return !string.IsNullOrEmpty(input);
// }
```

---

## Best Practices

### DO ✅
- Label all files with `✅ FULL FILE VERSION [filename]` or partial marker
- Use emoji markers consistently
- Provide "Search for:" anchors for easy navigation
- Show before/after for modifications
- Number all files in final list
- Be clear about current vs new code

### DON'T ❌
- Mix full and partial without clear markers
- Show full files upfront for minor changes
- Use inconsistent emoji markers
- Omit context lines in partial snippets
- Forget the "Reply with number(s)" end section

---

## Usage in Prompts

**Reference this fragment:**
```markdown
## Code Modification Format
> See: **PROMPT--FRAGMENT-CodeChanges.md**

### Project-Specific Notes
[Any project-specific formatting preferences]
```

---

## Variations by Context

### For Plans
- Use change summary tables extensively
- Group changes by phase/step
- Include risk/confidence ratings

### For Bug Fixes
- Focus on before/after comparisons
- Show test cases that verify the fix
- Include git commit message

### For Refactoring
- Show architectural impact
- Highlight interface changes
- Document breaking changes

---

**Version History:**
- 1.0 (2025-12-13) - Initial unified fragment based on SPACE-1.0-YI.md evolution
