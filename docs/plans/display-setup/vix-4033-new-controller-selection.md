# Select only the new controller after adding one in Display Setup (VIX-4033)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root. Issue: https://vixenlights.atlassian.net/browse/VIX-4033.


## Purpose / Big Picture


In Display Setup, the Controllers pane lists every output controller. When a user adds a new controller while another controller is selected, the pane should show only the new controller as selected. Today, both controllers appear highlighted. When the user then clicks a third controller, the original one stays highlighted and only clears after the user clicks it directly. This misleads the user about what Configure, Delete, Start, Stop, and the patching pane will act on.

After this change, adding a controller leaves exactly one highlighted controller: the new one. A later unmodified click selects only the clicked node. Ctrl+click and Shift+click keep their normal multi-select behavior, and a Shift+click range starts from the new controller. The reporter used a DDP controller. The maintainer reproduced the problem locally. The defect is in shared tree code, so it affects every controller type.


## Progress


- [x] (2026-12-29) Read VIX-4033 (no comments, no attachments), `.agents/PLANS.md`, the analyze-and-plan-issue skill, `ControllerTree`, `MultiSelectTreeview`, `SetupControllersSimple`, and the VIX-4004 plan that fixed the same class of defect elsewhere in `ControllerTree`.
- [x] (2026-12-29) Identified the root cause in `ControllerTree.AddControllerToTree(IControllerDevice)` and wrote this plan.
- [x] (2026-12-29) Reviewed the other `treeview.SelectedNodes.Clear()` call sites with the user. Added the test-helper fix to Milestone 2. Left `ElementTree` unchanged. Moved the read-only `SelectedNodes` hardening to VIX-4077.
- [x] (2026-12-29) Milestone 1: Update the VIX-4033 description with requirements, acceptance criteria, and test plan.
- [x] (2026-12-29) Milestone 2: Fix `AddControllerToTree(IControllerDevice)` and make `PopulateControllerTreeForTests` clear selection the way production does. Build passed (Vixen_Tests, Release|x64, exit 0, no errors). Filtered ControllerTree and SetupPatchingSimpleOutputOrder tests: 30 passed, 0 failed. Full suite: 1367 passed, 0 failed. Gortex `change` detect/tests/contract ran; contract verdict `warn` (co-change suggests ControllerTreeVirtualizationTests.cs; it already passed). Rider inspections not run (no Rider step was executed in this session).
- [x] (2026-12-29) Milestone 3: Manual validation by the user in Display Setup. User reported all manual steps pass (scenarios 1-8 as written in Validation and Acceptance; per-scenario results were not itemized).
- [x] (2026-12-29) Milestone 4: Reconcile the VIX-4033 description with the final behavior and post the validation comment. Description needed no change; validation comment posted as comment 40712. The second controller type was not named in the comment.


## Surprises & Discoveries


- Observation: `MultiSelectTreeview` stores selection in four places: the `SelectedNodes` list, the focus node `m_SelectedNode`, the Shift+click anchor `_selectionAnchorNode`, and each node's `BackColor`/`ForeColor` highlight. The public `SelectedNodes` getter returns the live `List<TreeNode>`. Calling `.Clear()` on that list empties only the list. The highlight colors and the anchor stay behind.
  Evidence: `MultiSelectTreeview.ClearSelectedNodes()` (src/Vixen.Common/Controls/MultiSelectTreeview.cs) resets colors on every listed node, then clears the list, the focus node, and the anchor. `ControllerTree.AddControllerToTree(IControllerDevice)` (src/Vixen.Common/Controls/ControllerTree.cs) calls `treeview.SelectedNodes.Clear()` instead.

- Observation: VIX-4004 found and fixed the same mistake in `ControllerTree.ProjectLogicalSelection()`. It did not fix the add-controller path. See `docs/plans/display-setup/vix-4004-controller-output-selection.md`, Surprises & Discoveries.

- Observation: `ControllerTree.AddControllerToTree(IControllerDevice)` resets `_selectedControllerIds` but not `_selectedOutputs`. If outputs were selected before the add, `GetSelectedControllerOutputs()` still returns them together with the new controller. The patching pane and the Find Patched Elements button then act on stale outputs.

