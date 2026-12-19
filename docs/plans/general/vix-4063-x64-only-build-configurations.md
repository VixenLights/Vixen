# Standardize Vixen build configurations on x64 only (VIX-4063)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root, and it was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md`.

## Purpose / Big Picture

Vixen ships only as a 64-bit Windows application, but its build files still describe three processor targets: `x86` (32-bit), `Any CPU` (a .NET-only "runs anywhere" target), and `x64` (64-bit). The extra targets are never shipped. Their only effects are that developers see confusing choices in the IDE configuration dropdown, new projects get wrongly mapped, and a build can pick a non-64-bit combination by accident. A mismatch makes the process fail at run time with `BadImageFormatException`, because a 64-bit process cannot load 32-bit native code.

After this change, opening `Vixen.sln` in JetBrains Rider or Visual Studio offers only `Debug | x64`, `Release | x64`, and `Deploy | x64`. Every project builds for `x64`, and building a single project directly from the command line without naming a platform still produces 64-bit output. The installer projects keep the existing WiX v5 toolset. They now produce only a 64-bit MSI and bundle, and the x64 bundle cannot run on 32-bit Windows. A custom 32-bit rejection message is not provided. To see it working, open the solution and look at the configuration dropdown, run the three command-line builds listed under Validation and Acceptance, and run the output-architecture check script. Every Vixen-built binary should report `x64`.

## Progress

- [x] (2026-12-19) Read VIX-4063 and the linked VIX-4061 (WiX v7 upgrade, out of scope), surveyed `Vixen.sln`, all `Directory.Build.props` files, 157 `.csproj`, 7 `.vcxproj`, 2 `.wixproj`, the `.wxs`/`.wxi` sources, the four GitHub workflows, `README.md`, `Installer/README.md`, and `AGENTS.md`.
- [x] (2026-12-19) Resolved three blocking ambiguities with the user (the Deploy configuration, the vendored Vamp SDK projects, and the x86 bundle packages); see Decision Log.
- [x] (2026-12-19) Milestone 1: Sync VIX-4063 description with the final requirements, acceptance criteria, and test plan.
- [x] (2026-12-19) Milestone 2: Removed non-x64 solution configurations and centralized platform properties. Release x64 command-line rebuild succeeded. User confirmed Rider lists only Debug, Deploy, and Release with x64, all three build, Deploy builds the installer, and no architecture errors were observed. Rider could not inspect `src/Directory.Build.props` because it is not included in a project.
- [x] (2026-12-19) Milestone 3: Removed Win32 configurations and centralized the C++ toolset. Debug and Release x64 command-line rebuilds succeeded; all three projects evaluate to v145 and default to x64. Rider inspections found no problems. User confirmed that Rider property pages show only Debug/Release x64 and inherited toolset v145 for all three projects.
- [x] (2026-12-19) Milestone 4: Removed x86 from the WiX v5 installer and bundle projects and sources. Deploy x64 rebuild succeeded and produced the Test bundle; cleanup search and Rider inspections passed. Installer smoke testing remains in Milestone 6. The unreachable custom 32-bit OS check was subsequently removed at the user's request.
- [x] (2026-12-19) Milestone 5: Updated CI and developer documentation for x64. PowerShell YAML parsing and `git diff --check` passed; Rider could not inspect the workflow because it is not included in the solution.
- [x] (2026-12-19) Milestone 6: End-to-end validation (Debug, Release, and Deploy builds, unit tests, binary architecture check, installer smoke test). Clean Debug, Release, and Deploy x64 builds succeeded; `dotnet test` passed 1283 of 1283; the architecture check found one pre-existing 32-bit native DLL, which was then removed at the user's request (see Surprises & Discoveries). The user confirmed Rider lists exactly Debug | x64, Deploy | x64, and Release | x64. The user ran all five installer smoke tests in Windows Sandbox (install, launch and shortcuts, Liquid effect, QM analysis, uninstall) and reported that all passed with no errors in the logs. The Claude session did not observe the sandbox run directly.
- [ ] Milestone 7: Final VIX-4063 description adjustments and validation comment.

## Surprises & Discoveries

- Observation (Milestone 5): The planned leftover search cannot have zero matches: `AGENTS.md` intentionally mentions `Any CPU` and `x86` when instructing developers to remove those entries. These are removal instructions, not supported configurations. Gortex text search covers indexed files and excludes the unindexed solution, which was checked in Milestone 2.

- Observation (Milestone 4 follow-up): The built Burn executable's PE machine is `0x8664` (x64), so 32-bit Windows cannot start it to display a `bal:Condition` message. Passing `VersionNT64=""` on a 64-bit Sandbox does not override the built-in OS detection.

- Observation (Milestone 3 baseline): QMLibrary's x64 configuration groups set `WholeProgramOptimization=true`, while its compiler settings set it to `false` and its linker sets `LinkTimeCodeGeneration=Default`. Box2D and LiquidLiquidFunWrapper do not enable `/GL`. Preserve these settings.

- Observation: The issue asks for only `Debug|x64` and `Release|x64`, but the solution also has a `Deploy` configuration that is deliberate and load-bearing. It is the only solution configuration that builds `Vixen.Installer` and `Vixen.DeployBundle`, and it maps every other project to `Release|x64`.
  Evidence: `.github/workflows/release_build.yml` line 143 runs `msbuild Vixen.sln ... -p:Configuration=Deploy -p:Platform=x64`, and `Installer/README.md` line 14 says "The solution will only build the installer projects when the Configuration is Deploy." A configuration-mapping scan of `Vixen.sln` found the two `.wixproj` projects to be the only ones without a `Build.0` entry under `Debug|x64` and `Release|x64`.

- Observation: None of the 157 `.csproj` files contain `PlatformTarget`, `Platforms`, `Prefer32Bit`, or any `x86`/`AnyCPU` conditional property groups. The only managed platform setting is `<Platforms>x86;x64</Platforms>` in `src/Directory.Build.props`. The "clean up `.csproj` files" part of the issue is already satisfied, and that work collapses to one line in one props file.
  Evidence: `Select-String` over `src/**/*.csproj` for each of those patterns returned zero files.

- Observation: There is no `.slnx` file and no repository-root `Directory.Build.props`. The root-level props for all projects is `src/Directory.Build.props`, and the nested `Directory.Build.props` files under `src/` import it through `GetPathOfFileAbove`. The repository root holds only `Directory.Packages.props` (NuGet versions) and `global.json`.

- Observation: Four vendored third-party Vamp SDK projects under `src/Vixen.Modules/Analysis/QMLibrary/QMFiles/vamp-plugin-sdk-2.10/build/` (`VampExamplePlugins.vcxproj`, `VampHostSDK.vcxproj`, `VampPluginSDK.vcxproj`, `VampSimpleHost.vcxproj`) contain `Win32` configurations and the `v120` toolset. They are not in `Vixen.sln` and are never built. They sit under `src/`, so they would technically inherit `src/Directory.Build.props`, but their own per-configuration `PlatformToolset` values override it.

