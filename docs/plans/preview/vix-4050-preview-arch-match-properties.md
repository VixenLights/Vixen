# Fix Match Properties for saved preview arches (VIX-4050)

This ExecPlan is a living document. Maintain `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` as work proceeds, following `.agents/PLANS.md`.

## Purpose / Big Picture

A user opening a saved preview should be able to select two or more arches and click **Match Properties** without Vixen closing. The selected arches should take their sizing and appearance properties from the reference arch while keeping their own lights and linked elements. Verify the result in the **Christmas** preview from the VIX-4050 attachment, where the reporter identified 15 arches in the middle of the canvas.

## Progress

- [x] (2026-12-05 01:24Z) Read VIX-4050 and the supplied fatal-log trace, traced the failing statement, and designed the fix and regression checks.
- [x] (2026-12-05 01:34Z) Milestone 1: updated and verified the Jira acceptance criteria; manual review completed.
- [x] (2026-12-05 01:39Z) Milestone 2: reproduced the failure, fixed the setters, and passed the automated regression.
- [x] (2026-12-05) Milestone 2 manual validation: the developer reports that all checks described below passed, with no crashes.
- [x] (2026-12-05) Milestone 3: verified the Jira description and posted and reread the validation results (comment 40651).

## Surprises & Discoveries

- `PreviewArch.Width` changes `_bottomRight.X`, then dereferences `_topRight` at line 178 from the fatal log. A saved arch persists `_topLeft` and `_bottomRight`. Data-contract deserialization bypasses the constructor and field initializers, and the arch's deserialization callback sets the saved points' types and calls `Layout()` without rebuilding the runtime handles. `TopRight` and `BottomLeft` already create and synchronize their handles on demand. `SelectDragPoints()` happens to call both getters, so opening a fixture and selecting it individually before the test can hide the crash.
- `Height` also writes `_topRight` directly. `TopLeft` and `BottomRight` each write both derived handle fields directly. Leaving those writes in place would preserve the same failure mode for other first edits on a loaded arch.
- The toolbar opens the existing move/resize undo capture before calling `MatchProperties` and completes it afterward. The source confirms this route. Full property restoration through the existing undo action has not been verified and is not a new requirement for this fix.

## Decision Log

- **2026-12-05, Codex.** Update the four setters to use the existing corner accessors after changing the defining coordinates. These accessors update the same mutable point instances that drag selection holds and create them when needed. Geometry edits will work even before any selection code requests the handles.
- **2026-12-05, Codex.** Preserve the two saved corner members, the existing dimension formulas and match sequence, and the toolbar and undo wiring. This keeps saved profiles compatible and confines the fix to arch handle access.
- **2026-12-05, Codex.** Use a `DataContractSerializer` round trip in an xUnit test to exercise the production failure state without importing the reporter's profile into automated tests. Use the supplied profile for toolbar, mapping, and save/reopen acceptance.

## Outcomes & Retrospective

The regression reproduced four first-edit NullReferenceExceptions before the fix, including Width during Match. After the fix all four cases passed. The full MSBuild test target succeeded before and after the fix, with NU1900 vulnerability lookup warnings; the filtered dotnet test command in Concrete Steps passed 4/4 after failing 4/4 before. Rider get_file_problems reported no errors in either changed C# file. The developer reports completing the full manual validation described in this plan, including the profile and toolbar checks, with no crashes and all features working correctly. Gortex guards reported no configured rules, and its contract analysis warned of a broad inferred blast radius and historical co-changes in other shapes; those unrelated shapes remain outside this arch-specific fix.

## Context and Orientation

Rider is connected and exposes the `Vixen.Application` and `Vixen.Tests` project configurations. Use its **Apply snippet from chat** action for the small blocks below if applying them interactively. An agent applying code uses the repository's guarded Gortex edit workflow and runs Rider's `get_file_problems` check for the changed C# files. Use the existing xUnit project at `src/Vixen.Tests/Vixen.Tests.csproj`, which already references the preview module. `src/Vixen.Tests/Preview/VixenPreview/PreviewMovingHeadSelectionTests.cs` shows the nearby fixture and namespace conventions.

In `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewSetup3.cs`, `toolbarAlignButton_Click` starts undo capture and dispatches to `VixenPreviewControl.MatchProperties()` in `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs`. The control requires at least two selections and checks that all shapes have the same type before changing any of them. The first item returned by `SelectedShapes()` is the reference, and each other selected shape receives `Match(reference)`. The control redraws, then the toolbar completes its existing undo bookkeeping.

