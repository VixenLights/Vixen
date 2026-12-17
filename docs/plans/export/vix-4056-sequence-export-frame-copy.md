# Remove the redundant per-frame export copy (VIX-4056)


This ExecPlan is a living document maintained under `.agents/PLANS.md`. Keep Progress, Surprises & Discoveries, Decision Log, and Outcomes & Retrospective current. The issue is [VIX-4056, Speed up sequence export by removing a redundant per-frame copy of all output data](https://vixenlights.atlassian.net/browse/VIX-4056).

## Purpose / Big Picture


Large sequences should export faster from the sequence editor, the Export Wizard, and FPP Direct Upload. With the same deterministic sequence, profile, format, and settings, the exported files should match the previous build byte for byte except for the existing timestamp-derived FPP identifier. Verify that export still reports progress, can be canceled, and leaves live output, preview, and scheduled playback behaving as before.

## Progress


- [x] (2026-12-17 15:28Z) Reviewed the Jira description and comment thread, traced the shared export path in Gortex, and prepared this plan.
- [x] (2026-12-17) Updated VIX-4056 with the agreed user-facing requirements and verified the description by reading the issue back.
- [x] (2026-12-17) Captured pre-change format files, timings, and available lifecycle observations; live lights unavailable and interval boundary cases deferred to automated tests.
- [x] (2026-12-17) Revised the plan to require UI-free parity tests of the core exporter's frame payload.
- [x] (2026-12-17) Implemented direct frame reads and the internal frame-filling method; Release x64 rebuild and 51 focused tests passed.
- [x] (2026-12-17) Completed milestone 3 candidate comparisons, timings, and available lifecycle observations; FPP timestamp differences are expected, live lights unavailable, and VIX-4060 tracks the existing editor crash.
- [x] (2026-12-17) Added and ran seven M4 parity and boundary cases; the focused filter passed 7/7. The MegatreePatchingOrderTests were isolated with the existing non-parallel collection and test-owned Vixen system managers; the rebuilt full command-line suite passed 1,266/1,266 tests with zero failures or skips.
- [x] (2026-12-17) Posted and verified Jira comment 40696 with the delivered behavior, timing reductions, format parity, lifecycle checks, test results, and remaining caveats.

## Surprises & Discoveries


`Export.ProcessExport` enumerates the same deferred controller selection first to capture output IDs and again to build channel names. Materializing it once lets the writer's channel labels and frame slots use the same resolved controllers.

The exporter starts generation before the first frame, writes the current frame, then calls `NextInterval()`. Preserve `HasNextInterval()` as the loop guard and keep the existing integer division for writer metadata and progress. Cover a duration shorter than one interval, exactly one interval, and a partial final interval with automated tests.

The old lookup selects commands by output GUID. `OutputStateList.AddCommands` assigns in generated controller and output order, so a duplicate ID keeps the last command, including from an unselected controller; a missing ID returns null. `OutputController.UpdateCommands` changes the existing outputs' `Command` properties. The exporter now resolves ordered output references once using the same last-ID-wins rule. A null command still occupies one byte. Milestone 4 must test duplicate and absent IDs using `ResolveOutputSlots`.

The current cleanup `finally` starts after generation and session setup. Cancel during the loop reaches it. Capture startup cancellation behavior in the baseline and preserve the existing generation, cancel, and cleanup sequence for this performance change.

## Decision Log


- **2026-12-17 / Codex.** Change only the shared exporter and its generator. All three export routes reach `Export.DoExport`, and writer input remains a reusable byte list.
- **2026-12-17 / Codex.** Make the collection opt-out internal and initialization-only. Existing callers retain the public `State` API and its collection behavior, and the option is fixed for the life of each generator instance.
- **2026-12-17 / Codex.** Preserve the old GUID lookup result. If the output layout permits duplicate IDs or selected slots outside the generated set, resolve the legacy mapping once at setup and read current commands through those ordered output references.
- **2026-12-17 / Codex.** Interpret the target as a 30% reduction in elapsed time. A candidate median at or below 70% of the baseline median passes. At a 130-second baseline the ceiling is 91 seconds. Jira’s 65–85 seconds is a projection for the profiled workload.
- **2026-12-17 / Codex.** The original plan used before-and-after application exports and the existing unit suite. Application checks cover the generation lifecycle, cancellation, and playback.
- **2026-12-17 / Codex.** Add post-implementation xUnit parity tests against the production core method that fills the writer's byte buffer. The method takes real output objects and the existing command handler, so the tests can prove byte order and reset behavior without constructing the application or any UI controls. Retain the every-format file comparisons for headers, compression, controller selection, and the full generation and writer sequence.

## Outcomes & Retrospective


The shared exporter and generator changes are implemented. The Release x64 rebuild succeeded and 51 existing focused tests passed. Candidate timing exceeded the 30% target. Deterministic CSV output matches byte for byte; uncompressed editor and compressed reversed-controller Wizard FSEQ outputs match except for the existing timestamp-derived identifier. The remaining five deterministic formats and their sidecars match byte for byte. The user reports successful Direct Upload comparison, scheduler, cancellation, progress, and playback checks, subject to the separately tracked editor cancellation crash. The user also confirmed preview works. M4 adds seven UI-free tests covering frame payload parity, reusable-buffer reset behavior, duplicate and missing output IDs, and shorter/exact/partial interval boundaries; the focused filter passes 7/7. The MegatreePatchingOrderTests now use isolated test-owned Vixen system managers under the existing non-parallel collection, preventing the prior PropertyManager initialization failures; the rebuilt full command-line suite passes 1,266/1,266 tests with zero failures or skips. Live lights remain unavailable.

## Architecture Design


Use JetBrains Rider Air and the exact Gortex worktree. Apply `.agents/skills/dotnet-best-practices/SKILL.md` and `.agents/skills/csharp-docs/SKILL.md` to the C# changes. No new interface, package, saved setting, or format is required.

The testing strategy is **Post-Implementation Unit Tests**. The exporter uses an internal frame-filling method during every real export. Test that method directly with real command outputs, the production `ExportCommandHandler`, and fixed expected byte arrays derived from the pre-change reset and dispatch rules. Use the same buffer and output objects for consecutive frames. The test process needs no WinForms or WPF controls, UI shims, reflection, global runtime initialization, or hardware. Compare real exports against baseline files for every available writer. Exercise progress, cancellation, Direct Upload, and playback through their ordinary entry points.

A frame is one export interval, usually 50 ms. Each frame has one byte per selected output. Order active controllers by their export index and enumerate each controller’s output slots in index order. Preserve source order when two export indexes tie. Reset `ExportCommandHandler` inside the inner loop, dispatch the current command if present, and append the handler value even for an empty or unpatched slot. Clear the reusable byte list once per frame and call the writer once after all slots. Keep the existing writer call behavior for a zero-slot frame.

## Context and Orientation


`src/Vixen.Core/Export/Export.cs` owns `DoExport`, `ProcessExport`, `BuildChannelNames`, and the private `UpdateState` that converts commands to bytes. `DoExport` selects a writer and creates `Vixen.Cache.Sequence.SequenceIntervalGenerator`. The exporter discovers concrete writers in loaded assemblies. The in-tree writer inventory includes `FSEQCompressedWriter.cs`, `FSEQWriter.cs`, `ESEQWriter.cs`, `CSVWriter.cs`, `HelixWriter.cs`, `Vir2Writer.cs`, and `Vix2Writer.cs` under `src/Vixen.Core/Export/`. Use the actual registered format list for acceptance.

`src/Vixen.Core/Cache/Sequence/SequenceIntervalGenerator.cs` owns `BeginGeneration`, `HasNextInterval`, `NextInterval`, `UpdateState`, `_UpdateState`, and `EndGeneration`. `_UpdateState` evaluates the sequence and updates controller commands. `src/Vixen.Core/Sys/Output/OutputController.cs` owns `UpdateCommands` and the live playback method `Update`. Jira describes a temporary `List<CommandOutput>` and an `OutputStateList` update in `src/Vixen.Core/Sys/OutputStateList.cs`. Read the generator, output controller, and state-list bodies before changing the handoff so the implementation follows the real controller order, state update, and reset behavior.

Gortex impact links the editor’s `ExportDialog.buttonStart_Click` in `src/Vixen.Modules/Editor/TimedSequenceEditor/ExportDialog.cs`, and the Wizard’s `BulkExportSummaryStage.ExportToFilePath` and `ExportDirect` in `src/Vixen.Modules/App/ExportWizard/BulkExportSummaryStage.cs`, to the same `Export.DoExport`. See `docs/plans/export/vix-4022-export-output-config-loading.md` for the existing distinction between File Path and Direct Upload. FPP is Falcon Player. Test Direct Upload on a designated device and compare the transferred sequence bytes separately from timing local exports.

Existing tests near this area include `src/Vixen.Tests/ExportWizard/ControllerNetworkConfigurationTests.cs`, `src/Vixen.Tests/ExportWizard/FppDirectUploadServiceTests.cs`, and `src/Vixen.Tests/Sequencer/SequenceExecutorLifecycleTests.cs`. They provide surrounding coverage. The file comparisons prove the changed frame construction.

## Plan of Work


### Milestone 1 — Record agreed user behavior in Jira


Target Model Tier: Low-Reasoning / Fast

Fetch the latest description with `mcp__atlassian__getJiraIssue` using `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4056"`, `fields: ["summary", "description", "status"]`, and `view: "evidence"`. Preserve any newer requirements and reproduction details. Once this plan is available as the lasting reference for the developer notes, use `mcp__atlassian__editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4056"`, `contentFormat: "markdown"`, and `fields: [{"key": "description", "value": "<Markdown below>"}]`. Update only the description. Use this text if the issue has no newer requirements.

    ## Summary

    Exporting a three-minute sequence on a profile with about 50,000 RGB pixels took about 130 seconds. Speed up sequence export for large displays while producing identical files.

    ## Scope

    - Apply the improvement to all sequence export formats in the editor and Export Wizard, including FPP Direct Upload.
    - Preserve export settings, file formats, progress, cancellation, live playback, preview, and scheduled shows.

    ## Acceptance Criteria

    - Given the same sequence and settings, when exported before and after the change, the files are byte-identical in every available format.
    - Given a large display profile, when the same sequence is exported on the same machine before and after the change, elapsed export time falls by at least 30%.
    - Given an export in progress, when the user cancels it, the export stops with the same visible behavior as before.
    - Given a completed or canceled export, when the user plays or previews a sequence or runs a scheduled show, output behaves as it did before the export.

    ## Test Plan

    Compare before-and-after files in every format, including compressed and uncompressed Falcon Player exports. Time repeated exports on one large profile. Verify local export, Direct Upload, cancellation, progress, and subsequent playback.

Fetch the issue again, verify the description, and record the result in Progress.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Capture pre-change outputs and timings


Target Model Tier: Mid-Reasoning

Before editing source, record the baseline commit, machine, build configuration, format, interval, channel count and order, and sequence length. Build Release x64 with the command below. Use a copy of a realistic profile and deterministic sequences. Capture files, timings, and behavior with the Validation and Acceptance matrix. Use the same sequence names and output basenames in both builds because writer metadata or sidecars may embed names. Save captures outside the source tree and record their locations in this plan. Completion requires reference files for all available formats, a median timing, and baseline observations for cancel, progress, and playback.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Read commands directly in the core exporter


Target Model Tier: Mid-Reasoning

In `src/Vixen.Core/Cache/Sequence/SequenceIntervalGenerator.cs`, add `internal bool CollectOutputState { get; init; } = true;` with XML documentation. Preserve the existing public constructor, `State` property type, state instance, and default behavior. In `_UpdateState(TimeSpan time)`, allocate the existing temporary output list only if collection is enabled. Change the return type to `List<CommandOutput>?`, with `null` for disabled collection. Run all existing effect, element, filter, and controller updates in their current order and append controller outputs only when the list exists. In `UpdateState`, call `_UpdateState` unconditionally and call `State.AddCommands` only when the returned list exists. Keep the default treatment of an empty list. Keep begin, advance, and end timing and continue updating controllers excluded from export.

In `src/Vixen.Core/Export/Export.cs`, set `CollectOutputState = false` in the generator initializer in `DoExport`. Materialize active controllers once in `ProcessExport` using `ControllerExportInfo.Where(x => x.IsActive).OrderBy(x => x.Index)` and `VixenSystem.OutputControllers.GetController(x.Id)`. Preserve the existing setup failure for a missing controller. Silently dropping a controller could shift saved channels. Pass the array to `BuildChannelNames` and size `_eventData` once using the channel count. Preserve session metadata, writer selection, session open and close, progress reports, cancellation checks, generation calls, and completion notifications.

Verify the existing mapping in `OutputStateList.AddCommands` and `GetCommandForOutput`, and the generator’s actual output enumeration. Build one `CommandOutput?[]` in `ProcessExport` setup by visiting selected controllers in the established export order and their outputs in index order. Store output references so the frame method reads current commands. When source verifies global ID uniqueness and that all selected outputs are generated, use those references directly. If uniqueness or membership cannot be guaranteed, build a one-time `Dictionary<Guid, CommandOutput>` by visiting the same generated outputs in the same order and assigning by ID, preserving the last value for a duplicate under Jira’s described dictionary behavior. Resolve selected slots through that mapping and preserve a null slot if the old lookup treated its ID as missing. A collision can involve an unselected controller because the generator updates all controllers. If source shows a different collision or missing-key rule, reproduce that rule and log the evidence here. Verify that the referenced output objects stay stable during generation so a fresh read of `Command` observes each period.

In `Vixen.Export.Export`, implement the internal static method below. `FillPeriodData` clears `destination` once and iterates the existing array by index. For each slot it resets `handler`, reads `outputs[i]?.Command`, dispatches a non-null command, and appends the resulting `handler.Value`. `ProcessExport` calls `FillPeriodData` with the resolved slots, `_exporterCommandHandler`, and `_eventData` where `UpdateState(commandList.ToArray())` ran, then calls `_output.WriteNextPeriodData(_eventData)` once before `NextInterval()`. Remove the old private method if it has no remaining caller, along with `commandList`, the per-frame `ToArray`, LINQ, and GUID reads. Keep the existing writer contract, format-specific writers, editor and Wizard callers, and live controller code. Updating only selected controllers is separate work.

    internal static void FillPeriodData(CommandOutput?[] outputs, ExportCommandHandler handler, List<byte> destination)

Use existing internals access from `Vixen.Tests` if present. If access is missing, grant it only to the existing `Vixen.Tests` assembly in `src/Vixen.Core/Vixen.Core.csproj`, following the repository’s `InternalsVisibleTo` convention. The production entry point and public API stay as defined above.

Use Gortex impact and signature verification before editing. Apply the focused changes with Gortex and run detect followed by tests, guards, and contract for the detected symbols. Run Rider’s **Run file inspections** hook (`get_file_problems` where exposed) on all changed files and resolve only introduced problems within changed lines before stopping. Build the application and run the existing focused suite. Capture the candidate application results in the validation matrix below. Record actual outcomes in the living sections.

STOP HERE for manual review and commit execution before proceeding. Review the milestone diff and invoke the project `commit-msg` skill with prefix `VIX-4056` for the review handoff.

### Milestone 4 — Verify core exporter frame parity without UI

Target Model Tier: Low-Reasoning / Fast

Add `src/Vixen.Tests/Export/ExportFrameParityTests.cs` in namespace `Vixen.Tests.Export`. Use xUnit `[Fact]` and `Assert.Equal` for complete byte arrays. Use the same production `FillPeriodData` that `ProcessExport` calls, with a new `ExportCommandHandler` and `List<byte>` per test. Use the production `Vixen.Sys.Output.CommandOutput` and `Vixen.Commands._8BitCommand` classes. Read the existing constructor and command-assignment APIs for those types before writing the fixture. In the test class, implement the fixture helper `private static CommandOutput CreateOutput(byte? value)` by constructing one real output using its ordinary API and assigning an `_8BitCommand` with the supplied byte, or leaving its `Command` null when `value` is null. Implement `private static void SetCommand(CommandOutput output, byte value)` using that same ordinary assignment API. Use the existing test assembly’s internal access for an internal setter. The two fixture helpers only arrange data. Use `using System;`, `using System.Collections.Generic;`, `using Vixen.Commands;`, `using Vixen.Export;`, `using Vixen.Sys.Output;`, and `using Xunit;`. The alias in the example allows the test namespace to include `Export` without hiding the core class.

The expected byte arrays encode the source-verified pre-change rule. `UpdateState` consumed commands in slot order, reset the handler to zero for every slot, and used the exact byte from `_8BitCommand` when present. State a fixed result for each frame instead of producing expected bytes by calling the new method twice. These vectors prove the writer payload bytes. Full-file acceptance below covers writer headers and compression.

    using CoreExport = Vixen.Export.Export;

    [Fact]
    public void FillPeriodData_PreservesSlotOrderAndNullBytes()
    {
        var firstControllerOutput = CreateOutput(103);
        var secondControllerOutput = CreateOutput(201);
        var unpatchedOutput = CreateOutput(null);
        CommandOutput?[] outputs = [secondControllerOutput, unpatchedOutput, firstControllerOutput, null, CreateOutput(255)];
        var destination = new List<byte>();

        CoreExport.FillPeriodData(outputs, new ExportCommandHandler(), destination);

        Assert.Equal(new byte[] { 201, 0, 103, 0, 255 }, destination.ToArray());
    }

    [Fact]
    public void FillPeriodData_ReadsUpdatedCommandsAndReusesBufferAcrossFrames()
    {
        var output = CreateOutput(128);
        CommandOutput?[] outputs = [null, output];
        var handler = new ExportCommandHandler();
        var destination = new List<byte> { 99, 99, 99 };

        CoreExport.FillPeriodData(outputs, handler, destination);
        Assert.Equal(new byte[] { 0, 128 }, destination.ToArray());

        SetCommand(output, 17);
        CoreExport.FillPeriodData(outputs, handler, destination);
        Assert.Equal(new byte[] { 0, 17 }, destination.ToArray());
    }

    [Fact]
    public void FillPeriodData_EmptyFrameClearsExistingBytes()
    {
        var destination = new List<byte> { 42 };

        CoreExport.FillPeriodData(Array.Empty<CommandOutput?>(), new ExportCommandHandler(), destination);

        Assert.Empty(destination);
    }

Add automated interval-boundary coverage for a sequence shorter than one interval, exactly one interval, and a partial final interval, verifying the existing frame count and advancement behavior.

If Milestone 3 required the fallback resolver for duplicate or missing IDs, add a UI-free setup regression using its production resolution routine. Pick two generated outputs sharing an ID, with distinct values and one belonging to a controller excluded from export. Assert that the selected slot yields the byte the old map would return, and include an absent ID if the old lookup permits it. Record that conditional test and its count separately. Keep the lookup confined to setup.

Use the test build and dedicated `ExportFrameParityTests` filter below. Expect three passing facts plus the conditional resolver case when applicable. Run the full existing suite and require zero failures. Run Rider’s **Run file inspections** hook on the added test file and fix any introduced issues. Review the diff, run Gortex detect and the applicable tests, guards, and contract checks, and record actual results. Keep all production changes in Milestone 3 and omit UI controls, shims, and reflection from the test fixture.

STOP HERE for manual review and commit execution before proceeding. Review the milestone diff and invoke the project `commit-msg` skill with prefix `VIX-4056` for the review handoff.

### Milestone 5 — Record delivered behavior and validation in Jira


Target Model Tier: Low-Reasoning / Fast

Fetch VIX-4056 with Milestone 1 parameters. If delivered scope or the test plan needs a description update, use the Milestone 1 edit parameters with the final description. Use `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4056"`, `contentFormat: "markdown"`, and `commentBody` from the template. Replace placeholders with observed results and name any pending checks. Use the lead sentence only after confirming the elapsed-time improvement. Read back with `mcp__atlassian__listJiraIssueComments` using the same site and issue key. Record the comment ID and actual validation results. Workflow changes are outside this milestone.

    Sequence export now finishes faster from the editor and Export Wizard, including FPP Direct Upload.

    - File comparison — [formats and results].
    - Large-profile export — [baseline median] to [candidate median], [elapsed time reduction].
    - Playback and export checks — [progress, cancel, live output, preview, scheduler, and Direct Upload results].
    - Release build and automated tests — [results and pending checks].

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps


Run from the repository root in Visual Studio Developer PowerShell with a C++-capable full MSBuild on PATH. Inspect status before editing and preserve user changes. Build the application for baseline and candidate checks, then launch `Release/Output/Vixen.exe` from the corresponding build.

    git status --short
    msbuild Vixen.sln -m -restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    $solutionRoot = (Get-Location).Path.Replace('\', '/') + '/'
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 "-p:SolutionDir=$solutionRoot" --filter 'FullyQualifiedName~ExportWizard|FullyQualifiedName~SequenceExecutorLifecycleTests'
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 "-p:SolutionDir=$solutionRoot" --filter 'FullyQualifiedName~ExportFrameParityTests'
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 "-p:SolutionDir=$solutionRoot"
    git diff --check

Expect successful builds and zero failed tests. Record passed and skipped counts. Full MSBuild builds the QMLibrary and LiquidFunWrapper C++/CLI dependencies that `dotnet test` cannot build by itself. After a milestone changes repository files, review its diff and use `.agents/skills/commit-msg/SKILL.md` to produce a commit message. Commit only with explicit user authorization.

## Validation and Acceptance


**Core frame payload.** Run the `ExportFrameParityTests` filter after the new test milestone. Compare the complete payload buffer with the fixed pre-change byte vectors for reordered slots, blank bytes, consecutive frames, and an empty frame. The same method fills the byte list passed to every production writer. Require the applicable duplicate-ID fixture if a fallback resolver was necessary.

**Files and formats.** Use a deterministic short sequence with distinguishable channels and frame values, an unpatched output, and controllers ordered differently from system enumeration, including one inactive controller. Include a lit frame followed by a blank one to expose stale handler output. Record the editor Export dialog’s format inventory. Export before and after in every available format, including FPP 2.6+ compressed and uncompressed and FPP 1.x. Repeat through the Wizard File Path route with the reordered subset and compare any requested sidecars. Cover sequences shorter than one interval, exactly one interval, and with a partial final interval in automated tests rather than manual file captures. Test a duplicate-ID layout against the baseline if that layout can reach generation. All equivalent deterministic files must compare byte for byte, except for the existing timestamp-derived FPP identifier at offsets 24–31, which the user confirmed is expected to vary.

Set `$baselineFile` and `$candidateFile` to the actual absolute file paths. Expected exit code is `0`. Code `1` indicates a mismatch and code `2` indicates a command or access error. Record results per format and retain hashes as needed.

    fc.exe /b "$baselineFile" "$candidateFile"
    $LASTEXITCODE
    Get-FileHash -Algorithm SHA256 -LiteralPath $baselineFile,$candidateFile

For an unexplained mismatch, repeat the baseline twice with identical settings to check for variable writer metadata. Record the differing bytes and report any remaining byte-parity discrepancy. Compare the generated frame payload separately to locate the cause. Writer header changes are outside the scope of this ticket.

**Elapsed time.** Use a three-minute sequence, 50 ms intervals, about 150,000 channels, and uncompressed FPP 2.6+ on one machine and local storage. Use one warm-up and at least three measured runs per build with the same cache policy, settings, and no debugger. Measure from export start to completion, excluding network transfer. Record individual runs and medians. Calculate `(baseline median - candidate median) / baseline median * 100`. Require at least a 30% reduction and equivalent output files, allowing the existing timestamp-derived FPP identifier to vary. If the threshold is missed, profile the candidate frame loop for remaining allocations and lookups, then record the cause before declaring the acceptance criterion met.

**Routes and lifecycle.** Run a Wizard Direct Upload to a designated test FPP device and compare the transferred sequence to the equivalent local export. Verify progress and completion during normal export. Cancel a longer job after progress starts in the editor and Wizard and compare partial-file handling, UI state, and the next export with the baseline. After both a completed and a canceled export, play the test sequence in preview and on designated live outputs, then run it through the scheduler and check startup and completion. Record device availability and actual outcomes.

## Idempotence and Recovery


Keep baseline and candidate directories distinct. Rerun a failed case with the same inputs in a fresh output directory. Preserve the failing file or its hash and exit code for diagnosis. Use a copied profile and test hardware for transfer and playback. If code needs rollback, reverse only this ticket’s changes after reviewing the current diff. If a Jira write’s outcome is uncertain, read the issue and comments before retrying.

## Artifacts and Notes


Jira reports 3,600 periods, about 130 seconds total, about 68 seconds for state writes and frame reconstruction plus dispatch, about 61 seconds for effect evaluation, and 0.4 seconds for file writing. It estimates 19 ms per period for the dictionary write and lookup rebuild.

Baseline capture (2026-12-17): Release x64 rebuild succeeded at commit `0501274cd69dbc2655e27416ffd2d307a089fdc7`; the initial sandboxed build failed with C++ FileTracker access denied, and the unrestricted retry succeeded with warnings. The user exported `Generated.tim` using the copied synthetic profile `C:\Dev\Vixen-wt2\baseline-50k-profile`, originating from `C:\VixenTest\Profile50k-cb`. Reference files and sidecars are in `C:\Dev\VIX-4056-Baseline\Original`. The user reports 50 ms and three combinations for FPP 2.6+:

| Reported combination | Individual elapsed times | Median |
| --- | --- | --- |
| 1.x | 2:10.25, 2:12.33, 2:31.76 | 2:12.33 (132.33 s) |
| 2.x compressed | 2:13.59, 2:37.13, 2:09.31 | 2:13.59 (133.59 s) |
| 2.x uncompressed | 2:08.30, 2:15.92, 2:09.27 | 2:09.27 (129.27 s) |

The 30% reduction threshold for the uncompressed median is 90.489 seconds. The three files named `1.0_standard` are 45,245,871 bytes each, the same size as the 2.x compressed files, and their first 12 bytes match the 2.x files. The user confirmed that the 1.x option was checked in the export dialog; preserve this setting for the candidate comparison. The user reports that cancellation in both the editor export dialog and Wizard stops progress and immediately closes the dialog. Normal export progress increments; the Wizard cycles between rendering and exporting for each sequence. Direct FPP upload also shows progress, briefly. Both routes leave a partial file after cancellation. After editor cancellation, a subsequent export crashed the application with `AggregateException` containing repeated `InvalidOperationException: Collection was modified; enumeration operation may not execute` at `IntentStateList.AddRangeIntentState` (IntentStateList.cs:36) and `Element._AggregateStateFromContexts` (Element.cs:99). A subsequent Wizard export succeeded. Playback worked after successful exports from both routes and after Wizard cancellation; editor cancellation required an application restart. This is an observed pre-change failure, not a candidate regression; it is tracked separately as [VIX-4060](https://vixenlights.atlassian.net/browse/VIX-4060). The synthetic profile has no connected lights, so live-output testing was not performed. The user reports that the scheduler works after exports, subject to the existing editor-cancellation crash and restart limitation.

The user confirms a three-minute sequence, 150,000 channels, default controller order, 50 ms interval, this machine, and a warm-up before the measured runs. All timed runs followed a warm-up in the same application launch and used consistent conditions. The other reference exports were produced in a subsequent launch without a warm-up; they were not timed. The editor format inventory is CSV, Falcon Player Effect, Falcon Player Sequence, Falcon Player Sequence 2.6+, Helix, Vixen 2 Routine, and Vixen 2 Sequence. Only Falcon Player Sequence 2.6+ was captured in the supplied samples, using the three stated option combinations. One FPP Direct Upload file matched its local equivalent. The user subsequently added reference exports and a Wizard Falcon Player 2.6+ export with reversed controller order at `Original\sequences\Generated.fseq`, with universe configuration at `Original\config\co-universes.json`. The directory inventory now includes reference files for CSV, Falcon Player Effect, Falcon Player Sequence, Falcon Player Sequence 2.6+, Helix, Vixen 2 Routine, and Vixen 2 Sequence, along with their accompanying configuration files. The user deferred shorter-than-one-interval, exactly-one-interval, and partial-final-interval cases to automated tests; no manual baseline captures are required for those cases. Candidate results and file comparisons remain pending.

Milestone 3 validation (2026-12-17): `msbuild Vixen.sln -m -restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m` succeeded with warnings. The first sandboxed attempt failed with locked output files and C++ FileTracker access restrictions; the user closed Vixen before the successful unrestricted retry. NuGet vulnerability checks reported network warnings. `dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir=C:/Dev/Vixen-wt2/ --filter 'FullyQualifiedName~ExportWizard|FullyQualifiedName~SequenceExecutorLifecycleTests'` passed 51 tests, zero skipped. Rider inspections found no errors after nullable annotation warnings introduced by the change were addressed. Gortex change detection reported graph publication pending, so changed-symbol checks were unavailable. Candidate exports, timings, cancellation and playback remain to be observed. The candidate executable is `C:\Dev\Vixen-wt2\Release\Output\Vixen.exe` and the copied profile remains `C:\Dev\Vixen-wt2\baseline-50k-profile`.

Candidate capture (2026-12-17): The user reports the same conditions and candidate files in `C:\Dev\VIX-4056-Baseline\Candidate`. FPP 2.6 compressed ran in 73.56, 73.12, 73.65 seconds (median 73.56; 44.94% below baseline median 133.59); uncompressed ran in 69.34, 70.60, 69.69 seconds (median 69.69; 46.09% below 129.27); the runs labelled 1.0 took 69.87, 69.38, 69.20 seconds (median 69.38; 47.57% below 132.33). Timing meets the 30% threshold but does not establish acceptance because exported content differs.

SHA-256 comparison of corresponding files found different sequence files for every format. The uncompressed FPP file begins differing in the header at byte 24; its frame payload starting at byte 1972 also differs. The first payload difference is at file offset 161581, frame index 1, channel 9610: baseline 44, candidate 0. The three uncompressed baseline payload hashes agree with one another, as do the three candidate payload hashes, but the two groups disagree. Compressed FPP files differ in length (45,245,871 versus 45,261,058 bytes), and the files labelled 1.0 differ in length (45,245,871 versus 540,001,972 bytes), so investigate actual format options as well as frame data. Several matching network sidecars were byte-identical; some sidecars have different names or formats. The user confirmed no changes to the profile or sequence and subsequently supplied the reversed-controller Wizard outputs: its configuration matches byte for byte, while its sequence differs in length (45,468,309 versus 45,484,828 bytes). `Generated.tim` contains Twinkle effects, and `Twinkle.GenerateTwinkleData` calls random generators during rendering; this can explain differing frame data across application launches but does not prove all differences stem from randomness. Use a deterministic sequence to establish parity. Candidate progress, cancellation, playback, scheduler and direct upload observations remain unconfirmed. Preserve both directories and resolve the data discrepancy before declaring milestone 3 complete.

Deterministic comparison (2026-12-17): The user created a one-minute sequence with Alternating, Pulse, and Set Level, and exported baseline files with the latest development build, reported equivalent to the branch starting code. Files are under `C:\Dev\VIX-4056-Baseline\Original-2` and `C:\Dev\VIX-4056-Baseline\Candidate-2`. SHA-256 shows the editor CSV, network XML, editor universe file, and reversed-controller Wizard universe JSON match byte for byte. A full byte comparison of the 180,001,004-byte uncompressed editor FSEQ and 97,409-byte compressed reversed-controller Wizard FSEQ found exactly five differing bytes in each, all at offsets 24–28. The existing `FSEQCompressedWriter.WriteFileHeader` populates offsets 24–31 from `DateTime.Now.Ticks` for an identifier, so these expected timestamp-dependent differences do not affect frame data; all other bytes, including compressed data, match. The user confirmed that this pre-existing timestamp-derived identifier is an expected difference in FSEQ comparisons. Other formats still lack deterministic comparisons, and candidate lifecycle and upload observations remain unconfirmed.

Candidate lifecycle observations (2026-12-17): The user reports progress looked fine, cancellation worked in the Wizard and FPP upload, and partial files remained as in the baseline. Playback worked after successful exports from both routes and after Wizard cancellation. In the editor export dialog, closing during compressed FSEQ export caused the previously observed crash on a subsequent export; the user did not observe it when closing an uncompressed export, and using Stop allowed another export without a crash. These are observed differences in reproduction, not a proven cause. Updated [VIX-4060](https://vixenlights.atlassian.net/browse/VIX-4060) with the details. The user reports that completed candidate Direct Upload matched and the scheduler worked as before. Live lights are unavailable.

Remaining deterministic format comparisons (2026-12-17): The user added Falcon Player Effect, Falcon Player Sequence, Helix, Vixen 2 Routine, and Vixen 2 Sequence to `Original-2` and `Candidate-2`. SHA-256 comparison confirms each of those five sequence files and their corresponding network or universe configuration files match byte for byte. All seven format entries have now been compared with the deterministic sequence; the previously documented FSEQ 2.6+ timestamp identifier is the sole observed exception to literal whole-file equality.

Pre-change source evidence from `Export.ProcessExport`:

    commandList.AddRange(controller.Select(guid => _generator.State.GetCommandForOutput(guid)));
    UpdateState(commandList.ToArray());
    _generator.NextInterval();

## Interfaces and Dependencies


`Vixen.Cache.Sequence.SequenceIntervalGenerator` retains its public constructor and `State` property. Add the internal `CollectOutputState` init property and a nullable private `_UpdateState` return to support the export opt-out. `Vixen.Export.Export.DoExport` keeps its signature. `Export.FillPeriodData` is an internal method shared by `ProcessExport` and the xUnit fixture, using ordered output references, the existing command handler, and the existing byte list. `IExportWriter.WriteNextPeriodData(List<byte>)`, the command handler, writers, and project references remain in place.

Revision (2026-12-17). Added a UI-free core exporter parity milestone at the user's request. The new assertions cover the production writer payload while every-format file comparisons remain the end-to-end check.

Revision (2026-12-17). Recorded milestone 3 implementation, the duplicate-ID resolver, completed build and focused tests, and outstanding candidate application checks.

Revision (2026-12-17). Recorded candidate timings and the reproducible frame payload mismatch; milestone 3 remains open pending investigation.

Revision (2026-12-17). Recorded deterministic editor and reversed-controller Wizard comparisons, including the existing timestamp-derived FSEQ header differences.

Revision (2026-12-17). Recorded candidate cancellation and playback observations and updated VIX-4060 with the narrower reproduction.

Revision (2026-12-17). Recorded the user's confirmation that completed Direct Upload matched and the scheduler worked as before.

Revision (2026-12-17). Recorded matching deterministic exports and sidecars for the five remaining formats.

Revision (2026-12-17). Recorded the user's confirmation that preview works. The copied baseline profile is a temporary test fixture that the user intends to remove.

Revision (2026-12-17). The user confirmed that the FPP timestamp identifier is an expected difference. Marked milestone 3 complete with live-light testing unavailable and the pre-existing cancellation bug tracked separately.
