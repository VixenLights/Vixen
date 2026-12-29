# Make MultiSelectTreeview.SelectedNodes read-only (VIX-4077)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root. Issue: https://vixenlights.atlassian.net/browse/VIX-4077.


## Purpose / Big Picture


Several Vixen windows show trees in which the user can select many items at once: elements and controllers in Display Setup, elements in Preview Set Elements, elements in the Lip Sync node picker, and elements in the Vixen 2.x channel mapper. All of them use one custom control, `MultiSelectTreeview`. The control hands out its internal list of selected nodes, and any code can empty that list directly. Doing so leaves old rows highlighted and the Shift+click starting point stale. That mistake caused two user-visible bugs, VIX-4004 and VIX-4033.

After this change the compiler rejects the mistake. Users should see no difference: selecting, multi-selecting, and dragging must work exactly as before. Success is therefore a clean build, a passing test suite, and unchanged behavior in the four windows. To demonstrate the protection, temporarily add `treeview.SelectedNodes.Clear();` to `ControllerTree` and see the build fail.


## Progress


- [x] (2026-12-29) Read VIX-4077 (no comments, no attachments), `.agents/PLANS.md`, the VIX-4033 plan, `MultiSelectTreeview`, and every reference to `SelectedNodes` and `SelectedTreeNodes`.
- [x] (2026-12-29) Checked the C# and drag-data assumptions with a throwaway .NET 10 program outside the repository, and wrote this plan.
- [x] (2026-12-29) Milestone 1: Made the four corrections to the VIX-4077 description. Re-fetched the issue: the description matches the payload, and status and fields are unchanged (In Progress, no Fix Version).
- [x] (2026-12-29) Milestone 2: Made the selection lists read-only and updated all consumers. Vixen_Tests build (Release|x64): 0 errors. Full solution build (Debug|x64): 0 errors. Targeted tests (MultiSelectTreeview, ControllerTree, SetupPatchingSimple): 50 passed, 0 failed. Full unit test suite: 1367 passed, 0 failed (same count as before). The three git grep checks gave the expected output. Protection check: a temporary `treeview.SelectedNodes.Clear();` in `ControllerTree` failed with CS1061, and the line was reverted. Gortex `change.impact` reported 28 affected, and `change.detect` listed 3 test files, all in the passing suite. `change.verify` for `ParseNodes` was inconclusive ("indexed signature arity unknown"); the two callers pass `treeview.SelectedNodes`, which compiles against the new parameter type. Rider `get_file_problems` on `MultiSelectTreeview.cs` showed no new warnings on changed lines; the only hits on changed lines were pre-existing auto-property hints. Not committed.
- [x] (2026-12-29) Milestone 3: Manual validation by the user. Scenarios 1 through 5 passed. Scenario 6 (Vixen 2.x channel mapper) was skipped because no Vixen 2 sequence file was available. The user reviewed the code, and it follows the same selection and drag path as the other consumers, so the user accepted M3 as complete.
- [x] (2026-12-29) Milestone 4: Description needed no change. Posted the validation comment on VIX-4077 (comment 40713). Status and Fix Version were not changed.


## Surprises & Discoveries


- Observation: the issue does not mention two public event-argument properties that also receive the internal list. `DragStartEventArgs.Nodes` and `DragSourceEventArgs.Nodes` are `List<TreeNode>`, and `MultiSelectTreeview` assigns `SelectedNodes` to them in `OnItemDrag`, `OnDragLeave`, and `OnKeyUp`. Those three assignments stop compiling when `SelectedNodes` changes type. They are also a second way to modify the selection from outside.
  Evidence: `ea.Nodes = SelectedNodes;` appears three times in src/Vixen.Common/Controls/MultiSelectTreeview.cs. Nothing in the solution reads either `Nodes` property. The only `DragStart` handler, `ElementTree.treeview_DragStart`, just sets `CancelDrag`, and nothing subscribes to `DragCancel`.

- Observation: the issue's alternative of a setter that accepts `IEnumerable<TreeNode>` is not possible in C#. A property's getter and setter share one type.

- Observation: no test needs to change. The issue expected `.Where(controllerTree.SelectedTreeNodes.Contains)` in `ControllerTreeVirtualizationTests` to need a lambda, but it still compiles because it binds to the LINQ `Contains` extension method. `treeView.SelectedNodes = [a, b]` in `MultiSelectTreeviewRangeSelectionOrderTests` also still compiles.
  Evidence: the throwaway program compiled both forms against an `IReadOnlyList<TreeNode>` property and gave the right result.