In `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewArch.cs`, the two saved points define a rectangle. The other two points are resize handles derived from that rectangle. The `TopRight` getter gives the handle the bottom-right X and top-left Y. The `BottomLeft` getter gives it the top-left X and bottom-right Y. Both getters assign the corresponding handle type and reuse a cached instance after the first access. `SelectDragPoints()` places those same instances in the drag-handle list. `Layout()` places existing lights along the arc from the defining points. `PreviewArch.Match()` copies width, height, and light size, then calls `PreviewBaseShape.Match()` to copy the stored rotation angle.

## Plan of Work

### Milestone 1. Confirm the user-facing contract in Jira

When Jira edits are authorized, preserve the reporter's repro and attachment in VIX-4050 and add the user-facing expectations. In the Christmas preview, selecting multiple arches and matching them completes without crashing, the arches adopt the reference arch's sizing and appearance, and their linked elements stay assigned. The same command works after saving and reopening. Mention the profile check in Jira and keep implementation and fixture details here. Verify the saved description before closing this milestone.

**STOP HERE for manual review and commit execution before proceeding.** Use the review steps under Concrete Steps.

### Milestone 2. Make the arch's first edit safe after load

In Rider, add `src/Vixen.Tests/Preview/VixenPreview/PreviewArchMatchPropertiesTests.cs` under the existing `Vixen.Tests.Preview.VixenPreview` namespace. Add an xUnit `[Fact]` named `Match_WhenTargetWasDeserialized_CopiesDimensionsWithoutSelectingHandles`. Create both arches at zoom `1` with `new PreviewArch(new PreviewPoint(0, 0), null, 1)`. Give the reference corners `(10, 20)` and `(90, 50)` and light size `5`. Give the target corners `(120, 100)` and `(160, 120)`, light size `3`, and a light count of `7`. Round-trip the target through a `MemoryStream` with `new DataContractSerializer(typeof(PreviewArch))`, rewinding to position zero before `ReadObject`. Snapshot the returned target's pixel objects and their ordered `NodeId` values. Call `target.Match(reference)` as the first geometry edit after deserialization. Leave `SelectDragPoints()`, `TopRight`, and `BottomLeft` untouched during setup. Before the fix, running this test should fail in `PreviewArch.set_Width` with `NullReferenceException`.

After the fix, assert target width `80`, height `30`, light size `5`, `TopLeft` at `(120, 90)`, and `BottomRight` at `(200, 120)`. The formulas keep the target's original left X and bottom Y. Also assert that the reference's corners and light size retain their arranged values, the target still has the original seven pixel objects in order, and the ordered mapping IDs are unchanged. Capture the derived handles after the match and check their coordinates and point types. Apply another width and height edit and inspect the captured top-right handle before rereading its property to verify that the existing object is synchronized. Check actual linked elements on the supplied profile as part of manual acceptance.

Add a small parameterized test for `Height`, `TopLeft`, and `BottomRight`, with a freshly deserialized target per case. Apply only the chosen setter as the first edit, then assert the defining coordinates and derived corners. Treat the first-call success as part of the assertion. A fixture that reads a derived handle before the first edit would mask the failure. Use ordinary xUnit tests for these shape-only operations, consistent with the nearby selection fixture.

Edit `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewArch.cs`. Preserve the existing assignments to `_topLeft` and `_bottomRight`. In `Width` and `Height`, replace the subsequent raw write to `_topRight` with an evaluation of `TopRight`. In `TopLeft` and `BottomRight`, replace both raw handle writes with evaluations of `TopRight` and `BottomLeft` before the existing `PreviewTools.TransformPreviewPoint(this)` and `Layout()` calls. The property getters derive all coordinates from the updated points and update existing handle instances. Document this side effect near the derived getters so a future reader can see why the setters deliberately evaluate them. Apply the repository's `csharp-docs` skill to the four public properties when implementing the change. For example, document width as the horizontal distance, with assignments moving the right defining point relative to the left.

Use these setter bodies for Rider's block-level update of `Width` and `Height` respectively.

    _bottomRight.X = _topLeft.X + value;
    _ = TopRight;
    Layout();

    _topLeft.Y = _bottomRight.Y - value;
    _ = TopRight;
    Layout();

In each position setter, after assigning both defining coordinates, use this common tail.

    _ = TopRight;
    _ = BottomLeft;
    PreviewTools.TransformPreviewPoint(this);
    Layout();