- Observation: `ElementTree._PopulateNodeTree()` (src/Vixen.Common/Controls/ElementTree.cs) also calls `treeview.SelectedNodes.Clear()`, but it already clears selection correctly. The line just before it, `treeview.SelectedNode = null`, goes through the `MultiSelectTreeview.SelectedNode` setter, which calls `ClearSelectedNodes()`. The later `SelectedNodes.Clear()` has nothing left to clear.
  Evidence: the `SelectedNode` setter in src/Vixen.Common/Controls/MultiSelectTreeview.cs calls `ClearSelectedNodes()` and then selects the value only when it is not null.

- Observation: the test-only `ControllerTree.PopulateControllerTreeForTests` calls `treeview.SelectedNodes.Clear()` and then `treeview.Nodes.Clear()`. The removed nodes cannot stay visibly highlighted. However, `m_SelectedNode` (the focus node) and `_selectionAnchorNode` (the Shift+click anchor) still point at nodes that are no longer in the tree. A test that selected, repopulated, and then made a Shift range selection would get an empty range. `NodesInVisibleRange` cannot walk from a node outside the tree to the target. A test that called `AddSelectedNode` would not get a new anchor, because the anchor is not null. None of the 10 current callers does this. `RepopulatingAfterOutputCountChange_RecreatesOnlyTheRequiredVirtualChild` repopulates twice but only expands a node in between. The production rebuild, `_PopulateControllerTree(IEnumerable<IControllerDevice>)`, calls `treeview.ClearSelectedNodes()`, so the helper does not match production.

- Observation: the underlying hazard is that `MultiSelectTreeview.SelectedNodes` returns its internal `List<TreeNode>` with full write access. Calling `.Clear()` on it compiles and looks correct, but it skips colors, focus, and anchor. This mistake has now appeared three times in `ControllerTree`: `ProjectLogicalSelection` (fixed in VIX-4004), `AddControllerToTree` (this issue), and `PopulateControllerTreeForTests`. Outside `MultiSelectTreeview` itself, the only code that modifies the list through `.Add`, `.Remove`, `.Insert`, `.Clear`, or `.Sort` is these three `SelectedNodes.Clear()` call sites and the one in `ElementTree`.


## Decision Log


- Decision: Fix the defect inside `ControllerTree.AddControllerToTree(IControllerDevice)` only. Use `treeview.ClearSelectedNodes()` in place of `treeview.SelectedNodes.Clear()`, and also clear `_selectedOutputs`.
  Rationale: This is the only path that clears the list while the old nodes stay in the tree. VIX-4004 used the same fix for the same mistake. Changing `MultiSelectTreeview.SelectedNodes` to a read-only view would fix the class of bug, but it would change a public API used by many trees across the application. That is outside the scope of a Minor bug.
  Date/Author: 2026-12-29 / Claude.

- Decision: No new unit tests. Validate manually in Display Setup and run the existing ControllerTree test suite as a regression guard.
  Rationale: The analyze-and-plan-issue skill forbids unit tests that instantiate WinForms controls. `ControllerTree` is a `UserControl`, and the defect is in its visual selection state (node highlight colors and the selection anchor). This repository already has STA tests that create a hidden `ControllerTree` handle (src/Vixen.Tests/Common/ControllerTreeVirtualizationTests.cs). Those tests still create WinForms controls, so the skill rule excludes new tests of that kind. The fix changes two lines and has no logic worth extracting into a non-UI helper.
  Date/Author: 2026-12-29 / Claude.

- Decision: Keep the existing order of operations, including `_topDisplayedNodes.Clear()`, `EnsureVisible()`, and raising `ControllerSelectionChanged`.
  Rationale: Only the clearing steps are wrong. Scrolling to and notifying about the new controller already work.
  Date/Author: 2026-12-29 / Claude.