- Observation: drag and drop identifies data by its exact type. A read-only view is not recognized as `List<TreeNode>`, but a `ToList()` copy is.
  Evidence, from the throwaway program:

        castable to List: False
        view present as List: False
        ToList present as List: True

- Observation: the compiler does not catch the drag problem. `DoDragDrop` accepts `object`, so a missed `ToList()` builds cleanly and the drop target silently refuses the data.

- Observation: in Preview Set Elements, a missed `ToList()` at one of the two drag sources might not be obvious in manual testing. `OnItemDrag` first raises the `ItemDrag` event, whose handler `PreviewSetElements.treeElements_ItemDrag` runs its own `DoDragDrop`. The base control then calls `DoDragDrop` again. Check both call sites in code review. This double call already exists and is out of scope.

- Observation: VIX-4033 has merged, so `ControllerTree` contains no `SelectedNodes.Clear()` calls. The only one left outside the control is in `ElementTree._PopulateNodeTree`.


## Decision Log


- Decision: Return `m_SelectedNodes.AsReadOnly()` typed as `IReadOnlyList<TreeNode>`, not the raw list typed as `IReadOnlyList<TreeNode>`.
  Rationale: The raw list could be cast back to `List<TreeNode>` and modified. `AsReadOnly()` prevents that. It is a live view, not a copy, so code that reads `SelectedNodes` repeatedly while the selection changes behaves as before. The neighboring property `SelectedNodesInSelectionOrder` already does this. The wrapper is one small object, so caching it is unnecessary.
  Date/Author: 2026-12-29 / Claude.

- Decision: Keep the `SelectedNodes` setter, with its type changed to `IReadOnlyList<TreeNode>`.
  Rationale: The setter calls `ClearSelectedNodes()` and then selects each node, so it keeps all selection state in sync. An existing test uses it.
  Date/Author: 2026-12-29 / Claude.

- Decision: Remove the five designer assignments and their `.resx` entries, as the issue proposes.
  Rationale: They would still compile, because a `List<TreeNode>` converts to `IReadOnlyList<TreeNode>`. However, each one only deserializes an empty list and assigns it to an already empty selection. The property is marked `DesignerSerializationVisibility.Hidden`, so the designer should not write them again.
  Date/Author: 2026-12-29 / Claude.

- Decision: Change `DragStartEventArgs.Nodes` and `DragSourceEventArgs.Nodes` to `IReadOnlyList<TreeNode>`. Leave `DragSourceDestinationEventArgs.SourceNodes` as `List<TreeNode>`.
  Rationale: The first two receive the selection itself and have no readers. `SourceNodes` receives the dragged data, which becomes an independent copy, so changing it cannot affect the selection.
  Date/Author: 2026-12-29 / Claude.

- Decision: Pass `SelectedNodes.ToList()` at both drag sources and leave the drop targets alone.
  Rationale: The drop targets look for `List<TreeNode>`. A copy keeps that format and does not expose the internal list. The copy is made when the drag starts, and it holds the same node objects.
  Date/Author: 2026-12-29 / Claude.

- Decision: Do not add unit tests. Run the existing suite and validate manually.
  Rationale: The compiler enforces the new rule. The remaining risk is WinForms drag and drop, and the analyze-and-plan-issue skill forbids new tests that create WinForms controls. There is no logic worth extracting into a non-UI class.
  Date/Author: 2026-12-29 / Claude.

- Decision: Use one implementation milestone.
  Rationale: Changing the property type breaks the build until every consumer is updated, so the core edits cannot be split into separately building steps.
  Date/Author: 2026-12-29 / Claude.

- Decision: Limit Milestone 1 to four small corrections in the issue's "Scope and known impacts" section.
  Rationale: The user asked for only the changes needed to align the issue with this plan. The problem, proposal, acceptance criteria, and test plan already match.
  Date/Author: 2026-12-29 / user and Claude.


## Outcomes & Retrospective


Not started. Complete this section after Milestone 4.


## Context and Orientation


Vixen is a .NET 10 Windows desktop application. The windows in this plan use WinForms, the older Windows UI toolkit. Its standard `TreeView` supports one selected node, so Vixen has its own subclass, `MultiSelectTreeview`, in `src/Vixen.Common/Controls/MultiSelectTreeview.cs`.