Keep the existing geometry conventions, including the use of absolute values in the dimension getters. No new handling for invalid or missing saved defining points is needed for this report. Run the narrow tests and the actual toolbar scenario below. Record the old and new results in this plan.

**STOP HERE for manual review and commit execution before proceeding.** Use the review steps under Concrete Steps.

### Milestone 3. Record validation in Jira

When Jira edits are authorized, bring the issue description into line with any approved acceptance changes, preserve the original reproduction, and post a short comment with the actual automated and profile results. State any check that remains pending. Verify the recorded results against the completed plan.

**STOP HERE for manual review and commit execution before proceeding.** Use the review steps under Concrete Steps.

## Concrete Steps

Run commands from `C:\Dev\Vixen`. Inspect `git status --short` before editing. Run the following in a Visual Studio Developer PowerShell with the full Windows x64 C++/CLI toolchain. The test project depends on native projects that require full MSBuild. Run both commands once with the test in place and the original production code, then again after the production fix.

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$((Get-Location).Path)/" --filter FullyQualifiedName~PreviewArchMatchPropertiesTests

The expected result before the fix includes a failed match test with `System.NullReferenceException` in `PreviewArch.set_Width`. Afterward the filtered test run should finish with zero failures and execute the match and first-edit cases. If Rider can use the built outputs, the gutter action on the test class provides a convenient rerun. Build the application through the `Vixen.Application` Rider configuration with the matching Windows toolchain before manual validation.

At each milestone boundary, stop execution of subsequent milestones. Run `git status --short` and inspect the changed files with `git diff -- <paths>`. For a milestone that changes repository files, invoke `commit-msg` with the `VIX-4050` prefix and present the paste-ready `Commit message` block. Wait for explicit approval before advancing and create a commit only when requested. Jira-only milestones use the saved description or comment for review and have no repository commit.

## Validation and Acceptance

Run the filtered tests above and inspect the changed C# files in Rider with `get_file_problems`. For the implementation, use Gortex impact before editing, then detect and run its tests, guards, and contract checks on the changed symbols after editing. Record the commands, outcomes, and any checks the environment prevents.

Use a disposable copy of `VixenProfile.zip` from VIX-4050. Open the **Christmas** preview in Preview Setup. Before individually editing any of the 15 center arches, select a pair as a group and click **Match Properties**. The dialog stays responsive and the target gets the reference dimensions and light size. Verify the target retains its own light count and linked elements. Retry with several arches. For a visually obvious match, use different dimensions and light sizes on a disposable copy, save, and reopen before the group selection. Save the matched result, reopen, and repeat the command on the loaded arches. Check the fatal log for absence of this exception during the operation.

Create a new arch and drag a derived corner after matching to check that the visible handle still controls the expected corner. Confirm a mixed selection still gives the existing like-shapes message and leaves the selected shapes intact. On a working baseline where the handles have already been selected, record the existing Undo/Redo behavior for Match Properties. Compare the fixed build against that behavior and confirm Undo/Redo does not introduce a crash. The plan does not extend which properties the undo action records.

## Idempotence and Recovery

The unit tests create fresh in-memory fixtures. For manual retries, reopen a disposable profile copy from its original state so the geometry and selection history are comparable. Keep the reporter's original archive outside the repository and do not commit profile contents or logs. If full MSBuild cannot resolve the C++/CLI target, rerun from a Developer PowerShell with the required Visual Studio components, then run the test command against the resulting build. Preserve unrelated working-tree files.

## Artifacts and Notes

The supplied fatal log identifies this application call sequence.

    VixenPreviewSetup3.toolbarAlignButton_Click (line 559)
    VixenPreviewControl.MatchProperties (line 3004)
    PreviewArch.Match (line 273)
    PreviewArch.set_Width (line 178) -> System.NullReferenceException

The report and profile are in [VIX-4050](https://vixenlights.atlassian.net/browse/VIX-4050). The attachment is `VixenProfile.zip` (Jira attachment `18290`).

## Interfaces and Dependencies

Keep the existing `PreviewArch.Width`, `Height`, `TopLeft`, `BottomRight`, `TopRight`, `BottomLeft`, and `Match(PreviewBaseShape)` signatures and the existing `[DataMember]` fields. The preview module uses the existing .NET data-contract serializer for saved shape data. The regression uses the same serializer plus the repository's existing `Vixen.Tests` xUnit tooling. The production change needs no new project references, dependencies, data fields, or migrations.

Revision 2026-12-05: Recorded the Jira milestones, regression results, implementation, and the developer's successful manual validation. The existing Jira description remained consistent with the approved scope; comment 40651 records the results.
