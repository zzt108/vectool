Feature: RepomixExclusions

  Rule: RepomixExclusions.FromEffective
    Repomix receives the effective lists as ignore globs; patterns it cannot express are skipped with a log line.

    Scenario Outline: A pattern becomes a glob or is skipped
      Given the Repomix excluded <kind> is "<pattern>"
      When the Repomix ignore globs are built
      Then the Repomix globs are "<globs>"
      And the Repomix skipped entries are "<skipped>"

      Examples:
        | kind   | pattern | globs      | skipped |
        | folder | obj     | **/obj/**  |         |
        | file   | *.log   | **/*.log   |         |
        | file   | *.      |            | *.      |
        | folder | a,b     |            | a,b     |
        | folder | a"b     |            | a"b     |
        | folder |         |            |         |

  Rule: RepomixExclusions.FromVtIgnore
    Simple .vtignore lines are passed to Repomix; negations and lines it cannot express are skipped with a log line.

    Scenario Outline: A line becomes globs or is skipped
      Given the .vtignore contains:
        """
        <line>
        """
      When the Repomix ignore globs are built
      Then the Repomix globs are "<globs>"
      And the Repomix skipped entries are "<skipped>"

      Examples:
        | line     | globs                  | skipped       |
        | docs/    | **/docs/**             |               |
        | /build   | build,build/**         |               |
        | secrets  | **/secrets,**/secrets/** |             |
        | *.tmp    | **/*.tmp               |               |
        | !keep.md |                        | !keep.md      |
        | /        |                        | empty pattern |

    Scenario: Comments and blank lines are ignored silently
      Given the .vtignore contains:
        """
        # a comment

        """
      When the Repomix ignore globs are built
      Then the Repomix globs are ""
      And the Repomix skipped entries are ""

    Scenario: A .vtignore file in the target folder is read
      When Repomix reads a target folder whose .vtignore contains "docs/|*.tmp" with excluded folder "obj"
      Then the Repomix file-based globs are "**/obj/**,**/docs/**,**/*.tmp"

  Rule: RepomixExclusions.HandoffUsesEffective
    LLM Handoff Pack and Project Overview pass the profile's effective exclusions to Repomix.

    Scenario: The handoff pack receives the preset folders
      Given a user preset "dotnet" with version 1 and folders "obj,bin"
      And the profiles:
        | name | presets | folders |
        | P    | dotnet |  |
      When the handoff pack is built with the effective exclusions
      Then the Repomix run was given exclusions that become the ignore globs "**/obj/**,**/bin/**"

    Scenario: The project overview receives the extra folders
      Given the profiles:
        | name | presets | folders |
        | P    |  | old-docs |
      When the project overview is built with the effective exclusions
      Then the Repomix run was given exclusions that become the ignore globs "**/old-docs/**"