- Observation: In C++ files, `WIN32` appears as a preprocessor macro (for example `WIN32;_WINDOWS;NDEBUG`) inside the `x64` configurations, and `<Keyword>Win32Proj</Keyword>` appears in the `Globals` group. Neither one is a build configuration. `WIN32` is the standard Windows-API macro that the Windows headers expect even on 64-bit builds, and `Keyword` is a Visual Studio project-template marker. Removing either would change compiled behavior or IDE behavior, so they must stay.

- Observation: `Box2D.vcxproj` declares `<Platform>Win32</Platform>` in its `Globals` property group, so building it without an explicit platform currently selects the soon-to-be-deleted `Win32` configuration.

- Observation (pre-existing, out of scope): `src/Vixen.Installer/Vixen.Installer.wixproj` names its middle environment `Staging`, while `Vixen.DeployBundle.wixproj`, `EnvironmentInclude.wxi`, `VixenFolders.wxs`, and `release_build.yml` all use `Development`. On a DevBuild the MSI therefore falls back to the default output name `Vixen.Installer.msi`. The bundle still works because it consumes the MSI through a project reference. Do not fix this here; it is recorded so the reviewer is not surprised.

- Observation (pre-existing, out of scope): `src/Vixen.DeployBundle/ASPNetCorePackage.wxs` searches for ASP.NET Core with `MajorVersion="6"` while installing 10.0.3. This is unrelated to processor architecture; leave it alone and consider a separate ticket.

- Observation (Milestone 6, resolved): `src/Vixen.Common/Libraries/SoundTouch.dll` was a tracked 32-bit (`I386`) native DLL shipped through `Content` items in `src/Vixen.Common/Libraries/Libraries.csproj`. The x64 process never loaded it, because `SoundTouch.cs` chose the 64-bit interop. At the user's request it was removed, along with `SoundTouchInterop32.cs` and the `is64Bit` branches in `SoundTouch.cs`. `SoundTouch.cs` now calls only `SoundTouchInterop64` (`SoundTouch_x64.dll`), and the public surface is unchanged. Post-removal validation is in Artifacts and Notes.

- Observation: Because `CopyLocalLockFileAssemblies` is `true` and no `RuntimeIdentifier` is set, NuGet packages with native code copy `runtimes\win-x86\...` (and other RID, or "runtime identifier", folders) into `Release\Output`, and the MSI harvests them. The .NET runtime only loads the folder matching the running process (`win-x64`), so these files are harmless. Pruning them would mean setting a runtime identifier, which changes publish semantics and is out of scope. The architecture check script in Milestone 6 skips non-`win-x64` `runtimes` subfolders for this reason.

## Decision Log

- Decision: Keep `Deploy|x64` as a third solution configuration alongside `Debug|x64` and `Release|x64`. Remove only `x86` and `Any CPU`.
  Rationale: Deploy is the switch that adds the two installer projects to an otherwise Release build. Removing it would either slow every local Release build (installers always built) or require restructuring the release workflow. The issue's intent is "x64 only", which is fully met. The JIRA acceptance criteria are updated in Milestone 1 to say "Debug, Release, and Deploy, all x64".
  Date/Author: 2026-12-19, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Leave the four vendored Vamp SDK `.vcxproj` files untouched, and exclude them from the "no `Win32`" acceptance criterion.
  Rationale: They are upstream third-party sources that are not part of the solution and are never built. Keeping them byte-identical to upstream makes future SDK updates a straight copy.
  Date/Author: 2026-12-19, user on recommendation from Claude.

- Decision: Remove the x86 chained packages (the .NET Desktop runtime, the ASP.NET Core runtime, and the VC++ redistributable with its x86 product search) and delete `Installer/Redist/VC_redist.x86.exe`. Remove the initially added bundle-level 32-bit OS condition and do not provide a custom rejection message.
  Rationale: The x64 Burn executable cannot start on 32-bit Windows, so the condition cannot display its message there. Vixen does not support x86, and building a separate 32-bit bootstrapper solely for the message is not worth the effort.
  Date/Author: 2026-12-19, user (Jeff Uchitjil).

- Decision: Do not upgrade WiX. Keep `WixToolset.Sdk/5.0.0`, the `http://wixtoolset.org/schemas/v4/wxs` namespaces (WiX v5 still uses the v4 schema URIs), and the extension package versions in `Directory.Packages.props`.
  Rationale: The WiX v7 upgrade is VIX-4061, which depends on this issue.
  Date/Author: 2026-12-19, from the issue text.

- Decision: Centralize all settings in the existing `src/Directory.Build.props` instead of creating a new repository-root file. Gate the managed-only properties on `'$(MSBuildProjectExtension)' == '.csproj'` and the C++ toolset on `'$(MSBuildProjectExtension)' == '.vcxproj'`. Default `Platform` to `x64` for every project type when it is empty.
  Rationale: `src/Directory.Build.props` is already the file every project inherits from. A second root file would be imported only if the `src` file chained to it, and it would split configuration across two places. `.vcxproj` and `.wixproj` also import `Directory.Build.props`, so properties meant for C# must be gated or they leak into C++/CLI and WiX builds. Without a platform, the SDK defaults are `AnyCPU` for C#, `Win32` for C++, and `x86` for WiX. Defaulting to `x64` lets a direct build (for example `dotnet test` on `Vixen.Tests.csproj`) work without passing a platform.
  Date/Author: 2026-12-19, Claude.

- Decision: Keep the `WIN32` preprocessor macro and `<Keyword>Win32Proj</Keyword>` in the C++ projects.
  Rationale: See Surprises & Discoveries. They are not build configurations, and removing the macro could change how Windows SDK headers compile.
  Date/Author: 2026-12-19, Claude.

- Decision: Do not change C++ optimization settings (`WholeProgramOptimization`, `LinkTimeCodeGeneration`) as part of this issue. Only verify and record them.
  Rationale: The issue says "if applicable". Turning on whole-program optimization and link-time code generation (`/GL`, `/LTCG`) changes the generated native code and build times and needs its own performance validation. This issue is a configuration cleanup that must not change behavior.
  Date/Author: 2026-12-19, Claude.

- Decision: Keep the redundant `-p:PlatformTarget=x64` arguments in `release_build.yml` and `unit_tests.yml`. Add an explicit `-p:Platform=x64` to `compile_test.yml`, which currently passes no platform.
  Rationale: The redundant arguments are harmless and editing release CI carries risk for no gain. `compile_test.yml` currently relies on MSBuild picking a default solution platform, which today is `Any CPU`. Once `Any CPU` is gone the default is still x64, but stating it explicitly makes CI deterministic and documents intent.
  Date/Author: 2026-12-19, Claude.

- Decision: Testing strategy is "No Unit Tests (manual and build verification only)".
  Rationale: The change touches only MSBuild, WiX, YAML, and Markdown files. No C# logic changes, so there is no seam for a unit test. Proof comes from clean builds in all three configurations, the existing unit-test suite passing, a script that reads PE (Portable Executable, the Windows binary format) headers to confirm every Vixen-built binary is x64, and an installer smoke test.
  Date/Author: 2026-12-19, Claude.

## Outcomes & Retrospective

