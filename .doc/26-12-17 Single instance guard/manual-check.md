# Manual check: single-instance guard

## What and why

Studio must run only once per Windows user. If you start it a second time, the first window should come to the front and the new one should quit quietly. No state file is written, so no test data is needed.

Setup: Studio is built (`dotnet build VecTool.sln`, green) and **not running**. Nothing from earlier runs is reused. Studio exe: `C:\Git\vectool\VecTool.Studio\bin\Debug\net10.0-windows\VecTool.Studio.exe`.

## Steps

1. Start Studio and wait for the window.
   ```powershell
   Start-Process C:\Git\vectool\VecTool.Studio\bin\Debug\net10.0-windows\VecTool.Studio.exe
   ```
   Expect: one Studio window. Otherwise stop and tell me.
2. Start it again with the same command. Do not touch the first window.
   ```powershell
   Start-Process C:\Git\vectool\VecTool.Studio\bin\Debug\net10.0-windows\VecTool.Studio.exe
   ```
   Expect: no second window appears; the first one comes forward (or its taskbar button flashes).
3. Count the processes.
   ```powershell
   (Get-Process VecTool.Studio).Count
   ```
   Expect: `1`.
4. Minimize the first window, then run the command from step 2 again.
   Expect: the first window is restored and in front; still `1` process.
5. Close Studio with its X button, then run the step 1 command.
   Expect: a normal start, one window.
6. Kill it hard, then start again (tests that a crash leaves no stale lock).
   ```powershell
   Stop-Process -Name VecTool.Studio -Force
   Start-Process C:\Git\vectool\VecTool.Studio\bin\Debug\net10.0-windows\VecTool.Studio.exe
   ```
   Expect: a normal start, one window.
7. Close Studio (X button).

Do not press anything inside Studio; no action is needed. If you see anything else: stop and tell me.

## Outcome

Run 2026-12-17, passed.

- Step 1: one window. Log: "MainWindow created" at 11:54:25.
- Steps 2-4: no second window; the first came forward and was restored from minimized (user); process count 1 (user). Log: no second "MainWindow created" while the first ran.
- Step 5 (clean close, then start): not run separately. The kill in step 6 is the stricter case.
- Step 6: after the hard kill, a normal start (log 11:55:55): no stale lock.
- Step 7: clean exit logged at 11:56:13; no Studio process left.
