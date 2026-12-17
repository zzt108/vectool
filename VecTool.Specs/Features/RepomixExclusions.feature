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
        | file   | .gitignore |         |         |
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

  Rule: RepomixExclusions.IncludeGlobs
    Repomix gets the include list as --include globs; patterns that Repomix cannot express are skipped with a warning.

    Scenario Outline: An include pattern becomes a glob or is skipped
      Given the profile include patterns are "<patterns>"
      When the Repomix include globs are built
      Then the Repomix include globs are "<globs>"
      And the Repomix include warning lists <skipped> skipped patterns

      Examples:
        | patterns   | globs               | skipped |
        |            |                     | 0       |
        | *.cs       | **/*.cs             | 0       |
        | *.cs\|README.md | **/*.cs,**/README.md | 0       |
        | *.         |                     | 1       |
        | a,b        |                     | 1       |
        | a"b        |                     | 1       |
        | *.cs\|*.    | **/*.cs             | 1       |
        | readme.md  | **/readme.md        | 0       |

    Scenario Outline: The warning names the skipped patterns
      Given the profile include patterns are "<patterns>"
      When the Repomix include globs are built
      Then the Repomix include warning says <warning>

      Examples:
        | patterns | warning |
        | *.cs     | (null)  |
        | *.cs\|*. | "Include list not fully applied to Repomix:[NL]*.: pattern ending in '.' cannot be expressed as a glob" |
        | *.       | "Include list not fully applied to Repomix:[NL]*.: pattern ending in '.' cannot be expressed as a glob[NL][NL]No pattern could be applied: Repomix exports every file that is not ignored." |

    Scenario: An include list becomes the --include argument
      Given the profile include patterns are "*.cs|README.md"
      When the Repomix include globs are built
      Then the Repomix arguments contain "--include "**/*.cs,**/README.md""

    Scenario: No usable pattern leaves out --include
      Given the profile include patterns are "*."
      When the Repomix include globs are built
      Then the Repomix arguments have no --include

  Rule: RepomixExclusions.HandoffIgnoresIncludeFilter
    The LLM Handoff Pack uses only its own include list; Project Overview uses the profile's include list.

    Scenario: The handoff pack does not get the profile include list
      Given the profiles:
        | name | include |
        | P    | *.cs |
      When the handoff pack is built with the effective exclusions
      Then the include globs for the handoff options are ""

    Scenario: The project overview gets the profile include list
      Given the profiles:
        | name | include |
        | P    | *.cs |
      When the project overview is built with the effective exclusions
      Then the include globs for the overview options are "**/*.cs"
