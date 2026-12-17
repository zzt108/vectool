Feature: Presets

  Rule: Presets.SeedBuiltIns
    On start, each built-in preset is copied to the user's preset folder when no file of that name exists; existing files are never overwritten.

    Scenario: A missing preset is copied from the built-ins
      Given a built-in preset "dotnet" with version 1 and folders "obj,bin"
      And no user preset "dotnet"
      When the built-in presets are seeded
      Then the user preset "dotnet" has version 1 and folders "obj,bin"

    Scenario: A user-edited preset is not overwritten
      Given a built-in preset "dotnet" with version 1 and folders "obj,bin"
      And a user preset "dotnet" with version 1 and folders "mine"
      When the built-in presets are seeded
      Then the user preset "dotnet" has version 1 and folders "mine"

  Rule: Presets.OfferUpdate
    A built-in preset with a higher version than the user's file is offered as an update; updating backs up the user's file and replaces it.

    Scenario: A higher built-in version is offered and updating keeps a backup
      Given a built-in preset "dotnet" with version 2 and folders "obj,bin,x64"
      And a user preset "dotnet" with version 1 and folders "obj"
      Then the updates available are "dotnet"
      When the preset "dotnet" is updated
      Then the user preset "dotnet" has version 2 and folders "obj,bin,x64"
      And the backup of the user preset "dotnet" has folders "obj"

    Scenario: The same version is not offered
      Given a built-in preset "dotnet" with version 2 and folders "obj,bin,x64"
      And a user preset "dotnet" with version 2 and folders "obj"
      Then the updates available are ""

  Rule: Presets.DetectionSuggests
    Detection marks presets as suggested from marker files in a selected folder's root or one level below; it never changes the saved choice.

    Background:
      Given the presets with markers:
        | name    | markers                                             |
        | dotnet  | *.sln,*.csproj                                      |
        | kotlin  | build.gradle.kts,build.gradle,settings.gradle.kts   |
        | flutter | pubspec.yaml                                        |
        | node    | package.json                                        |
        | python  | pyproject.toml,requirements.txt                     |

    Scenario Outline: A marker file selects its preset
      Given a project folder with the file "<file>"
      When presets are detected for the project folder
      Then the suggested presets are "<suggested>"

      Examples:
        | file                | suggested |
        | App.csproj          | dotnet    |
        | src/App.csproj      | dotnet    |
        | a/b/App.csproj      |           |
        | build.gradle.kts    | kotlin    |
        | pubspec.yaml        | flutter   |
        | package.json        | node      |
        | pyproject.toml      | python    |
        | readme.md           |           |

    Scenario: Suggestions never change the saved choice
      Given a project folder with the file "App.csproj"
      And the saved presets of the profile are "node"
      When presets are detected for the project folder
      Then the suggested presets are "dotnet"
      And the saved presets of the profile are "node"