- Decision: In the same milestone, change `ControllerTree.PopulateControllerTreeForTests` from `treeview.SelectedNodes.Clear()` to `treeview.ClearSelectedNodes()`.
  Rationale: The helper exists so tests can follow the production rebuild, and production clears selection with `ClearSelectedNodes()`. The change is one line in the same file. It stops future tests from inheriting a stale focus node or Shift anchor. No current test depends on the old behavior, and the existing ControllerTree tests already run in Milestone 2, which confirms that.
  Date/Author: 2026-12-29 / user and Claude.

- Decision: Leave `ElementTree._PopulateNodeTree()` unchanged.
  Rationale: It already clears selection correctly through the `SelectedNode = null` setter. Removing its redundant `SelectedNodes.Clear()` would be cleanup only, and AGENTS.md forbids cleanup that is unrelated to the task.
  Date/Author: 2026-12-29 / user and Claude.

- Decision: Track making `MultiSelectTreeview.SelectedNodes` read-only as a separate Jira ticket, VIX-4077 (linked "relates to" VIX-4033 and VIX-4004), not in VIX-4033.
  Rationale: A read-only return type would make the compiler reject this class of mistake. However, it changes a public API on a shared control used by many trees, and that is wider than a Minor bug. The ticket must remove the three remaining `SelectedNodes.Clear()` call sites, including `ElementTree`'s redundant one, because they will no longer compile.
  Date/Author: 2026-12-29 / user and Claude.


## Outcomes & Retrospective


Fix delivered in commit 91101a748 (VIX-4033). Automated: Vixen_Tests build succeeded; ControllerTree and patching-order tests 30/30; full suite 1367/1367. Manual Display Setup validation passed. VIX-4033 validation comment posted (comment 40712). The second controller type used in manual testing was not recorded. The Jira status was left as In Progress. Follow-up VIX-4077 (read-only SelectedNodes) is still open.


## Context and Orientation


Display Setup is the window where users define elements (lights), controllers (hardware outputs), and the patching (wiring) between them. It is a WinForms form, `src/Vixen.Application/Setup/DisplaySetup.cs`. Its Controllers pane is the user control `SetupControllersSimple` (src/Vixen.Application/Setup/SetupControllersSimple.cs). That control hosts a `ControllerTree` (src/Vixen.Common/Controls/ControllerTree.cs), which is a `UserControl` wrapping a `MultiSelectTreeview` field named `treeview` (src/Vixen.Common/Controls/MultiSelectTreeview.cs).

`MultiSelectTreeview` is a custom `TreeView` that supports multi-selection. The standard WinForms TreeView supports only one selected node. This control draws selection itself by setting each selected node's `BackColor` to `SystemColors.Highlight` and its `ForeColor` to `SystemColors.HighlightText`. It also tracks:

- `m_SelectedNodes`, the list exposed through the public `SelectedNodes` property.
- `m_SelectedNode`, the focus node, exposed through `SelectedNode`.
- `_selectionAnchorNode`, the node where a Shift+click range starts.

Its public `ClearSelectedNodes()` restores the default colors on every listed node and then clears all three fields. `AddSelectedNode(node)` highlights a node, adds it to the list, and makes it the focus node. It sets the anchor only when the anchor is `null`.

`ControllerTree` keeps a "logical selection" that survives tree rebuilds. It uses `_selectedControllerIds` (a `HashSet<Guid>` of selected controller roots) and `_selectedOutputs` (a `HashSet<OutputIdentity>` of selected outputs). `GetSelectedControllerOutputs()` reads these sets, and `SetupControllersSimple` uses them to update the patching pane.

The defect path:

1. The user selects controller A, picks a type in the combo box, and clicks Add. `SetupControllersSimple.buttonAddController_Click` calls `ControllerTree.AddNewControllerOfTypeWithPrompts(Guid)`.
2. That method prompts for a name and an output count, adds the controller to `VixenSystem.OutputControllers`, and calls the public `ControllerTree.AddControllerToTree(IControllerDevice)`.
3. `AddControllerToTree` calls `treeview.SelectedNodes.Clear()`. This empties the list, but A keeps its highlight colors, and `_selectionAnchorNode` still points at A. The method then calls `treeview.AddSelectedNode(newNode)`, so both A and the new node look selected, even though the list holds only the new node.
4. The user clicks controller B. `MultiSelectTreeview.SelectSingleNode` calls `ClearSelectedNodes()`, which resets colors only on nodes in the list (the new node). A is not in the list, so it stays highlighted. Clicking A puts it in the list. The next click then clears it, which matches the report.
5. `_selectedOutputs` is never cleared on this path, so previously selected outputs stay in the logical selection.

