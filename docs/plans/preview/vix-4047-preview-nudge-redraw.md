# Redraw singly selected preview items when nudged (VIX-4047)

Maintain this living ExecPlan according to `.agents/PLANS.md`. The issue is [VIX-4047](https://vixenlights.atlassian.net/browse/VIX-4047). The development environment is JetBrains Rider Air with Gortex code navigation and Rider file inspections.

## Purpose / Big Picture

In Preview Setup, users position props with the arrow keys. After the fix, a singly selected prop and its selection handles should appear at the new position after each arrow key press, before the user clicks another item or otherwise refreshes the canvas. To see the improvement, select one prop by clicking it at 100% zoom and tap each arrow key while keeping the mouse still.

## Progress

- [x] (2026-12-13 20:23Z) Reviewed Jira, recorded the user's local reproduction and production-build confirmation, and traced the movement and repaint paths with Gortex.
- [x] (2026-12-13 20:23Z) Defined the proposed fix and manual validation.
- [x] (2026-12-13 20:27Z) Synchronized the Jira description for VIX-4047, preserving the reported symptom and adding the scope and acceptance criteria.
- [x] (2026-12-13) Applied and inspected the targeted fix; manual validation confirmed that nudging refreshes and redraws both single and multiple selections, resolving the bug.
- [x] (2026-12-13) Updated VIX-4047's aligned Jira description and added the manual-validation comment (comment 40693); Jira validation is complete.

## Surprises & Discoveries

- `VixenPreviewControl.OnKeyDown` handles each arrow separately. In every direction the `_selectedDisplayItem` branch calls `Shape.Nudge` and skips `EndUpdate()`. The `SelectedDisplayItems` branch already calls `EndUpdate()` once after moving the visible selected items. This explains why a direct single selection can look stationary even though subsequent selection changes reveal the updated position.
- `EndUpdate()` clears `_holdRender` and calls `RenderInForeground()`. `SelectItemUnderPoint` already ends in `EndUpdate()` after selecting an item, giving the reported click-to-refresh behavior a direct source path.
- Gortex impact analysis returned a lower bound with no linked test files. The defect is observable at the WinForms canvas paint boundary.

## Decision Log

- 2026-12-13, Codex. Call the existing `EndUpdate()` immediately after each single-selection nudge. This keeps the patch within the four affected branches and uses the same redraw path as multi-selection. One redraw per nudge is sufficient.
- 2026-12-13, Codex. Use manual UI verification with a Release build. The regression is the timing of the WinForms repaint, which a unit test of coordinate movement would miss. The .NET and C# async guidance support keeping the redraw on the UI thread inside the existing override. Apply the C# XML documentation skill to the changed protected method.

## Outcomes & Retrospective

The code explained the reproduced symptom and identified one production method to change. The targeted fix was applied and manually validated: nudging now refreshes and redraws both singly and multiply selected items. The bug is resolved, and the validation has been recorded in Jira.

## Context and Orientation

`src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs` contains the WinForms Preview Setup canvas in namespace `VixenModules.Preview.VixenPreview`. `VixenPreviewControl_PreviewKeyDown` marks the four arrow keys as input keys, so they can reach `OnKeyDown`. `SelectItemUnderPoint` sets `_selectedDisplayItem` for direct single selection. The `SelectedDisplayItems` collection represents the separate list-based selection path. `Shape.Nudge(int, int)` performs the existing movement. `EndUpdate()` calls `RenderInForeground()`, which draws visible props and selection indicators from their current state and presents the resulting image on the canvas.

## Plan of Work

### Milestone 1 — Synchronize the Jira requirements

**Target Model Tier: Low-Reasoning / Fast**

When Jira changes are authorized, fetch the current description with `mcp__atlassian__getJiraIssue` using `cloudId: vixenlights.atlassian.net` and `issueIdOrKey: VIX-4047`. Preserve any requirements added since this plan was written. Call `mcp__atlassian__editJiraIssue` with those same IDs, `contentFormat: markdown`, and `fields: [{ key: description, value: <Markdown below> }]`.

    ## Summary

    In Preview Setup, arrow keys move a selected item, but its position on the canvas can stay stale until another action refreshes the view. Show the item's updated position after each arrow key press.

    ## Scope

    - Update the canvas immediately when nudging one selected preview item.
    - Preserve existing movement for multiple selected items.

    ## Acceptance Criteria

    - Given one item selected by clicking it on the canvas, when the user presses any arrow key, then the item and its selection handles display at the updated position without another action.
    - Given multiple items selected, when the user presses an arrow key, then the selected items continue to redraw together at the updated positions.
    - Given no item selected, when the user presses an arrow key, then no item moves.

    Verify in a test profile with each arrow direction, a short sequence of repeated presses, and a multi-item selection.

Read back the description and verify that it preserves the original symptom and contains the acceptance criteria. **STOP HERE for manual review and commit execution before proceeding.**

### Milestone 2 — Restore the single-selection redraw

**Target Model Tier: Mid-Reasoning**

In `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs`, modify `VixenModules.Preview.VixenPreview.VixenPreviewControl.OnKeyDown`, whose signature is `protected override async void OnKeyDown(KeyEventArgs e)`. For each of `Keys.Up`, `Keys.Down`, `Keys.Right`, and `Keys.Left`, add braces around the existing `_selectedDisplayItem != null` body and add `EndUpdate();` immediately after `Shape.Nudge(...)` in that body. Preserve the offsets `(0, -1)`, `(0, 1)`, `(1, 0)`, and `(-1, 0)` respectively. Each multi-selection branch keeps its existing single redraw after its filtered loop. Preserve positioning, selection, no-selection behavior, handling of modifiers, the `e.Handled` assignments, the `base.OnKeyDown(e)` call, and unrelated shortcuts. Add an XML `<inheritdoc/>` and a `<remarks>` describing the arrow-key redraw for a selected item. Keep the existing async override and its Escape path intact.

Run Gortex impact and obtain editing context before the edit. Apply the scoped change with Gortex, then run change detection and use the returned symbol IDs for the tests, guards, and contract queries. Run Rider's **Run file inspections** on `VixenPreviewControl.cs` with reformatting disabled, using `get_file_problems` or the available Rider file-inspection hook. Resolve diagnostics and `.editorconfig` violations introduced on changed lines. Run the build and manual checks below. For the milestone handoff, report the validation evidence and use the `commit-msg` skill to provide a suggested commit message. **STOP HERE for manual review and commit execution before proceeding.**

**Status — Complete (2026-12-13):** Manual validation confirmed that nudging refreshes and redraws both single and multiple selections. The reported redraw bug is resolved.

### Milestone 3 — Record the validation in Jira

**Target Model Tier: Low-Reasoning / Fast**

When Jira changes are authorized, read VIX-4047 and align the description with the verified behavior if acceptance criteria changed. Use the same edit parameters as Milestone 1 and preserve any intervening edits. After successful validation, call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId: vixenlights.atlassian.net`, `issueIdOrKey: VIX-4047`, `contentFormat: markdown`, and `commentBody` set to the following, adjusted to reflect the actual observations.

    Verified in a Release build with a local test profile. In Preview Setup, a singly selected item and its handles redraw after each arrow press in all four directions. Repeated nudges stay visible, multi-selection still redraws, and arrows with no selection move nothing.

Verified the validation comment appears once (Jira comment 40693); no validation gaps were reported. **STOP HERE for manual review and commit execution before proceeding.**

**Status — Complete (2026-12-13):** VIX-4047 already had the aligned description. Added one public validation comment confirming the single- and multiple-selection redraw behavior.

## Concrete Steps

Run these commands from `C:\Dev\Vixen` in a Visual Studio Developer PowerShell with full MSBuild and the installed C++ toolset. Check the working tree before editing. Use the Release configuration to match the build in which the reporter's symptom was confirmed.

    git status --short --branch
    msbuild Vixen.sln -m -restore -t:Build -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    git diff --check

The build should exit successfully and produce the application under `Release/Output/`. `git diff --check` should exit successfully with no output. Launch the built `VixenApplication.exe` and use the existing test profile or a disposable copy. Keep the production profile out of the test.

## Validation and Acceptance

Before implementation, use the known reproducing build and profile. Open Preview Setup, select one visibly distinct prop by clicking it directly (without Ctrl), and hold the mouse still. At 100% zoom tap Right once, pause, then click another prop. The baseline symptom is a stale canvas until the click, at which point the first prop appears at its new position. Capture the same sequence after the fix and verify the redraw now appears before any click or mouse motion.

In the fixed build, tap Up, Down, Left, and Right individually and pause between presses. The prop and handles follow each press, an opposite pair returns them to their starting position, and the previous position leaves no visual trail. Tap Right several times and hold it briefly to check key repeat. Ctrl-click another prop to form a multi-selection, then check that both props move and redraw together while keeping their relative positions. Click an empty area to clear selection and verify arrow presses move no prop. Repeat one single-selection run in a zoomed, scrolled canvas if the profile supports it to exercise the existing viewport rendering path.

Automated unit tests are omitted because the acceptance criterion is a visible repaint through the WinForms input and drawing path. The Release build, Rider inspection, and test-profile checks are the validation for this scoped change.

## Idempotence and Recovery

Repeat the UI checks in the disposable profile or restore original prop positions with the opposite arrow keys. If the issue persists in the patched build, put breakpoints on the single-selection `Shape.Nudge` and `EndUpdate()` calls to confirm the running executable contains the patch, that the selected item enters the expected branch, and that the redraw reaches `RenderInForeground()`. Recheck the build output path before investigating a second cause. In Jira, read current content before writing and check for an existing validation comment before retrying an add.

## Artifacts and Notes

Record the build command and result plus the baseline and fixed-build observations. Include the profile or prop type and zoom if they matter to reproduction. During planning, `git status --short --branch` showed the pre-existing untracked `.claude/settings.local.json` and warnings that Git could not read the global ignore file. Keep that untracked file outside the plan and fix.

## Interfaces and Dependencies

The implementation uses the existing `protected override async void OnKeyDown(KeyEventArgs e)` and `internal void EndUpdate()` on `VixenPreviewControl`. The movement offsets, stored coordinates, selection model, build dependencies, and public API signatures stay as they are. The fix requires only the existing UI-thread draw path.
