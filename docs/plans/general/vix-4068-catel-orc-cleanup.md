# Remove unused Catel and Orc package references (VIX-4068)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root, and it was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md`.

## Purpose / Big Picture

VIX-4068 originally asked to "update Catel, Orc, and Orchestra libs to current". Research showed that Vixen already uses the newest release of every one of these libraries within the generation it is built on (Catel 6). The current releases (Catel 7, Orc 6, Orchestra 8) are a new generation. Every Orc 6 and Orchestra 8 package requires Catel 7, so no Orc piece can be upgraded on its own. Catel 7 replaces Catel's own service container with the standard Microsoft one and changes the base class of every view model, which is a large migration. That migration was split out into the linked issue VIX-4071.

What remains for VIX-4068 is a small cleanup that makes the later migration easier and the build lighter:

1. The Timed Sequence Editor module references the `Catel.Serialization.Json` package, but no Vixen code uses it. It has no Catel 7 release, so it would also block VIX-4071. Remove it.
2. The Fixture Wizard module references `Orc.Controls` and `Orc.SystemInfo` directly, but no Vixen code uses either one. Both still arrive automatically as dependencies of `Orchestra.Core`, which the Fixture Wizard and the main application do use. Remove the redundant direct references.

After this change a user sees no difference: every editor, dialog, and wizard looks and behaves exactly as before. A developer sees two fewer package references, one fewer DLL (`Catel.Serialization.Json.dll`) in the build output, and an unchanged set of Orc and Orchestra DLLs. To see it working, build Release, compare the third-party DLL manifest against the baseline captured before the change, and smoke-test the Timed Sequence Editor marks docker and the Fixture Wizard.

## Progress

- [x] (2026-12-27) Read VIX-4068; surveyed `Directory.Packages.props`, every `.csproj` referencing Catel, Orc, or Orchestra, and the C#/XAML usage of those namespaces; checked NuGet for current versions and package dependency chains; inspected the Catel 7.1.0 source tag.
- [x] (2026-12-27) Agreed with the user to reduce VIX-4068 to cleanup and move the Catel 7 migration to a linked issue. Created VIX-4071 and linked it to VIX-4068 as "relates to".
- [x] (2026-12-27) Milestone 1: Synced VIX-4068 summary and description with the reduced scope. Read-back confirmed the new summary, the three description sections, and the "relates to" link to VIX-4071; Fix Version is empty and status is unchanged (Accepted).
- [x] (2026-12-27) Milestone 2: Captured the baseline manifest (57 lines), removed `Catel.Serialization.Json` from `Directory.Packages.props` and `TimedSequenceEditor.csproj`, rebuilt Release (0 errors, 72 warning lines, same as baseline). Manifest comparison shows only `<= Catel.Serialization.Json.dll|6.2.0`. Leftover search finds no references.
- [x] (2026-12-27) Milestone 3: Removed the direct `Orc.Controls` and `Orc.SystemInfo` references from `FixtureWizard.csproj` and their `PackageVersion` entries from `Directory.Packages.props`. Release rebuild: 0 errors, no NU1603/NU1608. Manifest comparison against baseline: only `<= Catel.Serialization.Json.dll|6.2.0`; all Orc and Orchestra DLLs identical. Rider reports no problems in `FixtureWizard.csproj`.
- [x] (2026-12-27) Milestone 4: End-to-end validation. Full Debug rebuild and full Release rebuild each EXIT 0, 0 errors, 70 warning lines; Vixen_Tests built with full MSBuild, `dotnet test --no-build` passed 1300 of 1300 (0 failed, 0 skipped); Release manifest differs from baseline only by `<= Catel.Serialization.Json.dll|6.2.0`. The user ran all four manual smoke tests (application start with no assembly-load errors, Timed Sequence Editor marks export and import, Fixture Wizard end to end, Custom Prop Editor open and close) and all passed.
- [x] (2026-12-27) Milestone 5: Description checked against the delivered scope (no change needed). Closing validation comment posted to VIX-4068 (comment 40704). Status and Fix Version left unchanged.

## Surprises & Discoveries

