Feature: Exclusions

  Rule: Exclusions.EffectiveIsUnion
    The effective exclusion lists are the union of the global list, the profile's presets and the profile's extras, trimmed and de-duplicated case-insensitively.

    Scenario: Global, preset and extras are united
      Given the global exclusions are folders ".git" and files ""
      And a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | files | folders |
        | P    | dotnet |  | old-docs |
      When the effective exclusions are resolved
      Then the effective folders are ".git,obj,bin,old-docs"

    Scenario: A duplicate that differs only in case keeps the first source
      Given the global exclusions are folders "" and files ""
      And a user preset "dotnet" with version 1 and folders "obj"
      And the profiles:
        | name | presets | files | folders |
        | P    | dotnet |  | OBJ |
      When the effective exclusions are resolved
      Then the effective folders are "obj"
      And the folder "obj" comes from "preset:dotnet"

    Scenario: No presets and no extras give the global list only
      Given the global exclusions are folders ".git" and files "*.log"
      And the profiles:
        | name | presets | files | folders |
        | P    |  |  |  |
      When the effective exclusions are resolved
      Then the effective folders are ".git"
      And the effective files are "*.log"

    Scenario: Entries are trimmed
      Given the global exclusions are folders "" and files ""
      And the profiles:
        | name | presets | files | folders |
        | P    |  |  | " tmp " |
      When the effective exclusions are resolved
      Then the effective folders are "tmp"

  Rule: Exclusions.BrokenPresetWarns
    A preset that is missing or unreadable is skipped and reported as a warning; the rest still applies.

    Scenario: A preset without a file is skipped with a warning
      Given the global exclusions are folders ".git" and files ""
      And the profiles:
        | name | presets | files | folders |
        | P    | kotlin |  | old-docs |
      When the effective exclusions are resolved
      Then the effective folders are ".git,old-docs"
      And the warnings are "Preset 'kotlin' not found."

    Scenario: A preset with invalid JSON is skipped and the warning names the file
      Given the global exclusions are folders ".git" and files ""
      And a user preset file "bad" containing "{ not json"
      And the profiles:
        | name | presets | files | folders |
        | P    | bad |  | old-docs |
      When the effective exclusions are resolved
      Then the effective folders are ".git,old-docs"
      And a warning mentions "bad.json"

    Scenario: An export with a missing preset shows the warning in the status line
      Given the profiles:
        | name | presets | root  | watched |
        | p    | kotlin | C:\r | C:\w    |
      When the action "Convert to Markdown" is run for the profile "p"
      Then the status line says "Exclusion warnings: Preset 'kotlin' not found."

    Scenario: The Settings tab shows the warning and keeps the missing preset listed so it can be unticked
      Given the global exclusions are folders ".git" and files ""
      And the profiles:
        | name | presets | files | folders  |
        | A    | kotlin  |       | old-docs |
      When the Settings tab is opened on the profile "A"
      Then the Settings tab shows the warning "Preset 'kotlin' not found."
      And the Settings tab lists the preset "kotlin" as checked

  Rule: Exclusions.IncludeFilter
    A profile's include list limits the export to files whose name matches one of its patterns; an empty list includes every file. Exclusions win over the include list.

    Scenario Outline: The include list decides which file names are exported
      Given the include patterns are <include> and the exclude patterns are <exclude>
      Then the file "<file>" is <verdict>

      Examples:
        | include                | exclude   | file       | verdict          |
        | ""                     | ""        | a.cs       | exported         |
        | ""                     | ""        | readme.md  | exported         |
        | "*.cs"                 | ""        | a.cs       | exported         |
        | "*.cs"                 | ""        | readme.md  | not exported     |
        | "*.cs,README.md"       | ""        | readme.md  | exported         |
        | "*.cs"                 | "*.g.cs"  | x.g.cs     | not exported     |
        | "*.cs"                 | "*.g.cs"  | x.cs       | exported         |
        | "*."                   | ""        | Makefile   | exported         |
        | "*."                   | ""        | a.cs       | not exported     |
        | " "                    | ""        | a.cs       | exported         |
        | " *.cs "               | ""        | a.cs       | exported         |

  Rule: Exclusions.AllConsumersUseEffective
    Every export and the watched-folder scan use the effective lists, never the raw profile lists.

    Scenario Outline: Every action receives the preset folders
      Given a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | root  | watched |
        | p    | dotnet | C:\r | C:\w    |
      When the action "<action>" is run for the profile "p"
      Then the export received the excluded folders "obj,bin"

      Examples:
        | action              |
        | Convert to Markdown |
        | Git changes         |
        | File size           |
        | Tests               |
        | Repomix             |
        | Repomix Lean        |
        | Handoff             |
        | Overview            |

    Scenario: The include list limits the real Markdown export and file size summary
      Given a temp folder with the files "a.cs,b.md,c.txt"
      And the profile includes only "*.cs"
      When Convert to Markdown and File size run over the temp folder
      Then the Markdown export contains only the files "a.cs"
      And the file size summary counts only the extension ".cs"

    Scenario: The watched-folder scan skips the preset folders
      Given a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | root  | watched |
        | p    | dotnet | C:\r | C:\w    |
      When the watched folders are scanned
      Then the scan was told to skip the folders ".git,bin,node_modules,obj"
