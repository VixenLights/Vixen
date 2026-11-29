# Make Scheduler Stop Now safe after a failed launch in VIX-4039

This ExecPlan is a living document maintained according to `.agents/PLANS.md`. Update `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` as work proceeds.

## Purpose / Big Picture

An operator can stop a running show even if its configured startup command could not launch. Vixen reports the launch error, stops the show when the operator clicks **Stop Now**, and remains available to restart the show. A successfully launched command retains its existing wait and stop behavior.

The source ticket is [VIX-4039, Crash when the Stop button on the Scheduler is pressed after show is running](https://vixenlights.atlassian.net/browse/VIX-4039). The reporter mentions the Scheduler Stop button. The supplied stack identifies **Stop Now** specifically.

## Progress

- [x] (2026-11-29 15:58Z) Read the Jira report and supplied log excerpts, inspected `LaunchAction`, and mapped its callers in Gortex.
- [x] (2026-11-29 15:59Z) Reproduced the underlying Windows `Process` failure sequence with a nonexistent executable and verified the test project's dependencies in Rider.
- [x] (2026-11-29) Review and record the user-facing requirements, acceptance criteria, and test scenarios in Jira; user approved the wording, and the updated issue was read back successfully with the original attachment preserved.
- [x] (2026-11-29) Added LaunchAction regression tests in the dedicated `src/Vixen.Tests/Scheduler/` project and implemented process lifecycle ownership, asynchronous output capture, and send-once completion. Placed the LaunchAction tests in the existing `Vixen.Tests` project under the `Scheduler` folder. Validation after integrating the folder: the Release `Vixen_Tests` target succeeded and the focused `LaunchActionTests` filter passed 3/3. User reports the full build and all 1,227 existing tests passed.
- [x] (2026-11-29) Run Rider diagnostics and manual Scheduler/launch tester scenarios. User reports the Release build succeeded and all 1,227 tests passed. Missing startup executable was tested in Scheduler with wait enabled and disabled; the show started and stopped without crashing. A valid delayed command ran in Scheduler and the launch tester with the command window visible. The launch tester displayed a missing-command error, logged it, and closed normally. Rider diagnostics completed; warnings are recorded below.
- [x] (2026-11-29) Reconcile VIX-4039 with delivered behavior and post actual validation results. The accepted expected behavior/test plan remains accurate. Added public Jira comment 40649 with Release build, focused 3/3 tests, user-reported 1,227-test suite, and Scheduler/launch tester outcomes; read back and verified.

## Surprises & Discoveries

- The `Process` field is assigned before `Start()`. `Execute()` catches the startup exception, logs it, writes `ResultString`, and calls `Complete()` while retaining that object. `Stop()` later sees a non-null field and evaluates `HasExited`, which requires an associated operating-system process. The 17:00:15 startup failure and 17:02:14 Stop Now crash, and the 17:31:10 startup failure and 17:31:54 Stop Now crash, match that sequence. The intermediate 17:27:49 crash has the same stop stack.
- `Execute()` can call `Complete()` from both the failed-start branch and the no-wait branch. Its exit callback also reads through the mutable process field, and a waiting process killed by `Stop()` can take both the stop and exit completion paths. Verify the base event contract before changing completion and keep the fix specific to `LaunchAction`.
- Manual Scheduler validation reported on 2026-11-29: a test show with a nonexistent startup executable and repeating sequence started and stopped without crashing, with `Launch_WaitForExit` both unchecked and checked. The error log records the expected `System.ComponentModel.Win32Exception (2)` from `Process.Start()` for `C:\Users\jeffu\Downloads\ACNView_v3.1.0.exe`; this confirms the launch failure was logged while the show remained stoppable. The displayed stack appears twice in the pasted log excerpt.
- The launch failures show direct process creation for `D:\XMAS\2026\SHOW_2026\before.bat` with `C:\Program Files\Vixen Lights\Vixen` as the working directory. Error 2 does not establish that the script was missing. Windows documents running a batch file through the command interpreter with `/c`. Verify the saved path and independently reproduce the original invocation with an existing script before diagnosing batch support. [Microsoft CreateProcessW documentation](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-createprocessw)
- The 16:34:01 fatal log identifies a disposed `VixenApplication.VixenApplication` while a queued `ShowDialogAsync` tried to obtain its owner handle from `VixenApp_FormClosing`. The fatal logger also recorded a save in progress. The stack establishes the failed owner access but does not establish which close or disposal path invalidated the form. For a separate shutdown investigation, reproduce a close during an intentionally delayed save in a disposable profile and record `CloseReason`, close-handler entry and reentry, save completion, and owner disposal. Design around one UI-thread close operation, cancellation of reentrant closes while the save and progress UI are pending, and a single approved close after completion. Exercise the existing cancel and save-failure paths before choosing the shutdown implementation.
- The `LiveContext` warning says an effects-clear call reached a non-running context. The supplied warnings precede the first fatal exception and have no caller stack or matching transition. Use a separate trace across the caller and context state if they recur during a controlled repro.

## Decision Log

- Decision (2026-11-29, Codex). Scope VIX-4039 to the scheduler failure in the ticket title. Make a failed launch safe for every stop caller. Track the save dialog owner and any reproducible live-context ordering issue independently. The three fatal Stop Now stacks agree with the checked-out `LaunchAction` behavior. The shutdown stack identifies a different runtime path.
- Decision (2026-11-29, Codex). Keep process ownership and completion in `LaunchAction`. The existing `Shows.Action` command boundary already serves the scheduler and the launch tester. A caller-side catch would leave an invalid action and duplicate the fix across callers. This applies the repository .NET best-practices and design-pattern guidance on resource ownership and keeping a change at the class responsible for the behavior.
- Decision (2026-11-29, Codex). Preserve the configured filename, raw argument string, default working directory, `UseShellExecute = false`, output capture, command-window option, and direct-child termination policy. Automatic script wrapping changes command parsing and merits its own compatibility decision. Fix send-once completion in `LaunchAction`, reusing any applicable base behavior that the implementation verifies.

## Outcomes & Retrospective

Planning is complete. Jira was read and Rider confirmed that `Vixen.Tests` uses xUnit and has no direct `Shows` project dependency. The Windows process probe reproduced the two exception types using the installed PowerShell host's .NET 11 runtime. The supplied report independently establishes the failure in Vixen. Milestone 1 is closed: Jira VIX-4039 now records the approved expected behavior and test plan; the issue was read back successfully and its original logs attachment remains present. Milestone 2 is complete. The dedicated Scheduler test project was registered in `Vixen.sln`. Direct Release build `msbuild src/Vixen.Tests/Scheduler/Vixen.Scheduler.Tests.csproj -m -restore -t:Build -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m` succeeded; `dotnet test src/Vixen.Tests/Scheduler/Vixen.Scheduler.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64` passed 3/3. The user reports the full Release build and all 1,227 existing tests passed. Manual Scheduler validation with a missing startup executable passed for both wait settings. A valid delayed `cmd.exe` launch ran in the launch tester and Scheduler with the command window visible; start/end output appeared together after the delay. The launch tester displayed the expected missing-command message, logged the `Win32Exception (2)`, and closed normally. Rider file diagnostics found no errors, with warnings and style suggestions in changed code (including redundant `base`, private-field naming, test methods marked async without awaits, and closure/disposal suggestions); no unrelated cleanup was performed. The separate application shutdown scenario remains out of scope. Milestone 3: retained the accepted Jira description and added public validation comment 40649 to VIX-4039; the comment was read back and confirmed.

## Context and Orientation

Rider MCP is available for the solution at `C:\Dev\Vixen`. Open the symbols below with Go to Symbol, then use **Apply snippet from chat** for each method-sized replacement during implementation. Review each applied block and run `get_file_problems` for the C# files touched.

`src/Vixen.Modules/App/Shows/Actions/LaunchAction.cs` contains `LaunchAction.Execute()` and `LaunchAction.Stop()`. A `Process` is the .NET object that refers to a Windows process after a successful start. An action completion notifies the scheduler or launch tester that it may continue. A no-wait launch signals completion after starting and can still have a running process that needs to be stopped later.

`src/Vixen.Modules/App/Shows/Actions/Action.cs` declares the common action completion path. `src/Vixen.Modules/App/Shows/ShowItem.cs` creates actions, and `src/Vixen.Modules/App/Shows/Editors/LaunchTypeTester.cs` uses the same launch class for the editor's test dialog. `src/Vixen.Modules/App/SuperScheduler/StatusForm.cs` calls `ScheduleExecutor.Stop(false)` from `buttonStopNow_Click`. The stack proceeds through `src/Vixen.Modules/App/SuperScheduler/ScheduleExecutor.cs` and `src/Vixen.Modules/App/SuperScheduler/ScheduleItem.cs` into `LaunchAction.Stop()`. Those scheduler and tester files are integration points for inspection and validation.

The shutdown stack points to `src/Vixen.Application/VixenApplication.cs`, `VixenApp_FormClosing`, reported build line 381. It is a separate investigation. Runtime line numbers in the report are from the reporter's build.

## Plan of Work

### Milestone 1 — Record the behavior in Jira

In VIX-4039, preserve the original reproduction and attachment. Add a plain-language description of the expected Stop Now, failure reporting, and restart behavior, and include a brief test plan covering a missing command and a valid command under both wait settings. Keep the saved-profile path and implementation details in this plan. Perform the Jira update when authorized to edit the issue. Verify the updated description by reading the issue back.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and inspect `git diff` for any files touched. If this milestone includes repository edits, use the `commit-msg` skill to present a paste-ready `VIX-4039` commit message and wait for explicit confirmation before advancing.

### Milestone 2 — Fix launch and stop ownership

Read the uncompressed bodies of `LaunchAction.Execute` and `Stop`, the base action reset and completion methods, and the scheduler and tester consumers above before editing. Confirm how action instances are reused and when the scheduler subscribes and unsubscribes. Add the targeted regressions described below to `src/Vixen.Tests/LaunchActionTests.cs`. Add a direct project reference in `src/Vixen.Tests/Vixen.Tests.csproj` to `../Vixen.Modules/App/Shows/Shows.csproj`, following the existing reference metadata and output conventions. Use the failing tests to pin the `Execute` then repeated `Stop` behavior before fixing it.

Keep the existing `public override void Execute()` and `public override void Stop()` declarations in `LaunchAction.cs`. Update their XML documentation using the repository `csharp-docs` skill. Use private synchronization for start, stop, and process release. Create and configure the process locally and publish it to the shared active slot only after `Start()` succeeds. On an exception or a false return, release the local process, leave the active slot empty, set the result, log a single failure, and return after requesting completion. A stop overlapping startup must observe the start outcome before acting. A stop with no active process is a no-op.

Keep one completion decision per invocation. For a successful no-wait launch, complete promptly and retain the child in the active slot for stop and cleanup. For a successful wait launch, complete on natural exit or when a stop request successfully initiates termination, whichever wins. Use the same completion decision for a failed start. Publish the result before its completion callback when the result is available. Call the base completion and any external subscribers outside the lifecycle lock, since the scheduler may advance to another action from that callback. Match the exact process identity before clearing the active slot or publishing a late result. Reset completion state only for a new execution according to the caller lifetime verified at the start of this milestone.

Observe exit for the exact process passed to the monitor. Begin draining stdout and stderr after startup and await exit and the stream reads asynchronously. Retain the existing result policy of nonempty stdout first, then stderr. Give that monitor responsibility for disposing successful launches after output capture, including when a stop initiates exit. Release the active slot before disposal while coordinating with `Stop()` so it cannot access a released process. Cover setup failures after a successful start so they still stop or observe the real child and release resources. Observe and log monitoring errors so no task faults go unobserved.

When stopping a successfully started child, request the existing immediate `Kill()` behavior without synchronously waiting for exit or draining streams on the UI thread. Handle the race where the child exits between `HasExited` and `Kill()`. If Windows denies termination, log the error, retain monitoring ownership, and avoid reporting successful termination. Leave the process monitor able to observe natural exit. Keep synchronization as short as possible and verify completion is published once when stop and exit overlap.

Run the Rider and command-line validation below. Exercise both the Scheduler and the launch tester against a nonexistent program and a valid program. Once the milestone is validated, record actual results in the living sections.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and `git diff` for the milestone files. Invoke `commit-msg` and provide a paste-ready `VIX-4039` commit message. Wait for explicit confirmation before advancing.

### Milestone 3 — Record actual verification in Jira

After code review and validation, reconcile the issue description with the behavior delivered. When authorized, post one comment with the actual Debug or Release build used, the test result, and the observed Scheduler and launch tester outcomes. State any scenario that remains unverified. Confirm the issue and comment by reading them back.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and inspect `git diff` for any milestone files. If there are repository edits, use `commit-msg` to provide a paste-ready `VIX-4039` commit message. Wait for explicit confirmation before advancing.

## Concrete Steps

Run from `C:\Dev\Vixen`. Use full Visual Studio MSBuild with the C++/CLI x64 toolset. The tests depend on C++/CLI projects and require this build before running `dotnet test` with `--no-build`.

    git status --short
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter 'FullyQualifiedName~LaunchActionTests'
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/"
    msbuild Vixen.sln -m -restore -t:Build -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    git diff --check

Expect the missing-program tests to reproduce the old `InvalidOperationException` at `Stop()` before the fix. After the fix, expect all launch-action cases to pass and no new failures in the full suite. Use Rider's Unit Tests window to repeat the targeted cases after rebuilding. Start the built Vixen application from Rider with the Release x64 configuration for the manual scenarios. Capture the exact test counts and manual results here during implementation.

## Validation and Acceptance

Use xUnit v3 and Windows system executables. Use an absolute random nonexistent `.exe` path inside the temporary directory to prove an actual Windows start failure. Run the missing-executable test with both `Launch_WaitForExit` values. Subscribe to the action completion, execute, check the failure result, and call `Stop()` twice. The failure is observable, both stops return, and completion occurs once. Use bounded waits and always clean up child test processes in `finally`.

For an ordinary exit, run `cmd.exe /d /c echo vix4039-ok` with wait enabled and expect one completion and stdout containing `vix4039-ok`. Exercise stderr fallback with a command that writes only stderr. Exercise simultaneous stdout and stderr with output sufficient to fill a pipe, and verify completion within a bounded wait. For no-wait and immediate stop tests, use the Windows `powershell.exe` executable with `-NoProfile -NonInteractive -Command "Start-Sleep -Seconds 30"`. Coordinate callbacks with bounded test signals. Verify no-wait completes before the child exits and a subsequent stop terminates the child without incrementing the completion count. For wait-enabled stop, verify stop and natural exit each publish at most one completion and repeated stop is safe. Include a fast-exit/stop overlap scenario and verify the next action advances once. Check termination by retaining the specific process identity in the fixture, for example by having the fixture script publish its own PID to an isolated temporary file. Avoid process-name matching.

In a disposable Vixen profile, configure a show with the missing executable as its startup launch and a short repeating sequence. Start it from Scheduler Status, observe the launch error in `Application.Error.Log`, and click **Stop Now** while the show is running. Verify the show stops, the UI stays responsive, no matching exception appears in `Application.Fatal.Log`, and the operator can start the show again. Repeat with wait disabled and with a valid long-running command. Verify **Stop Gracefully** still follows its existing sequence boundary and the launch tester can report a failed command and close normally. Inspect the log from the reproduction window so earlier failures are distinguishable from current results.

## Idempotence and Recovery

Repeat tests using unique temporary paths and a disposable profile. Clean up only fixture child processes and files. A retried Jira edit should first read the current issue and avoid duplicating content or comments. If a lifecycle regression appears, revert the scoped implementation in the development checkout and preserve the failing test and reproduction evidence. Before publication, confirm the final diff is limited to launch behavior, its targeted tests, and the plan.

## Artifacts and Notes

A read-only PowerShell probe configured `System.Diagnostics.Process` with `UseShellExecute = false`, redirected stdout and stderr, and attempted to start a random nonexistent `.exe`. It then invoked the `HasExited` getter by reflection to surface the underlying exception. Actual output follows.

    Start: Win32Exception (2)
    HasExited: InvalidOperationException: No process is associated with this object.
    .NET 11.0.0

The probe isolates the .NET behavior. The integration acceptance above exercises Vixen on its .NET 10 target. The plan uses the reporter's supplied excerpts and the Jira issue details. The attachment archive was not examined separately.

## Interfaces and Dependencies

`ShowItem`, `Action`, `LaunchAction.Execute()` and `LaunchAction.Stop()` retain their existing public types and signatures. `LaunchAction` continues to use `System.Diagnostics.Process` and NLog. Private state can use a nullable owned process, one synchronization object, and an invocation-specific completion flag. The only new project dependency is the test project's reference to `Shows`. No profile migration is needed.

Analysis complete and plan integrated with plans.md.
