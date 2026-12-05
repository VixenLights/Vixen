# Fix Bottom Right patching order for pixel Megatrees

This ExecPlan is a living document maintained in accordance with `.agents/PLANS.md`. Keep `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` current as work proceeds.

## Purpose / Big Picture

When someone creates a pixel Megatree with **Bottom Right** as its wiring start, patching should begin at the bottom of the rightmost string. Today it starts at the top of the leftmost string, so controller outputs can drive pixels in the wrong order. Verify the fix in Display Setup by inspecting the Patching Order list for a small tree and patching it to a temporary controller.

## Progress

- [x] (2026-12-05 00:49Z) Compared the Megatree traversal with the VIX-3482 Pixel Grid fix and identified the incorrect reversal.
- [x] (2026-12-05 01:04Z) Drafted the ExecPlan with a Jira creation milestone and concrete validation cases.
- [x] (2026-12-04 20:12 CST) Milestone 1. Created Jira bug [VIX-4052](https://vixenlights.atlassian.net/browse/VIX-4052) and linked it as Related to VIX-3482.
- [x] (2026-12-04 CST) Milestone 2. Captured the baseline, corrected the Bottom Right traversal, and validated patching. Automated regression coverage passed, and manual Display Setup/controller validation confirmed both Bottom Right use cases are correct.
- [x] (2026-12-04 CST) Milestone 3. Updated [VIX-4052](https://vixenlights.atlassian.net/browse/VIX-4052) with the validation outcome and posted the [validation comment](https://vixenlights.atlassian.net/browse/VIX-4052?focusedCommentId=40653). Read-back verified the description, comment, and Related link to VIX-3482.

## Surprises & Discoveries

- `Megatree.GenerateElements` uses the same `Children.SelectMany(x => x.GetLeafEnumerator().Reverse())` expression that VIX-3482 replaced for vertically oriented Pixel Grids. The Pixel Grid fix is commit `c9e4764814cf08a902416466b35933f277aae866`.
- `Megatree_FormClosed` records only Bottom Left or Bottom Right. The source also contains branches for the two top corners, which the current wizard cannot select.
- Gortex reported no mapped test target for `Megatree.GenerateElements`. The before-and-after check through the wizard and the patching UI exercises the behavior the user sees.

## Decision Log

- Decision made on 2026-12-04 by the user. Create a new Jira issue as the first milestone because this defect has no assigned key. VIX-3482 supplies the historical comparison.
- Decision made on 2026-12-04 by Codex. Change only the Bottom Right traversal and reuse the existing patching-order helper. This applies the vertical Pixel Grid rule directly to the Megatree's vertical strings and preserves the existing separation between element hierarchy and patching order.
- Decision made on 2026-12-04 by Codex. Use a descriptive plan filename while the issue key is pending. Record the assigned key in this file so links to the plan remain stable.

## Outcomes & Retrospective

The traversal problem is established by source comparison. Jira VIX-4052 is recorded and linked to VIX-3482. The pre-fix focused run reproduced the defect: both Bottom Right tests failed with `String 1 Pixel 5` instead of `String 5 Pixel 1`, while the Bottom Left control case passed. The production Bottom Right traversal fix is implemented and covered by three focused tests: both Bottom Right cases pass after the fix, and the Bottom Left control case passes. The user reported that the full solution build succeeds, and the focused Release test-project build also passed. Manual Display Setup/controller validation then confirmed both Bottom Right cases—Zig Zag off and Zig Zag on—produce the correct patching order and controller output mapping. Milestone 3 updated VIX-4052 with the validation outcome and posted the validation comment; read-back verified the issue description, comment, and Related link to VIX-3482.

## Context and Orientation

Patching assigns display elements to controller outputs. An element tree is the hierarchy shown in Display Setup. A leaf is an individual pixel for a pixel Megatree. Patching order is a number stored on each leaf that can override the element tree order when assigning outputs.

In `src/Vixen.Application/Setup/ElementTemplates/Megatree.cs`, `Megatree.GenerateElements` creates a tree group, its string groups in ascending order, and pixels within each string in ascending order. For the Bottom Left start, the normal traversal starts at the base of the leftmost string. Bottom Right should visit the string groups in descending order while still starting at the base. `Megatree_FormClosed` reads the wiring-start controls and the Zig Zag option. `UpdateZigZag` sets the run length to the number of pixels per string. `src/Vixen.Common/Utilities/ElementTemplateHelper.cs` calls the same template through the Display Setup and Preview entry points.

## Architecture Design — Jira VIX-4052

The detected IDE is Rider. Locate `Megatree.GenerateElements` using Gortex, then use Rider to review the small replacement block and inspect the changed lines. For execution, apply the block through the repository-required Gortex edit tool. The snippet below is also suitable for Rider's block-level Apply Snippet review.

Use the existing LINQ traversal and C# practices from the repository's `dotnet-best-practices` skill. Reverse the string groups before flattening each group's leaves. A single group keeps its one group position and retains its normal pixel order. Zig Zag, also called serpentine wiring, reverses every second string after the string direction has been chosen. In `src/Vixen.Modules/Property/Order/OrderModule.cs`, `AddPatchingOrder` already implements this by keeping the first run in order and alternating the direction of later runs. The change uses the existing element tree, order property, and method signatures. Application code changes are confined to `Megatree.cs`. `src/Vixen.Application/Setup/ElementTemplates/PixelGrid.cs` and `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewMegaTree.cs` are comparison references.

## Plan of Work

### Milestone 1 — Create the Jira bug

Use the repository `jira` skill and Atlassian connector. Validate that project `VIX` accepts the Bug issue type and check required fields. Search `VIX` for the same Megatree Bottom Right defect before submitting. Use the summary **Megatree wizard patches pixels from the wrong corner with Bottom Right selected**. Include the following user-facing description and reference VIX-3482 as a related Pixel Grid fix. Add the Jira relationship if the project offers a related-issue link.

**Summary**

Creating a pixel Megatree with Bottom Right selected starts patching at the top of the leftmost string. The first output should drive the bottom pixel of the rightmost string.

**Scope**

Correct Bottom Right on newly created pixel Megatrees. Coverage includes straight wiring, Zig Zag wiring, and the existing Bottom Left behavior.

**Acceptance Criteria**

- Given a five-string tree with five pixels per string, when the wiring start is Bottom Right and Zig Zag is off, patching starts at String 5 Pixel 1 and proceeds upward on each string, then moves left to the next string.
- Given the same tree with Bottom Right and Zig Zag on, patching starts at String 5 Pixel 1, goes up String 5, then goes down String 4 and alternates for the remaining strings.
- Given the same tree with Bottom Left selected, patching starts at String 1 Pixel 1 and visits strings from left to right. With Zig Zag on, every second string is traversed downward.
- Verify these scenarios in Display Setup using Patching Order and controller output patching.

Read the created issue back from Jira and verify its title, description, criteria, and related issue reference. Record the returned key and URL here and replace the pending tracker heading. Confirm that this is the key used in later milestones.

STOP HERE for manual review and commit execution before proceeding. From `C:\Dev\Vixen`, review `git status --short` and the plan diff. If repository files changed, use `commit-msg` with the new Jira key to provide a paste-ready message. Wait for the user's review before advancing. Commits require explicit user direction.

### Milestone 2 — Correct the traversal and verify the wizard

Build and run the current app from Rider before editing. Use a disposable profile to reproduce the wrong first pixel for both Bottom Right modes. Record the first two strings' orders. In the current source, Bottom Right without Zig Zag starts `S1P5 … S1P1`, then `S2P5 … S2P1`. With Zig Zag on, the first string is still `S1P5 … S1P1`, followed by `S2P1 … S2P5`.

Check the working tree and use Gortex `change(operation:"impact")` on `Megatree.GenerateElements`. Read the complete method and use `edit` to replace the assignment in the `StartLocation.BottomRight` block with the following snippet, preserving repository indentation.

    leafNodes = result.First().Children.Reverse().SelectMany(x => x.GetLeafEnumerator());

Use the repository `csharp-docs` skill for the touched public method. Document the existing element-generation contract and that the wiring start determines the pixels' patching order. Retain the shared zigzag call and other start branches. Run Gortex `change(operation:"detect")` and use the returned symbol IDs with `tests`, `guards`, and `contract`. In Rider run `get_file_problems` on `src/Vixen.Application/Setup/ElementTemplates/Megatree.cs` and review diagnostics on the modified lines. Build again, then repeat the checks in Validation and Acceptance with newly created trees.

STOP HERE for manual review and commit execution before proceeding. From `C:\Dev\Vixen`, run `git status --short` and `git diff` for the affected files. Use `commit-msg` with the assigned Jira key to provide a paste-ready message in a `Commit message` block. Wait for the user's review before advancing. Commits require explicit user direction.

### Milestone 3 — Post validation results to Jira

Review the Jira description against the implemented behavior and update it if the accepted requirements or validation scenarios changed. Add a concise comment to the new issue stating the observed first pixel for each wiring start, the observed Zig Zag behavior, whether the controller patch matched, and the build and inspection results. State any checks that remain pending. Read back the issue and verify that the comment is present, then record its link and the final outcome in this plan.

STOP HERE for manual review and commit execution before proceeding. From `C:\Dev\Vixen`, run `git status --short` and review the plan diff. If repository files changed, use `commit-msg` with the assigned Jira key to provide a paste-ready message in a `Commit message` block. Commits require explicit user direction.

## Concrete Steps

From `C:\Dev\Vixen` in PowerShell, inspect the working tree and build the Debug x64 solution before the baseline run and after the fix. The solution build provides the application and the modules the UI loads for the manual check.

    git status --short
    msbuild Vixen.sln -m -restore -t:Build -p:Configuration=Debug -p:Platform=x64 -p:PlatformTarget=x64 -v:m

Expect the build to exit successfully and populate `Debug/Output/`. Run the Debug x64 `Vixen.Application` project in Rider using that build. After editing, check the code diff and whitespace from the same directory.

    git diff --check
    git diff -- src/Vixen.Application/Setup/ElementTemplates/Megatree.cs

A successful whitespace check prints nothing. The source diff should show the Bottom Right assignment and the associated method documentation.

## Validation and Acceptance

In a disposable Vixen profile, open Setup Display and add a Megatree through the element template picker. Enable Pixel Tree and set both Strings and Pixels per String to five. Give each run a unique tree name. For each combination below, select the generated tree in Display Setup and open Configure → Patching Order. Read the full ordered list and close the helper without saving changes. `S5P1` means String 5, Pixel 1. Within each shown range, the omitted pixels are traversed consecutively.

    Bottom Right, Zig Zag off     S5P1…S5P5  S4P1…S4P5  S3P1…S3P5  S2P1…S2P5  S1P1…S1P5
    Bottom Right, Zig Zag on      S5P1…S5P5  S4P5…S4P1  S3P1…S3P5  S2P5…S2P1  S1P1…S1P5
    Bottom Left, Zig Zag off      S1P1…S1P5  S2P1…S2P5  S3P1…S3P5  S4P1…S4P5  S5P1…S5P5
    Bottom Left, Zig Zag on       S1P1…S1P5  S2P5…S2P1  S3P1…S3P5  S4P5…S4P1  S5P1…S5P5

For both Bottom Right cases, patch the whole tree to a fresh block of controller outputs. Use a single-color configuration if prompted, so each pixel consumes one output. Confirm output 1 maps to `S5P1`. With Zig Zag off, outputs 6 and 25 should map to `S4P1` and `S1P5`. With Zig Zag on, outputs 6 and 25 should map to `S4P5` and `S1P5`. Check the element tree still displays strings and their pixels in ascending order.

If the picker accepts one string, create a one-string, five-pixel Bottom Right tree and confirm it starts at `S1P1` with either Zig Zag setting. Record build exit status, scoped IDE diagnostics, and the observed orders. Retest with a new tree each time because the wizard assigns order when it creates the elements.

## Idempotence and Recovery

Once a Jira key is recorded, reuse it. If issue creation times out, search for the exact summary and inspect recent issues before retrying. If posting the validation comment times out, read the comment list before retrying. Keep the manual test trees and controller patches in the disposable profile so repeated runs are independent of existing configuration. Preserve unrelated working-tree edits and inspect the scoped diff before adjusting or retrying the implementation.

## Artifacts and Notes

Use this plan to retain the Jira key and URL, baseline and corrected first strings, the focused test/build results, the controller patching results, and the final Jira comment link. The historical comparison is VIX-3482 and commit `c9e4764814cf08a902416466b35933f277aae866`. Keep actual results beside the expected sequences; Milestone 2 manual validation confirmed both Bottom Right cases matched the expected sequences and controller mappings. Milestone 3 validation comment: https://vixenlights.atlassian.net/browse/VIX-4052?focusedCommentId=40653.

## Interfaces and Dependencies

`Megatree.GenerateElements(IEnumerable<IElementNode>? selectedNodes = null)` continues to return `Task<IEnumerable<ElementNode>>` through `IElementTemplate`. It uses `ElementNode.GetLeafEnumerator()` to enumerate pixels and `OrderModule.AddPatchingOrder` to assign their order numbers. The existing .NET Windows application, Rider inspections, full MSBuild toolchain, and Atlassian connector support execution.

Analysis complete and plan integrated with plans.md.