- Observation: Every package was already at the newest release of its current major version, except `Catel.Fody` (7.0.0 in use, 7.1.0 available). "Update to current" therefore means a major-version migration.
  Evidence (NuGet stable versions, 2026-12-27): Catel.Core and Catel.MVVM 6.2.0 is the last 6.x, and 7.0.0, 7.0.1, 7.1.0 follow. Orc.Controls 5.4.1 is the last 5.x (6.1.1 is newest). Orc.Wizard 5.2.0 is the last 5.x (6.1.0). Orc.SystemInfo 5.1.0 is the last 5.x (6.0.0). Orchestra.Core 7.3.0 is the last 7.x (8.1.4). Catel.Serialization.Json 6.2.0 is newest overall; there is no 7.x.

- Observation (Milestone 3): The Release build lost two warnings, `MSBUILD : warning : Fody/LoadAssembliesOnStartup: Could not find version attribute for 'Orc.Controls'` and the same for `Orc.SystemInfo`. Those warnings came from the direct references, so removing the references removed them. `FodyWeavers.xml` does not name either package, and the DLLs still arrive transitively through `Orchestra.Core`. Warning count went from 72 to 70 lines, and no warning was added.
- Observation (Milestone 2): An incremental Release Rebuild does not delete the output of a dropped package reference. `Release\Output\Catel.Serialization.Json.dll` (dated Nov 2025) stayed in place after the rebuild, although no `deps.json` referenced it. It was deleted by hand from the gitignored `Release\Output` folder, and the manifest was then recaptured. Milestone 3 and 4 should expect the same and delete stale output before comparing.
- Observation (Milestone 2): Rider `get_file_problems` cannot analyze `Directory.Packages.props` ("File is not included in any project of the current solution"). The `.csproj` analyzed cleanly with no errors.

- Observation: No Orc 6 package can be adopted while staying on Catel 6.
  Evidence (package `.nuspec` dependencies): Orc.Automation 6.0.1 needs Catel.MVVM >= 7.0.0; Orc.Theming 6.0.0/6.1.0 needs Catel.MVVM >= 7.0.0/7.0.1; Orc.FileSystem 6.0.0 and Orc.Serialization.Json 6.0.0 need Catel.Core >= 7.0.0; Orc.SystemInfo 6.0.0 needs Catel.Core >= 7.0.0; Orc.Controls 6.x, Orc.Wizard 6.x, and Orc.LogViewer 6.x depend on Orc.Automation and Orc.Theming 6.x; Orchestra.Core 8.1.4 needs Catel.MVVM >= 7.0.1 and Orc 6.x.

- Observation: `Orchestra.Core` 7.3.0 already depends on `Orc.Controls` >= 5.4.1 and `Orc.SystemInfo` >= 5.1.0, the exact versions Vixen pins. `Orc.Wizard` 5.2.0 depends on Orc.Automation >= 5.1.0 and Orc.Theming >= 5.4.0 (not on Orc.Controls). The direct references in `FixtureWizard.csproj` are therefore redundant for version resolution.

- Observation: Gortex did not serve text search for this worktree during analysis (the worktree overlay was still awaiting discovery), and Gortex does not index MSBuild XML. Usage was confirmed with ripgrep over `src/**/*.cs`, `*.xaml`, `*.config`, and `*.json`: there are no matches for `Orc.Controls`, `Orc.SystemInfo`, `Catel.Runtime`, or `Catel.Serialization`, and no XAML `xmlns` that points at an Orc or Orchestra namespace. The only Orc/Orchestra code in use is `Orc.Wizard` and `Orc.Theming` (fixture wizard and `src/Vixen.Application/Setup/ElementTemplates/IntelligentFixtureTemplate.cs`), the `/Orc.Wizard;component/themes/generic.xaml` resource, and the Orchestra `ApplyTheme()` extension at `src/Vixen.Application/VixenApplication.cs` line 90.

- Observation (for VIX-4071): Catel 7 is a breaking rewrite. See "Catel 7 research notes for VIX-4071" under Artifacts and Notes.

## Decision Log