That control keeps selection state in four places: the list `m_SelectedNodes`, the focus node `m_SelectedNode`, the Shift+click starting node `_selectionAnchorNode`, and the highlight colors set on each node. `ClearSelectedNodes()`, `AddSelectedNode(node)`, the `SelectedNode` setter, and the `SelectedNodes` setter keep these in sync. The `SelectedNodes` getter currently returns `m_SelectedNodes` itself, so `SelectedNodes.Clear()` empties the list and leaves the other three stale.

These production files use the property and need changes:

`src/Vixen.Common/Controls/ElementTree.cs` and `src/Vixen.Common/Controls/ControllerTree.cs` are the element and controller trees. Each wraps a `MultiSelectTreeview` field named `treeview` and republishes the list as `public List<TreeNode> SelectedTreeNodes`.

`src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewSetElements.cs` is the dialog that links elements to a preview shape. The user drags elements from a tree onto a list.

`src/Vixen.Modules/Sequence/Vixen2x/Vixen2xSequenceImporterChannelMapper.cs` maps Vixen 2 channels to elements during import.

Designer files (`*.Designer.cs`) hold generated UI setup code, and `.resx` files hold the data they load. Five pairs contain a leftover serialized empty selection, listed in the Plan of Work.

These consumers only read the list and need no change: `src/Vixen.Modules/App/LipSyncApp/LipSyncNodeSelect.cs`, `src/Vixen.Application/Setup/SetupElementsTree.cs`, `src/Vixen.Common/Utilities/ElementTemplateHelper.cs`, and the tests in `src/Vixen.Tests/`.


## Plan of Work


In `MultiSelectTreeview.cs`, change the `SelectedNodes` property as shown below. Its attributes stay the same:

    /// <summary>
    /// Gets or sets the selected nodes.
    /// </summary>
    /// <value>A live, read-only view of the selected nodes.</value>
    /// <remarks>
    /// The returned view cannot be used to modify the selection. Use <see cref="ClearSelectedNodes" />,
    /// <see cref="AddSelectedNode" />, or the setters of this property and <see cref="SelectedNode" />, which keep
    /// the highlight colors, focus node, and range-selection anchor in sync. Setting this property replaces the
    /// current selection; <see langword="null" /> clears it.
    /// </remarks>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<TreeNode> SelectedNodes
    {
        get { return m_SelectedNodes.AsReadOnly(); }
        set
        {
            (unchanged body)
        }
    }

In the same file, in `OnItemDrag`, change the drag call to:

    // Drop targets look for List<TreeNode> data, so pass a copy of that exact type.
    DoDragDrop(SelectedNodes.ToList(), DragDropEffects.All);

Near the end of the file, in both `DragSourceEventArgs` and `DragStartEventArgs`, change the `Nodes` property and its `_nodes` field from `List<TreeNode>` to `IReadOnlyList<TreeNode>`. Change each property's summary to "Gets or sets the nodes that were or are being dragged." The three `ea.Nodes = SelectedNodes;` assignments then compile unchanged. Do not change `DragSourceDestinationEventArgs`, `OnDragOver`, or `OnDragDrop`.

In `ElementTree.cs`, delete the line `treeview.SelectedNodes.Clear();` in `_PopulateNodeTree`. The line above it, `treeview.SelectedNode = null;`, already does a full clear and must stay. Change `SelectedTreeNodes` to return `IReadOnlyList<TreeNode>` and add this documentation:

    /// <summary>
    /// Gets the selected tree nodes.
    /// </summary>
    /// <value>A live, read-only view of the selected tree nodes.</value>

In `ControllerTree.cs`, make the same type and documentation change to `SelectedTreeNodes`.

In `PreviewSetElements.cs`, in `treeElements_ItemDrag`, pass `treeElements.SelectedNodes.ToList()` to `DoDragDrop`. Leave the drop handlers alone.

In `Vixen2xSequenceImporterChannelMapper.cs`, change the private method signature to `ParseNodes(IReadOnlyList<TreeNode> nodes)`. Its body stays the same.

In each designer file below, delete the one line that assigns `SelectedNodes`. In the matching `.resx`, delete the whole `<data>` element with the given name, from its opening tag to `</data>`:

- `src/Vixen.Common/Controls/ControllerTree.Designer.cs` and `.resx`: `treeview.SelectedNodes`
- `src/Vixen.Common/Controls/ElementTree.Designer.cs` and `.resx`: `treeview.SelectedNodes`
- `src/Vixen.Modules/App/LipSyncApp/LipSyncNodeSelect.Designer.cs` and `.resx`: `nodeTreeView.SelectedNodes`
- `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewSetElements.Designer.cs` and `.resx`: `treeElements.SelectedNodes`
- `src/Vixen.Modules/Sequence/Vixen2x/Vixen2xSequenceImporterChannelMapper.Designer.cs` and `.resx`: `multiSelectTreeview1.SelectedNodes`

In `LipSyncNodeSelect.Designer.cs` and `Vixen2xSequenceImporterChannelMapper.Designer.cs`, that line is the only use of the local variable `resources`. Delete its declaration at the top of `InitializeComponent` too. The other three designer files still use `resources` for images, so keep it there. Keep all five `.resx` files, even if no data entries remain. Edit these files as text; do not open and save them in the WinForms designer, which can reformat them.


## Concrete Steps


Run all commands in Git Bash from the repository root, `C:\Dev\Vixen-wt1`, with MSBuild on the PATH. Before editing:

    git status

Expect branch `VIX-4077` with no unrelated changes. After editing, build the tests with full MSBuild, because `dotnet` cannot build the C++ dependencies:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m

Expect no errors. Run the affected tests, then the full suite:

    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/" --filter "FullyQualifiedName~MultiSelectTreeview|FullyQualifiedName~ControllerTree|FullyQualifiedName~SetupPatchingSimple"
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

Expect 0 failures. The full suite had 1367 passing tests at the end of VIX-4033, and this plan adds none. The test target may not build every module, so also build the whole solution. This also produces the application for manual testing:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Debug -p:Platform=x64 -v:m

Confirm that nothing was missed:

    git grep -n "SelectedNodes" -- '*.resx' '*.Designer.cs'
    git grep -nE "SelectedNodes\.(Clear|Add|Remove|Insert|Sort)\(" -- 'src/*.cs'
    git grep -n "DoDragDrop(.*SelectedNodes" -- 'src/*.cs'

Expect no output from the first. The second should show only `m_SelectedNodes` lines inside `MultiSelectTreeview.cs`. The third should show exactly two lines, both with `.ToList()`.


## Validation and Acceptance


Use the Debug build and a profile with grouped elements and at least two controllers. Every scenario should behave as it did before the change.

1. Display Setup, elements: click, Ctrl+click, Shift+click, and Shift+Down each select the expected rows. Clicking empty space clears all highlights.
2. Display Setup, elements: drag several selected elements into another group, and drag some to reorder them within a group. They move in the order shown. Delete a multi-selection.
3. Display Setup, controllers: repeat the selection checks from scenario 1 on controllers and outputs. Move a selected controller with the raise and lower buttons.
4. Preview Set Elements: in the preview editor, select a light shape and open its linked elements editor. Select several elements and drag them onto a row in the list. The row highlights during the drag, and the elements fill consecutive rows from the drop point. Repeat with a single element.
5. Lip Sync node select: in the sequence editor, choose "Edit Element Face Mapping". Select several elements and click Add. All of them appear in the chosen list.
6. Vixen 2.x channel mapper: start importing a Vixen 2 sequence and click "Create New Map". Drag several selected elements onto a channel row. They fill consecutive rows, and a dragged group expands to its leaf elements.

Automated acceptance is that both builds succeed and all tests pass. No test fails before the change and passes after it. To prove the protection, temporarily add `treeview.SelectedNodes.Clear();` to a `ControllerTree` method, build, expect compiler error CS1061, and remove the line.


## Idempotence and Recovery


The edits are plain source changes and saved user data is not affected. Builds and tests can be repeated safely. Before committing, use `git diff` to review and `git checkout -- <file>` to undo a file changed by this plan. Milestone 1 replaces the Jira description with a complete payload, so running it twice gives the same result. Jira's issue history keeps the earlier text.


## Artifacts and Notes


