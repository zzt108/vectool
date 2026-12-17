Feature: ProfileMigration

  Rule: ProfileMigration.StripGlobalEntries
    On first load of an unmigrated profile file, entries equal to a global entry are removed from each profile's lists, the original file is backed up, and the file is marked migrated.

    Scenario: Global entries are removed, other entries stay as extras
      Given the global exclusions are folders "obj,bin" and files ""
      And the profiles:
        | name | schema | folders | files |
        | P    | 1 | obj,Bin,docs |  |
      When the profiles are migrated
      Then the profile "P" has folders "docs" and schema version 2
      And the migration reports a change

    Scenario: A profile that is already migrated is left alone
      Given the global exclusions are folders "obj" and files ""
      And the profiles:
        | name | schema | folders | files |
        | P    | 2 | obj |  |
      When the profiles are migrated
      Then the profile "P" has folders "obj" and schema version 2
      And the migration reports no change

    Scenario: A profile without a schema version in its JSON is treated as version 1
      Given the global exclusions are folders "obj" and files ""
      And the profile file contains:
        """
        { "P": { "ExcludedFolders": ["obj", "docs"] } }
        """
      When the profiles are migrated
      Then the profile "P" has folders "docs" and schema version 2

    Scenario: A snapshot entry the global list does not have is kept as an extra
      Given the global exclusions are folders "" and files "*.log"
      And the profiles:
        | name | schema | folders | files |
        | P    | 1 |  | *.,*.log |
      When the profiles are migrated
      Then the profile "P" has files "*." and schema version 2

    Scenario: A profile whose snapshot lacked a global entry gets it through the effective list
      Given the global exclusions are folders "" and files "*.log"
      And the profiles:
        | name | schema | folders | files |
        | P    | 1 |  | *.cs |
      When the profiles are migrated
      Then the effective files of the profile "P" are "*.log,*.cs"

    Scenario: A migrating load backs up the original file and saves the migrated one
      Given the global exclusions are folders "obj" and files ""
      And the profile file on disk contains:
        """
        { "P": { "ExcludedFolders": ["obj", "docs"], "SchemaVersion": 1 } }
        """
      When the profile file is loaded from disk
      Then a backup of the profile file exists with the original content
      And the profile file on disk holds the profile "P" with folders "docs" and schema version 2

    Scenario: A file that is already migrated gets no backup
      Given the global exclusions are folders "obj" and files ""
      And the profile file on disk contains:
        """
        { "P": { "ExcludedFolders": ["docs"], "SchemaVersion": 2 } }
        """
      When the profile file is loaded from disk
      Then no backup of the profile file exists

    Scenario: A file that cannot be parsed is backed up before the first save
      Given the global exclusions are folders "obj" and files ""
      And the profile file on disk contains:
        """
        { not json
        """
      When the profile file is loaded from disk
      And a profile "New" is saved
      Then a backup of the profile file exists with the original content

    Scenario: A failing save keeps the migrated profiles in memory
      Given the global exclusions are folders "obj" and files ""
      And the profile file on disk contains:
        """
        { "P": { "ExcludedFolders": ["obj", "docs"], "SchemaVersion": 1 } }
        """
      And the profile file on disk is read-only
      When the profile file is loaded from disk
      Then the loaded profile "P" has folders "docs"
      And the profile file on disk holds the profile "P" with folders "obj,docs" and schema version 1
