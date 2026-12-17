Feature: Run Tests

  Rule: RunTests.SolutionDiscovery
    Run Tests looks for *.sln and *.slnx files in each selected folder, its repository root and every folder above them; it does not look into subfolders.

    Scenario Outline: Solution files are found by extension
      Given a project folder holding the files <files>
      When the solution files are discovered
      Then the discovered solutions inside the folder are <found>

      Examples:
        | files           | found           |
        | "A.sln"         | "A.sln"         |
        | "A.slnx"        | "A.slnx"        |
        | "A.sln,A.slnx"  | "A.sln,A.slnx"  |
        | "sub/A.sln"     | ""              |

    Scenario Outline: Folders above the selected one are searched
      Given a project folder with the files <files> and the selected folder <selected>
      When the solution files are discovered
      Then the discovered solutions inside the folder are <found>

      Examples:
        | files                                   | selected   | found           |
        | "outer/A.sln,outer/inner/x.txt"         | "outer/inner" | "outer/A.sln" |
        | "repo/.git/,repo/R.sln,repo/src/x.txt"  | "repo/src" | "repo/R.sln"    |

  Rule: RunTests.PickerWhenNotUnique
    With exactly one solution found, Run Tests uses it. With none or several, it asks for the file; cancelling runs nothing.

    Scenario: One hit runs without a picker and stores nothing
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the discovery finds "C:\r\a.sln"
      When Run Tests runs for the profile "p"
      Then the picker was not shown
      And the tests ran on "C:\r\a.sln"
      And the profile "p" has no remembered solution

    Scenario: Several hits start the picker at the first one
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the discovery finds "C:\r\a.sln,C:\r\b.sln"
      And the picker answers "C:\r\b.sln"
      When Run Tests runs for the profile "p"
      Then the picker started at "C:\r\a.sln"
      And the tests ran on "C:\r\b.sln"

    Scenario: No hit starts the picker in the first selected folder
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the discovery finds ""
      And the picker answers "C:\r\a.sln"
      When Run Tests runs for the profile "p"
      Then the picker started at "C:\r\x.sln"
      And the tests ran on "C:\r\a.sln"

    Scenario: A cancelled picker runs nothing and stores nothing
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the discovery finds "C:\r\a.sln,C:\r\b.sln"
      And the picker is cancelled
      When Run Tests runs for the profile "p"
      Then the picker was shown
      And no tests ran
      And the profile "p" has no remembered solution

  Rule: RunTests.RememberedSolution
    A solution picked in the dialog is stored in the profile and used without asking while the file exists.

    Scenario: A picked solution is stored in the profile
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the discovery finds "C:\r\a.sln,C:\r\b.sln"
      And the picker answers "C:\r\b.sln"
      When Run Tests runs for the profile "p"
      Then the profile "p" remembers "C:\r\b.sln"

    Scenario: A stored solution that exists runs without a picker
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the profile "p" remembers the solution "C:\r\b.sln"
      And the existing files are "C:\r\b.sln"
      And the discovery finds "C:\r\a.sln,C:\r\c.sln"
      When Run Tests runs for the profile "p"
      Then the picker was not shown
      And the tests ran on "C:\r\b.sln"

    Scenario: A stored solution that is deleted falls back to discovery
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the profile "p" remembers the solution "C:\r\b.sln"
      And the discovery finds "C:\r\a.sln"
      When Run Tests runs for the profile "p"
      Then the tests ran on "C:\r\a.sln"

    Scenario: A stored solution that is blank falls back to discovery
      Given the profiles:
        | name | root |
        | p    | C:\r |
      And the profile "p" remembers the solution " "
      And the discovery finds "C:\r\a.sln"
      When Run Tests runs for the profile "p"
      Then the tests ran on "C:\r\a.sln"

    Scenario: A profile switch during the pick does not move the stored solution
      Given the profiles:
        | name | root |
        | p    | C:\r |
        | q    | C:\q |
      And the discovery finds "C:\r\a.sln,C:\r\b.sln"
      And the picker first switches to the profile "q" and then answers "C:\r\b.sln"
      When Run Tests runs for the profile "p"
      Then the profile "p" remembers "C:\r\b.sln"
      And the profile "q" has no remembered solution