- Decision: Limit VIX-4068 to removing unused or redundant package references. Move the Catel 7 / Orc 6 / Orchestra 8 / Catel.Fody 7.1 upgrade to VIX-4071.
  Rationale: No Orc or Orchestra upgrade is possible without Catel 7, and the Catel 7 migration touches about 65 view model and model types and about 45 service-lookup call sites, and needs architectural decisions (how runtime-loaded modules register services, how library logging reaches NLog). It deserves its own issue and plan.
  Date/Author: 2026-12-27, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Do not bump `Catel.Fody` from 7.0.0 to 7.1.0 in this issue.
  Rationale: Catel.Fody is a build-time code weaver (a tool that rewrites compiled code to add property-change notifications). 7.0.0 is proven to work with Catel 6.2. Whether 7.1.0 emits calls that only exist in Catel 7 has not been verified, and the upgrade belongs with the Catel 7 migration in VIX-4071.
  Date/Author: 2026-12-27, Claude.

- Decision: Remove the `Orc.Controls` and `Orc.SystemInfo` `PackageVersion` entries from `Directory.Packages.props` together with the direct references.
  Rationale: The repository uses central package management (`ManagePackageVersionsCentrally=true`) with transitive pinning off (`CentralPackageTransitivePinningEnabled=false`). With pinning off, a `PackageVersion` entry with no matching `PackageReference` has no effect, so leaving it would only mislead readers. Orchestra.Core 7.3.0 resolves both packages to the same versions (5.4.1 and 5.1.0) on its own. The manifest comparison in Milestone 3 proves the output is unchanged.
  Date/Author: 2026-12-27, Claude.

- Decision: Leave the other Fody weavers in `FixtureWizard.csproj` (`LoadAssembliesOnStartup.Fody`, `ModuleInit.Fody`, `Obsolete.Fody`) and the redundant direct `Catel.Core` references in projects that also reference `Catel.MVVM` untouched.
  Rationale: They were not confirmed unused, and changing them is outside the agreed cleanup. VIX-4071 will revisit all Catel references anyway.
  Date/Author: 2026-12-27, Claude.

- Decision: Testing strategy is "No Unit Tests (build, manifest, and manual verification only)".
  Rationale: Only MSBuild project files change; no C# logic changes, so there is no seam for a unit test. Proof comes from clean Debug and Release builds, the existing unit-test suite passing, a before/after manifest of third-party DLLs in the build output, and manual smoke tests of the two affected modules.
  Date/Author: 2026-12-27, Claude.

## Outcomes & Retrospective

VIX-4068 is complete in scope. Two unused or redundant references were removed (`Catel.Serialization.Json` and the direct `Orc.Controls` and `Orc.SystemInfo` references), commits `bfc02e1a7` and `771571d4c`. Debug and Release builds succeed; 1300 unit tests pass; the Release output differs from baseline only by the removed `Catel.Serialization.Json.dll`; and the user passed all four manual smoke tests. Two lessons for future work: an incremental Rebuild leaves stale output for dropped references, so delete it before comparing; and Rider cannot analyze `Directory.Packages.props`. The Catel 7 / Orc 6 / Orchestra 8 migration remains open in VIX-4071.

## Context and Orientation

Development environment: JetBrains Rider Air with the Rider MCP tools (`get_file_problems` for file inspections, `build_solution_start` for builds) and the Gortex MCP code graph. Gortex indexes C# symbols, not MSBuild XML, so this plan targets files by path; read and edit these project files with ordinary file tools. Shell commands below are PowerShell, run from the repository root `C:\Dev\Vixen-wt1` (or wherever the repository is checked out). Python is not installed on the development machine; do not use it. Work happens on branch `VIX-4068`. Before editing, run `git status` and confirm the tree is clean apart from this plan file.

Vixen is a .NET 10 Windows desktop application (WinForms main window that hosts WPF editors). Its third-party libraries come from NuGet. *Central package management* means every package version is declared once in `Directory.Packages.props` at the repository root as `<PackageVersion Include="Name" Version="x.y.z" />`, and each project lists only `<PackageReference Include="Name" />` without a version. *Transitive* dependencies are packages pulled in automatically because a referenced package depends on them.

