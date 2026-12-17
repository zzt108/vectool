# Rules overview

Generated from the feature files. Do not edit by hand: run the tests with UPDATE_RULES_OVERVIEW=1 to regenerate.

✅ 28 · ◐ 1 · ❌ 0 · ⛔ 0 · 🐞 0

## ExclusionSettings

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| ExclusionSettings.EditsSelectedProfile | The Settings tab edits the profile selected in the folder panel; Save stores presets, extras and the include list through the profile store, and a failed save keeps the previous values. | ✅ | 4 | 4 |  | ExclusionSettings.feature |
| ExclusionSettings.UnsavedChanges | Unsaved edits can be reverted; switching profile with unsaved edits asks whether to save them to the previous profile. | ✅ | 3 | 3 |  | ExclusionSettings.feature |
| ExclusionSettings.EffectivePreview | The preview lists every effective entry with its source (global, preset name, profile). | ✅ | 2 | 2 |  | ExclusionSettings.feature |
| ExclusionSettings.PreviewFilter | The preview can be narrowed by a filter text that must appear in a row's pattern, kind or source (ignoring case); the summary says how many of all entries are shown. | ✅ | 3 | 3 |  | ExclusionSettings.feature |
| ExclusionSettings.OpenVtIgnore | For a selected folder, the tab opens its .vtignore; a missing file is created only after confirmation. | ✅ | 3 | 3 |  | ExclusionSettings.feature |
| ExclusionSettings.UpdatePreset | The Update button replaces the user's copy of a preset with the built-in one (the old copy is kept as a backup) and clears the "update available" badge; if the update fails, an error message is shown and the badge stays. | ✅ | 2 | 2 |  | ExclusionSettings.feature |
| ExclusionSettings.TestSolution | The Settings tab shows the profile's stored test solution and can clear it at once. | ✅ | 4 | 4 |  | ExclusionSettings.feature |

## Exclusions

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Exclusions.EffectiveIsUnion | The effective exclusion lists are the union of the global list, the profile's presets and the profile's extras, trimmed and de-duplicated case-insensitively. | ✅ | 4 | 4 |  | Exclusions.feature |
| Exclusions.BrokenPresetWarns | A preset that is missing or unreadable is skipped and reported as a warning; the rest still applies. | ✅ | 4 | 4 |  | Exclusions.feature |
| Exclusions.IncludeFilter | A profile's include list limits the export to files whose name matches one of its patterns; an empty list includes every file. Exclusions win over the include list. | ✅ | 1 | 11 |  | Exclusions.feature |
| Exclusions.AllConsumersUseEffective | Every export and the watched-folder scan use the effective lists, never the raw profile lists. | ✅ | 3 | 10 |  | Exclusions.feature |

## Meta

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Meta.FeatureStructure | Every feature file parses, and every scenario is inside a `Rule:`. | ✅ | 3 | 3 |  | Meta.feature |
| Meta.FeatureRuleIds | Every `Rule:` in the feature files is titled with an ID `<Area>.<RuleName>`, unique across all feature files. | ✅ | 3 | 3 |  | Meta.feature |
| Meta.RuleStatusDerived | A rule with scenarios is ✅, one without is ❌; `@partial` makes it ◐ and requires at least one scenario and a `Gaps:` line; `@deprecated` makes it ⛔ and allows no scenarios; `@defect` adds 🐞. | ✅ | 9 | 9 |  | Meta.feature |
| Meta.SingleCatalog | No rule ID is both in `.doc/rules.md` and in a feature file. | ✅ | 3 | 3 |  | Meta.feature |
| Meta.OverviewCurrent | `.doc/rules-overview.md` equals the overview rendered from the feature files (line endings ignored); `UPDATE_RULES_OVERVIEW=1` rewrites it. | ◐ | 3 | 3 | the UPDATE_RULES_OVERVIEW rewrite, the stale or missing file message and the line-ending normalisation are checked by hand only. | Meta.feature |

## Presets

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Presets.SeedBuiltIns | On start, each built-in preset is copied to the user's preset folder when no file of that name exists; existing files are never overwritten. | ✅ | 2 | 2 |  | Presets.feature |
| Presets.OfferUpdate | A built-in preset with a higher version than the user's file is offered as an update; updating backs up the user's file and replaces it. | ✅ | 2 | 2 |  | Presets.feature |
| Presets.DetectionSuggests | Detection marks presets as suggested from marker files in a selected folder's root or one level below; it never changes the saved choice. | ✅ | 2 | 9 |  | Presets.feature |

## ProfileMigration

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| ProfileMigration.StripGlobalEntries | On first load of an unmigrated profile file, entries equal to a global entry are removed from each profile's lists, the original file is backed up, and the file is marked migrated. | ✅ | 9 | 9 |  | ProfileMigration.feature |

## RepomixExclusions

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| RepomixExclusions.FromEffective | Repomix receives the effective lists as ignore globs; patterns it cannot express are skipped with a log line. | ✅ | 1 | 6 |  | RepomixExclusions.feature |
| RepomixExclusions.FromVtIgnore | Simple .vtignore lines are passed to Repomix; negations and lines it cannot express are skipped with a log line. | ✅ | 3 | 8 |  | RepomixExclusions.feature |
| RepomixExclusions.HandoffUsesEffective | LLM Handoff Pack and Project Overview pass the profile's effective exclusions to Repomix. | ✅ | 2 | 2 |  | RepomixExclusions.feature |
| RepomixExclusions.IncludeGlobs | Repomix gets the include list as --include globs; patterns that Repomix cannot express are skipped with a warning. | ✅ | 4 | 13 |  | RepomixExclusions.feature |
| RepomixExclusions.HandoffIgnoresIncludeFilter | The LLM Handoff Pack uses only its own include list; Project Overview uses the profile's include list. | ✅ | 2 | 2 |  | RepomixExclusions.feature |

## RunTests

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| RunTests.SolutionDiscovery | Run Tests looks for *.sln and *.slnx files in each selected folder, its repository root and every folder above them; it does not look into subfolders. | ✅ | 2 | 6 |  | RunTests.feature |
| RunTests.PickerWhenNotUnique | With exactly one solution found, Run Tests uses it. With none or several, it asks for the file; cancelling runs nothing. | ✅ | 4 | 4 |  | RunTests.feature |
| RunTests.RememberedSolution | A solution picked in the dialog is stored in the profile and used without asking while the file exists. | ✅ | 5 | 5 |  | RunTests.feature |

## Startup

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Startup.SingleInstance | Only one Studio instance runs per user: a second start brings the running one to the front and does not start; if the lock itself fails, the app starts anyway. | ✅ | 3 | 3 |  | Startup.feature |