Milestone 6 (2026-12-19): The three x64 configurations build cleanly, with no architecture-related warnings. The unit tests pass (1283 of 1283). The Deploy build produces the installer. The Vixen binaries are all x64 or IL-only AnyCPU, and the 32-bit `SoundTouch.dll` was removed. The IDE dropdown shows exactly Debug | x64, Deploy | x64, and Release | x64. The user ran all five installer smoke tests in Windows Sandbox (install, launch and shortcuts, Liquid effect, QM analysis, uninstall) with no errors in the logs. Milestone 7 (JIRA alignment) has not started and needs the user's review first.

## Context and Orientation

Development environment: JetBrains Rider Air with the Rider MCP tools (`get_file_problems` for file inspections, `build_solution_start` for builds) and the Gortex MCP code graph. Gortex indexes C# symbols, not MSBuild/WiX XML, so this plan targets files by path. The implementing agent should read and edit these build files with ordinary file tools. Before editing, run `git status` and confirm the tree is clean, apart from this plan file.

Architecture terms used in this plan:

A *solution configuration* is a named pair such as `Release|x64` that appears in the IDE dropdown. It is defined in `Vixen.sln` under `GlobalSection(SolutionConfigurationPlatforms)`. For each project, `GlobalSection(ProjectConfigurationPlatforms)` holds lines of the form `{PROJECT-GUID}.Release|x64.ActiveCfg = Release|x64` (which project configuration to use) and `{PROJECT-GUID}.Release|x64.Build.0 = Release|x64` (whether to build it at all). `Vixen.sln` is UTF-8 with a byte-order mark and uses LF line endings. Today it has nine solution configurations (`Debug`, `Release`, and `Deploy` × `Any CPU`, `x64`, `x86`) and 162 real projects (157 C#, 3 C++, 2 WiX) plus solution folders. Solution folders have the type GUID `{2150E333-8FDC-42A3-9474-1A3956D46DE8}` and have no configuration lines.

A *Directory.Build.props* file is an MSBuild file that every project in or under its folder automatically imports early in evaluation. The main one is `src/Directory.Build.props`. It sets `TargetFramework` to `net10.0-windows`, the shared output path `$(SolutionDir)$(Configuration)\Output`, a default `Configuration` of `Debug`, and today `<Platforms>x86;x64</Platforms>`. Nested props files (`src/Vixen.Common/`, `src/Vixen.Core/`, `src/Vixen.Modules/*/`, `src/Vixen.Tests/`) import it and add module-specific settings; none of them mention platforms.

The C++ projects in the solution are `src/Vixen.Common/Box2D/Box2D.vcxproj` (a native static library), `src/Vixen.Modules/Effect/Liquid/LiquidFunWrapper/LiquidLiquidFunWrapper.vcxproj` (C++/CLI, meaning C++ compiled to also host .NET code, which links `Box2D.lib` by the path `$(SolutionDir)src\Vixen.Common\Box2D\$(Platform)\$(Configuration)\Box2D.lib`), and `src/Vixen.Modules/Analysis/QMLibrary/QMLibrary.vcxproj` (C++/CLI audio analysis). Each one declares four `ProjectConfiguration` items (Debug/Release × Win32/x64) and pairs of conditioned property groups, import groups, and item-definition groups. Every `PlatformToolset` (the Visual C++ compiler version) is `v145`. `Win32` is Visual C++'s name for the x86 platform; the solution maps its `x86` configuration to project `Win32`.

The WiX projects are `src/Vixen.Installer/Vixen.Installer.wixproj` (builds the MSI from everything in `$(SolutionDir)$(Configuration)\Output`) and `src/Vixen.DeployBundle/Vixen.DeployBundle.wixproj` (builds the "Burn" bootstrapper `.exe` that chains prerequisites and the MSI). Both use `WixToolset.Sdk/5.0.0`, and both currently carry `x86` `OutputName` property groups. The bundle chain lives in `src/Vixen.DeployBundle/VixenBundles.wxs`, which references package groups defined in `VCRedistPackage.wxs`, `NetCorePackage.wxs`, `ASPNetCorePackage.wxs`, and `SetupMsiPackage.wxs`. `$(sys.BUILDARCH)` is a WiX preprocessor variable equal to the platform the `.wixproj` is built for. `VersionNT64` is a built-in condition that is true on 64-bit Windows. `ProgramFiles6432Folder` resolves to the 64-bit Program Files folder in a 64-bit package, so for a 64-bit-only installer it is equivalent to `ProgramFiles64Folder`.

CI lives in `.github/workflows/`. `compile_test.yml` builds Release with no platform, `unit_tests.yml` builds and runs `Vixen.Tests` as `Release|x64`, and `release_build.yml` builds `Deploy|x64` and uploads `Release\Setup\<Environment>\Vixen*Setup-64bit.exe`. None of them pass `x86` or `Any CPU`.

The developer docs that mention platforms are `AGENTS.md` (the "Adding Projects to the Solution" section tells agents to map new projects' `Any CPU` entries, including `Deploy|Any CPU`, to x64), `README.md` line 61, and `Installer/README.md` lines 18–23.

## Plan of Work

### Milestone 1 — JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

Scope: bring VIX-4063's description in line with the decisions above (Deploy kept, vendored Vamp files excluded, bundle x86 removal, WiX v5 retained). This milestone changes no repository files, so skip `git status` and `commit-msg`.

Call `mcp__atlassian__editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4063"`, `contentFormat: "markdown"`, and `fields` set so the `description` field equals the Markdown below. Then call `mcp__atlassian__getJiraIssue` with the same key and confirm the description reads as below. Do not transition the issue status.

    ## Summary

    Standardize solution, project, and WiX v5 installer build configurations on x64 only.

    ## Background & Goal

    The solution still carries `Any CPU` and `x86` configurations that are never shipped. They clutter the IDE configuration list, cause new projects to be mis-mapped, and risk 32/64-bit mismatches (`BadImageFormatException`). Vixen targets 64-bit Windows exclusively. This task removes every `Any CPU`, `x86`, and `Win32` build configuration, centralizes the x64 settings in `src/Directory.Build.props`, and removes x86 from the existing WiX v5 installer.

    > **Out of scope:** Upgrading WiX from v5 to v7 (VIX-4061). Keep `WixToolset.Sdk/5.0.0`, the v4 schema namespaces, and the extension versions. Vendored third-party Vamp SDK project files under `QMLibrary/QMFiles/vamp-plugin-sdk-2.10/build/` (not in the solution) are left untouched.

    ## Scope

    1. **Solution (`Vixen.sln`):** Remove all `Any CPU` and `x86` solution configurations. Keep exactly `Debug|x64`, `Release|x64`, and `Deploy|x64`. `Deploy|x64` stays because it is the only configuration that builds the installer projects (it maps every other project to `Release|x64`). Every project maps to its x64 configuration.
    2. **Centralized properties (`src/Directory.Build.props`):** Default `Platform` to `x64` for all projects. For `.csproj`, set `Platforms` and `PlatformTarget` to `x64` (replacing `x86;x64`). For `.vcxproj`, set `PlatformToolset` to `v145`. No `.csproj` currently contains platform overrides, so none need editing.
    3. **C++ projects (`Box2D`, `LiquidLiquidFunWrapper`, `QMLibrary`):** Remove the `Win32` project configurations and every `Win32`-conditioned group or metadata. Remove the per-configuration `PlatformToolset` so the value comes from the props file. Keep the x64 settings unchanged, including the `WIN32` preprocessor macro and current optimization settings.
    4. **WiX v5 installer:** Remove the x86 `OutputName` groups from both `.wixproj` files. Remove the x86 .NET Desktop, ASP.NET Core, and VC++ redistributable packages from the bundle. Use `ProgramFiles64Folder` consistently. Delete the unreferenced `Installer/Redist/VC_redist.x86.exe`.
    5. **CI & docs:** Make `compile_test.yml` pass `-p:Platform=x64`. Update `AGENTS.md`, `README.md`, and `Installer/README.md` to describe x64-only builds.

    ## Acceptance Criteria

    * The IDE configuration dropdown lists only `Debug | x64`, `Release | x64`, and `Deploy | x64`.
    * `Vixen.sln` and the in-solution `.csproj`, `.vcxproj`, and `.wixproj` files contain no `Any CPU`, `AnyCPU`, `x86`, or `Win32` build configurations or configuration conditions.
    * `src/Directory.Build.props` defines `Platforms` and `PlatformTarget` as `x64` for managed projects and `PlatformToolset` as `v145` for C++ projects.
    * Installer projects remain on WiX v5 and `Deploy|x64` produces `Release\Setup\<Environment>\Vixen*-Setup-64bit.exe` without missing-file errors.
    * Clean rebuilds of `Debug|x64`, `Release|x64`, and `Deploy|x64` succeed with zero errors and no new platform-mismatch warnings (`MSB3270`, `MSB3276`).
    * All `Vixen.Tests` unit tests pass under x64.
    * Every Vixen-built binary in `Release\Output` (Vixen.\*, Module.\*, QMLibrary, LiquidLiquidFunWrapper) is a 64-bit image. Third-party binaries are either 64-bit or IL-only `AnyCPU` (managed code with no bitness requirement).
    * The installed application launches, and the Liquid effect and QM audio analysis (the native C++ components) load without `BadImageFormatException`.
    * CI workflows (`compile_test`, `unit_tests`, `release_build`) succeed.

    ## Test Plan

    Build all three configurations from the command line, run the unit tests with the documented MSBuild + `dotnet test --no-build` flow, and run a PE-header script over `Release\Output` to verify architectures. Install the Deploy bundle on a 64-bit Windows machine or VM. Launch Vixen, render a Liquid effect, and run a QM-based audio analysis.

Validation and Acceptance: `getJiraIssue` returns the description above, and the status is unchanged.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Solution configurations and centralized managed properties

Target Model Tier: Mid-Reasoning

Scope: after this milestone, `Vixen.sln` offers only the three x64 configurations, and `src/Directory.Build.props` holds the x64 settings for every project type. The C++ and WiX projects still contain their now-unused `Win32`/`x86` sections; those are removed in Milestones 3 and 4. The solution must still build in all three configurations at the end of this milestone.

First, edit `Vixen.sln` with the script below. It deletes every solution-level and project-level configuration line whose solution platform is `x86` or `Any CPU`, and it preserves the UTF-8 byte-order mark and LF line endings. A dry run on 2026-12-19 reduced the file from 3,628 to 1,687 lines and left 976 project configuration lines, all `x64`. Run it from the repository root in PowerShell 7. Running it a second time is safe: it matches nothing and rewrites identical content.

    $path = Join-Path (Get-Location) 'Vixen.sln'
    $text = [System.IO.File]::ReadAllText($path)
    $lines = $text -split "`r?`n"
    $keep = $lines | Where-Object { $_ -notmatch '^\s*(\{[0-9A-Fa-f-]+\}\.)?(Debug|Release|Deploy)\|(x86|Any CPU)(\.| =)' }
    [System.IO.File]::WriteAllText($path, ($keep -join "`n"), [System.Text.UTF8Encoding]::new($true))
    "before $($lines.Count) after $($keep.Count)"

Expected output: `before 3628 after 1687`. The counts differ if projects were added since this plan was written; in that case, check that the removed count equals the number of `x86`/`Any CPU` lines. Then confirm that `GlobalSection(SolutionConfigurationPlatforms)` contains exactly these three lines (tab-indented):

    Debug|x64 = Debug|x64
    Deploy|x64 = Deploy|x64
    Release|x64 = Release|x64

and that `Select-String -Path Vixen.sln -Pattern 'x86|Any CPU|Win32'` returns nothing. Confirm the two WiX projects (`{F553D2C8-3343-499D-B07B-EE4FA5611438}` Vixen.Installer, `{8696BB96-E975-4A6B-9033-5E2F54C87CFA}` Vixen.DeployBundle) still have `Deploy|x64.Build.0 = Release|x64` and no `Build.0` under `Debug|x64` or `Release|x64`. That keeps the installers in Deploy only. Do not open and re-save the solution in the IDE before checking the diff, because the IDE may reorder sections.

Second, edit `src/Directory.Build.props`. Remove the line `<Platforms>x86;x64</Platforms>` from the large property group. Immediately after the existing `<Configuration Condition=...>` property group, insert these three groups, using tabs as the file does:

    <PropertyGroup>
        <!-- Vixen builds for 64-bit Windows only (VIX-4063). Like Configuration above, default
             the platform when a project is built directly without -p:Platform so it never
             falls back to the SDK defaults of AnyCPU (C#), Win32 (C++) or x86 (WiX). -->
        <Platform Condition="'$(Platform)' == ''">x64</Platform>
    </PropertyGroup>
    <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.csproj'">
        <Platforms>x64</Platforms>
        <PlatformTarget>x64</PlatformTarget>
    </PropertyGroup>
    <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.vcxproj'">
        <!-- Single source of truth for the Visual C++ toolset used by all in-solution C++ projects. -->
        <PlatformToolset>v145</PlatformToolset>
    </PropertyGroup>

The `PlatformToolset` line has no effect yet, because each `.vcxproj` still sets its own value later in evaluation, and later values win. Milestone 3 removes those per-project values. Do not add `Prefer32Bit`; no project sets it, and the SDK default is already false.

Verify the properties evaluate as intended. Run these from the repository root in a Developer PowerShell for VS, where `msbuild` 17.8 or later supports `-getProperty`:

    msbuild src\Vixen.Core\Vixen.Core.csproj -getProperty:Platform -getProperty:PlatformTarget -getProperty:Platforms
    msbuild src\Vixen.Installer\Vixen.Installer.wixproj -getProperty:Platform -getProperty:InstallerPlatform

Expected values: `Platform` `x64`, `PlatformTarget` `x64`, `Platforms` `x64` for the first command, and `x64` for both properties in the second. If `InstallerPlatform` is not `x64`, record it in Surprises & Discoveries. The WiX SDK derives it from `Platform`; if needed, add `<InstallerPlatform Condition="'$(InstallerPlatform)' == ''">x64</InstallerPlatform>` to a `.wixproj`-gated group.

Then build:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

Expect `Build succeeded.` with 0 errors and no new `MSB3270`/`MSB3276` processor-architecture-mismatch warnings. Run Rider `get_file_problems` on `src/Directory.Build.props` and resolve anything introduced. Then open the solution in Rider and confirm that the configuration dropdown shows only the three x64 entries.

Commit with a message produced by the `commit-msg` skill (`.agents/skills/commit-msg/SKILL.md`), for example subject `VIX-4063 Remove x86 and Any CPU solution configurations`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — C++ projects: remove Win32, centralize PlatformToolset

Target Model Tier: Mid-Reasoning

Scope: the three in-solution `.vcxproj` files keep only `Debug|x64` and `Release|x64`, and they take their toolset from `src/Directory.Build.props`. The x64 compile, link, and output settings must be byte-for-byte unchanged except for the removed `PlatformToolset` lines. Do not touch the Vamp SDK files under `QMFiles/vamp-plugin-sdk-2.10/build/`.

In each of `src/Vixen.Common/Box2D/Box2D.vcxproj`, `src/Vixen.Modules/Effect/Liquid/LiquidFunWrapper/LiquidLiquidFunWrapper.vcxproj`, and `src/Vixen.Modules/Analysis/QMLibrary/QMLibrary.vcxproj`, delete the following:

1. The `<ProjectConfiguration Include="Debug|Win32">` and `<ProjectConfiguration Include="Release|Win32">` items, each including its child elements and closing tag.
2. Every `<PropertyGroup>`, `<ImportGroup>`, and `<ItemDefinitionGroup>` whose `Condition` is `'$(Configuration)|$(Platform)'=='Debug|Win32'` or `=='Release|Win32'`, including its whole body.
3. Every individual element carrying such a condition inside an unconditioned group. In `Box2D.vcxproj` these are the `OutDir`, `IntDir`, `TargetName`, `TargetExt` (and any sibling) lines in the `_ProjectFileVersion` property group, around lines 62–72. In `LiquidLiquidFunWrapper.vcxproj`, the `<PrecompiledHeader Condition="...Win32'">Create</PrecompiledHeader>` metadata around lines 156–158. In `QMLibrary.vcxproj`, the `<AdditionalUsingDirectories Condition="'$(Configuration)|$(Platform)'=='Release|Win32'">` element around line 217. Search each file for `Win32'` after editing to catch any others.
4. Every `<PlatformToolset>v145</PlatformToolset>` line in the remaining `Debug|x64` and `Release|x64` `Label="Configuration"` property groups.

In `Box2D.vcxproj` only, change the `Globals` line `<Platform>Win32</Platform>` to `<Platform Condition="'$(Platform)' == ''">x64</Platform>`, so a direct build without a platform picks x64.

Do not change `<Keyword>Win32Proj</Keyword>`, any `WIN32` in `PreprocessorDefinitions`, the `Box2D.lib` x64 `AdditionalDependencies` paths, `PreferredToolArchitecture`, `WholeProgramOptimization`, `LinkTimeCodeGeneration`, or `CLRSupport`. Before deleting, record the current x64 optimization settings in Surprises & Discoveries. As surveyed: QMLibrary sets `WholeProgramOptimization=true` in its x64 configuration groups but `WholeProgramOptimization=false` under `ClCompile` with `LinkTimeCodeGeneration=Default`. Box2D and LiquidLiquidFunWrapper do not enable `/GL`.

Verify that the props file supplies the toolset and default platform. Run from the repository root:

    msbuild src\Vixen.Common\Box2D\Box2D.vcxproj -p:Configuration=Release -p:Platform=x64 -getProperty:PlatformToolset
    msbuild src\Vixen.Modules\Analysis\QMLibrary\QMLibrary.vcxproj -p:Configuration=Release -p:Platform=x64 -getProperty:PlatformToolset
    msbuild src\Vixen.Modules\Effect\Liquid\LiquidFunWrapper\LiquidLiquidFunWrapper.vcxproj -p:Configuration=Release -p:Platform=x64 -getProperty:PlatformToolset
    msbuild src\Vixen.Common\Box2D\Box2D.vcxproj -p:Configuration=Release -getProperty:Platform

Expected: `v145` three times, then `x64`. If `PlatformToolset` comes back empty or as a different default, Visual C++ evaluated its default before importing `Directory.Build.props`. In that case use the fallback: in `src/Directory.Build.props`, rename the property inside the `.vcxproj` group to `<VixenPlatformToolset>v145</VixenPlatformToolset>`, and in each of the three projects put `<PlatformToolset>$(VixenPlatformToolset)</PlatformToolset>` back into the two x64 configuration groups. Record the outcome in Surprises & Discoveries and the Decision Log. If the last command does not print `x64` for `LiquidLiquidFunWrapper` or `QMLibrary` when run without `-p:Platform`, add the same conditional `<Platform>` line to their `Globals` groups.

Confirm cleanup with `Select-String -Path <the three files> -Pattern "Win32'|\|Win32|>Win32<"`; expect no output. Build:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Debug -p:Platform=x64 -v:m
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

Both must succeed. Confirm `src\Vixen.Common\Box2D\x64\Release\Box2D.lib` and `Release\Output\QMLibrary.dll` and `Release\Output\LiquidLiquidFunWrapper.dll` have fresh timestamps. Run Rider `get_file_problems` on the three edited files and on `src/Directory.Build.props`, and resolve anything introduced. Reload the projects in Rider and confirm each C++ project's property pages show toolset v145 and only x64 platforms.

Commit via the `commit-msg` skill, for example `VIX-4063 Remove Win32 configurations from C++ projects`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — WiX v5 installer and bundle: remove x86

Target Model Tier: Mid-Reasoning

Scope: both WiX projects describe only x64. The x64 bundle chains only x64 prerequisites; 32-bit Windows cannot run the bundle. No WiX version, SDK, extension, or namespace changes.

In `src/Vixen.Installer/Vixen.Installer.wixproj`, delete the three `<PropertyGroup>` blocks conditioned on `'$(Environment)|$(Platform)'=='Test|x86'`, `'Staging|x86'`, and `'Production|x86'`. Leave the x64 blocks exactly as they are, including the `Staging` name (see Surprises & Discoveries). In `src/Vixen.DeployBundle/Vixen.DeployBundle.wixproj`, delete the three blocks conditioned on `'Test|x86'`, `'Development|x86'`, and `'Production|x86'`. `PublishFolder=$(SolutionDir)$(Configuration)\Output` already points at the shared x64 output, and there are no `bin\x86` paths to fix.

In `src/Vixen.DeployBundle/VCRedistPackage.wxs`, delete the `<util:ProductSearch Id="VCREDIST_x86" .../>` element. In the comment block, delete the `DownloadUrl="https://aka.ms/vc14/vc_redist.x86.exe"` line. Inside `<PackageGroup Id="VCRedistPackage">`, remove the `<?if $(sys.BUILDARCH) = x64 ?>`, `<?elseif $(sys.BUILDARCH) = x86 ?>` with the whole x86 `ExePackage` under it, and `<?endif?>`, so the group contains only the x64 `ExePackage` (keep its attributes unchanged, including `InstallCondition="VersionNT64"`). Then delete the file `Installer/Redist/VC_redist.x86.exe` with `git rm`.

In `src/Vixen.DeployBundle/NetCorePackage.wxs` and `src/Vixen.DeployBundle/ASPNetCorePackage.wxs`, delete the second `ExePackage` in each, the one whose `DisplayName` ends in `(x86)` and whose `InstallCondition` is `NOT VersionNT64`, together with its `ExePackagePayload` and `ExitCode` children. Leave the x64 packages and the `DotNetCoreSearch` elements unchanged, including the pre-existing `MajorVersion="6"`.

In `src/Vixen.DeployBundle/VixenBundles.wxs`, change `Value="[ProgramFiles6432Folder]$(var.Manufacturer)\$(var.Name)"` to `Value="[ProgramFiles64Folder]$(var.Manufacturer)\$(var.Name)"`. Do not add a 32-bit OS launch condition: the x64 bundle cannot start on a 32-bit OS. In `src/Vixen.Installer/VixenFolders.wxs`, change `<StandardDirectory Id="ProgramFiles6432Folder">` to `<StandardDirectory Id="ProgramFiles64Folder">`. For a 64-bit package both names resolve to `C:\Program Files`, so the install location and upgrades are unaffected.

Confirm cleanup:

    Select-String -Path src\Vixen.Installer\*.wixproj,src\Vixen.Installer\*.wxs,src\Vixen.Installer\*.wxi,src\Vixen.DeployBundle\*.wixproj,src\Vixen.DeployBundle\*.wxs -Pattern 'x86|6432|NOT VersionNT64'

Expect no output. Build the installer:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -v:m

Expect success and the file `Release\Setup\Test\Vixen-Test-0.0.0-Setup-64bit.exe` (the default `App_Version` is `0.0.0` and the default `Environment` is `Test`). WiX errors such as `WIX0103` (file not found) or `WIX0094` (unresolved reference) mean an edit removed too much; compare against `git diff`. Run Rider `get_file_problems` on every edited `.wxs`/`.wixproj` file.

Commit via the `commit-msg` skill, for example `VIX-4063 Remove x86 from WiX v5 installer and bundle`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 5 — CI and developer documentation

Target Model Tier: Mid-Reasoning

Scope: CI is explicit about x64, and the documentation no longer tells anyone to use or map `x86`/`Any CPU`.

In `.github/workflows/compile_test.yml`, change the build step's command to:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64

Leave `release_build.yml` and `unit_tests.yml` unchanged; they already pass `-p:Platform=x64`.

In `AGENTS.md`, add `-p:Platform=x64` to both commands in the `## Build` section. Replace the body of `### Adding Projects to the Solution`, from its first paragraph through the code block, with text equivalent to the following, keeping the existing `dotnet sln add` spurious-folder paragraph after it unchanged:

    The solution builds only x64. Its solution configurations are `Debug|x64`, `Release|x64`, and `Deploy|x64`
    (`Deploy` builds everything as `Release` plus the two installer projects). After running `dotnet sln add`,
    open `Vixen.sln` and find the new project's GUID in `GlobalSection(ProjectConfigurationPlatforms)`.
    Delete any lines that mention `Any CPU` or `x86`. If `dotnet sln add` re-created `Any CPU` or `x86` lines in
    `GlobalSection(SolutionConfigurationPlatforms)`, delete those too. Ensure the project has exactly these lines:

        {GUID}.Debug|x64.ActiveCfg = Debug|x64
        {GUID}.Debug|x64.Build.0 = Debug|x64
        {GUID}.Deploy|x64.ActiveCfg = Release|x64
        {GUID}.Deploy|x64.Build.0 = Release|x64
        {GUID}.Release|x64.ActiveCfg = Release|x64
        {GUID}.Release|x64.Build.0 = Release|x64

    Do not add `Platforms`, `PlatformTarget`, or `Prefer32Bit` to a `.csproj`; `src/Directory.Build.props` sets them.

Use a real fenced code block for the six lines in `AGENTS.md`, matching the existing style. They are indented here only because of this plan's formatting rule.

In `README.md` line 61, replace "We no longer actively support x86 builds." with "Vixen builds for 64-bit Windows (x64) only."

In `Installer/README.md`, in the `Configuration` bullet (line 18), change the typo "rwo" to "two". Change the first `Platform` bullet (line 19) to "Platform - Always x64. The solution has no other platforms." Delete the duplicate `Platform` bullet at line 23. Add a sentence to the Overview stating that the bundle installs only on 64-bit Windows.

Finally, search the repository for leftovers, excluding build output, vendored sources, and plan history:

    Get-ChildItem -Recurse -File -Include *.md,*.yml,*.props,*.targets,*.sln,*.csproj,*.vcxproj,*.wixproj,*.wxs,*.wxi | Where-Object { $_.FullName -notmatch '\\(bin|obj|Debug|Release|packages|QMFiles)\\|\\docs\\plans\\' } | Select-String -Pattern '\bx86\b|Any ?CPU|\|Win32'

Expect no output. Anything found must be fixed or justified in Surprises & Discoveries.

This milestone changes only YAML and Markdown, so Rider inspections are limited to confirming that the YAML parses; run `get_file_problems` on `compile_test.yml`.

Commit via the `commit-msg` skill, for example `VIX-4063 Update CI and docs for x64-only builds`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 6 — End-to-end validation

Target Model Tier: Mid-Reasoning

Scope: prove the whole change works. Run everything from the repository root in a Developer PowerShell for VS. This milestone changes no repository files except this plan's living sections.

Clean the outputs first: delete the `Debug\Output`, `Release\Output`, and `Release\Setup` folders if they exist. They are git-ignored build outputs. Then run, in order:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Debug -p:Platform=x64 -v:m
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(Get-Location)\"
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -v:m

Each build must end in `Build succeeded.` with `0 Error(s)`. Search each build log for `MSB3270` and `MSB3276`; there must be none that were not present before this issue. If you are unsure, compare against a build of the `master` branch. `dotnet test` must report `Failed: 0`; record the passed count here. The Deploy build must produce `Release\Setup\Test\Vixen-Test-0.0.0-Setup-64bit.exe`.

Next, check the binary architectures. The script uses `System.Reflection.PortableExecutable.PEReader`, which ships with PowerShell 7, to read each binary's header. `Amd64` means a 64-bit image. An IL-only image (pure managed code) without the "requires 32-bit" flag is `AnyCPU` and loads fine in a 64-bit process. Anything else is a failure. Non-`win-x64` runtime folders are skipped, because the .NET host never loads them in a 64-bit process.

    $root = Join-Path (Get-Location) 'Release\Output'
    $results = foreach ($f in Get-ChildItem $root -Recurse -File -Include *.dll,*.exe) {
        if ($f.FullName -match '\\runtimes\\(?!win-x64\\|win\\)') { continue }
        $fs = [System.IO.File]::OpenRead($f.FullName)
        try {
            $h = [System.Reflection.PortableExecutable.PEReader]::new($fs).PEHeaders
            $cor = $h.CorHeader
            $kind = if ($h.CoffHeader.Machine -eq [System.Reflection.PortableExecutable.Machine]::Amd64) { 'x64' }
                    elseif ($cor -and $cor.Flags.HasFlag([System.Reflection.PortableExecutable.CorFlags]::ILOnly) -and -not $cor.Flags.HasFlag([System.Reflection.PortableExecutable.CorFlags]::Requires32Bit)) { 'AnyCPU-IL' }
                    else { "BAD-$($h.CoffHeader.Machine)" }
            [pscustomobject]@{ Kind = $kind; File = $f.FullName.Substring($root.Length + 1) }
        } catch { } finally { $fs.Dispose() }
    }
    $results | Group-Object Kind | Select-Object Count, Name
    'Non-x64 Vixen binaries:'; $results | Where-Object { $_.File -match '(^|\\)(Vixen\.|Module\.|QMLibrary|LiquidLiquidFunWrapper)[^\\]*\.(dll|exe)$' -and $_.Kind -ne 'x64' }
    'Bad binaries:'; $results | Where-Object Kind -like 'BAD*'

Expected: the group table shows only `x64` and `AnyCPU-IL`, and both the "Non-x64 Vixen binaries" and "Bad binaries" lists are empty. Paste the group table into Artifacts and Notes. If a third-party binary is flagged `BAD`, record its name and package in Surprises & Discoveries. It is a pre-existing package issue, not something this plan introduced, but the user must decide on it.

Then run the installer smoke test on a 64-bit Windows machine or VM where Vixen is not installed; Windows Sandbox is fine. Run `Vixen-Test-0.0.0-Setup-64bit.exe`. Confirm it installs to `C:\Program Files\Vixen Lights\Vixen Test`, launches Vixen, and that the Start-menu and desktop shortcuts work. Inside Vixen, create or open a sequence in the Timed Sequence Editor and add and render a Liquid effect (this loads `LiquidLiquidFunWrapper.dll` and Box2D). Then run a QM-based audio analysis on an audio file, such as beat/bar detection from the editor's audio analysis tools (this loads `QMLibrary.dll`). Neither action may raise `BadImageFormatException` or a "could not load file or assembly" error. Uninstall from Settings → Apps and confirm the folder is removed. No custom 32-bit OS rejection message is provided; the x64 bundle cannot run on 32-bit Windows.

Finally, confirm in Rider that the configuration dropdown lists exactly `Debug | x64`, `Deploy | x64`, and `Release | x64`. After the branch is pushed (by the user), confirm that the `compile_test`, `unit_tests`, and (if run) `release_build` workflows pass.

Record every command and its result in Progress and Artifacts and Notes, and write the Outcomes & Retrospective entry.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 7 — Final JIRA alignment and validation comment

Target Model Tier: Low-Reasoning / Fast

Scope: make VIX-4063 reflect what was actually delivered, and record the evidence. This milestone changes no repository files.

If any decision changed during Milestones 2–6 (for example the `VixenPlatformToolset` fallback, or removal of the custom 32-bit OS message), update the matching lines of the description from Milestone 1 using `mcp__atlassian__editJiraIssue` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4063"`, `contentFormat: "markdown"`). Then add one comment with `mcp__atlassian__addOrEditJiraIssueComment` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4063"`, `contentFormat: "markdown"`). Fill the angle-bracket placeholders from Milestone 6's Artifacts and Notes:

    ## Validation results

    **Builds (msbuild, x64):** Debug <result>, Release <result>, Deploy <result>. No new MSB3270/MSB3276 warnings.

    **Unit tests:** `dotnet test` Release x64 — <passed> passed, 0 failed.

    **Binary architecture check (Release\Output):** <x64 count> x64, <AnyCPU-IL count> IL-only AnyCPU, 0 bad. All Vixen.*, Module.*, QMLibrary and LiquidLiquidFunWrapper binaries are x64.

    **Installer:** `Vixen-Test-0.0.0-Setup-64bit.exe` built with WiX v5 (no upgrade). Installed on <OS/VM>, launched, Liquid effect rendered, QM audio analysis ran, uninstalled cleanly. The bundle is x64 and has no custom 32-bit OS rejection message.

    **IDE:** Configuration list shows Debug | x64, Deploy | x64, Release | x64 only.

    **CI:** compile_test <result>, unit_tests <result>, release_build <result or not run>.

    **Notes:** Vendored Vamp SDK .vcxproj files intentionally untouched. Pre-existing, out of scope: Installer `Staging` vs `Development` naming mismatch, and ASP.NET Core `DotNetCoreSearch MajorVersion="6"`.

Read both back with `getJiraIssue` and `listJiraIssueComments`. Do not transition the issue status; the PR and merge process handles that.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

All commands run from the repository root (`C:\Dev\Vixen-wt1` or your clone) in a Developer PowerShell for VS with PowerShell 7, so `msbuild` and `dotnet` are both on `PATH`. The exact commands for each step are in the milestones above. Update this section with any command that had to change during implementation.

## Validation and Acceptance

The change is accepted when all of the following hold. The IDE configuration dropdown shows only `Debug | x64`, `Deploy | x64`, and `Release | x64`. Clean `msbuild` rebuilds of all three succeed with zero errors and no new processor-architecture warnings. `dotnet test` on `Vixen.Tests` reports zero failures. The PE-header script reports every Vixen-built binary as `x64` and no third-party binary as `BAD`. The Deploy bundle installs, launches, and runs the Liquid effect and QM analysis on 64-bit Windows. The leftover search in Milestone 5 returns nothing outside the excluded vendored and plan folders. There are no unit tests to add; see the Decision Log.

## Idempotence and Recovery

The `Vixen.sln` filter script is idempotent; a second run changes nothing. Every other edit is a deletion or a small replacement in a git-tracked file, so `git diff` shows the exact change and `git restore <file>` undoes it. `Installer/Redist/VC_redist.x86.exe` is deleted with `git rm` and can be restored from history with `git restore --source=HEAD~1 Installer/Redist/VC_redist.x86.exe` if needed. Build outputs (`Debug\`, `Release\`, `obj\`, `src\Vixen.Common\Box2D\x64\`) are git-ignored and safe to delete. If a milestone's build fails, fix it before committing; each milestone leaves the solution buildable on its own.

## Artifacts and Notes

Pre-change survey (2026-12-19):

    Vixen.sln: 3,628 lines; 9 solution configurations; 162 projects (157 .csproj, 3 .vcxproj, 2 .wixproj)
    Lines with |x86: 973   |Any CPU: 1,046   |Win32: 18
    Dry-run filter: 3,628 -> 1,687 lines; 976 x64 project-configuration lines remain; 0 x86/Any CPU/Win32
    Projects not built in Debug|x64 and Release|x64: Vixen.Installer, Vixen.DeployBundle (Deploy only, by design)
    .csproj with PlatformTarget / Platforms / Prefer32Bit / x86 / AnyCPU conditions: 0

Milestone 4 validation (2026-12-19): `msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -v:m -fl -flp:logfile=Release\vix-4063-m4.log` succeeded and generated `Release\Setup\Test\Vixen-Test-0.0.0-Setup-64bit.exe`. The log contains no MSB3270, MSB3276, WIX0103, or WIX0094. NuGet vulnerability checks reported NU1900 network warnings, and WiX reported WIX1076 ICE60. The planned WiX cleanup search returned no matches; Rider reported no problems in the seven edited WiX files. The initial sandboxed build failed on network access and C++ tool execution; the subsequent rebuild succeeded with elevated execution. The user reports that the installer works as expected in Windows Sandbox (2026-12-19). The user also reports a simple application smoke test with no issues. The specific native-component and uninstall smoke-test details have not been confirmed. The custom 32-bit OS condition was subsequently removed because the x64 bundle cannot run on 32-bit Windows.

Milestone 5 validation (2026-12-19): `Get-Content -Raw -LiteralPath '.github/workflows/compile_test.yml' | ConvertFrom-Yaml | Out-Null` and `git diff --check` succeeded. Rider `get_file_problems` could not analyze the workflow because it is not included in a project. Gortex text search found the intentional removal instructions in `AGENTS.md`, along with excluded historical plans and unrelated non-target files; it does not provide a complete scan of unindexed files. The initial Python YAML parsing attempt failed because `python.exe` was unavailable. CI execution remains for Milestone 6 after push.

Milestone 6 validation (2026-12-19). Each build ran after deleting `Debug\Output`, `Release\Output`, and `Release\Setup`. Each log has no MSB3270, MSB3276, WIX0103, or WIX0094.

    msbuild Vixen.sln -t:Rebuild -p:Configuration=Debug -p:Platform=x64        -> Build succeeded, 0 Error(s), 379 Warning(s)
    msbuild Vixen.sln -t:Rebuild -p:Configuration=Release -p:Platform=x64      -> Build succeeded, 0 Error(s), 379 Warning(s)
    msbuild ... -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64         -> Build succeeded, 0 Error(s), 292 Warning(s)
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build        -> Passed: 1283, Failed: 0, Skipped: 0 (1 m 29 s)
    msbuild Vixen.sln -t:Rebuild -p:Configuration=Deploy -p:Platform=x64      -> Build succeeded, 0 Error(s), 379 Warning(s); produced Release\Setup\Test\Vixen-Test-0.0.0-Setup-64bit.exe

Binary architecture check (PE header script from Milestone 6, run on `Release\Output` with non-`win-x64` runtime folders skipped; 271 files scanned):

    | Kind        | Count |
    |-------------|-------|
    | x64         | 165   |
    | AnyCPU-IL   | 105   |
    | BAD-I386    | 1     |

    Non-x64 Vixen binaries (Vixen.*, Module.*, QMLibrary, LiquidLiquidFunWrapper): none.
    The one BAD binary is `Release\Output\SoundTouch.dll`, a third-party 32-bit native DLL, not a Vixen binary. See Surprises & Discoveries.

SoundTouch 32-bit cleanup (2026-12-19), after the user asked for removal. The changes were: `SoundTouchInterop32.cs` deleted, `SoundTouch.dll` removed from git, `SoundTouch.cs` switched to `SoundTouchInterop64` only, and the `SoundTouch.dll` items removed from `Libraries.csproj`. `change(operation:"impact")` on `SoundTouchInterop32` listed only the wrapper's own methods, and no test covers them. The following runs were done after the change:

    msbuild Vixen.sln -t:Rebuild -p:Configuration=Debug -p:Platform=x64        -> Build succeeded, 0 Error(s), 379 Warning(s)
    msbuild Vixen.sln -t:Rebuild -p:Configuration=Release -p:Platform=x64      -> Build succeeded, 0 Error(s), 378 Warning(s)
    msbuild Vixen.sln -t:Rebuild -p:Configuration=Deploy -p:Platform=x64       -> Build succeeded, 0 Error(s), 381 Warning(s); installer produced
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build       -> Passed: 1283, Failed: 0
    PE architecture check (Release\Output, 271 files): 165 x64, 105 AnyCPU-IL, 0 BAD. `Release\Output` contains only `SoundTouch_x64.dll`.

The Release warning count fell by one. The Deploy count rose from 379 to 381. I did not identify the two extra Deploy warnings; no SoundTouch file appears in the warning output.

## Interfaces and Dependencies

There are no C# API changes. The build surface at the end of the plan:

`src/Directory.Build.props` defines `Platform` (default `x64` when empty, for all project types), `Platforms=x64` and `PlatformTarget=x64` (for `.csproj` only), and `PlatformToolset=v145` (for `.vcxproj` only; or `VixenPlatformToolset` if the Milestone 3 fallback was needed). `Vixen.sln` defines exactly the solution configurations `Debug|x64`, `Release|x64`, and `Deploy|x64`. Each C++ project defines exactly the `ProjectConfiguration` items `Debug|x64` and `Release|x64`. The WiX projects stay on `WixToolset.Sdk/5.0.0` with `WixToolset.Bal.wixext`, `WixToolset.Netfx.wixext`, and `WixToolset.Util.wixext` at their current central versions in `Directory.Packages.props`. The bundle executable is x64 and contains no custom 32-bit OS launch condition.

Toolchain assumptions: Visual Studio 2026 / Build Tools with the v145 C++ toolset and C++/CLI .NET support, MSBuild 17.8 or later (for `-getProperty`), .NET SDK per `global.json` (10.0.103, roll-forward latestFeature), and PowerShell 7.

---

Revision note (2026-12-19): Initial plan authored from the VIX-4063 description and a repository survey. The user resolved three ambiguities (keep `Deploy|x64`; leave the vendored Vamp SDK projects untouched; remove the x86 bundle packages and add a 64-bit OS condition), and those choices are reflected throughout.

Revision note (2026-12-19): Recorded Milestone 4 implementation and build evidence, including warnings and the remaining installer smoke tests.

Revision note (2026-12-19): Recorded Milestone 6 build, test, and architecture-check evidence. The architecture check found the pre-existing 32-bit `SoundTouch.dll`. Milestone 6 stays open until the installer smoke-test steps are resolved. Milestone 7 has not started.

Revision note (2026-12-19): Milestone 6 closed. The user reported that all five Windows Sandbox smoke tests passed with no errors in the logs, and the checkbox and Outcomes entry were updated to match.

Revision note (2026-12-19): Removed the 32-bit SoundTouch path at the user's request (`SoundTouchInterop32.cs`, the `is64Bit` branches, `SoundTouch.dll` and its project items). Rebuilt Debug, Release, and Deploy; tests pass 1283 of 1283; the architecture check has no BAD binaries.

Revision note (2026-12-19): Removed the unreachable 32-bit OS message per user decision and aligned later documentation and validation instructions. `msbuild Vixen.sln -m -t:Vixen_DeployBundle -p:Configuration=Deploy -p:Platform=x64 -v:m` succeeded outside the sandbox and regenerated the Test bundle; Rider reported no problems in `VixenBundles.wxs`. The initial sandboxed attempt failed; the successful build retained NU1900 network and WIX1076 warnings.