*Catel* is an MVVM (Model-View-ViewModel, a pattern that separates WPF screens from their logic) framework used by Vixen's WPF editors. *Orc* is a family of WPF component libraries built on Catel (`Orc.Wizard` provides the wizard framework used by the Fixture Wizard; `Orc.Theming` provides theme and accent-color services). *Orchestra* is an application shell library built on Catel and Orc; Vixen uses only its `ApplyTheme()` extension and gets Orc.Controls, Orc.SystemInfo, Orc.Theming, and Orc.Automation through it.

The files this plan changes:

- `Directory.Packages.props` (repository root). Lines 7–10 declare Catel.Core 6.2.0, Catel.Fody 7.0.0, Catel.MVVM 6.2.0, Catel.Serialization.Json 6.2.0. Lines 36–39 declare Orc.Controls 5.4.1, Orc.SystemInfo 5.1.0, Orc.Wizard 5.2.0, Orchestra.Core 7.3.0.
- `src/Vixen.Modules/Editor/TimedSequenceEditor/TimedSequenceEditor.csproj`. Line 16 is `<PackageReference Include="Catel.Serialization.Json" />`. It is the only project that references this package. The project also references `Newtonsoft.Json` directly (line 20), so removing Catel.Serialization.Json (which depends on Newtonsoft.Json) does not remove Newtonsoft.Json.
- `src/Vixen.Modules/Editor/FixtureWizard/FixtureWizard.csproj`. Lines 22–23 are `<PackageReference Include="Orc.Controls" />` and `<PackageReference Include="Orc.SystemInfo" />`. It is the only project that references them. Lines 24–25 (`Orc.Wizard`, `Orchestra.Core`) stay.

