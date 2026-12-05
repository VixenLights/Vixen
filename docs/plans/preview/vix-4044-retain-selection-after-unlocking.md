# VIX-4044 Retain preview selection after unlocking

## Purpose / Big Picture

In Preview Setup, hold Shift and click a visible locked prop to select it. After unlocking it, the same prop should still have its selection handles, so you can drag a handle to resize it or move it immediately. If you unlock a selection of several props, the same props should still be selected together so you can move or align them.

This ExecPlan is a living document maintained under `.agents/PLANS.md`. Keep `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` current. The source issue is [VIX-4044, Locked items lose their selection state after unlocking](https://vixenlights.atlassian.net/browse/VIX-4044).

## Progress

- [x] (2026-12-05 20:43Z) Read VIX-4044 and the Preview Setup visibility requirements, traced the unlock and selection paths, and designed the fix and regression coverage.
- [x] (2026-12-05 20:50Z) Approved the requirements, synchronized the Jira description for VIX-4044, and verified the saved content.
- [x] (2026-12-05 21:10Z) Assessed the attempted unit tests and removed the draft from compilation. Use manual regression checks and the existing Preview suite.
- [x] (2026-12-05 21:15Z) Applied the production change and built the Release x64 test target; the existing Preview suite passed 63 of 63 tests.
- [x] (2026-12-05 21:30Z) Ran Rider inspections and validated all four gesture scenarios in Preview Setup; all manual checks passed.
- [x] (2026-12-05 21:30Z) Reconciled the Jira description and posted the verified validation results to VIX-4044.

## Surprises & Discoveries

- `Unlock()` directly calls `DeSelectSelectedDisplayItem()` for both selected-item paths and clears `SelectedDisplayItems` in the list path. The deselect method calls `Shape.Deselect()` and nulls the single selection. Pressing a drag handle later uses that single selected item and `Shape.PointInSelectPoint(...)`.
- `Unlock(true)` and the setup form's separate Unlock All handler already retain visible selections. The latter changes the flags directly. These routes need a regression check for behavior, and VIX-4044 needs no command-routing change.
- `PreviewItemsLockUndoAction` copies the supplied items before the change. `Undo_Lock` restores the stored lock value on undo and inverts it on redo. Passing an already-unlocked prop in a mixed selection currently makes redo lock it. Retaining the selection also makes repeated Ctrl+U possible, so record only the props whose lock flag changes.
- VIX-3768 requires hidden locked props to be excluded from selection and editing. Unlocking a prop, turning on Hide Locked, then undoing the unlock will exercise that rule on a newly retained selection. See `docs/plans/preview/vix-3768-hide-locked-preview-shapes-requirements.md`.
- Even when the test set selection fields directly, the draft constructed the WinForms canvas and a window handle, set the internal undo manager, and replaced application node state through reflection. The decision to clear selection lives in `Unlock()` on that control. Testing a shape's `Locked` property alone would still pass if `Unlock()` cleared its selection.

## Decision Log

- Decision: Preserve selected item references and existing handle objects in place, then refresh commands through `OnSelectionChanged`. Rationale: Selection already contains the objects used for subsequent edits, and handle hit testing already has the points it needs. Date/Author: 2026-12-05, Codex.
- Decision: Keep the existing single-item and list selection forms. Rationale: Single-item handles serve resizing, while the list supports group actions such as moving and aligning. Date/Author: 2026-12-05, Codex.
- Decision: Save lock history only for selected items that transition from locked to unlocked. During lock undo/redo, reapply the existing hidden-selection cleanup before the final command refresh. Rationale: This keeps redo accurate for a mixed selection and prevents editing a retained item after it becomes hidden. Date/Author: 2026-12-05, Codex.
- Decision: The initial plan proposed test-driven development through the real WinForms control. Rationale: The public selection methods appeared sufficient to exercise the command without changing production access. Date/Author: 2026-12-05, Codex.
- Decision: Skip new unit tests for selection retention and require the manual Preview Setup regression scenarios. Rationale: The attempted fixture showed that direct coverage needs fragile UI and application-state setup even for one assertion. The shortest meaningful check is to Shift-click a locked prop, unlock it, and immediately drag an existing handle. The existing Preview suite still checks adjacent behavior. Date/Author: 2026-12-05 21:10Z, Codex.

## Outcomes & Retrospective

The Jira requirements are synchronized. The fixture investigation is complete and the unfinished test file is outside the compiled project. The production fix, Release x64 test build, existing Preview suite, and all four manual Preview Setup scenarios are complete. The verified results were posted to VIX-4044.

## Context and Orientation

The development environment is JetBrains Rider Air with Gortex MCP. `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs` is the WinForms canvas for Preview Setup. `VixenPreviewControl_MouseDown` passes the Shift modifier to `SelectItemUnderPoint` as `selectOverride`. `DisplayItemAtPoint` filters hidden items before applying the override. `SelectItemUnderPoint` stores a single item in `_selectedDisplayItem` and calls `Shape.Select(true)` to populate its draggable points. The canvas stores a selection of multiple items in `SelectedDisplayItems`, a `List<DisplayItem>`. `DisplayItem` wraps a prop and its shape. `RenderInForeground` draws items using their current selection and lock states.

`src/Vixen.Modules/Preview/VixenPreview/VixenPreviewSetup3.cs` owns the toolbar and Edit menu. Its `unlockButton_ButtonClick` calls `Unlock()`. The canvas context menu dispatches `Unlock` through `contextMenuStrip1_ItemClicked`. `OnKeyDown` sends Ctrl+U to `Unlock()` and Ctrl+N to `Unlock(true)`. The canvas's right-click path can select the item under the pointer before showing its menu, so use the toolbar, Edit menu or Ctrl+U for group-selection validation. `Preview_OnSelectionChanged` updates command states through `SetButtonEnabledState`, which also refreshes Hide Locked and group action commands.

`src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewBaseShape.cs` owns `Locked`, `Selected`, and the existing resize and rotation handles. `src/Vixen.Modules/Preview/VixenPreview/Undo/PreviewItemsLockUndoAction.cs` owns lock snapshots. `src/Vixen.Tests/Preview/HideLockedPreviewTests.cs` covers existing visibility policy. The Preview tests are in `src/Vixen.Tests/Vixen.Tests.csproj`.

## Plan of Work

### Milestone 1 — Sync the Jira issue specification

Target Model Tier: Low-Reasoning / Fast

With authorization to update the issue, call `mcp__atlassian__editJiraIssue` with `cloudId = "https://vixenlights.atlassian.net"`, `issueIdOrKey = "VIX-4044"`, `contentFormat = "markdown"`, and `fields = { "description": <payload below> }`. If the issue description has changed since this plan was drafted, preserve any new requirements and reconcile them with the payload. Verify with `mcp__atlassian__getJiraIssue` using the same site and issue key and `fields = ["summary", "description"]`.

    ## Summary

    In Preview Setup, unlocking props selected with Shift clears their selection. Keep the current selection so the user can resize, move, or continue editing immediately after unlocking.

    ## Scope

    - Preserve selection through the Unlock command in Preview Setup.
    - Keep Hide Locked behavior and the existing editing controls for single props and selections of several props.

    ## Acceptance Criteria

    - Given a visible locked prop with selection handles, when the user unlocks it, then its handles remain available and the user can resize it immediately.
    - Given a selection of several props that includes a locked prop, when the user unlocks the selection, then the same props remain selected and can be moved or aligned together.
    - Given Hide Locked is active, when Unlock All reveals previously hidden props, then the visible selection is preserved and the revealed props appear unselected.
    - Given an unlocked prop is still selected and would be hidden when it is locked, when the user undoes the unlock, then it becomes hidden and leaves the selection.

    ## Test Plan

    - Exercise Unlock from the toolbar, Edit menu, canvas context menu, and Ctrl+U where available. Drag an existing handle immediately after unlocking a single prop.
    - Unlock and move a mixed selection, and verify lock states through undo and redo. Verify selection and visibility with Hide Locked and Unlock All.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Review the attempted unit-test fixture (closed)

Target Model Tier: Mid-Reasoning

The attempted fixture required the real WinForms control, application node state, and internal undo wiring. The test-first milestone is closed with the decision to validate the regression in Preview Setup. The untracked draft was moved out of the project so it cannot enter the test build.

Stop after reviewing the plan diff and preparing a `VIX-4044` commit message with the repository `commit-msg` skill. STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Preserve the live selection in the canvas

Target Model Tier: Mid-Reasoning

Edit `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs`. Use the `dotnet-best-practices` and `csharp-docs` skills. In `public void Unlock(bool all = false)`, keep the visibility filter at entry and the existing `all` branch. In the list branch, materialize only selected items with `Shape.Locked` into a local `List<DisplayItem>`. If the list is empty, return. Give the existing `PreviewItemsLockUndoAction` the changed items before changing their flags, then clear `Locked` on those items. Keep the original `SelectedDisplayItems` and its order. Call `OnSelectionChanged?.Invoke(this, EventArgs.Empty)` after the flag changes, then `EndUpdate()`.

In the single-item branch, match `_selectedDisplayItem` only when its shape is locked. Register the existing single-item undo action before clearing the flag. Keep `_selectedDisplayItem`, its `Shape.Selected` flag, and its existing drag points. Send the same notification and repaint as the list branch. Use the existing selection precedence, where the nonempty list branch wins. Empty and already-unlocked selections should produce no extra history. Call neither `DeSelectSelectedDisplayItem` nor selection setters on a successful selected-item unlock. Document that `Unlock` retains visible selection and describe the optional `all` argument.

In `public void Undo_Lock(List<DisplayItem> ChangedPreviewItems, bool undo = true)`, retain the existing flag restoration. After the loop call `RemoveHiddenDisplayItemsFromSelection()`, then notify `OnSelectionChanged` and repaint so visibility-dependent commands see the final state. The cleanup may also emit a notification when it removes the single item. The final notification covers removal from the list and lock-state changes with unchanged selection. Keep the existing geometry-based item lookup and document the arguments and visibility cleanup. `Undo_Lock` makes a reappearing item visible without restoring a former selection. Keep the existing `Lock()` behavior and the two Unlock All routes. `VixenPreviewSetup3.cs`, the designer files, shapes, and the undo action class serve as verification references for this change.

Use `change(operation:"impact")` on the listed production symbols before the Gortex edit. After the edit, run `change(operation:"detect")` and use the returned IDs for `tests`, `guards`, and `contract` in the Gortex change tool. Run Rider’s **Run file inspections** and `get_file_problems` on the modified control. Fix only introduced issues. Build and run the existing Preview tests under `Concrete Steps`, then complete the Preview Setup checks in `Validation and Acceptance`. Record the existing suite's discovered and passed counts and each manual outcome. Review `git status` and the diff on the modified files. Prepare a `VIX-4044` commit message with the repository `commit-msg` skill.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — Record validation on Jira

Target Model Tier: Low-Reasoning / Fast

With authorization to update the issue, read `VIX-4044` through `mcp__atlassian__getJiraIssue` with `cloudId = "https://vixenlights.atlassian.net"`, `issueIdOrKey = "VIX-4044"`, and `fields = ["summary", "description"]`. If the final verified behavior or manual test plan differs from milestone 1, call `mcp__atlassian__editJiraIssue` with those same site and issue parameters, `contentFormat = "markdown"`, and `fields = { "description": <revised milestone 1 payload> }`. Preserve other issue content and the current status.

Post results using `mcp__atlassian__addOrEditJiraIssueComment` with the same site and issue parameters, `contentFormat = "markdown"`, and `commentBody` set to the payload below. Replace bracketed text with observed results and list any unrun check and its reason. Check for an existing identical completion comment before posting to avoid duplicates. Verify the final text with `mcp__atlassian__listJiraIssueComments` using the same site and issue parameters.

    Preview Setup keeps the same props selected after Unlock. A single prop keeps its resize handles, and a selection of several props is ready to move or align.

    - Preview Setup checks: [record the commands and gestures verified, including immediate resize].
    - Existing Preview tests: [record result and count].
    - The unlock interaction was covered by the Preview Setup checks.

Update the plan’s living sections with the observed results. If repository files change, review `git status` and the diff on those files. Prepare a `VIX-4044` commit message with the repository `commit-msg` skill.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Run from `C:\Dev\Vixen` or the root of the working checkout in a Visual Studio Developer PowerShell with the solution's C++ toolset and .NET 10 installed. Use full MSBuild to build the test target before invoking the .NET test runner because `QMLibrary` and `LiquidFunWrapper` are C++/CLI dependencies.

    git status --short --branch
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter "FullyQualifiedName~Vixen.Tests.Preview"
    git diff --check

Expect the Release x64 build and the existing Preview tests to pass. Record the discovered and passed counts. Use the manual checks below for selection retention and editing behavior.

## Validation and Acceptance

Open `Vixen.Application` in Rider, run its x64 configuration, and open Preview Setup in a disposable practice profile. Create or use at least three separated props. A line with an endpoint handle makes resizing easy to observe. Save the manual results in this plan.

1. Select a line and lock it. Dismiss the one-time lock hint if shown, then hold Shift and click the now-locked line. Confirm the line displays selection handles. Click toolbar Unlock and drag the existing endpoint immediately. Confirm the line resizes without a new selection gesture and the Lock command is now available. Repeat from a fresh locked selection with Edit > Unlock and with Ctrl+U. Repeat by Shift-right-clicking a visible locked prop and choosing Unlock from the canvas context menu.
2. Lock two items and leave a third unlocked. Select one locked prop plus the unlocked prop with Shift-assisted marquee selection or Ctrl+Shift additive selection. Use toolbar Unlock. Confirm that group selection remains, the unselected locked prop stays locked, and an align command or a drag acts on the retained group. With a fresh mixed selection, undo and redo the unlock before resizing or moving anything. Confirm undo relocks the previously locked prop and redo unlocks it again while the previously unlocked prop stays unlocked.
3. With a visible unlocked prop selected, enable Hide Locked while another prop is locked. Run Unlock All from the toolbar or Edit menu, then repeat with Ctrl+N on a fresh setup. Confirm the hidden prop reappears without joining the selection, the selected prop retains its handles, and the toggle still reads Show Locked.
4. Unlock a selected locked prop while Hide Locked is off. Turn Hide Locked on, then undo the unlock. The prop should disappear and cease to be the current edit target. Redo the unlock and confirm it reappears unselected. Normal click and Shift-click should still respect whether a prop is currently visible.

## Idempotence and Recovery

Re-run existing tests against a fresh build after code edits so `--no-build` exercises the intended binary. Use a fresh practice profile or restore the practice geometry and lock state before each manual case. Preserve any existing working-tree changes. Jira description edits can be retried with the same reviewed text. Read the comments after an uncertain post before sending another. Record environment failures separately from assertion outcomes before retrying.

## Artifacts and Notes

Gortex confirmed the following production targets and identified keyboard, canvas context-menu, setup, and undo consumers. The existing Preview suite covers adjacent behavior. Manual gestures exercise the affected command routes.

    Vixen/src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs::VixenPreviewControl.Unlock
    Vixen/src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs::VixenPreviewControl.Undo_Lock

## Interfaces and Dependencies

Keep `VixenModules.Preview.VixenPreview.VixenPreviewControl.Unlock(bool all = false)` and `VixenModules.Preview.VixenPreview.VixenPreviewControl.Undo_Lock(List<DisplayItem> ChangedPreviewItems, bool undo = true)` as `public void` methods. The lock change uses `VixenModules.Preview.VixenPreview.Shapes.DisplayItem`, the existing `PreviewItemsLockUndoAction`, and `Common.Controls.UndoManager`. Selection remains transient canvas state. The serialized `Locked` flag remains the existing property on `PreviewBaseShape`. No new public API, project reference, package, or data migration is required.

## Revision Note

2026-12-05 21:10Z. Closed the proposed unit-test milestone after the attempted fixture showed that even one meaningful assertion depends on the live canvas and application state. The manual resize check now supplies direct regression coverage, supported by the existing Preview suite.

2026-12-05 21:30Z. User-confirmed Rider inspections and all four Preview Setup validation scenarios passed. The existing Preview suite passed 63 of 63 tests. Posted the completion results to VIX-4044 in comment 40655.