The current method body (src/Vixen.Common/Controls/ControllerTree.cs, inside `#region Tree view population`):

    /// <summary>
    /// Add a new controller without rebuilding the entire tree
    /// </summary>
    /// <param name="controller"></param>
    public void AddControllerToTree(IControllerDevice controller)
    {
        treeview.BeginUpdate();
        treeview.SelectedNodes.Clear();
        _topDisplayedNodes.Clear();
        AddControllerToTree(treeview.Nodes, controller);
        _selectedControllerIds.Clear();
        _selectedControllerIds.Add(controller.Id);

        var treeNode = treeview.Nodes[treeview.Nodes.Count - 1];
        //Select the new controller
        treeview.AddSelectedNode(treeview.Nodes[treeview.Nodes.Count - 1]);

        treeview.EndUpdate();

        treeNode.EnsureVisible();

        OnControllerSelectionChanged();
    }

A private overload `AddControllerToTree(TreeNodeCollection, IControllerDevice)` creates the node. Do not change it.


## Plan of Work


Milestone 1 (Jira only) records the requirements in VIX-4033. No repository files change.

Milestone 2 changes one method in `src/Vixen.Common/Controls/ControllerTree.cs`: the public `AddControllerToTree(IControllerDevice controller)`. Replace `treeview.SelectedNodes.Clear();` with `treeview.ClearSelectedNodes();`. Add `_selectedOutputs.Clear();` immediately after `_selectedControllerIds.Clear();`. Replace the stale XML documentation, which has an empty `<param>`, following `.agents/skills/csharp-docs/SKILL.md`. Make no other changes to the method or the file. `ClearSelectedNodes()` raises no events and only touches node colors and fields, so calling it inside `BeginUpdate`/`EndUpdate` is safe. Clearing the anchor also lets `AddSelectedNode` make the new controller the Shift+click anchor.

The resulting method must read:

    /// <summary>
    /// Adds a controller to the end of the tree without rebuilding the tree and makes it the only selected node.
    /// </summary>
    /// <param name="controller">The controller to add and select.</param>
    /// <remarks>
    /// Clears the previous visual and logical selection first, including highlight colors, the focus node,
    /// the Shift+click anchor, and any selected outputs. Then selects and scrolls to the new controller and
    /// raises <see cref="ControllerSelectionChanged" />.
    /// </remarks>
    public void AddControllerToTree(IControllerDevice controller)
    {
        treeview.BeginUpdate();
        treeview.ClearSelectedNodes();
        _topDisplayedNodes.Clear();
        AddControllerToTree(treeview.Nodes, controller);
        _selectedControllerIds.Clear();
        _selectedOutputs.Clear();
        _selectedControllerIds.Add(controller.Id);

        var treeNode = treeview.Nodes[treeview.Nodes.Count - 1];
        //Select the new controller
        treeview.AddSelectedNode(treeview.Nodes[treeview.Nodes.Count - 1]);

        treeview.EndUpdate();

        treeNode.EnsureVisible();

        OnControllerSelectionChanged();
    }

Use tabs for indentation, as `src/.editorconfig` requires. The plan shows four-space indentation only because of the document format.

In the same file, change the `internal` test helper `PopulateControllerTreeForTests(IEnumerable<IControllerDevice> controllers)` in one place: replace `treeview.SelectedNodes.Clear();` with `treeview.ClearSelectedNodes();`. Leave the rest of the helper unchanged, including the `try`/`finally`, `treeview.Nodes.Clear()`, and the loop that adds controllers. The helper is `internal`, so it needs no XML documentation change. Its callers are the tests in `src/Vixen.Tests/Common/ControllerTreeVirtualizationTests.cs` and `src/Vixen.Tests/Setup/SetupPatchingSimpleOutputOrderTests.cs`. Running them verifies the change.