Build output goes to `Release\Output\` or `Debug\Output\` under the repository root, with modules in subfolders. The installer (`src/Vixen.Installer`) harvests everything in that folder, so removing a DLL from the output removes it from the installer automatically; no installer source lists these DLLs by name (verified with ripgrep).

## Plan of Work

### Milestone 1 — JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

Scope: bring VIX-4068's summary and description in line with the reduced scope. This milestone changes no repository files, so skip `git status` and `commit-msg`. Do not change the issue's status or Fix Version.

Concrete steps: call `mcp__atlassian__editJiraIssue` with `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4068`, content format markdown, setting the summary to `Remove unused Catel and Orc library references` and the description to the payload below (copy it without the four-space indentation).

    ## Summary

    Vixen already uses the newest Catel, Orc, and Orchestra releases available for the library generation it is built on. Moving to the newest generation (Catel 7, Orc 6, Orchestra 8) is a larger migration, because every newer Orc and Orchestra release requires Catel 7. That migration is tracked in VIX-4071. This issue removes library references that Vixen does not use, so the build is lighter and the later migration has fewer pieces to move.

    ## Scope

    - Remove the unused Catel JSON serialization library from the Timed Sequence Editor.
    - Remove the redundant direct references to the Orc Controls and Orc System Info libraries from the Fixture Wizard. These libraries are still delivered with Vixen because the Orchestra library depends on them.
    - No user-visible behavior changes. All editors, dialogs, and the Fixture Wizard look and behave as before.
    - Upgrading Catel, Orc, or Orchestra to a newer release is out of scope (see VIX-4071).

    ## Acceptance Criteria

    - Given a Release build, when it completes, then it succeeds and the Catel JSON serialization library is no longer in the build output, while the Orc and Orchestra libraries in the output are the same files and versions as before.
    - Given the Timed Sequence Editor is open, when marks are imported and exported through the marks docker, then it works as before.
    - Given the Fixture Wizard is started from Display Setup, when it is completed, then the fixture is created as before and the wizard displays correctly in the dark theme.
    - Given the unit test suite is run, when it finishes, then all tests pass.

Validation and acceptance: read VIX-4068 back with `mcp__atlassian__getJiraIssue` and confirm the summary and the three description sections match. Confirm VIX-4068 shows a "relates to" link to VIX-4071.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Capture the baseline, then remove Catel.Serialization.Json

Target Model Tier: Mid-Reasoning

Scope: record what third-party DLLs the current build produces, then remove the unused package. At the end, `Catel.Serialization.Json` is referenced nowhere and the build output lacks `Catel.Serialization.Json.dll`, with everything else unchanged.

Work, in order:

First, before editing anything, build Release (command 1 under Concrete Steps) and capture the baseline manifest (command 2). The baseline file lives outside the repository so it never gets committed.

Second, edit `src/Vixen.Modules/Editor/TimedSequenceEditor/TimedSequenceEditor.csproj`: delete the single line `<PackageReference Include="Catel.Serialization.Json" />` inside the first package `ItemGroup`. Change nothing else in the file; keep its existing tab/space mix exactly as is.

Third, edit `Directory.Packages.props`: delete the single line `<PackageVersion Include="Catel.Serialization.Json" Version="6.2.0" />`.

Fourth, rebuild Release, capture the "after" manifest, and compare (commands 1, 3, 4). Run the Rider `get_file_problems` inspection on both edited files; if Rider reports that a file is not part of a project (as happened for props files in VIX-4063), record that in Surprises & Discoveries and continue.

Validation and acceptance: the build succeeds with no new warnings or errors. The manifest comparison shows only lines ending in `Catel.Serialization.Json.dll` as removed (`<=`), and no other differences. A ripgrep for `Catel.Serialization.Json` across `*.csproj` and `*.props` returns nothing. Then output a commit message using the `commit-msg` skill (for example subject `VIX-4068 Remove unused Catel.Serialization.Json reference`); do not commit unless the user asks.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Remove redundant Orc.Controls and Orc.SystemInfo references

Target Model Tier: Mid-Reasoning

Scope: remove the two direct references that nothing uses and that Orchestra.Core already supplies. At the end, the build output contains exactly the same Orc and Orchestra DLLs, at the same versions, as the baseline.

Work: edit `src/Vixen.Modules/Editor/FixtureWizard/FixtureWizard.csproj` and delete the two lines `<PackageReference Include="Orc.Controls" />` and `<PackageReference Include="Orc.SystemInfo" />`. Keep `Orc.Wizard`, `Orchestra.Core`, `Catel.MVVM`, `Catel.Fody`, and the other Fody weavers. Edit `Directory.Packages.props` and delete `<PackageVersion Include="Orc.Controls" Version="5.4.1" />` and `<PackageVersion Include="Orc.SystemInfo" Version="5.1.0" />`. Rebuild Release, capture the "after" manifest, and compare against the baseline from Milestone 2. Run Rider `get_file_problems` on both edited files.

Validation and acceptance: the build succeeds with no new warnings, in particular no `NU1603`/`NU1608` package-resolution warnings. The comparison against the baseline shows only the `Catel.Serialization.Json.dll` removals from Milestone 2; every `Orc.*.dll` and `Orchestra.*.dll` line is identical (same relative path and file version). If any Orc file is missing or a version differs, restore the two `PackageReference` lines and both `PackageVersion` lines, record the finding in Surprises & Discoveries, and stop for the user's decision. Output a commit message using the `commit-msg` skill (for example subject `VIX-4068 Remove redundant Orc.Controls and Orc.SystemInfo references`).

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — End-to-end validation

Target Model Tier: Mid-Reasoning

Scope: prove the cleanup changes nothing a user can see. No repository files change, except updating this plan's living sections with the evidence.

Work: run a full Debug rebuild and a full Release rebuild (command 1 and its Debug variant). Build and run the unit tests (commands 5 and 6). Re-run the manifest comparison on the Release output. Then ask the user to perform the manual smoke tests below, because they need the running application and a person to look at it, and record what they report:

1. Start Vixen from `Release\Output\VixenApplication.exe`. Confirm the main window opens and the Vixen log (the `Logs` folder of the active Vixen profile) has no new errors about missing assemblies (`FileNotFoundException`, `Could not load file or assembly`).
2. Open a sequence in the Timed Sequence Editor. Open the Marks docker, export a mark collection, then import it back. Both complete without errors.
3. Open Display Setup, add an Intelligent Fixture element so the Fixture Wizard starts, step through every page, and finish. The wizard pages render in the dark theme with blue page markers, and the fixture is created.
4. Open Tools > Custom Prop Editor and close it, to confirm another Catel-based window still opens.

Validation and acceptance: both builds succeed; unit tests report zero failures (record the passed count); the manifest differs from baseline only by the removed `Catel.Serialization.Json.dll`; the user confirms the four smoke tests. Update Progress, Outcomes & Retrospective, and Artifacts and Notes with the evidence. If this plan file changed, output a commit message using the `commit-msg` skill.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 5 — Final JIRA alignment and validation comment

Target Model Tier: Low-Reasoning / Fast

Scope: if anything in Milestones 2–4 changed the requirements or acceptance criteria, update the VIX-4068 description with `mcp__atlassian__editJiraIssue` to match. Then add a closing comment. Do not transition the issue status and do not set Fix Version. This milestone changes no repository files except recording the outcome in this plan.

Concrete steps: call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4068`, and this markdown body (fill in the bracketed values from Milestone 4; remove the indentation):

    Cleanup complete.

    - Removed the unused Catel JSON serialization library and the redundant direct Orc Controls and Orc System Info references.
    - Debug and Release builds succeed. Unit tests: [N] passed, 0 failed.
    - Build output compared before and after: only the Catel JSON serialization library was removed; Orc and Orchestra libraries are unchanged.
    - Smoke tested: application start, Timed Sequence Editor marks import/export, Fixture Wizard end to end, Custom Prop Editor open/close. No errors.
    - The Catel 7 / Orc 6 / Orchestra 8 upgrade continues in VIX-4071.