The core of the change:

    -		public List<TreeNode> SelectedNodes
    +		public IReadOnlyList<TreeNode> SelectedNodes
     		{
    -			get { return m_SelectedNodes; }
    +			get { return m_SelectedNodes.AsReadOnly(); }


## Interfaces and Dependencies


No new packages. At the end of Milestone 2 these members, all in namespace `Common.Controls`, must have these types:

    public IReadOnlyList<TreeNode> MultiSelectTreeview.SelectedNodes { get; set; }
    public IReadOnlyList<TreeNode> ElementTree.SelectedTreeNodes { get; }
    public IReadOnlyList<TreeNode> ControllerTree.SelectedTreeNodes { get; }
    public IReadOnlyList<TreeNode> DragStartEventArgs.Nodes { get; set; }
    public IReadOnlyList<TreeNode> DragSourceEventArgs.Nodes { get; set; }

`DragSourceDestinationEventArgs.SourceNodes` stays `List<TreeNode>`. Third-party modules compiled against the old types would need to be rebuilt.


## Milestones


### [ ] Milestone 1: JIRA Issue Specification Sync

Target Model Tier: Low-Reasoning / Fast

Context: VIX-4077 on `vixenlights.atlassian.net`. Do not change the status, Fix Version, or any field except the description.

Plan of Work: Make only these four corrections, all under "Scope and known impacts". Every other line stays as it is.

1. First bullet: remove ", plus any remaining ones in `ControllerTree` if VIX-4033 has not merged yet", because VIX-4033 has merged.
2. Second bullet: remove the sentence "Alternatively, have the setter accept `IEnumerable<TreeNode>`.", because C# does not allow it.
3. Third bullet: remove the sentence about the test that needs a lambda, because it does not.
4. After the drag and drop bullet: add one bullet for the two event-argument properties.

Concrete Steps: Fetch the issue with `mcp__atlassian__getJiraIssue` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4077"`, `view: "evidence"`). If the description has changed since 2026-12-29, apply the four corrections to the current text instead of using the payload. Otherwise call `mcp__atlassian__editJiraIssue` with the same `cloudId` and `issueIdOrKey`, setting only the description, as Markdown, to this payload without the four-space indent:

    ## Problem

    `MultiSelectTreeview.SelectedNodes` returns its internal `List<TreeNode>` with full write access. Calling `.Clear()` on it compiles and looks correct, but it only empties the list. Node highlight colors, the focus node (`SelectedNode`) and the Shift+click anchor are left stale. The correct call is `MultiSelectTreeview.ClearSelectedNodes()`, which resets all four.

    This mistake has caused two bugs in `ControllerTree`: VIX-4004 (`ProjectLogicalSelection`) and VIX-4033 (`AddControllerToTree`). The test helper `ControllerTree.PopulateControllerTreeForTests` had the same issue and is fixed under VIX-4033. `ElementTree._PopulateNodeTree` also calls `SelectedNodes.Clear()`, but only redundantly: the line before it (`SelectedNode = null`) already does a full clear.

    ## Proposal

    Change `MultiSelectTreeview.SelectedNodes` to return `IReadOnlyList<TreeNode>`, so the compiler rejects outside mutation. All selection changes then go through `ClearSelectedNodes`, `AddSelectedNode`, the `SelectedNode` setter, or the `SelectedNodes` setter, which keep the colors, focus node and anchor in sync.

    ## Scope and known impacts

    * Remove the redundant `SelectedNodes.Clear()` in `ElementTree._PopulateNodeTree`.
    * The `SelectedNodes` setter is assigned from .resx resources in five designer files, each cast to `List<TreeNode>`: `ControllerTree.Designer.cs`, `ElementTree.Designer.cs`, `LipSyncNodeSelect.Designer.cs`, `PreviewSetElements.Designer.cs` and `Vixen2xSequenceImporterChannelMapper.Designer.cs`. Remove these serialized assignments and their resx entries; the property is already marked `DesignerSerializationVisibility.Hidden`.
    * `ControllerTree.SelectedTreeNodes` and `ElementTree.SelectedTreeNodes` are public and return `List<TreeNode>`. Change them to `IReadOnlyList<TreeNode>`. Existing consumers only read the list (Count, indexer, foreach, LINQ).
    * Drag and drop: `MultiSelectTreeview.OnItemDrag` and `PreviewSetElements` pass `SelectedNodes` to `DoDragDrop`. `PreviewSetElements`' drop handlers read the data back with `GetData(typeof(List<TreeNode>))`. The drag source must pass `SelectedNodes.ToList()`, or those drop targets silently stop recognizing the data.
    * `DragStartEventArgs.Nodes` and `DragSourceEventArgs.Nodes` are also assigned from `SelectedNodes`. Change them to `IReadOnlyList<TreeNode>`.
    * `Vixen2xSequenceImporterChannelMapper.ParseNodes` and `LipSyncNodeSelect` only read or iterate the list; check their parameter types.

    ## Acceptance criteria

    * `MultiSelectTreeview.SelectedNodes` cannot be modified by callers outside the control, and the solution builds.
    * Selection, Ctrl+click, Shift+click, keyboard selection and drag/drop behave unchanged in Display Setup (elements and controllers), Preview Set Elements, Lip Sync node select and the Vixen 2.x channel mapper.
    * The XML docs on changed public members are updated.
    * All unit tests pass, including the MultiSelectTreeview range/keyboard selection tests and the ControllerTree virtualization tests.

    ## Test plan

    Build `Vixen_Tests` with full MSBuild and run the full suite. Manually exercise the selection, multi-select and drag/drop scenarios in each listed form, especially dragging elements onto a preview shape in Preview Set Elements.

Validation and Acceptance: Fetch the issue again. Only the four corrections differ from the previous description, and the status is unchanged. No repository files change except this plan's Progress section, so skip the commit message unless that update is committed separately.

STOP HERE for manual review and commit execution before proceeding.


### [ ] Milestone 2: Make the selection lists read-only

Target Model Tier: Mid-Reasoning

Context: `src/Vixen.Common/Controls/MultiSelectTreeview.cs` and the consumers named in the Plan of Work. When this milestone is done, code outside the control can no longer modify the selection list, and the application behaves as before. Read `.agents/skills/csharp-docs/SKILL.md` and `.agents/skills/dotnet-best-practices/SKILL.md` first.

Plan of Work: Apply exactly the edits in the Plan of Work section. Use tabs and LF line endings. Do not change selection logic, drop handlers, tests, or unrelated formatting. If a test does not compile, stop and record why in Surprises & Discoveries before changing it.

Concrete Steps: Follow AGENTS.md for Gortex: run `change(operation:"impact")` and `change(operation:"verify")` for the changed signatures before editing, then `change(operation:"detect")`, `tests`, `guards`, and `contract` afterward. Run every command in the Concrete Steps section. Run Rider file inspections (`get_file_problems` or `lint_files`) on each changed `.cs` file and fix only problems on changed lines.

Validation and Acceptance: Both builds succeed, all tests pass, and the three `git grep` checks give the expected results. Record the test counts in Progress. Produce a commit message with `.agents/skills/commit-msg/SKILL.md`, prefixed `VIX-4077`, with VIX-4004 and VIX-4033 as related issues. Do not commit unless the user asks.

STOP HERE for manual review and commit execution before proceeding.


### [ ] Milestone 3: Manual validation

Target Model Tier: Low-Reasoning / Fast (the user performs the steps; the agent records the results)

Context: Requires the Debug build from Milestone 2, a profile as described in Validation and Acceptance, and a Vixen 2 sequence file for scenario 6.

Plan of Work: The user launches `Debug/Output/VixenApplication.exe`, runs scenarios 1 through 6, and reports the results. Scenarios 2, 4, and 6 matter most, because the compiler cannot detect broken drag and drop. Record each result in Progress. If one fails, add a Decision Log entry and a new implementation milestone before continuing.

Concrete Steps: Run the scenarios in Validation and Acceptance. No commands are needed.

Validation and Acceptance: All six scenarios pass. Record any that were skipped, and why.

STOP HERE for manual review and commit execution before proceeding.


### [ ] Milestone 4: JIRA Validation Close-out

Target Model Tier: Low-Reasoning / Fast

Context: VIX-4077 on `vixenlights.atlassian.net`. Do not change the status or Fix Version.

Plan of Work: Edit the description only if Milestone 2 or 3 changed a requirement. Then post the results.

Concrete Steps: Call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4077"`, and this body, with the bracketed values filled in from Progress:

    `MultiSelectTreeview.SelectedNodes` is now a read-only view, so the selection can only be changed through the control's own members.

    Automated validation:
    - Vixen_Tests build (Release|x64): [result]
    - Full solution build (Debug|x64): [result]
    - Full unit test suite: [N] passed, [N] failed

    Manual validation:
    - Display Setup elements, selection: [result]
    - Display Setup elements, drag/drop and delete: [result]
    - Display Setup controllers, selection and reorder: [result]
    - Preview Set Elements, drag onto linked elements: [result]
    - Lip Sync node select, multi-select and add: [result]
    - Vixen 2.x channel mapper, drag onto channels: [result]

Validation and Acceptance: The comment appears on VIX-4077 and the description matches the delivered change. Update Progress and Outcomes & Retrospective in this plan, and produce a commit message for the plan update.

STOP HERE for manual review and commit execution before proceeding.


## Revision Notes


- 2026-12-29: Initial version.