Do not change `src/Vixen.Common/Controls/ElementTree.cs`. See the Decision Log.

Milestone 3 is manual validation by the user in the running application. Milestone 4 (Jira only) records the results.


## Concrete Steps


All commands run from the repository root (for example `C:\Dev\Vixen-wt1`) in a shell with MSBuild on the PATH (a Visual Studio Developer prompt).

Before editing:

    git status
    (expect: On branch VIX-4033, nothing to commit, working tree clean)

After the Milestone 2 edit, build the test target with full MSBuild. `dotnet build` cannot build the C++/CLI dependencies.

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    (expect: Build succeeded. 0 Error(s))

Run the existing ControllerTree and patching-order regression tests. Both suites call `PopulateControllerTreeForTests`.

    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/" --filter "FullyQualifiedName~ControllerTree|FullyQualifiedName~SetupPatchingSimpleOutputOrder"
    (expect: Passed! Failed: 0; record the passed count in Progress)

Then run the full suite and record the total:

    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"
    (expect: Failed: 0)

To produce a runnable application for Milestone 3, build the full solution in Debug:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Debug -p:Platform=x64 -v:m
    (the application is in Debug/Output/)


## Validation and Acceptance


Acceptance is behavior a person sees in Display Setup (Setup Display from the main window) with at least two existing controllers, A and B:

1. Select A. Choose DDP in the controller type combo box and click Add. Enter a name and an output count. Expect only the new controller to be highlighted, and A to be unhighlighted. The type and output-count labels describe the new controller. The patching pane shows only the new controller's outputs.
2. Continuing from step 1, click B with no modifier keys. Expect only B to be highlighted.
3. Repeat step 1. Then Shift+click A. Expect a contiguous range from A to the new controller to be highlighted, and nothing outside that range.
4. Repeat step 1. Then Ctrl+click A. Expect both A and the new controller to be highlighted, and the label to read "2 controllers selected". Ctrl+click A again to deselect it.
5. Expand A and select two outputs. Add a controller. Expect the output highlights to clear and only the new controller to be highlighted. The patching pane and the Find Patched Elements button should reflect only the new controller, not the old outputs.
6. Select A and click Add. Cancel the name dialog. Repeat and cancel the output-count dialog. Expect A to stay selected and no controller to be added. This path returns before `AddControllerToTree` and should behave as before.
7. Repeat step 1 with one other controller type (for example E1.31 or Generic Serial) to confirm the fix is not specific to DDP.
8. Click OK, then reopen Display Setup. Expect the new controller to be listed and to behave normally.

The automated acceptance is that the full-MSBuild test target builds and that the existing ControllerTree and SetupPatchingSimpleOutputOrder tests and the full suite pass with no failures. These tests also cover the `PopulateControllerTreeForTests` change. No test fails before the fix. This change has no new automated regression test (see Decision Log).


## Idempotence and Recovery


The edit is a two-line change in one method and a one-line change in one test helper, both in the same file. Rerunning the steps is harmless. To roll back, run `git checkout -- src/Vixen.Common/Controls/ControllerTree.cs`. The Jira milestones overwrite the description and add one comment. If a comment is posted twice by mistake, delete the duplicate in Jira.


## Artifacts and Notes


The expected diff for Milestone 2, excluding XML documentation. In `PopulateControllerTreeForTests`:

     				treeview.Nodes.Clear();
    -				treeview.SelectedNodes.Clear();
    +				treeview.ClearSelectedNodes();

In `AddControllerToTree(IControllerDevice)`:

    -			treeview.SelectedNodes.Clear();
    +			treeview.ClearSelectedNodes();
     			_topDisplayedNodes.Clear();
     			AddControllerToTree(treeview.Nodes, controller);
     			_selectedControllerIds.Clear();
    +			_selectedOutputs.Clear();
     			_selectedControllerIds.Add(controller.Id);