Validation and acceptance: read the issue back and confirm the comment is present and the description matches the delivered scope. Record completion in Progress and write the final Outcomes & Retrospective entry; output a commit message for the plan update using the `commit-msg` skill.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

All commands run in PowerShell from the repository root.

1. Release rebuild (use `-p:Configuration=Debug` for the Debug variant):

        msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

    Expect the build to end with `0 Error(s)`. Note the warning count before the change so a later build can be compared.

2. Capture the baseline manifest of third-party DLLs (run once, before any edit):

        $out = (Resolve-Path 'Release\Output').Path
        New-Item -ItemType Directory -Force "$env:TEMP\vix4068" | Out-Null
        Get-ChildItem $out -Recurse -File -Include 'Catel*.dll','Orc*.dll','Orchestra*.dll','ControlzEx.dll','Newtonsoft.Json.dll' |
            ForEach-Object { '{0}|{1}' -f $_.FullName.Substring($out.Length + 1), $_.VersionInfo.FileVersion } |
            Sort-Object | Set-Content "$env:TEMP\vix4068\before.txt"

3. Capture the "after" manifest: the same command, writing to `"$env:TEMP\vix4068\after.txt"`.

4. Compare:

        Compare-Object (Get-Content "$env:TEMP\vix4068\before.txt") (Get-Content "$env:TEMP\vix4068\after.txt")

    Expected after Milestone 2 and after Milestone 3: only lines whose path ends in `Catel.Serialization.Json.dll`, each with `SideIndicator` `<=`. Any `=>` line, or any `<=` line for another file, is a failure.

5. Build the test project (needs full MSBuild because of C++/CLI dependencies):

        msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m

6. Run the tests:

        dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$((Get-Location).Path)\"

    Expect `Failed: 0`.

7. Leftover check:

        rg -n "Catel.Serialization.Json|Orc.Controls|Orc.SystemInfo" -g "*.csproj" -g "*.props"

    Expect no output after Milestone 3.

## Validation and Acceptance

The change is accepted when all of the following hold. Debug and Release rebuilds of `Vixen.sln` succeed with no new warnings. The unit tests pass with zero failures. The before/after manifest of third-party DLLs in `Release\Output` differs only by the removed `Catel.Serialization.Json.dll`, and every Orc and Orchestra DLL keeps the same path and file version. The leftover check finds no references to the three removed packages. A person running Vixen can export and import marks in the Timed Sequence Editor, complete the Fixture Wizard with the dark theme and blue page markers, and open the Custom Prop Editor, with no assembly-load errors in the log.

## Idempotence and Recovery

Every step can be repeated. Deleting a line that is already gone is a no-op, and rebuilds and manifests can be regenerated at any time. The baseline manifest must come from a build of the unmodified tree. If it is lost after edits have been made, recreate it by checking out the last commit before Milestone 2 into a temporary worktree (`git worktree add ..\vix4068-base HEAD~N`), build Release there, and capture the manifest from that worktree's `Release\Output`. Do not use bare `git stash`; the stash stack is shared with other worktrees. To roll back any milestone, restore the deleted lines (they are listed verbatim in that milestone) or `git checkout -- <file>` before committing.

