# VIX-4044 Retain preview selection after unlocking

## Purpose / Big Picture

In Preview Setup, hold Shift and click a visible locked prop to select it. After unlocking it, the same prop should still have its selection handles, so you can drag a handle to resize it or move it immediately. If you unlock a selection of several props, the same props should still be selected together so you can move or align them.

This ExecPlan is a living document maintained under `.agents/PLANS.md`. Keep `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` current. The source issue is [VIX-4044, Locked items lose their selection state after unlocking](https://vixenlights.atlassian.net/browse/VIX-4044).

## Progress

- [x] (2026-12-05 20:43Z) Read VIX-4044 and the Preview Setup visibility requirements, traced the unlock and selection paths, and designed the fix and regression coverage.
- [x] (2026-12-05 20:50Z) Approved the requirements, synchronized the Jira description for VIX-4044, and verified the saved content.
- [ ] Add and run the focused tests on the unfixed implementation.
- [ ] Apply the production change, run tests and Rider inspections, and validate the gestures in Preview Setup.
- [ ] Reconcile the Jira description and post verified validation results.

## Surprises & Discoveries

- `Unlock()` directly calls `DeSelectSelectedDisplayItem()` for both selected-item paths and clears `SelectedDisplayItems` in the list path. The deselect method calls `Shape.Deselect()` and nulls the single selection. Pressing a drag handle later uses that single selected item and `Shape.PointInSelectPoint(...)`.
- `Unlock(true)` and the setup form's separate Unlock All handler already retain visible selections. The latter changes the flags directly. These routes need a regression check for behavior, and VIX-4044 needs no command-routing change.
- `PreviewItemsLockUndoAction` copies the supplied items before the change. `Undo_Lock` restores the stored lock value on undo and inverts it on redo. Passing an already-unlocked prop in a mixed selection currently makes redo lock it. Retaining the selection also makes repeated Ctrl+U possible, so record only the props whose lock flag changes.
- VIX-3768 requires hidden locked props to be excluded from selection and editing. Unlocking a prop, turning on Hide Locked, then undoing the unlock will exercise that rule on a newly retained selection. See `docs/plans/preview/vix-3768-hide-locked-preview-shapes-requirements.md`.

## Decision Log

- Decision: Preserve selected item references and existing handle objects in place, then refresh commands through `OnSelectionChanged`. Rationale: Selection already contains the objects used for subsequent edits, and handle hit testing already has the points it needs. Date/Author: 2026-12-05, Codex.
- Decision: Keep the existing single-item and list selection forms. Rationale: Single-item handles serve resizing, while the list supports group actions such as moving and aligning. Date/Author: 2026-12-05, Codex.
- Decision: Save lock history only for selected items that transition from locked to unlocked. During lock undo/redo, reapply the existing hidden-selection cleanup before the final command refresh. Rationale: This keeps redo accurate for a mixed selection and prevents editing a retained item after it becomes hidden. Date/Author: 2026-12-05, Codex.
- Decision: Use test-driven development. Rationale: `SelectItemUnderPoint`, `Unlock`, and the public selection getters let xUnit test the real WinForms control on an STA thread without a production seam. STA means the Windows thread mode used by the control. Manual testing proves the actual gestures and painting. Date/Author: 2026-12-05, Codex.

## Outcomes & Retrospective

The design is ready for implementation. Jira was read for context. Source changes, Jira writes, build and test execution, and hands-on Preview Setup validation are pending the milestones below.

## Context and Orientation

The development environment is JetBrains Rider Air with Gortex MCP. `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs` is the WinForms canvas for Preview Setup. `VixenPreviewControl_MouseDown` passes the Shift modifier to `SelectItemUnderPoint` as `selectOverride`. `DisplayItemAtPoint` filters hidden items before applying the override. `SelectItemUnderPoint` stores a single item in `_selectedDisplayItem` and calls `Shape.Select(true)` to populate its draggable points. The canvas stores a selection of multiple items in `SelectedDisplayItems`, a `List<DisplayItem>`. `DisplayItem` wraps a prop and its shape. `RenderInForeground` draws items using their current selection and lock states.

`src/Vixen.Modules/Preview/VixenPreview/VixenPreviewSetup3.cs` owns the toolbar and Edit menu. Its `unlockButton_ButtonClick` calls `Unlock()`. The canvas context menu dispatches `Unlock` through `contextMenuStrip1_ItemClicked`. `OnKeyDown` sends Ctrl+U to `Unlock()` and Ctrl+N to `Unlock(true)`. The canvas's right-click path can select the item under the pointer before showing its menu, so use the toolbar, Edit menu or Ctrl+U for group-selection validation. `Preview_OnSelectionChanged` updates command states through `SetButtonEnabledState`, which also refreshes Hide Locked and group action commands.

`src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewBaseShape.cs` owns `Locked`, `Selected`, and the existing resize and rotation handles. `src/Vixen.Modules/Preview/VixenPreview/Undo/PreviewItemsLockUndoAction.cs` owns lock snapshots. `src/Vixen.Tests/Vixen.Tests.csproj` already references the preview module and provides xUnit and `Xunit.StaFact`. `src/Vixen.Tests/Preview/HideLockedPreviewTests.cs` covers existing visibility policy. `src/Vixen.Tests/Setup/MegatreePatchingOrderTests.cs` shows the project's `[StaFact]` convention.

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

### Milestone 2 — Write the regression tests first

Target Model Tier: Low-Reasoning / Fast

Add `src/Vixen.Tests/Preview/UnlockPreviewSelectionTests.cs` with the class below. Remove the Markdown block's four-space prefix and use tabs for C# indentation when adding the test file. It uses the existing xUnit arrangement and assertions. `WithPreview` runs a real control with distinct line bounds, which matters because the current undo action finds display items by their bounds. It installs the same `UndoManager` that the setup form normally sets. The reflection call accesses an existing internal setter and keeps production access unchanged. Start each test with its own data and manager, restore the static single selection in `finally`, and remove the disposed control's constructor-installed static event subscriptions. The control renders to a Windows handle, so run under the Windows test runner with all five tests on STA threads. No saved Vixen profile, hardware, or full application window is needed.

    using System.Reflection;
    using Common.Controls;
    using VixenModules.Preview.VixenPreview;
    using VixenModules.Preview.VixenPreview.Shapes;
    using Xunit;

    namespace Vixen.Tests.Preview;

    /// <summary>
    /// Verifies selection and editing state when unlocking props in Preview Setup.
    /// </summary>
    public sealed class UnlockPreviewSelectionTests
    {
        /// <summary>
        /// Verifies a single prop keeps the same editable handle and refreshes commands after unlocking.
        /// </summary>
        [StaFact]
        public void Unlock_KeepsSingleSelectionAndHandle()
        {
            var item = CreateLine(20, locked: true);
            WithPreview((preview, undo) =>
            {
                var point = new PreviewPoint(20, 20);
                preview.SelectItemUnderPoint(point, addToSelection: false, selectOverride: true);
                Assert.Same(item, preview.SingleItemSelected);
                var handle = item.Shape.PointInSelectPoint(point);
                Assert.NotNull(handle);
                var refreshCount = 0;
                preview.OnSelectionChanged += (_, _) =>
                {
                    refreshCount++;
                    Assert.Same(item, preview.SingleItemSelected);
                    Assert.False(item.Shape.Locked);
                };

                preview.Unlock();

                Assert.Same(item, preview.SingleItemSelected);
                Assert.True(item.Shape.Selected);
                Assert.Same(handle, item.Shape.PointInSelectPoint(point));
                Assert.Equal(1, refreshCount);
                Assert.Equal(1, undo.NumUndoable);
            }, item);
        }

        /// <summary>
        /// Verifies a mixed selection stays intact and redo changes only the original locked prop.
        /// </summary>
        [StaFact]
        public void Unlock_KeepsMixedSelectionAndTracksOnlyChangedLocks()
        {
            var locked = CreateLine(20, locked: true);
            var unlocked = CreateLine(50, locked: false);
            var outsideSelection = CreateLine(80, locked: true);
            WithPreview((preview, undo) =>
            {
                preview.SelectItemUnderPoint(new PreviewPoint(20, 20), addToSelection: true, selectOverride: true);
                preview.SelectItemUnderPoint(new PreviewPoint(20, 50), addToSelection: true, selectOverride: true);
                var selection = preview.SelectedDisplayItems;

                preview.Unlock();

                Assert.Same(selection, preview.SelectedDisplayItems);
                Assert.Collection(selection, item => Assert.Same(locked, item), item => Assert.Same(unlocked, item));
                Assert.Null(preview.SingleItemSelected);
                Assert.False(locked.Shape.Locked);
                Assert.False(unlocked.Shape.Locked);
                Assert.True(outsideSelection.Shape.Locked);
                Assert.Equal(1, undo.NumUndoable);
                undo.Undo();
                Assert.True(locked.Shape.Locked);
                Assert.False(unlocked.Shape.Locked);
                undo.Redo();
                Assert.False(locked.Shape.Locked);
                Assert.False(unlocked.Shape.Locked);
                Assert.True(outsideSelection.Shape.Locked);
            }, locked, unlocked, outsideSelection);
        }

        /// <summary>
        /// Verifies unlocking an already-unlocked selection preserves it and creates no history.
        /// </summary>
        [StaFact]
        public void Unlock_WhenSelectionIsAlreadyUnlocked_IsANoOp()
        {
            var item = CreateLine(20, locked: false);
            WithPreview((preview, undo) =>
            {
                preview.SelectItemUnderPoint(new PreviewPoint(20, 20), addToSelection: false, selectOverride: false);

                preview.Unlock();

                Assert.Same(item, preview.SingleItemSelected);
                Assert.Equal(0, undo.NumUndoable);
            }, item);
        }

        /// <summary>
        /// Verifies a relocked prop leaves the selection when hide mode makes it invisible.
        /// </summary>
        [StaFact]
        public void UndoUnlock_WhenHideLockedIsActive_RemovesRelockedPropFromSelection()
        {
            var item = CreateLine(20, locked: true);
            WithPreview((preview, undo) =>
            {
                var point = new PreviewPoint(20, 20);
                preview.SelectItemUnderPoint(point, addToSelection: false, selectOverride: true);
                preview.Unlock();
                preview.HideLockedDisplayItems = true;
                Assert.Same(item, preview.SingleItemSelected);

                undo.Undo();

                Assert.True(item.Shape.Locked);
                Assert.False(preview.IsDisplayItemVisibleOnCanvas(item));
                Assert.Null(preview.SingleItemSelected);
                Assert.Null(item.Shape.PointInSelectPoint(point));
                undo.Redo();
                Assert.True(preview.IsDisplayItemVisibleOnCanvas(item));
                Assert.Null(preview.SingleItemSelected);
            }, item);
        }

        /// <summary>
        /// Verifies Unlock All reveals hidden props while retaining the current visible selection.
        /// </summary>
        [StaFact]
        public void UnlockAll_RetainsVisibleSelectionWithoutSelectingRevealedProp()
        {
            var selected = CreateLine(20, locked: false);
            var hidden = CreateLine(50, locked: true);
            WithPreview((preview, _) =>
            {
                preview.HideLockedDisplayItems = true;
                preview.SelectItemUnderPoint(new PreviewPoint(20, 20), addToSelection: false, selectOverride: false);
                Assert.False(preview.IsDisplayItemVisibleOnCanvas(hidden));

                preview.Unlock(all: true);

                Assert.True(preview.HideLockedDisplayItems);
                Assert.True(preview.IsDisplayItemVisibleOnCanvas(hidden));
                Assert.Same(selected, preview.SingleItemSelected);
                Assert.False(hidden.Shape.Selected);
                Assert.Empty(preview.SelectedDisplayItems);
            }, selected, hidden);
        }

        private static DisplayItem CreateLine(int y, bool locked) => new()
        {
            Shape = new PreviewLine(new PreviewPoint(20, y), new PreviewPoint(60, y), 3, null, 1)
            {
                Locked = locked
            }
        };

        private static void WithPreview(Action<VixenPreviewControl, UndoManager> test, params DisplayItem[] items)
        {
            var previousSelection = VixenPreviewControl._selectedDisplayItem;
            using var preview = new VixenPreviewControl();
            try
            {
                var undo = new UndoManager();
                typeof(VixenPreviewControl).GetProperty("UndoManager", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(preview, undo);
                preview.OnSelectDisplayItem += (_, _) => { };
                preview.OnDeSelectDisplayItem += (_, _) => { };
                preview.Data = new VixenPreviewData { DisplayItems = [.. items] };
                test(preview, undo);
            }
            finally
            {
                VixenPreviewControl.PreviewItemsMovedNew -= preview.vixenpreviewControl_PreviewItemsMovedNew;
                VixenPreviewControl.PreviewItemsResizingNew -= preview.vixenpreviewControl_PreviewItemsResizingNew;
                VixenPreviewControl._selectedDisplayItem = previousSelection;
            }
        }
    }

Run Rider’s **Run file inspections** on the test file and check `get_file_problems`. Fix introduced issues and run the focused command under `Concrete Steps`. Expected red result is four failures and one pass. The single case fails at `Assert.Same` inside the refresh callback because deselection nulled the single item. The mixed case fails because the selection is empty. The already-unlocked case fails because its single selection is cleared. The hide-and-undo case fails at its pre-undo selection assertion. Unlock All passes as a control case. A build error, control initialization error, or unrelated assertion failure calls for repairing the test setup within this milestone. Production files must stay untouched during the red phase. Review `git status` and include a commit message prepared with the repository `commit-msg` skill in the milestone handoff.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Preserve the live selection in the canvas

Target Model Tier: Mid-Reasoning

Edit `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs`. Use the `dotnet-best-practices` and `csharp-docs` skills. In `public void Unlock(bool all = false)`, keep the visibility filter at entry and the existing `all` branch. In the list branch, materialize only selected items with `Shape.Locked` into a local `List<DisplayItem>`. If the list is empty, return. Give the existing `PreviewItemsLockUndoAction` the changed items before changing their flags, then clear `Locked` on those items. Keep the original `SelectedDisplayItems` and its order. Call `OnSelectionChanged?.Invoke(this, EventArgs.Empty)` after the flag changes, then `EndUpdate()`.

In the single-item branch, match `_selectedDisplayItem` only when its shape is locked. Register the existing single-item undo action before clearing the flag. Keep `_selectedDisplayItem`, its `Shape.Selected` flag, and its existing drag points. Send the same notification and repaint as the list branch. Use the existing selection precedence, where the nonempty list branch wins. Empty and already-unlocked selections should produce no extra history. Call neither `DeSelectSelectedDisplayItem` nor selection setters on a successful selected-item unlock. Document that `Unlock` retains visible selection and describe the optional `all` argument.

In `public void Undo_Lock(List<DisplayItem> ChangedPreviewItems, bool undo = true)`, retain the existing flag restoration. After the loop call `RemoveHiddenDisplayItemsFromSelection()`, then notify `OnSelectionChanged` and repaint so visibility-dependent commands see the final state. The cleanup may also emit a notification when it removes the single item. The final notification covers removal from the list and lock-state changes with unchanged selection. Keep the existing geometry-based item lookup and document the arguments and visibility cleanup. `Undo_Lock` makes a reappearing item visible without restoring a former selection. Keep the existing `Lock()` behavior and the two Unlock All routes. `VixenPreviewSetup3.cs`, the designer files, shapes, and the undo action class serve as verification references for this change.

Use `change(operation:"impact")` on the listed production symbols before the Gortex edit. After the edit, run `change(operation:"detect")` and use the returned IDs for `tests`, `guards`, and `contract` in the Gortex change tool. Run Rider’s **Run file inspections** and `get_file_problems` on the modified control. Fix only introduced issues. Build and run the tests under `Concrete Steps`, then complete the Preview Setup checks in `Validation and Acceptance`. Expect five focused passes and a green broader preview test run. Review `git status` and include a commit message prepared with the repository `commit-msg` skill in the milestone handoff.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — Record validation on Jira

Target Model Tier: Low-Reasoning / Fast

With authorization to update the issue, read `VIX-4044` through `mcp__atlassian__getJiraIssue` with `cloudId = "https://vixenlights.atlassian.net"`, `issueIdOrKey = "VIX-4044"`, and `fields = ["summary", "description"]`. If the final verified behavior or test plan differs from milestone 1, call `mcp__atlassian__editJiraIssue` with those same site and issue parameters, `contentFormat = "markdown"`, and `fields = { "description": <revised milestone 1 payload> }`. Preserve other issue content and the current status.

Post results using `mcp__atlassian__addOrEditJiraIssueComment` with the same site and issue parameters, `contentFormat = "markdown"`, and `commentBody` set to the payload below. Replace bracketed text with observed results and list any unrun check and its reason. Check for an existing identical completion comment before posting to avoid duplicates. Verify the final text with `mcp__atlassian__listJiraIssueComments` using the same site and issue parameters.

    Preview Setup keeps the same props selected after Unlock. A single prop keeps its resize handles, and a selection of several props is ready to move or align.

    - Focused selection tests: [record result and count].
    - Preview regression tests: [record result and count].
    - Preview Setup checks: [record the shortcuts, commands, and gestures verified].

Update the plan’s living sections with the observed results. If repository files change, review `git status` and include a commit message prepared with the repository `commit-msg` skill in the milestone handoff.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Run from `C:\Dev\Vixen` or the root of the working checkout in a Visual Studio Developer PowerShell with the solution's C++ toolset and .NET 10 installed. Use full MSBuild to build the test target before invoking the .NET test runner because `QMLibrary` and `LiquidFunWrapper` are C++/CLI dependencies.

    git status --short --branch
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter "FullyQualifiedName~Vixen.Tests.Preview.UnlockPreviewSelectionTests"
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter "FullyQualifiedName~Vixen.Tests.Preview"
    git diff --check

The focused run should report total 5, failed 4 before the fix and total 5, failed 0 afterward. In the implementation milestone run the focused command first, then run the broader Preview namespace command and record its discovered and passed counts. The tests check the editing state used by the canvas. The manual test checks what the user sees and can drag.

## Validation and Acceptance

Open `Vixen.Application` in Rider, run its x64 configuration, and open Preview Setup in a disposable practice profile. Create or use at least three separated props. A line with an endpoint handle makes resizing easy to observe. Save the manual results in this plan.

1. Select a line and lock it. Dismiss the one-time lock hint if shown, then hold Shift and click the now-locked line. Confirm the line displays selection handles. Click toolbar Unlock and drag the existing endpoint immediately. Confirm the line resizes without a new selection gesture and the Lock command is now available. Repeat from a fresh locked selection with Edit > Unlock and with Ctrl+U. Repeat by Shift-right-clicking a visible locked prop and choosing Unlock from the canvas context menu.
2. Lock two items and leave a third unlocked. Select one locked prop plus the unlocked prop with Shift-assisted marquee selection or Ctrl+Shift additive selection. Use toolbar Unlock. Confirm that group selection remains, the unselected locked prop stays locked, and an align command or a drag acts on the retained group. With a fresh mixed selection, undo and redo the unlock before resizing or moving anything. Confirm undo relocks the previously locked prop and redo unlocks it again while the previously unlocked prop stays unlocked.
3. With a visible unlocked prop selected, enable Hide Locked while another prop is locked. Run Unlock All from the toolbar or Edit menu, then repeat with Ctrl+N on a fresh setup. Confirm the hidden prop reappears without joining the selection, the selected prop retains its handles, and the toggle still reads Show Locked.
4. Unlock a selected locked prop while Hide Locked is off. Turn Hide Locked on, then undo the unlock. The prop should disappear and cease to be the current edit target. Redo the unlock and confirm it reappears unselected. Normal click and Shift-click should still respect whether a prop is currently visible.

## Idempotence and Recovery

Re-run tests against a fresh build after every code edit, so `--no-build` exercises the intended binary. Use a fresh practice profile or restore the practice geometry and lock state before each manual case. Preserve any existing working-tree changes. Jira description edits can be retried with the same reviewed text. Read the comments after an uncertain post before sending another. Record environment failures separately from assertion outcomes before retrying.

## Artifacts and Notes

Gortex confirmed the following production targets. The impact graph listed keyboard, canvas context-menu, setup, and undo consumers. The deeper traversal was truncated and reported zero linked tests, so the plan validates those entry points and adds focused coverage.

    Vixen/src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs::VixenPreviewControl.Unlock
    Vixen/src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs::VixenPreviewControl.Undo_Lock

The Rider Air connection did not expose the attempted `find_tests` command. Test targets were checked against Gortex-indexed source and the test project. The commands above provide repeatable test execution, and Rider inspections are required for each C# milestone.

## Interfaces and Dependencies

Keep `VixenModules.Preview.VixenPreview.VixenPreviewControl.Unlock(bool all = false)` and `VixenModules.Preview.VixenPreview.VixenPreviewControl.Undo_Lock(List<DisplayItem> ChangedPreviewItems, bool undo = true)` as `public void` methods. The lock change uses `VixenModules.Preview.VixenPreview.Shapes.DisplayItem`, the existing `PreviewItemsLockUndoAction`, and `Common.Controls.UndoManager`. Selection remains transient canvas state. The serialized `Locked` flag remains the existing property on `PreviewBaseShape`. No new public API, project reference, package, or data migration is required.
