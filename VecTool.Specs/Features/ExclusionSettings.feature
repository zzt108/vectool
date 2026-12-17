Feature: ExclusionSettings

  Rule: ExclusionSettings.EditsSelectedProfile
    The Settings tab edits the profile selected in the folder panel; Save stores presets, extras and the include list through the profile store, and a failed save keeps the previous values.

    Scenario: Selecting a profile shows its presets and extras
      Given a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | files | folders  |
        | A    | dotnet  |       | old-docs |
        | B    |         |       |          |
      When the Settings tab is opened on the profile "A"
      Then the checked presets are "dotnet"
      And the extra folders are "old-docs"

    Scenario: Save stores the new values through the profile store
      Given a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | files | folders |
        | A    |         |       |         |
      And the Settings tab is opened on the profile "A"
      When the user ticks the preset "dotnet"
      And the user types the extra folders "old-docs"
      And the user saves
      Then the profile store was saved 1 time
      And the stored profile "A" has presets "dotnet", files "" and folders "old-docs"

    Scenario: A failed save keeps the previous values and shows an error
      Given the profiles:
        | name | presets | files | folders |
        | A    |         |       | keep    |
      And the Settings tab is opened on the profile "A"
      And saving the profiles fails
      When the user types the extra folders "other"
      And the user saves
      Then an error message is shown mentioning "disk full"
      And the stored profile "A" has presets "", files "" and folders "keep"

    Scenario: The include list is trimmed on Save and Revert restores it
      Given the profiles:
        | name | presets | files | folders | include |
        | A    |         |       |         | *.md    |
      And the Settings tab is opened on the profile "A"
      When the user types the include text:
        """
        *.cs

         *.md 
        """
      Then the Settings tab has unsaved changes
      When the user saves
      Then the stored profile "A" has included files "*.cs,*.md"
      When the user types the include text:
        """
        *.txt
        """
      And the user reverts
      Then the include text is "*.cs,*.md"
      And the Settings tab has no unsaved changes

  Rule: ExclusionSettings.UnsavedChanges
    Unsaved edits can be reverted; switching profile with unsaved edits asks whether to save them to the previous profile.

    Scenario: Revert brings the saved values back
      Given the profiles:
        | name | presets | files | folders  |
        | A    |         |       | old-docs |
      And the Settings tab is opened on the profile "A"
      When the user types the extra folders "tmp"
      And the user reverts
      Then the extra folders are "old-docs"
      And the Settings tab has no unsaved changes

    Scenario: Switching profile and answering Yes saves to the previous profile
      Given the profiles:
        | name | presets | files | folders |
        | A    |         |       | keep    |
        | B    |         |       | other   |
      And the Settings tab is opened on the profile "A"
      And the user answers "Yes" to the question
      When the user types the extra folders "tmp"
      And the user selects the profile "B"
      Then the user was asked "Save changes to 'A'?"
      And the stored profile "A" has presets "", files "" and folders "tmp"
      And the Settings tab shows the profile "B"
      And the extra folders are "other"

    Scenario: Switching profile and answering No discards the edits
      Given the profiles:
        | name | presets | files | folders |
        | A    |         |       | keep    |
        | B    |         |       | other   |
      And the Settings tab is opened on the profile "A"
      And the user answers "No" to the question
      When the user types the extra folders "tmp"
      And the user selects the profile "B"
      Then the user was asked "Save changes to 'A'?"
      And the stored profile "A" has presets "", files "" and folders "keep"
      And the Settings tab shows the profile "B"

  Rule: ExclusionSettings.EffectivePreview
    The preview lists every effective entry with its source (global, preset name, profile).

    Scenario: Every entry shows where it comes from
      Given the global exclusions are folders ".git" and files ""
      And a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | files | folders  |
        | A    | dotnet  |       | old-docs |
      When the Settings tab is opened on the profile "A"
      Then the preview lists the folder "obj" from "preset: dotnet"
      And the preview lists the folder ".git" from "global"
      And the preview lists the folder "old-docs" from "profile"

    Scenario: An extra already covered by a preset is marked and dropped on save
      Given a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | files | folders |
        | A    |         |       |         |
      And the Settings tab is opened on the profile "A"
      When the user ticks the preset "dotnet"
      And the user types the extra folders "obj,old-docs"
      Then the preview marks the folder "obj" as "already in preset: dotnet"
      When the user saves
      Then the stored profile "A" has presets "dotnet", files "" and folders "old-docs"

  Rule: ExclusionSettings.PreviewFilter
    The preview can be narrowed by a filter text that must appear in a row's pattern, kind or source (ignoring case); the summary says how many of all entries are shown.

    Scenario: A filter on the source keeps only matching rows
      Given the global exclusions are folders ".git" and files ""
      And a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | files | folders  |
        | A    | dotnet  |       | old-docs |
      And the Settings tab is opened on the profile "A"
      When the user filters the preview by "PRESET"
      Then the preview shows "obj,bin"
      And the preview summary is "2 of 4 entries"

    Scenario: A filter on the pattern ignores case
      Given the global exclusions are folders ".git" and files ""
      And the profiles:
        | name | presets | files | folders  |
        | A    |         |       | old-docs |
      And the Settings tab is opened on the profile "A"
      When the user filters the preview by "DOCS"
      Then the preview shows "old-docs"

    Scenario: Clearing the filter shows every entry again
      Given the global exclusions are folders ".git" and files ""
      And the profiles:
        | name | presets | files | folders  |
        | A    |         |       | old-docs |
      And the Settings tab is opened on the profile "A"
      When the user filters the preview by "git"
      And the user filters the preview by ""
      Then the preview shows ".git,old-docs"
      And the preview summary is "2 entries"

  Rule: ExclusionSettings.OpenVtIgnore
    For a selected folder, the tab opens its .vtignore; a missing file is created only after confirmation.

    Scenario: An existing file is opened without a question
      Given the profiles:
        | name | presets | files | folders |
        | A    |         |       |         |
      And the Settings tab is opened on the profile "A"
      And the folder "C:\proj" has a .vtignore
      When the user opens the .vtignore of the folder "C:\proj"
      Then the .vtignore of "C:\proj" was opened
      And the user was not asked anything

    Scenario: A missing file is created after Yes and then opened
      Given the profiles:
        | name | presets | files | folders |
        | A    |         |       |         |
      And the Settings tab is opened on the profile "A"
      And the user answers "Yes" to the question
      When the user opens the .vtignore of the folder "C:\proj"
      Then the user was asked "Create .vtignore in C:\proj?"
      And the .vtignore of "C:\proj" was created
      And the .vtignore of "C:\proj" was opened

    Scenario: A missing file is left alone after No
      Given the profiles:
        | name | presets | files | folders |
        | A    |         |       |         |
      And the Settings tab is opened on the profile "A"
      And the user answers "No" to the question
      When the user opens the .vtignore of the folder "C:\proj"
      Then the .vtignore was not created
      And the .vtignore was not opened

  Rule: ExclusionSettings.UpdatePreset
    The Update button replaces the user's copy of a preset with the built-in one (the old copy is kept as a backup) and clears the "update available" badge; if the update fails, an error message is shown and the badge stays.

    Scenario: Update replaces the preset and clears the badge
      Given a built-in preset "dotnet" with version 2 and folders "obj,bin,out"
      And a user preset "dotnet" with version 1 and folders "obj"
      And the profiles:
        | name | presets | files | folders |
        | A    | dotnet  |       |         |
      And the Settings tab is opened on the profile "A"
      When the user clicks Update on the preset "dotnet"
      Then the preset "dotnet" shows no update badge
      And the backup of the user preset "dotnet" has folders "obj"
      And the user preset "dotnet" has version 2 and folders "obj,bin,out"

    Scenario: A failing update shows an error and keeps the badge
      Given a built-in preset "dotnet" with version 2 and folders "obj,bin,out"
      And a user preset "dotnet" with version 1 and folders "obj"
      And the user file of the preset "dotnet" is read-only
      And the profiles:
        | name | presets | files | folders |
        | A    | dotnet  |       |         |
      And the Settings tab is opened on the profile "A"
      When the user clicks Update on the preset "dotnet"
      Then an error message is shown mentioning "Could not update preset 'dotnet'"
      And the preset "dotnet" shows an update badge

  Rule: ExclusionSettings.TestSolution
    The Settings tab shows the profile's stored test solution and can clear it at once.

    Scenario: A stored test solution is shown
      Given the profiles:
        | name | solution  |
        | A    | C:\r\a.slnx |
      When the Settings tab is opened on the profile "A"
      Then the test solution row shows "C:\r\a.slnx"
      And Clear test solution is enabled

    Scenario: Without a stored test solution the row says none
      Given the profiles:
        | name | solution |
        | A    |          |
      When the Settings tab is opened on the profile "A"
      Then the test solution row shows "(none)"
      And Clear test solution is disabled

    Scenario: Clear forgets the solution at once and keeps pending edits pending
      Given the profiles:
        | name | folders | solution  |
        | A    |         | C:\r\a.slnx |
      And the Settings tab is opened on the profile "A"
      When the user types the extra folders "tmp"
      And the user clears the test solution
      Then the test solution row shows "(none)"
      And Clear test solution is disabled
      And the stored profile "A" has no test solution
      And the profile store was saved 1 time
      And the extra folders are "tmp"
      And the Settings tab has unsaved changes

    Scenario: A solution picked in Run Tests shows up without a profile switch
      Given the profiles:
        | name | solution |
        | A    |          |
      And the Settings tab is opened on the profile "A"
      When Run Tests stores the solution "C:\r\b.sln" for the profile "A"
      Then the test solution row shows "C:\r\b.sln"