## Artifacts and Notes

Evidence from each milestone (build summaries, manifest comparisons, test counts, smoke-test reports) is recorded here as work proceeds.

### Catel 7 research notes for VIX-4071

These notes were gathered on 2026-12-27 while scoping VIX-4068. They are kept here because VIX-4071's description points to this plan.

The Catel 7.0.0 release notes only say "See https://docs.catelproject.com for the migration guide", and the guide's update-guides URL returned HTTP 404. There are no release notes for Catel 7.1.0, Orchestra 8, or Orc 6. What was verified directly in the Catel source at tag `7.1.0`:

- `src/Catel.Core/IoC` contains `IoCContainer.cs`, `InitializeAtStartup.cs`, and folders `Extensions`, `Interfaces`, `Managers`, `Models`, `Tracking`. There is no `ServiceLocator.cs`, `TypeFactory.cs`, or `DependencyResolver.cs`. The extension classes `IServiceCollectionExtensions` and `IServiceProviderExtensions` (namespace `Catel`) expose `AddParentServiceProviderRegistrations`, `AddServiceCollectionRegistrations`, `IsRegistered`, `CreateTypesThatMustBeConstructedAtStartup`, and `GetServiceCollection`; there is no `GetDependencyResolver` or `GetTypeFactory`. Catel.Core 7.1.0 depends on Microsoft.Extensions.DependencyInjection and Microsoft.Extensions.Logging.Abstractions.
- `src/Catel.MVVM/MVVM/ViewModels/ViewModelBase.cs` has a single constructor, `protected ViewModelBase(IServiceProvider serviceProvider)`, which resolves `IViewModelManager` and `IObjectIdGenerator<IViewModel, int>` from the provider.
- On the develop branch, `Catel.Core/Logging/LogManager.cs` exposes only `FallbackLoggerFactory`, `GetLogger<T>()`, and `GetLogger(Type)`; `LogManager.AddListener` no longer exists. Vixen calls it at `src/Vixen.Application/Program.cs` line 27 to forward Catel logs to NLog.

Vixen's exposure, measured with ripgrep on 2026-12-27: 115 C# files import Catel, Orc, or Orchestra namespaces; 65 types inherit Catel base classes (`ViewModelBase`, `ModelBase`, `ObservableObject`, `ValidatableModelBase`, and the wizard page bases); about 45 call sites use `ServiceLocator.Default`, `this.GetDependencyResolver()`, or `this.GetTypeFactory()`, including two in `src/Vixen.Tests`. Modules register services at runtime from `Loading()` (for example `src/Vixen.Modules/App/CustomPropEditor/CustomPropEditorModule.cs` lines 21–25, `src/Vixen.Modules/App/TimedSequenceMapper/TimedSequencePackagerModule.cs` line 27, and `VixenApplication.RegisterIOC()`), which does not fit a Microsoft DI container that is immutable once built. Open questions for VIX-4071: how runtime-loaded modules contribute registrations (one root container built before modules load, or a child container per module); whether to bridge Catel logging to NLog with NLog.Extensions.Logging (needs the licence review required for code signing); and whether to split the migration by module area.

## Interfaces and Dependencies

No C# types, interfaces, or signatures change. The only dependency changes are:

- `Catel.Serialization.Json` 6.2.0: removed from `Directory.Packages.props` and `src/Vixen.Modules/Editor/TimedSequenceEditor/TimedSequenceEditor.csproj`.
- `Orc.Controls` 5.4.1 and `Orc.SystemInfo` 5.1.0: removed as direct references from `src/Vixen.Modules/Editor/FixtureWizard/FixtureWizard.csproj` and from `Directory.Packages.props`. They remain in the output as transitive dependencies of `Orchestra.Core` 7.3.0, which declares `Orc.Controls (>= 5.4.1)` and `Orc.SystemInfo (>= 5.1.0)`.
- Unchanged: Catel.Core 6.2.0, Catel.MVVM 6.2.0, Catel.Fody 7.0.0, Orc.Wizard 5.2.0, Orchestra.Core 7.3.0.
