# Stop Match Properties from moving custom props at non-100% zoom (VIX-4045)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. This document must be maintained in accordance with `.agents/PLANS.md` at the repository root.

## Purpose / Big Picture

In Preview Setup a user can select two or more props of the same type and click the **Match Properties** toolbar button. Every selected prop then takes its size (and rotation) from the first selected prop, the "reference". The reporter of VIX-4045 found that the matched props often jump to a different place on the canvas: sometimes back toward where they were before a recent move, sometimes to a scaled position away from it. The reporter usually works with the preview zoomed to something other than 100% and suspected the zoom was involved.

After this change, Match Properties resizes a custom prop in place at every zoom level. The prop's top-left corner stays where it was on the canvas and only its width, height, and rotation change. You can see it working by zooming the preview to 50% or 200%, selecting two custom props of different sizes, and clicking Match Properties. The target prop now grows or shrinks from its own top-left corner. Before the fix it jumped across the canvas, and at high zoom it could jump almost to the canvas origin.

## Progress

- [x] (2026-12-08 20:10Z) Read VIX-4045 through the Jira REST API (the Atlassian MCP server timed out), traced the toolbar button to the shape `Match` overrides, and identified the root cause in `PreviewCustomProp.Match`.
- [x] (2026-12-08 20:20Z) Designed the fix and the regression tests and wrote this plan.
- [x] (2026-12-08 20:45Z) Milestone 1: Updated the VIX-4045 Jira description with requirements, acceptance criteria, and a test plan (reporter's paragraph kept verbatim; status unchanged).
- [x] (2026-12-08 21:30Z) Milestone 2: Added failing regression tests `PreviewCustomPropMatchPropertiesTests` (TDD, no production edits). Result: Failed 3, Passed 2, as predicted; the fixture also needed the `VixenSystem.Nodes` setup described in Surprises.
- [x] (2026-12-08 21:20Z) Milestone 3, code: fixed `PreviewCustomProp.Match` as written in this plan. Filtered tests 5/5 passed, full `Vixen.Tests` 1250/1250 passed, full Release application build succeeded.
- [x] (2026-12-08 21:39Z) Milestone 3, manual: Jeff Uchitjil ran the Preview Setup validation and reported that all checks passed.
- [x] (2026-12-08 21:39Z) Milestone 4: Compared the Jira description with the delivered behavior (no change needed) and posted the validation results as comment 40658; status unchanged.

## Surprises & Discoveries

- Observation: The movement comes from `PreviewCustomProp`, not from the older shapes. The legacy shapes (line, arch, rectangle, mega tree, and others) store their defining points in unzoomed coordinates and apply zoom only when laying out pixels. Their `Match` overrides keep their first defining point, so their position does not depend on zoom.
  Evidence: `PreviewLine.Match` keeps `_points[0]` and sets `_points[1]` relative to it. `PreviewArch.Match` sets `Width`/`Height`, which keep the left X and bottom Y.

- Observation: `PreviewCustomProp` keeps two coordinate spaces. `PropPixels` (saved with the prop) holds original coordinates: unzoomed and unrotated. `Pixels` holds clones of them that `Layout()` multiplies by `ZoomLevel` and then rotates. `Layout()` calls `UpdateBounds()` after zooming and before rotating, so `Bounds`, and therefore the `Left`, `Top`, `Right`, and `Bottom` properties, are in zoomed, unrotated screen coordinates.
  Evidence: `PreviewCustomProp.Layout` runs `Zoom(); UpdateBounds(); if (RotationAngle != 0) Rotate();`. `Left` returns `(int)Bounds.Left`.

- Observation (root cause): `PreviewCustomProp.Match` calls `Scale(xAspect, yAspect, Left, Top)`. `Scale` transforms `PropPixels` (original space) around the point `(Left, Top)` (zoomed space). At zoom Z, a scale factor s moves the anchor corner by about `L0 · (Z − 1) · (1 − s)`, where L0 is the prop's original left coordinate (the same applies to Y). At 100% zoom the term is zero, so the bug appears only when the preview is zoomed and the two props differ in size. The resize-handle code in the same class already converts with `ZoomCoordToOriginal`. `Match` was the only caller that skipped the conversion.
  Evidence (hand-computed for the regression fixture below, reference original pixels at (100,50) and (298,148), target at (400,300) and (498,348), pixel size 2): at zoom 0.5 the current code computes xAspect = 101/51 and yAspect = 51/26 and scales around (200,150). The target's first pixel moves from (400,300) to about (596.08, 444.23). At zoom 2.0 it moves to about (−4.04, −6.12), close to the canvas origin. This matches the "scaled off" symptom in the report.

- Observation: Moving a prop first is not required to trigger the bug. Any match between custom props of different sizes at zoom ≠ 100% moves the target. The reporter probably noticed it after moves because that is when the offset is most visible.

- Observation (out of scope, recorded for follow-up): `PreviewBaseShape.Match` copies `_rotationAngle` directly. It bypasses the `RotationAngle` setter, which re-centers `RotationAxis`. If a legacy shape is rotated and its center moves during the match, it keeps rotating around the old center and can shift a little. No action in this plan. A separate Jira ticket is recommended.

- Observation (out of scope): `PreviewRectangle.Match` computes Y offsets with `shape._topRight.Y - shape._topRight.Y` (always zero) and repeats the `_topRight` assignments. A skewed rectangle is flattened rather than moved. No action in this plan.

- Observation (test fixture, Milestone 2): `new PreviewCustomProp(1)` and `Layout()` work in the test host, but any zoom change other than to 1.0 throws `NullReferenceException` in `PreviewPixel.Clone` → `PreviewPixel.Node` → `VixenSystem.Nodes.GetElementNode`, because `VixenSystem.Nodes` is null outside the application. The 1.0 case passed only because the `ZoomLevel` setter returns early when the value is unchanged. Fix applied in the test fixture only: the test class joins the existing `PreviewCustomPropStateImportTestCollection` (it mutates process-wide state) and its constructor sets `VixenSystem.Nodes` to `new NodeManager()` by reflection, the same pattern `PreviewCustomPropStateImportTests` uses. No expected value changed.

- Observation (out of scope): `PreviewCustomProp.Clone` assigns `newProp.Pixels = PropPixels` (the original's list), not the clone's own list. That does not cause this bug. Note it in case undo work later touches cloned custom props.

## Decision Log

- Decision: Fix only `PreviewCustomProp.Match`. Compute both the size ratio and the scale anchor in the original (`PropPixels`) coordinate space.
  Rationale: That is the only place where the coordinate spaces are mixed, and the reporter's symptom (zoom-dependent jumps) comes only from this path. Working in original space makes the result independent of zoom. At 100% zoom it is the same as the current behavior, apart from removing the integer truncation of `Left`/`Top` (less than one pixel).
  Date/Author: 2026-12-08, Claude (analysis for Jeff Uchitjil).

- Decision: Keep the existing anchor (the unrotated top-left corner of the target), the existing rotation-copy order, and the existing size semantics. The size semantics include the pixel-size term that `GetCombinedBounds` adds, so a matched prop can still differ from the reference by up to one pixel size.
  Rationale: Changing these would change behavior users already see at 100% zoom. The ticket asks only that the props stop moving.
  Date/Author: 2026-12-08, Claude.

- Decision: Guard against a zero-width or zero-height target by using a ratio of 1 on that axis.
  Rationale: The current code divides by zero, which turns every pixel location into NaN. The guard costs one comparison per axis and cannot change any valid match.
  Date/Author: 2026-12-08, Claude.

- Decision: Keep a fallback for a non-custom-prop reference. Divide that shape's `Left/Top/Right/Bottom` by its own `ZoomLevel`.
  Rationale: `VixenPreviewControl.MatchProperties` already rejects mixed types, so the path cannot be reached from the UI. `Match` is public, though, and the fallback keeps the previous tolerant behavior with correct coordinates.
  Date/Author: 2026-12-08, Claude.

- Decision: Testing strategy is TDD. Write xUnit tests against `PreviewCustomProp` directly and do not touch WinForms.
  Rationale: `PreviewCustomProp` is a plain C# shape class. The existing `PreviewArchMatchPropertiesTests` already constructs preview shapes in `src/Vixen.Tests`, and the bug reproduces with a failing assertion against current code.
  Date/Author: 2026-12-08, Claude.

- Decision: Do not fix the legacy-shape rotation-axis issue or the rectangle typo here.
  Rationale: Neither causes the reported zoom-dependent jump. Fixing them would widen the change to every legacy shape and need its own manual validation.
  Date/Author: 2026-12-08, Claude.

## Outcomes & Retrospective

Milestone 3 (2026-12-08): Match Properties now resizes custom props in place. The automated checks pass, and Jeff Uchitjil reported that all manual Preview Setup checks passed: Match Properties at 50%, 100% and 200% zoom, after moving the target, and with a rotated reference; save and reopen; the mixed-type selection message; and Undo/Redo. No separate notes on Undo/Redo behavior were recorded beyond the pass.

Milestone 4 (2026-12-08): the VIX-4045 requirements and acceptance criteria did not change, so the description was left as is. The validation results are in Jira comment 40658, which was read back and renders correctly.

The purpose of the plan is met. Remaining follow-ups, outside this plan: legacy shapes copy rotation without re-centering their rotation axis, and `PreviewRectangle.Match` has a Y-offset typo. The fallback for a non-custom-prop reference has no automated test; the UI cannot reach it. The lesson for similar work is to check which coordinate space (original or zoomed) each value is in before passing it to a transform.

## Context and Orientation

Vixen is a Windows desktop application (.NET 10, WinForms and WPF) for sequencing light shows. A **preview** is a 2-D canvas that shows the user's lights. **Preview Setup** is the editor where the user draws and arranges **shapes** (also called props) on that canvas. The preview module lives in `src/Vixen.Modules/Preview/VixenPreview/`.

**Zoom.** Preview Setup can be zoomed. Each shape has a `ZoomLevel` property (1.0 = 100%). Shapes store their geometry in unzoomed coordinates and multiply by `ZoomLevel` when they lay out the on-screen pixel positions.

**The button path.** `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewSetup3.cs`, method `toolbarAlignButton_Click`, starts the existing move/resize undo capture (`beginResize_Move(true)`), calls `VixenPreviewControl.MatchProperties()` for `buttonMatchProperties`, and then records the undo action. `src/Vixen.Modules/Preview/VixenPreview/VixenPreviewControl.cs`, method `MatchProperties`, requires two or more selected shapes of the same runtime type. It treats `SelectedShapes()[0]` as the reference and calls `shape.Match(reference)` on every other selected shape. Neither file changes in this plan.

**Custom props.** `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewCustomProp.cs` defines `PreviewCustomProp`, the shape created from a Custom Prop Editor model. It is the shape most modern Vixen profiles use. Its important members:

- `PropPixels` (`List<PreviewPixel>`, saved with the profile) holds each light's `Location` (`System.Windows.Point`, double precision) in **original** coordinates, unzoomed and unrotated.
- `Pixels` holds what is drawn. At zoom 1 with no rotation it is the same list as `PropPixels`. Otherwise `Layout()` replaces it with clones, multiplies each location by `ZoomLevel` (`Zoom()`), calls `UpdateBounds()`, and then rotates about `_rotationCenter` (`Rotate()`).
- `Bounds` (`System.Windows.Rect`) is the union of `Rect(location, PixelSize, PixelSize)` over `Pixels`, computed before rotation. It is therefore in **zoomed, unrotated** coordinates. `Left`, `Top`, `Right`, and `Bottom` are `Bounds` edges cast to `int`.
- `Scale(scaleX, scaleY, centerX, centerY)` (private) applies a `ScaleTransform` to every `PropPixels` location and then calls `Layout()`. The center must be in original coordinates. The resize-handle code in `MouseMove` passes `ZoomCoordToOriginal(...)`, which divides by `ZoomLevel`.
- `Match(PreviewBaseShape matchShape)` (public override) is the method being fixed. It currently computes the size ratio from `Bottom - Top` and `Right - Left` (zoomed), copies `RotationAngle`, and calls `Scale(xAspect, yAspect, Left, Top)` with a **zoomed** anchor. That is the defect.

`GetCombinedBounds(IEnumerable<Rect>)` is a `protected static` helper on the base class `PreviewBaseShape` (`src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewBaseShape.cs`). It returns the union rectangle, or `Rect(0,0,0,0)` for an empty sequence.

**Tests.** `src/Vixen.Tests/Vixen.Tests.csproj` is an xUnit project that references the preview module and targets `net10.0-windows`, so `System.Windows.Point` and `System.Windows.Rect` are available. `src/Vixen.Tests/Preview/VixenPreview/PreviewArchMatchPropertiesTests.cs` (from VIX-4050) is the closest example: namespace `Vixen.Tests.Preview.VixenPreview`, plain `[Fact]`/`[Theory]` tests, and no fixtures or mocks. Two of the test project's dependencies are C++/CLI projects, so the project must be built with full MSBuild before `dotnet test --no-build` can run it.

**Tooling.** The developer uses JetBrains Rider with its MCP server and the Gortex code-graph MCP server. Agents edit indexed C# source through Gortex (`change` impact, then `edit`, then `change` detect/tests/guards/contract). After every code edit they run Rider's file inspections (`get_file_problems`) on the touched files and fix any warning introduced on the changed lines.

## Plan of Work

### Milestone 1: JIRA Issue Specification Sync

Target Model Tier: Low-Reasoning / Fast

Context: Jira issue VIX-4045 ("Match properties preview button moves elements"), project VIX, site `https://vixenlights.atlassian.net`. The current description holds only the reporter's text. This milestone replaces it with the reporter's text plus requirements, acceptance criteria, and a test plan. No repository files change.

Plan of Work: Update the issue description with the payload below and keep the reporter's original paragraph verbatim at the top. Do not change status, assignee, or other fields.

Concrete Steps: Call the Atlassian MCP tool `editJiraIssue` with `cloudId` = `cc8261dc-f522-4dfa-96f0-3effdc1f0a1f`, `issueIdOrKey` = `VIX-4045`, `contentFormat` = `markdown`, and `fields` = `{ "description": <payload> }`. The payload must be real Markdown (`##` headings), not Jira wiki markup. If the MCP server is unavailable or rejects the call, use the Jira REST API v3 instead (`PUT /rest/api/3/issue/VIX-4045`, basic auth with the Atlassian e-mail and API token from the user's Claude configuration). The REST API needs the description as Atlassian Document Format (ADF): write the JSON body to a temporary file first and convert each heading, paragraph, and list item to ADF nodes. Never print the token. The payload:

    When using the match properties button in preview setup it often moves elements. It feels like it does this if you move items first and then use match properties on the item it matches the properties but also moves it either back to where it was or somewhere scaled off where it was before your original move. I am often working on previews in a non 100% scale setting, this may influence when and how it moves.

    ## Root cause

    Custom props store their lights in unzoomed coordinates, but Match Properties scaled them around the prop's zoomed on-screen corner. At any zoom other than 100% this shifted the matched prop by an amount proportional to the zoom difference, the size change, and the prop's distance from the canvas origin. Moving the prop first is not required; it only makes the jump easier to notice.

    ## Requirements

    - Match Properties on custom props resizes each target so it matches the reference's width and height, and copies the reference's rotation angle, without moving the target's top-left corner, at every preview zoom level.
    - At 100% zoom the result is unchanged from today's behavior (within one pixel).
    - The reference prop is never modified.
    - Matched props keep their own lights and element assignments.
    - Other shape types and the "like shapes only" check are unchanged.

    ## Acceptance criteria

    - With the preview zoomed to 50% and to 200%, matching a smaller custom prop to a larger one (and the reverse) leaves the target's top-left corner where it was; only its size (and rotation) change.
    - The same check passes after first moving the target prop.
    - At 100% zoom, Match Properties produces the same result as before.
    - Saving, closing, and reopening the preview shows the matched props where they were left.
    - Automated regression tests cover zoom levels 1.0, 0.5 and 2.0, a rotated reference, and an unchanged reference.

    ## Test plan

    - Automated: new xUnit tests `PreviewCustomPropMatchPropertiesTests` in `src/Vixen.Tests`; they fail before the fix at zoom 0.5 and 2.0 and pass after it.
    - Manual: in Preview Setup, place two custom props of different sizes, zoom to 50%, 100% and 200%, move the target, select the reference first and the target second, click Match Properties, and confirm the target does not move. Repeat with a rotated reference. Save and reopen the preview and confirm positions persist. Confirm Undo/Redo behaves as before.

Validation and Acceptance: Read the issue back (MCP `getJiraIssue`, or `GET /rest/api/3/issue/VIX-4045?fields=description`). Confirm the four headings render as headings and the reporter's paragraph is intact.

STOP BOUNDARY: Jira-only milestone. No repository files change, so skip `git status` and `commit-msg`. STOP HERE for manual review and commit execution before proceeding.

### Milestone 2: Failing regression tests (TDD)

Target Model Tier: Low-Reasoning / Fast

Context: Add one new test file. Do **not** modify any production file in this milestone.

Plan of Work: Create `src/Vixen.Tests/Preview/VixenPreview/PreviewCustomPropMatchPropertiesTests.cs` with the exact content below (tabs for indentation, LF line endings, per `src/.editorconfig`). The fixture builds each prop with two lights at known original coordinates and pixel size 2, then sets the zoom level. Reference lights are at (100,50) and (298,148), so its original bounds are 200 × 100. Target lights are at (400,300) and (498,348), so its original bounds are 100 × 50. Matching should therefore double the target around its own top-left corner. The first light stays at (400,300) and the second moves to (400 + 2·98, 300 + 2·48) = (596,396), at every zoom.

    using System.Linq;
    using VixenModules.Preview.VixenPreview.Shapes;
    using Xunit;
    using WinPoint = System.Windows.Point;

    namespace Vixen.Tests.Preview.VixenPreview;

    public class PreviewCustomPropMatchPropertiesTests
    {
    	private const int LightSize = 2;
    	private const int Precision = 6;

    	[Theory]
    	[InlineData(1.0)]
    	[InlineData(0.5)]
    	[InlineData(2.0)]
    	public void Match_AtAnyZoomLevel_KeepsTargetTopLeftAndCopiesReferenceSize(double zoomLevel)
    	{
    		var reference = CreateProp(100, 50, 298, 148, zoomLevel);
    		var target = CreateProp(400, 300, 498, 348, zoomLevel);
    		var targetPixels = target.PropPixels.ToArray();

    		target.Match(reference);

    		AssertLocation(400, 300, target.PropPixels[0]);
    		AssertLocation(596, 396, target.PropPixels[1]);
    		Assert.Equal(targetPixels, target.PropPixels);
    		Assert.Equal((int)(400 * zoomLevel), target.Left);
    		Assert.Equal((int)(300 * zoomLevel), target.Top);
    	}

    	[Fact]
    	public void Match_WhenZoomedAndReferenceRotated_CopiesRotationWithoutMovingTarget()
    	{
    		var reference = CreateProp(100, 50, 298, 148, 0.5);
    		reference.RotationAngle = 90;
    		var target = CreateProp(400, 300, 498, 348, 0.5);

    		target.Match(reference);

    		Assert.Equal(90, target.RotationAngle);
    		AssertLocation(400, 300, target.PropPixels[0]);
    		AssertLocation(596, 396, target.PropPixels[1]);
    	}

    	[Fact]
    	public void Match_WhenZoomed_DoesNotChangeReference()
    	{
    		var reference = CreateProp(100, 50, 298, 148, 0.5);
    		var target = CreateProp(400, 300, 498, 348, 0.5);

    		target.Match(reference);

    		AssertLocation(100, 50, reference.PropPixels[0]);
    		AssertLocation(298, 148, reference.PropPixels[1]);
    		Assert.Equal(0.5, reference.ZoomLevel);
    	}

    	private static PreviewCustomProp CreateProp(double left, double top, double right, double bottom, double zoomLevel)
    	{
    		var prop = new PreviewCustomProp(1);
    		prop.PropPixels.Add(new PreviewPixel(new WinPoint(left, top), LightSize));
    		prop.PropPixels.Add(new PreviewPixel(new WinPoint(right, bottom), LightSize));
    		prop.Layout();
    		prop.ZoomLevel = zoomLevel;
    		return prop;
    	}

    	private static void AssertLocation(double expectedX, double expectedY, PreviewPixel pixel)
    	{
    		Assert.Equal(expectedX, pixel.Location.X, Precision);
    		Assert.Equal(expectedY, pixel.Location.Y, Precision);
    	}
    }

Run the commands in Concrete Steps (filtered to this class). Expected outcome before the fix: the class compiles. Three test cases fail and two pass:

    Match_AtAnyZoomLevel_KeepsTargetTopLeftAndCopiesReferenceSize(zoomLevel: 1)   Passed  (baseline: 100% zoom already works)
    Match_AtAnyZoomLevel_KeepsTargetTopLeftAndCopiesReferenceSize(zoomLevel: 0.5) Failed  Expected 400, Actual ~596.078431
    Match_AtAnyZoomLevel_KeepsTargetTopLeftAndCopiesReferenceSize(zoomLevel: 2)   Failed  Expected 400, Actual ~-4.040404
    Match_WhenZoomedAndReferenceRotated_CopiesRotationWithoutMovingTarget         Failed  Expected 400, Actual ~596.078431
    Match_WhenZoomed_DoesNotChangeReference                                       Passed  (guard)

If the zoom 1.0 case or the reference guard fails, or a case fails for a reason other than the target's first light moving (for example an exception while building the fixture), stop and record it in `Surprises & Discoveries`. Do not change the expected values to make a test pass. Record the actual failure output in `Artifacts and Notes`.

Rider inspection gate: run Rider `get_file_problems` on the new test file and fix every warning or error it reports in that file.

Validation and Acceptance: the filtered run shows `Failed: 3, Passed: 2`, with the failures as above. `git status --short` shows only the new test file and this plan.

STOP BOUNDARY: Run `git status --short` and `git diff` / inspect the new file. Invoke the `commit-msg` skill (`.agents/skills/commit-msg/SKILL.md`) for this milestone's files only, with the `VIX-4045` prefix, and present the paste-ready `Commit message` block. Do not commit unless asked. STOP HERE for manual review and commit execution before proceeding.

### Milestone 3: Fix `PreviewCustomProp.Match`

Target Model Tier: Mid-Reasoning

Context: One production file, `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewCustomProp.cs`, class `VixenModules.Preview.VixenPreview.Shapes.PreviewCustomProp`. The file already has `using System.Windows;` (so `Rect` is `System.Windows.Rect`), and implicit usings provide LINQ. No signature changes, new fields, saved-data changes, or project references.

Plan of Work: Call Gortex `change(operation:"impact")` on `PreviewCustomProp.Match` before editing (its only production caller is `VixenPreviewControl.MatchProperties`). Then replace the body of `Match` and add two private helpers directly below it. The behavior contract:

1. Compute the target's original-space bounds from `PropPixels`: the union of `Rect(location.X, location.Y, PixelSize, PixelSize)` over every light, using the base helper `GetCombinedBounds`. This matches how `UpdateBounds` measures, but without zoom or rotation.
2. Compute the reference's original-space bounds the same way when the reference is a `PreviewCustomProp`. Otherwise divide its `Left`, `Top`, `Right - Left`, and `Bottom - Top` by its `ZoomLevel`.
3. `xAspect` = reference width / target width, or 1 if the target width is not greater than 0. `yAspect` = reference height / target height, or 1 if the target height is not greater than 0.
4. If the reference is a `PreviewCustomProp`, set `RotationAngle` from it, as the current code does.
5. Call `Scale(xAspect, yAspect, targetBounds.Left, targetBounds.Top)`. The anchor is now in the same original space as `PropPixels`. `Scale` already calls `Layout()`.

Replacement code (keep the file's tab indentation):

    /// <inheritdoc />
    /// <remarks>
    /// The size ratio and the scaling anchor are computed from <see cref="PropPixels"/>, which hold unzoomed and
    /// unrotated coordinates. This keeps the prop's top-left corner in place at every preview zoom level.
    /// </remarks>
    public override void Match(PreviewBaseShape matchShape)
    {
    	var customProp = matchShape as PreviewCustomProp;
    	var referenceBounds = customProp?.GetOriginalBounds() ?? GetOriginalBounds(matchShape);
    	var targetBounds = GetOriginalBounds();

    	var xAspect = targetBounds.Width > 0 ? referenceBounds.Width / targetBounds.Width : 1;
    	var yAspect = targetBounds.Height > 0 ? referenceBounds.Height / targetBounds.Height : 1;

    	if (customProp != null)
    	{
    		//match up the rotation angle and set it directly
    		//the scale below will call layout, so no need to do it twice.
    		RotationAngle = customProp.RotationAngle;
    	}

    	Scale(xAspect, yAspect, targetBounds.Left, targetBounds.Top);
    }

    /// <summary>
    /// Gets the bounds of the prop's lights in original (unzoomed, unrotated) coordinates.
    /// </summary>
    /// <returns>The union of every light's location and size in <see cref="PropPixels"/>.</returns>
    private Rect GetOriginalBounds()
    {
    	return GetCombinedBounds(PropPixels.Select(p => new Rect(p.Location.X, p.Location.Y, p.PixelSize, p.PixelSize)));
    }

    /// <summary>
    /// Gets the unzoomed bounds of a shape that is not a custom prop.
    /// </summary>
    /// <param name="shape">The shape whose zoomed edges are converted.</param>
    /// <returns>The shape's bounds divided by its zoom level.</returns>
    private static Rect GetOriginalBounds(PreviewBaseShape shape)
    {
    	var zoom = shape.ZoomLevel;
    	return new Rect(shape.Left / zoom, shape.Top / zoom, (shape.Right - shape.Left) / zoom, (shape.Bottom - shape.Top) / zoom);
    }

Notes for the implementer: `customProp?.GetOriginalBounds()` is a `Rect?`, and `??` falls back to the static overload, so the expression type is `Rect`. Calling the private instance method on another instance of the same class is legal C#. Do not change `Scale`, `Layout`, `UpdateBounds`, the toolbar, or `VixenPreviewControl.MatchProperties`. Apply the `csharp-docs` skill (`.agents/skills/csharp-docs/SKILL.md`) to the `Match` remarks and the two helpers, because `Match` is a public API whose observable behavior changes.

After editing, call Gortex `change(operation:"detect")`, then `change(operation:"tests")`, `change(operation:"guards")`, and `change(operation:"contract")` with the returned symbol IDs, and record the results here.

Rider inspection gate: run Rider `get_file_problems` on `PreviewCustomProp.cs`. Resolve any warning, error, or `.editorconfig` violation on the lines this milestone changed. Leave pre-existing warnings elsewhere in the file alone.

Manual UI verification (the toolbar is WinForms, so there are no automated UI tests): build the application (Rider `Vixen.Application` configuration, or the Release MSBuild command in Concrete Steps) and open Preview Setup on a disposable profile copy. Add two custom props of clearly different sizes, for example from the same Custom Prop Editor model, resizing one with a corner handle. Note the target's top-left corner. At zoom 100%, select the reference, then Ctrl+click the target. Selection order decides the reference, and `SelectedShapes()[0]` is the first selected. Click **Match Properties**. The target takes the reference's size and its top-left corner does not move. Undo, then repeat at 50% and 200% zoom, again after dragging the target to a new place, and again with the reference rotated (for example 45°). Each time, only the target's size and rotation change. Save, close, and reopen the preview and confirm the matched props stay where they were. Check that selecting a custom prop together with a different shape type still shows "You can only match the properties of like shapes." and changes nothing. Record how Undo/Redo after Match Properties behaves compared with the previous build; it must not crash. This plan does not extend what undo restores.

Validation and Acceptance: the filtered test run shows `Passed: 5, Failed: 0`. The full `Vixen.Tests` run shows no new failures compared with the baseline. All manual checks above pass and are recorded in `Outcomes & Retrospective`.

STOP BOUNDARY: Run `git status --short` and `git diff -- src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewCustomProp.cs`. Invoke the `commit-msg` skill for this milestone's files, with the `VIX-4045` prefix, and present the paste-ready `Commit message` block. Do not commit unless asked. STOP HERE for manual review and commit execution before proceeding.

### Milestone 4: Record validation in Jira

Target Model Tier: Low-Reasoning / Fast

Context: VIX-4045. No repository files change. Use the same MCP-then-REST fallback and the same `cloudId` as Milestone 1. Do not transition the issue status.

Plan of Work: If Milestones 2–3 changed any requirement or acceptance criterion, edit the description to match and keep the reporter's paragraph. Then add a comment (`addCommentToJiraIssue`, `contentFormat` = `markdown`) with the actual results. Fill in the bracketed values from `Outcomes & Retrospective`; never claim a check that was not run.

    ## Validation results

    **Fix:** `PreviewCustomProp.Match` now measures sizes and anchors the resize in the prop's unzoomed coordinates, so matched custom props no longer move at non-100% zoom.

    **Automated:** `PreviewCustomPropMatchPropertiesTests` - before fix: [3 failed / 2 passed]; after fix: [5 passed]. Full `Vixen.Tests` run: [N passed, 0 failed].

    **Manual (Preview Setup):** Match Properties at 50%, 100% and 200% zoom, after moving the target, and with a rotated reference: [result]. Save/reopen: [result]. Mixed-type selection message: [result]. Undo/Redo: [result].

    **Not changed / follow-ups:** legacy shapes copy rotation without re-centering their rotation axis; `PreviewRectangle.Match` Y-offset typo. Neither affects this report.

Validation and Acceptance: read the comment back and confirm it renders and matches the recorded results.

STOP BOUNDARY: Jira-only milestone. Skip `git status`/`commit-msg` unless this plan file was updated, in which case present a commit message for the plan. STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Work from the repository root (`C:\Dev\Vixen-wt2` in the analysis environment; any clone root works). Run `git status --short` before editing and preserve unrelated changes. Build and test from a Visual Studio Developer PowerShell with the x64 C++/CLI toolchain, because `dotnet test` alone cannot build the native dependencies:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$((Get-Location).Path)/" --filter FullyQualifiedName~PreviewCustomPropMatchPropertiesTests

For the full regression run, drop the `--filter` argument. To build the application for manual checks:

    msbuild Vixen.sln -m -t:restore -t:Build -p:Configuration=Release -v:m

The output lands in `Release/Output/`. Expected filtered results: Milestone 2 gives `Failed: 3, Passed: 2, Total: 5`, and Milestone 3 gives `Failed: 0, Passed: 5, Total: 5`.

## Validation and Acceptance

The change is accepted when three things hold. The new tests fail before the fix and pass after it. The full test project has no new failures. In Preview Setup, at 50% and 200% zoom, clicking Match Properties on two custom props of different sizes changes only the target's size and rotation and leaves its top-left corner in place, including after the target has been moved and when the reference is rotated. At 100% zoom the result is visually the same as before. Positions persist through save and reopen. Rider shows no new problems on the changed lines.

## Idempotence and Recovery

The tests build fresh in-memory props and leave no files behind. Re-running them is safe. The production change touches one method plus two new private helpers and no saved data, so reverting the commit fully restores the previous behavior. Use a disposable copy of a profile for manual checks so a mistaken match never touches real show data. If full MSBuild cannot resolve the C++/CLI toolchain, rerun from a Developer PowerShell with the Visual Studio C++ workload installed. If `new PreviewCustomProp(1)` throws in the test host because some global Vixen state is missing, record the exception in `Surprises & Discoveries` before changing the fixture.

## Artifacts and Notes

The call chain for the button:

    VixenPreviewSetup3.toolbarAlignButton_Click       (VixenPreviewSetup3.cs)
      -> VixenPreviewControl.MatchProperties           (VixenPreviewControl.cs)
        -> PreviewCustomProp.Match(reference)          (Shapes/PreviewCustomProp.cs)  <- defect
          -> PreviewCustomProp.Scale(sx, sy, Left, Top)  anchor in zoomed space, applied to unzoomed PropPixels

The current (defective) body, for comparison:

    var yAspect =  (matchShape.Bottom - matchShape.Top) / (double)(Bottom - Top);
    var xAspect = (matchShape.Right - matchShape.Left) / (double)(Right - Left);
    ...
    Scale(xAspect, yAspect, Left, Top);

The displacement formula: a scale with factor s around the zoomed anchor Z·L0, applied to the original coordinate L0, gives `L0 · (Z(1 − s) + s)` instead of `L0`. The error is `L0 · (Z − 1)(1 − s)`, which is zero only when Z = 1 or s = 1.

Record actual test output from Milestones 2 and 3 here.

Milestone 3 (2026-12-08):

    Filtered: Passed!  - Failed: 0, Passed: 5, Skipped: 0, Total: 5
    Full:     Passed!  - Failed: 0, Passed: 1250, Skipped: 0, Total: 1250
    msbuild Vixen.sln -t:Build -p:Configuration=Release: Build succeeded, 0 errors

Rider `get_file_problems` on `PreviewCustomProp.cs` reported nothing on the changed lines. Gortex results: `detect` listed `Match` and the two helpers; `guards` has no rules configured; `contract` returned `warn` (behavioral change, blast radius 1, which is the intended change); `tests` reported no coverage, which is wrong, since `PreviewCustomPropMatchPropertiesTests` calls `Match` and exercises the instance helper.

## Interfaces and Dependencies

No public signature changes. At the end of Milestone 3, `VixenModules.Preview.VixenPreview.Shapes.PreviewCustomProp` keeps `public override void Match(PreviewBaseShape matchShape)` (updated remarks) and adds two private helpers: `private Rect GetOriginalBounds()` and `private static Rect GetOriginalBounds(PreviewBaseShape shape)`. `Rect` is `System.Windows.Rect`. The helpers rely on the existing `protected static Rect GetCombinedBounds(IEnumerable<Rect>)` from `PreviewBaseShape`. The tests use xUnit (already referenced by `src/Vixen.Tests`), `PreviewPixel(System.Windows.Point location, int pixelSize)`, and the public `PreviewCustomProp.PropPixels`, `Layout()`, `ZoomLevel`, `RotationAngle`, `Left`, and `Top` members. No NuGet packages, project references, solution entries, or data migrations are needed.

Revision 2026-12-08: Initial plan written from the VIX-4045 report and code analysis.
