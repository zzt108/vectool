Feature: Startup

  Rule: Startup.SingleInstance
    Only one Studio instance runs per user: a second start brings the running one to the front and does not start; if the lock itself fails, the app starts anyway.

    Scenario: The first instance starts normally
      Given no other Studio instance runs
      When Studio starts
      Then the app starts and no window is activated

    Scenario: A second start hands over to the running instance
      Given another Studio instance runs
      When Studio starts
      Then the running window is activated and the app does not start

    Scenario: A failing lock does not keep the app from starting
      Given the instance lock fails with an error
      When Studio starts
      Then the app starts