Follow-up outside this plan: VIX-4077 (https://vixenlights.atlassian.net/browse/VIX-4077) proposes making `MultiSelectTreeview.SelectedNodes` return a read-only list, so the compiler rejects direct `.Clear()` calls. Do not do that work under VIX-4033.


## Interfaces and Dependencies


No signatures change. `public void Common.Controls.ControllerTree.AddControllerToTree(IControllerDevice controller)` keeps its signature. Only its body and XML documentation change. `internal void Common.Controls.ControllerTree.PopulateControllerTreeForTests(IEnumerable<IControllerDevice> controllers)` keeps its signature, and only one line of its body changes. It relies on the existing `public void Common.Controls.MultiSelectTreeview.ClearSelectedNodes()`. The only production caller is `ControllerTree.AddNewControllerOfTypeWithPrompts(Guid)`, called by `SetupControllersSimple.buttonAddController_Click`.


## Milestones


### [x] Milestone 1: JIRA Issue Specification Sync

Target Model Tier: Low-Reasoning / Fast

Context: VIX-4033 on site `vixenlights.atlassian.net`. Status stays "Accepted". Do not transition the issue, and do not set Fix Version.

Plan of Work: Replace the description with the payload below. It keeps the reporter's original text and adds requirements, acceptance criteria, and a test plan. No repository files change, so skip `git status` and commit-msg.

Concrete Steps: Call `mcp__atlassian__editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4033"`, and `fields: { "description": <payload> }`, using Markdown content. Payload:

    With a controller selected add a new controller (I added DDP, haven't tested others) once you've given the new controller a name and channels, you get returned to the controller list with both the controller you had first selected and the new one selected. If you then select a different controller the first controller remains selected and doesn't unselect unless you click on it.
    The standard behavior should only have one controller selected unless you are pressing ctrl or shift.

    ## Root cause
    ControllerTree.AddControllerToTree(IControllerDevice) clears the tree's selected-node list directly instead of calling MultiSelectTreeview.ClearSelectedNodes(). The previously selected node keeps its highlight and the Shift anchor is not reset. Previously selected outputs also remain in the controller tree's logical selection. The defect is in shared code and affects every controller type.

    ## Requirements
    - Adding a controller clears all prior controller and output selection, visually and logically, then selects only the new controller.
    - Subsequent unmodified clicks select only the clicked node; Ctrl+click and Shift+click behave normally, with Shift ranges anchored on the new controller.
    - Cancelling either add-controller prompt leaves the existing selection unchanged.

    ## Acceptance criteria
    - With controller A selected, adding a controller leaves only the new controller highlighted, and the info labels and patching pane describe only the new controller.
    - Clicking another controller afterwards leaves only that controller highlighted.
    - With outputs selected, adding a controller clears those output highlights and removes them from the patching pane.
    - Existing ControllerTree unit tests and the full unit test suite pass.

    ## Test plan
    Manual, in Display Setup: add a DDP controller and one other type with another controller selected; click another controller; Shift+click and Ctrl+click after adding; add while outputs are selected; cancel each prompt; OK and reopen. Automated: build Vixen_Tests with full MSBuild and run the ControllerTree tests and the full suite.

Validation and Acceptance: Fetch VIX-4033 with `mcp__atlassian__getJiraIssue`. Confirm that the description contains the Root cause, Requirements, Acceptance criteria, and Test plan sections, and that the status is still Accepted.

STOP HERE for manual review and commit execution before proceeding.


### [x] Milestone 2: Fix add-controller selection clearing

Target Model Tier: Mid-Reasoning

Context: `src/Vixen.Common/Controls/ControllerTree.cs`, method `public void AddControllerToTree(IControllerDevice controller)` and the `internal` test helper `PopulateControllerTreeForTests(IEnumerable<IControllerDevice> controllers)`, both in `#region Tree view population`. Do not edit `src/Vixen.Common/Controls/ElementTree.cs`. Use the Gortex `change(operation:"impact")` operation before editing and `edit` to apply the change, as AGENTS.md requires. Read `.agents/skills/csharp-docs/SKILL.md` before writing the XML documentation.

Plan of Work: Apply exactly the changes described in the Plan of Work section. In `AddControllerToTree`, add `ClearSelectedNodes()`, `_selectedOutputs.Clear()`, and the replacement XML documentation. In `PopulateControllerTreeForTests`, change one line to `ClearSelectedNodes()`. Do not touch other methods, other files, or formatting.

Concrete Steps: Run `git status`, apply the edit, build the Vixen_Tests target, and run the filtered and full test commands from Concrete Steps. Then run Rider file inspections (`get_file_problems` or `lint_files`) on `src/Vixen.Common/Controls/ControllerTree.cs`. Resolve only warnings on the changed lines. After the edit, run Gortex `change(operation:"detect")`, followed by `tests` and `contract` on the detected symbol IDs.

Validation and Acceptance: The build succeeds. The filtered ControllerTree and SetupPatchingSimpleOutputOrder tests and the full suite report Failed: 0. `git diff` for `src/` shows only the `AddControllerToTree` body change, its XML documentation, and the one-line change in `PopulateControllerTreeForTests`. Record the pass counts in Progress. Produce a commit message using `.agents/skills/commit-msg/SKILL.md`, prefixed `VIX-4033`. Do not commit unless the user asks.

STOP HERE for manual review and commit execution before proceeding.


### [x] Milestone 3: Manual validation in Display Setup

Target Model Tier: Low-Reasoning / Fast (the user performs the steps; the agent records the results)

Context: Requires the Debug build from Concrete Steps and a profile with at least two controllers.

Plan of Work: The user runs scenarios 1 through 8 from Validation and Acceptance and reports pass or fail for each. Record the results in Progress and Surprises & Discoveries. If a scenario fails, add a Decision Log entry and a new implementation milestone before continuing.

Concrete Steps: Build in Debug, launch `Debug/Output/VixenApplication.exe`, open Setup Display, and run the scenarios.

Validation and Acceptance: All eight scenarios pass as described.

STOP HERE for manual review and commit execution before proceeding.


### [x] Milestone 4: JIRA Validation Close-out

Target Model Tier: Low-Reasoning / Fast

Context: VIX-4033 on `vixenlights.atlassian.net`. Do not transition the issue, and do not set Fix Version.

Plan of Work: If Milestones 2 or 3 changed any requirement or acceptance criterion, edit the description to match. Then add a comment with the results. No repository files change unless this plan is updated.

Concrete Steps: Call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId: "vixenlights.atlassian.net"` and `issueIdOrKey: "VIX-4033"`, with this body after filling in the bracketed values from Progress:

    Fix: ControllerTree.AddControllerToTree now uses MultiSelectTreeview.ClearSelectedNodes() and clears the logical output selection before selecting the new controller.

    Automated validation:
    - msbuild Vixen.sln -t:Vixen_Tests (Release|x64): [result]
    - ControllerTree tests: [N] passed, 0 failed
    - Full unit test suite: [N] passed, 0 failed

    Manual validation (Display Setup):
    - Add DDP with controller selected -> only new controller selected: [pass/fail]
    - Click another controller after add -> single selection: [pass/fail]
    - Shift+click / Ctrl+click after add: [pass/fail]
    - Add while outputs selected -> outputs cleared: [pass/fail]
    - Cancel name / output-count prompt -> selection unchanged: [pass/fail]
    - Second controller type ([type]): [pass/fail]
    - OK and reopen: [pass/fail]

Validation and Acceptance: The comment appears on VIX-4033, and the description matches the delivered behavior. Update Outcomes & Retrospective in this plan.

STOP HERE for manual review and commit execution before proceeding.


## Revision Notes


- 2026-12-29: After the user asked about the other `SelectedNodes.Clear()` call sites, the plan was revised. Milestone 2 now also changes `ControllerTree.PopulateControllerTreeForTests` to use `ClearSelectedNodes()`, so the helper matches the production rebuild and cannot leave a stale focus node or Shift anchor. The test filter now includes `SetupPatchingSimpleOutputOrder`, which also calls the helper. `ElementTree` stays unchanged because it already clears selection through the `SelectedNode = null` setter. Making `MultiSelectTreeview.SelectedNodes` read-only moved to a separate Jira ticket. Surprises & Discoveries, the Decision Log, Plan of Work, Concrete Steps, Validation and Acceptance, Artifacts and Notes, Interfaces and Dependencies, and Milestone 2 were updated to match.
