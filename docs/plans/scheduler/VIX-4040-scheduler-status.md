# Restore Scheduler status and playback in VIX-4040

This ExecPlan is a living document maintained under `.agents/PLANS.md`. Update `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` at each stopping point.

## Purpose / Big Picture

When a show is scheduled for later today, the Scheduler Status window should show `Up Next` with the show name and local start time as soon as the scheduler starts. After saving an edit to the time or enabled checkbox for a schedule, the window should show the current next show by the next scheduler check. Turning **Scheduler → Enabled** off and back on should resume automatic scheduling, show the correct status, and let the show start at the scheduled time without restarting Vixen. [VIX-4040, Scheduler status shows incorrect show status](https://vixenlights.atlassian.net/browse/VIX-4040)

## Progress

- [x] (2026-11-29 18:27Z) Read the Jira report and repository guidance, trace the scheduling and status paths, and record the design and validation steps. Jira has no comments or attachments.
- [x] (2026-11-29) Milestone 1. Added the user-facing scope, acceptance criteria, and test plan to VIX-4040 and read the issue back. The reported pre-fix reproduction used a schedule starting at 12:16 PM and ending at 2:00 PM on the same day; status showed `Nothing scheduled…` at startup while playback still occurred, and after Scheduler off/on it showed `All Show Disabled` and playback did not occur until Vixen restarted.
- [x] (2026-11-29) Milestone 2. Implemented the local next-start forecast and executor status selection; added 11 deterministic xUnit cases and test assembly wiring. User reports the full build succeeded, all 1,238 tests passed, and desktop validation showed the correct Up Next start for schedules ending today and tomorrow; schedule edit test #2 and multiple-schedule enabled/disabled combinations also passed. Rider file diagnostics returned no issues; `git diff --check` passed.
- [x] (2026-11-29) Milestone 3. Refactored the menu enable/disable transition and status refresh into the same UI-thread scheduler check; manual stop suppression remains separate from menu disable. Full Release solution build succeeded, all 1,238 tests passed, Rider diagnostics found no issues in `ScheduleExecutor.cs`, and `git diff --check` passed. User confirmed Validation scenarios #3 (menu toggle and actual playback) and #4 (selection, manual controls, resume, and normal exit) pass.
- [x] (2026-11-29) Milestone 4. Reconciled VIX-4040 with the validated behavior, posted the full build/test and desktop results in Jira comment 40650, and read back both the issue and comment.

## Surprises & Discoveries

- `ScheduleItem.EndDate` stores midnight at the start of the selected final day. `IsSchedulableInFuture` tests `_endDate > nextDateTime` against a value that carries the current time of day. An enabled show later on that final day is excluded from status even though `CheckForStartup` allows playback on that day. A single-day schedule is sufficient to reproduce this mismatch. The same forecast also misses schedules whose date range starts in the future and can reject later days by comparing a future day's start to today's time of day.
- `ScheduleExecutor.CheckSchedule` calls `Stop(false)` when the menu turns the scheduler off. `Stop` sets `ManuallyDisabled = true`. The enable path starts the timer and resets the item states but leaves that flag set. The timer keeps showing `All Show Disabled` and never calls `ProcessSchedule` until the flag is cleared. Restarting Vixen creates a fresh executor with the default false flag.
- The setup form writes accepted changes to the schedule object already in `SuperSchedulerData.Items`. The periodic scheduler check reads that same collection. `SuperSchedulerModule.Loading` and the menu handler already request an immediate `CheckSchedule`, but today the status label is set only by the timer callback.

## Decision Log

- Decision (2026-11-29, Codex). Calculate the next scheduled start directly from local calendar dates and the configured time, using inclusive date endpoints and a strictly future timestamp. Playback eligibility already uses inclusive dates, and an occurrence on a later day can have a wall-clock time earlier than today's current time. Use a fixed timestamp in the unit tests and the same timestamp for every item in one status pass.
- Decision (2026-11-29, Codex). Treat a deliberate menu off-to-on transition as an explicit request to re-arm automatic scheduling, including after a manual stop. A normal timer check or an edit to an individual schedule must preserve a manual stop. Keep the menu preference in `SuperSchedulerData.IsEnabled` and the runtime stop flag in `ScheduleExecutor.ManuallyDisabled`.
- Decision (2026-11-29, Codex). Keep the existing serialized schedule fields, playback start/end window rules, UI wording, log behavior, and immediate/graceful action-stop routines. Covers edited dates, days, times and per-schedule enabled state through the existing shared data. The ticket supplies no reproduction involving reassignment of a show while it is playing.

## Outcomes & Retrospective

Planning used the current VIX-4040 branch and source inspection. Rider's coverage lookup could not resolve the two scheduler methods. The test project has no direct SuperScheduler reference and no existing test file for these methods was found. Milestone 1 baseline used a same-day 12:16 PM–2:00 PM schedule. For milestone 2, the full build and all 1,238 tests passed per the user; the focused 11 forecast tests also passed, Rider diagnostics found no issues in changed C# files, and `git diff --check` passed. Manual validation showed the correct Up Next start for schedules ending today and tomorrow, schedule edit test #2 passed, and multiple schedules with enabled/disabled combinations displayed the correct next item after confirming dialog changes. Milestone 3 code passed the full Release solution build and all 1,238 tests. The user confirmed menu toggle and actual playback scenario #3 and selection/manual controls scenario #4 pass, including resume and normal exit. Milestone 4 posted a concise validation summary as Jira comment 40650; both issue and comment were read back.

## Context and Orientation

### Architecture Design for VIX-4040

Rider MCP is available for `C:\Dev\Vixen`. Use Rider's Go to Symbol and **Apply snippet from chat** for the method-sized blocks below if applying the plan interactively. Agents applying edits directly must use Gortex for source changes. Use Rider `get_file_problems` on changed C# files and the Unit Tests window to inspect the focused cases. The design follows the repository's `dotnet-best-practices` and `csharp-docs` skills. This Scheduler window uses Windows Forms.

`src/Vixen.Modules/App/SuperScheduler/SuperSchedulerModule.cs` owns the menu. `Loading()` constructs the executor and calls `CheckSchedule()`. `CreateMenu()` sets `SuperSchedulerData.IsEnabled` in the **Enabled** callback, calls `CheckSchedule()`, then saves configuration. `Unloading()` sets the executor's `Enabled` property to false to stop its timer and hide the form.

`src/Vixen.Modules/App/SuperScheduler/ScheduleExecutor.cs` owns the runtime timer, status text, and menu transition. `Enabled` controls the timer and status form. `ManuallyDisabled` suppresses automatic starts after **Stop Now**, **Stop Gracefully**, or manual show playback. `StatusForm.cs` calls the executor's `Stop` and `Start` methods. The timer posts to the UI synchronization context, which runs work on the thread that owns the form. All status writes must use that thread.

`src/Vixen.Modules/App/SuperScheduler/ScheduleItem.cs` owns the schedule's date range, weekday switches, and configured start and end times. An occurrence is one start for this item on an allowed calendar day. `CheckForStartup()` decides whether a waiting item can start now. The new forecast finds only future occurrences. `SetupScheduleForm.buttonOK_Click` applies accepted changes, and `SetupForm` saves dirty data on closing. Both forms are verification points.

`src/Vixen.Tests/Scheduler/LaunchActionTests.cs` shows the scheduler-area xUnit v3 convention. Add calendar coverage beside this file using the existing `src/Vixen.Tests/Vixen.Tests.csproj`. `src/Vixen.Modules/App/FPPClient/FPPClient.csproj` shows how the repository grants the test assembly access to internal methods through an SDK-generated assembly attribute.

## Plan of Work

### Milestone 1 — Confirm the reproduction and record acceptance in Jira

Use a disposable Vixen profile and follow the single-day startup, edited schedule, and off/on scenarios in `Validation and Acceptance`. Save the exact status text and whether playback occurred. If both symptoms cannot be reproduced, record the app version, profile dates, and observed behavior. The inspected source explains both reports, so a failed manual reproduction alone does not establish that the defects are fixed.

When authorized to edit Jira, read the latest issue description and preserve the reporter's original reproduction. Add a short `Scope` and `Acceptance Criteria` in plain language. State that the correct upcoming show and its time appear on startup and after editing or enabling a schedule, that turning the scheduler off prevents a due show from automatically starting, and that turning it back on restores the next-show status and actual playback. Add a short test plan covering a single-day schedule, an edit, multiple eligible shows, and playback after the menu toggle. Read the issue back to confirm the update. Obtain authorization for the external edit if the execution request does not already include it.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and inspect `git diff` for milestone files. If repository files changed, invoke `commit-msg` with the `VIX-4040` subject prefix and present the paste-ready `Commit message` block. A Jira-only step has no repository commit. Wait for explicit confirmation at this boundary.

### Milestone 2 — Forecast the next allowed local start

In `src/Vixen.Modules/App/SuperScheduler/ScheduleItem.cs`, add `internal DateTime? GetNextStartDateTime(DateTime now)`. `now` is a local wall-clock timestamp. `_startDate` and `_endDate` already hold midnight, and playback uses start time rounded down to whole seconds. Use `DaySupported` for the weekday rule. Use this body for the internal method.

    internal DateTime? GetNextStartDateTime(DateTime now)
    {
        var startTimeOfDay = new TimeSpan(_startTime.Hour, _startTime.Minute, _startTime.Second);
        var date = now.Date < _startDate ? _startDate : now.Date;
        if (date > _endDate)
        {
            return null;
        }

        if (date.Add(startTimeOfDay) <= now)
        {
            if (date == _endDate)
            {
                return null;
            }

            date = date.AddDays(1);
        }

        for (var day = 0; day < 7; day++)
        {
            if (DaySupported(date.DayOfWeek))
            {
                return date.Add(startTimeOfDay);
            }

            if (date == _endDate)
            {
                break;
            }

            date = date.AddDays(1);
        }

        return null;
    }

Use tabs for C# indentation. The first candidate is either today or the schedule's first day, whichever is later. Move to tomorrow if the candidate timestamp has arrived. Seven consecutive dates cover every weekday. Stop at the inclusive final date before incrementing to avoid overflow even at `DateTime.MaxValue.Date`. Leave the item-level `Enabled` and `Waiting` checks in the executor. Leave `CheckForStartup`, the end-time/overnight playback code, and data members intact.

Replace `NextStartDateTime` with `public DateTime? NextStartDateTime => GetNextStartDateTime(DateTime.Now);`. Keep `public bool IsSchedulableInFuture(out DateTime nextDateTime)`. Implement it with a single `var now = DateTime.Now;` and `var next = GetNextStartDateTime(now);`, then `nextDateTime = next ?? now;` and `return next.HasValue;`. Update both XML comments to describe the first strictly future scheduled start and the Boolean method's out value on failure. No source caller depends on the old provisional out value. Use `csharp-docs` for these changes.

In `src/Vixen.Modules/App/SuperScheduler/ScheduleExecutor.cs`, update `UpNext` and its status consumer as one edit. Capture `DateTime.Now` once at the call site. Replace the existing repeated property calls with `UpNext(DateTime now)` below. Its stable sort keeps the existing item order for equal starts and the returned timestamp is the same one used to choose the item.

    private (ScheduleItem? Item, DateTime? Start) UpNext(DateTime now)
    {
        return Data.Items
            .Where(item => item.State == StateType.Waiting && item.Enabled)
            .Select(item => (Item: item, Start: item.GetNextStartDateTime(now)))
            .Where(candidate => candidate.Start.HasValue)
            .OrderBy(candidate => candidate.Start)
            .FirstOrDefault();
    }

At the call site use `var next = UpNext(DateTime.Now);` and `if (next.Item is { } item && next.Start is { } start)`. Replace both interpolated date values with `start`. Keep `Up Next: Show not selected on …` when the selected item has no show and retain the existing `Nothing scheduled.... ` fallback. Keep running, starting, shutdown and paused labels ahead of the upcoming status.

Add `<ProjectReference Include="..\Vixen.Modules\App\SuperScheduler\SuperScheduler.csproj" />` beside the existing Shows reference in `src/Vixen.Tests/Vixen.Tests.csproj`, following the existing metadata defaults. In `src/Vixen.Modules/App/SuperScheduler/SuperScheduler.csproj`, add a separate `ItemGroup` with `<AssemblyAttribute Include="System.Runtime.CompilerServices.InternalsVisibleToAttribute"><_Parameter1>Vixen.Tests</_Parameter1></AssemblyAttribute>`, formatted on separate lines as in `FPPClient.csproj`. Create `src/Vixen.Tests/Scheduler/ScheduleItemNextStartTests.cs` with the fixed-time cases below. No solution registration or package is needed. Run focused tests, Rider diagnostics and the single-day and edited-schedule desktop cases before closing the milestone. The immediate menu refresh and restart fix follow in Milestone 3.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and review `git diff` for milestone files, including a no-index diff for the new test file while untracked. Invoke `commit-msg` with the `VIX-4040` subject prefix, present the paste-ready `Commit message` block, and wait for explicit confirmation.

### Milestone 3 — Re-arm scheduling and refresh status on the menu transition

In `src/Vixen.Modules/App/SuperScheduler/ScheduleExecutor.cs`, move the loop that stops non-waiting items from `Stop(bool gracefully)` into `private void StopScheduledShows(bool gracefully)`. Keep `Stop` setting `ManuallyDisabled = true` and then calling that helper. This preserves both stop buttons and the manual-play suppression used by `StatusForm`. Add XML documentation to `Stop` for manual suppression and its graceful argument.

Move the existing scheduler configuration and processing body from `CheckSchedule` into `private void CheckScheduleInUIThread()`. Replace its enable/disable branches and retain the processing loop as follows. Reset all item states to `Waiting` only on the actual enable transition, preserving the existing reset. Resume before showing the status form so its initial button state sees the resumed flag. The global disable branch stops running shows without creating a manual-stop request. A queued timer tick after disable or unload should be ignored.

    internal void CheckSchedule()
    {
        if (Data.IsEnabled || Enabled)
        {
            _synchronizationContext.Send(_ => CheckScheduleInUIThread(), null);
        }
    }

    private void CheckScheduleInUIThread()
    {
        if (Data.IsEnabled && !Enabled)
        {
            ManuallyDisabled = false;
            foreach (ScheduleItem item in Data.Items)
            {
                item.State = StateType.Waiting;
            }

            Enabled = true;
        }
        else if (!Data.IsEnabled && Enabled)
        {
            StopScheduledShows(false);
            Enabled = false;
        }

        if (Enabled && !ManuallyDisabled)
        {
            foreach (ScheduleItem item in Data.Items)
            {
                item.ProcessSchedule();
            }
        }

        if (Enabled)
        {
            RefreshStatus();
        }
    }

    private void ProcessTimerInUIThread()
    {
        if (Enabled)
        {
            CheckScheduleInUIThread();
        }
    }

Extract `private void RefreshStatus()` from the old `ProcessTimerInUIThread` by moving all of the body after the initial `CheckSchedule()` call, including the Milestone 2 tuple selection. Preserve its existing guard around the status form and its existing label precedence. Keep `_scheduleCheckTimer_Elapsed` and its `Post` unchanged. Only the enable transition clears `ManuallyDisabled` in the check. `Start()` still clears that flag when the user clicks the status window's Start button, and the next timer tick resumes normal scheduling. Keep the menu handler, config save timing, form visibility policy and unload entry point as they are.

Run the build, focused tests, full suite and Rider diagnostics below. Verify enabling with a future show and with an already-open schedule window. In the latter case the immediate check should start the show and report `Running`, with a single start in the scheduler log. Test both manual stop modes and the playback restart on the same app instance. Record the actual observations.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and inspect `git diff` for milestone files. Invoke `commit-msg` with the `VIX-4040` subject prefix, present the paste-ready `Commit message` block, and wait for explicit confirmation.

### Milestone 4 — Record delivered behavior and validation in Jira

When authorized to write to Jira, read back VIX-4040, reconcile the description with any approved change to the requirements or test plan, then post one comment with the actual focused and full test counts, build configuration, and startup/edit/menu-toggle observations. Include any unverified scenario. Read back both issue and comment. Update the living sections with the result and comment ID.

STOP HERE for manual review and commit execution before proceeding. Run `git status --short` and inspect `git diff` for milestone files. If repository files changed, invoke `commit-msg` with the `VIX-4040` subject prefix and present the paste-ready `Commit message` block. A Jira-only step has no repository commit. Wait for explicit confirmation at this boundary.

## Concrete Steps

Run from `C:\Dev\Vixen`. Use the installed full Visual Studio MSBuild with the C++/CLI x64 toolset for the `Vixen_Tests` build. The test project reaches native projects, so run `dotnet test` only after building with full MSBuild. Before editing, inspect `git status` and use Gortex `explore(task)` and `change(impact)` for each current change group, with `change(verify)` for the proposed private `UpNext` signature. Read full bodies of the methods to be changed and apply guarded Gortex edits. Afterward, run `change(detect)` and use the returned code symbol IDs with `change(tests)`, `change(guards)`, and `change(contract)`. Run Rider `get_file_problems` on `ScheduleItem.cs`, `ScheduleExecutor.cs` and `ScheduleItemNextStartTests.cs` when each is changed. Fix diagnostics introduced by the edited lines.

    git status --short
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter 'FullyQualifiedName~ScheduleItemNextStartTests'
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/"
    msbuild Vixen.sln -m -restore -t:Build -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    git diff --check

The focused run should report 11 passed, zero failed. The full suite and full build should finish successfully with no new failures. Open the built `Vixen.Application` Release x64 configuration in Rider and run the desktop scenarios in the test profile. Use the Release app from `Release/Output/` if starting outside Rider.

## Validation and Acceptance

In `ScheduleItemNextStartTests`, make one `[Fact]` per case below, using `namespace Vixen.Tests.Scheduler;`, `using Xunit;` and `using VixenModules.App.SuperScheduler;`. Construct `ScheduleItem` directly, use `new DateTime(2026, 11, 30, ...)` and the corresponding December dates for `now` and expected results, and call `GetNextStartDateTime(now)`. For a weekday-restricted case, explicitly set all seven Boolean fields from the allowed set. November 30, 2026 is Monday. Use the configured start time stated in each case and leave `ShowID` at its default. No form, show playback, sleep, machine clock change, time zone conversion, mock, or runtime application initialization is needed.

1. `SingleDayLaterToday` uses Nov 30 only, all weekdays allowed, now Nov 30 09:00 and a 17:30 start. Expect Nov 30 17:30.
2. `LaterTodayOnFinalDay` uses Nov 28–30, all weekdays allowed, now Nov 30 09:00 and a 17:30 start. Expect Nov 30 17:30.
3. `FutureFirstDay` uses Dec 2–4, all weekdays allowed, now Nov 30 21:00 and a 09:00 start. Expect Dec 2 09:00.
4. `TodayPassedAndTomorrowIsAllowed` uses Nov 30–Dec 2, all weekdays allowed, now Nov 30 18:00 and a 17:00 start. Expect Dec 1 17:00.
5. `NextAllowedWeekday` uses Nov 30–Dec 4, Thursday only, now Nov 30 21:00 and a 09:00 start. Expect Dec 3 09:00.
6. `SameWeekdayAfterSevenDays` uses Nov 30–Dec 7, Monday only, now Nov 30 17:00 and a 17:00 start. Expect Dec 7 17:00.
7. `ExactStartOnLastDay` uses Nov 30 only, all weekdays allowed, now Nov 30 17:00 and a 17:00 start. Expect null because the forecast is strictly future.
8. `NoWeekdaysEnabled` uses Nov 30–Dec 7, all weekday switches false, now Nov 30 09:00 and a 17:00 start. Expect null.
9. `NextAllowedWeekdayIsOutsideRange` uses Nov 30–Dec 2, Thursday only, now Nov 30 09:00 and a 17:00 start. Expect null.
10. `ExpiredSchedule` uses Nov 29–30, all weekdays allowed, now Dec 1 09:00 and a 17:00 start. Expect null.
11. `MillisecondsAreIgnoredLikePlayback` uses Nov 30 only, all weekdays allowed, now Nov 30 09:00 and a stored 17:30:15.500 start. Expect Nov 30 17:30:15.

For the desktop run, create a disposable profile with output hardware disconnected or disabled and a show named `VIX-4040 test show` containing a short repeating sequence. Enable the weekday for today. For each scenario choose a start several minutes ahead and an end at least five minutes later, on the same local date. Avoid running across midnight. If the prepared time passes before running a scenario, choose a new future time. Expand the Scheduler Status log and check for the `Show started` entry for the test show in that scenario's time window. Use Preview when available to check actual playback.

1. **Startup and final day.** Set both calendar dates to today, enable the row and **Scheduler → Enabled**, save, close and reopen Vixen before the scheduled time. On the fixed build the enabled status window immediately shows `Up Next: VIX-4040 test show on …` with the correct local start. At the scheduled time, the log records a start and the label changes to `Running: VIX-4040 test show`. For a baseline run the original code can report `Nothing scheduled.... ` and still start playback.
2. **Schedule edit.** With the menu enabled and a future show, open **Scheduler → Schedules**. Change the start to another later time, first with the item disabled. Accept and close the dialog. Confirm the disabled item is excluded. Open it again, enable the item and save. Within the next configured scheduler check (one second by default) the label shows the edited time. Optionally restart before the new time to verify that it was saved.
3. **Menu toggle and actual playback.** With a future start, uncheck **Scheduler → Enabled** and confirm the status window hides. Leave it off past a separately prepared start and confirm there was no automatic `Show started` entry during the disabled interval. Set a fresh future start, toggle the menu on, and confirm `Up Next` immediately. Leave Vixen open through the start. Confirm `Running` and one matching `Show started` entry. Repeat by turning it on during an already-open time window and confirm a single immediate start. For the baseline run, the reported failure is `All Show Disabled` upon re-enable with no automatic start.
4. **Selection and manual control.** Before either start, add a second enabled waiting show with an earlier future start. Confirm it is shown first, and disabling it restores the later show as next. Disable all rows to see `Nothing scheduled.... `. Re-enable a future row and use **Stop Now** in the status window. Confirm `All Show Disabled` persists across timer checks and scheduled starts are suppressed. Click the status window's Start button and verify normal status resumes. Repeat with **Stop Gracefully** during an active show and verify the existing stop-at-boundary behavior, followed by the same manual suppression and recovery. Also verify a menu off/on cycle explicitly resumes automatic scheduling after a manual stop. Close Vixen with scheduling enabled and confirm normal exit, with no status window reopening as a pending timer callback drains.

## Idempotence and Recovery

Use fresh times in the disposable profile and keep its test schedules disabled when finished. Repeat fixed-clock unit tests unchanged. Before retrying a partial edit, inspect the current method and test results, then apply only missing blocks. Preserve unrelated workspace changes. If an acceptance scenario fails, record the exact inputs and status/log output, repair the smallest relevant path, and repeat that scenario and the focused tests before closing the milestone. Before retrying an authorized Jira write, read its current description and comments to avoid duplicating content.

## Artifacts and Notes

Expected user-visible evidence for a healthy menu off/on cycle with a future `VIX-4040 test show` start. The app formats the date using the current Windows locale.

    Up Next: VIX-4040 test show on <configured local start>
    Running: VIX-4040 test show
    <local timestamp> ( VIX-4040 test show ) Show started

Replace this example with a short actual transcript and test summary during implementation, keeping profile details private. The neighboring VIX-4039 plan covers a distinct failure in show action stopping and is useful for the existing build and test workflow.

## Interfaces and Dependencies

`ScheduleItem` exposes an internal `DateTime? GetNextStartDateTime(DateTime now)` method to the existing `Vixen.Tests` assembly. The existing public APIs `NextStartDateTime`, `IsSchedulableInFuture(out DateTime nextDateTime)`, `ScheduleExecutor.Stop(bool gracefully)` and `ScheduleExecutor.Start()` keep their signatures. `UpNext(DateTime now)` returns a private tuple of the selected item and its calculated local start. The other new executor methods are private. The implementation uses `DateTime`, `TimeSpan`, LINQ and the existing `SynchronizationContext`. The persisted profile format stays compatible with existing schedules.

Analysis complete and plan integrated with plans.md.
