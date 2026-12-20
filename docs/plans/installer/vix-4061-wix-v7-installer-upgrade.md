# Upgrade the Vixen installer from WiX v5 to WiX v7 with an external, version-pinned Visual C++ prerequisite (VIX-4061)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root, and it was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md`.

## Purpose / Big Picture

Vixen is distributed as a single Windows setup program, `Vixen-<version>-Setup-64bit.exe`. That program is a WiX "bundle": a small installer engine that first installs the Microsoft runtimes Vixen needs (the Visual C++ runtime, the .NET Desktop runtime, and the ASP.NET Core runtime) and then installs Vixen's own MSI package. Today the bundle is built with WiX Toolset v5 and carries a full 18.5 MB copy of Microsoft's Visual C++ redistributable inside it, while the two .NET runtimes are already downloaded from Microsoft on demand.

After this change, the same setup program is built with WiX Toolset v7 (the current supported WiX release). It no longer embeds any Microsoft binary. All three runtimes are downloaded from version-pinned Microsoft URLs and verified by exact size and SHA-512 hash before they run, and a repository script proves each pinned download is Microsoft-signed. This matters for two reasons. First, WiX v5 is no longer the maintained line. Second, the licensing and code-signing review in VIX-4059 needs an installer whose every third-party payload is identified, sourced directly from its vendor, and documented with hashes. This issue produces that installer and the evidence for it.

To see it working, build the Deploy configuration, extract the resulting setup program with the `wix` command-line tool, and observe that the bundle contains only the Vixen MSI plus WiX's own bootstrapper files, and that its manifest lists three Microsoft downloads with pinned URLs, sizes, and hashes. Then install it in a clean Windows Sandbox: it downloads and installs missing runtimes, skips runtimes that are already present at a compatible newer version, upgrades an existing WiX v5-built Vixen installation in place, uninstalls cleanly, and, when the network is unavailable, fails with a clear message without leaving a half-installed Vixen behind.

## Progress

- [x] (2026-12-19) Read VIX-4061 and the related VIX-4059 (licensing audit) and VIX-4063 (x64-only build, closed and merged). Surveyed both `.wixproj` projects, all `.wxs`/`.wxi`/`.wxl` sources, `VixenTheme.xml`, `Directory.Packages.props`, `src/Directory.Build.props`, `.github/workflows/release_build.yml` and `compile_test.yml`, `Installer/README.md`, the `sandbox/` tooling, the VIX-4063 ExecPlan, and the VIX-4059 audit's "Planned x64-only installer for SignPath review" section on the `VIX-4059` branch.
- [x] (2026-12-19) Verified external facts: WiX v7 EULA mechanics, current WiX 7.0.x package versions on nuget.org, the pinned Visual C++ download URL, size, SHA-512, and signature, and the local MSVC toolset version. See Surprises & Discoveries and Artifacts and Notes.
- [x] (2026-12-19) Resolved blocking decisions with the user (EULA recording, Visual C++ pin version, ASP.NET detection fix, Staging naming left alone, evidence location). See Decision Log.
- [x] (2026-12-19) Milestone 1: Sync the VIX-4061 description with final requirements, acceptance criteria, and test plan. Description written via editJiraIssue and read back to confirm; status left at In Progress.
- [x] (2026-12-19) Milestone 2: Capture the WiX v5 baseline bundle and its extracted evidence (no repository changes). Baseline 0.0.1 built on branch `VIX-4061` at `master` 3a1241963; evidence in `%USERPROFILE%\VixenEvidence\vix-4061\v5`.
- [x] (2026-12-20) Milestone 3: Upgrade the toolset to WiX v7 with recorded EULA acceptance (Visual C++ still embedded). WiX 7.0.1 Deploy build succeeded with only the baseline `WIX1076` warning. Sandbox smoke test by the user: install, launch, uninstall, and clean install with all prerequisites removed all worked, and the screens match the v5 build.
- [x] (2026-12-19) Revised the plan at the user's request: the sandbox installs prerequisites from the bundle's own declarations, and the .NET prerequisites move to 10.0.16. Also corrected the signer check in the verification script.
- [x] (2026-12-20) Milestone 4: Replace the embedded Visual C++ redistributable with the pinned external download, update .NET to 10.0.16, fix ASP.NET Core detection, add the prerequisite verification and install script, and make the sandbox install from the bundle sources.
- [x] (2026-12-20) Milestone 5: Verify the bundle and write the installer evidence report. Report in `docs/plans/installer/vix-4061-installer-evidence.md`; raw artifacts zipped to `%USERPROFILE%\VixenEvidence\vix-4061\vix-4061-evidence.zip`.
- [x] (2026-12-20) Revised the plan at the user's request: added Milestone 6, which resolves the two pre-existing MSI defects found during Milestone 5 and the builds (the `.pdb` exclusion that does nothing and the `WIX1076` ICE60 warning). The former Milestones 6, 7, and 8 are now 7, 8, and 9. Root causes are in Surprises & Discoveries.
- [x] (2026-12-20) Revised Milestone 6 at the user's request: keep shipping the `.pdb` files, which give user stack traces their file and line numbers, and delete the exclude that does nothing instead of repairing it. Embedded PDBs, which would lower the file count, are left to a separate future issue.
- [x] (2026-12-20) Milestone 6: Remove the `.pdb` exclude that does nothing, resolve the ICE60 warning in the MSI, then rebuild the 0.0.2 bundle and refresh the evidence. The font is now an explicit `File` with `DefaultLanguage="0"`, `WIX1101` is suppressed, the Deploy log has no WiX warnings, and the MSI still has all 662 files (158 `.pdb`).
- [x] (2026-12-20) Milestone 7: Clean-environment installer tests in Windows Sandbox. Scenarios A to F passed (run by the user; logs read by Claude). Two findings from the first runs were fixed and retested by the user: present prerequisites were still downloaded (C, fixed with `Cache="remove"` on the three ExePackages), and the no-network error dialog did not mention the network (D, `FailureHyperlinkLogText` now tells the user to check the internet connection).
- [ ] Milestone 8: CI validation on the pull request; the user rebases into the VIX-4059 branch after the merge to master. (Recorded in Jira, not in this plan.)
- [ ] Milestone 9: Final VIX-4061 description alignment, validation comment, and evidence handoff to VIX-4059. (Done in Jira after the pull request build; held until then.)

## Surprises & Discoveries

- Observation: Most of VIX-4061's x86 scope is already done. VIX-4063 (merged to `master` as commits `cf8c47a46`, `1e91d2f1a`, `41536a6d7`) removed the x86 solution configurations, the x86 `OutputName` groups in both `.wixproj` files, the x86 .NET, ASP.NET Core, and Visual C++ `ExePackage` declarations, `Installer/Redist/VC_redist.x86.exe`, and the 32-bit SoundTouch interop. The VIX-4063 plan also recorded that the built Burn engine is an x64 image (PE machine `0x8664`).
  Evidence: `src/Vixen.DeployBundle/VCRedistPackage.wxs`, `NetCorePackage.wxs`, and `ASPNetCorePackage.wxs` on `master` each contain exactly one x64 `ExePackage`. `release_build.yml` has a single `build_x64` job. This plan therefore only verifies and records the x86 removal (Milestones 5 and 9) rather than re-implementing it.

- Observation: WiX v7 refuses to build until its Open Source Maintenance Fee (OSMF) end-user license agreement is accepted explicitly. The EULA identifier for v7 is `wix7`. Accepted forms are the MSBuild property `<AcceptEula>wix7</AcceptEula>`, the CLI switch `wix build -acceptEula wix7`, and a per-user acceptance through `wix eula accept wix7` or `msbuild -t:AcceptEula -p:EulaId=wix7`. Community reports show a failed check raises error `WIX7015`. MSBuild also reads `AcceptEula` from an environment variable of the same name.
  Evidence: FireGiant OSMF documentation (docs.firegiant.com/wix/osmf/), WiX v7 release notes ("Require an explicit gesture to accept the OSMF EULA", wixtoolset/issues#9196), and the Azure CLI WiX v7 migration (Azure/azure-cli PR #34273), which sets `AcceptEula=wix7` in its pipeline environment.

- Observation: WiX v7 removed Heat, the legacy file-harvesting tool that was deprecated in v6. Vixen does not use Heat: `src/Vixen.Installer/VixenReleasePackage.wxs` already harvests with the `<Files Include="$(var.PublishFolder)\**">` element. However, `Directory.Packages.props` still declares `<PackageVersion Include="WixToolset.Heat" Version="5.0.0" />` with no consumer. `src/Vixen.Installer/obj/x64/Debug/_HarvestedComponents_dir.wxs` is a stale, git-ignored build output from an older Heat-based build.
  Evidence: a text search for `WixToolset.Heat` in all `.wixproj`, `.csproj`, `.props`, and `.targets` files matches only `Directory.Packages.props`.

- Observation: WiX v7 made one documented authoring-breaking change: relative paths in `Files` are now resolved relative to the source file. Vixen's only `Files` element uses an absolute path (`$(var.PublishFolder)`, defined as `$(SolutionDir)$(Configuration)\Output` in `Vixen.Installer.wixproj`), so this change should not affect it. WiX v6 was described by its authors as "intentionally highly compatible" with v5. The v6 changes concern custom bootstrapper applications, WixUI dialog sets, and a new optional `Id` attribute on `Package`/`Bundle`, none of which Vixen uses. v7 also detects elevation by integrity level, and a user-filed WiX issue (wixtoolset/issues#9321) reports that the v7 standard bootstrapper no longer shows the UAC shield icon on the Install button for per-machine bundles. That issue is cosmetic, but the Milestone 7 tester should look for it so it is not mistaken for a Vixen regression.

- Observation: The latest WiX 7 release is 7.0.1 for all four packages Vixen uses (`WixToolset.Sdk`, `WixToolset.Bal.wixext`, `WixToolset.Netfx.wixext`, `WixToolset.Util.wixext`). The release notes date 7.0.1 to 26 October 2026 and describe it as released "to avoid a vulnerable .NET assembly".
  Evidence: `https://api.nuget.org/v3-flatcontainer/<id>/index.json` lists `7.0.0-rc.1`, `7.0.0-rc.2`, `7.0.0`, and `7.0.1` for each package on 2026-12-19.

- Observation (drives the Visual C++ pin): this development machine compiles the C++ projects (`Box2D`, `QMLibrary`, `LiquidLiquidFunWrapper`) with MSVC toolset 14.52.37025. Microsoft requires the Visual C++ runtime on the user's machine to be the same version as, or newer than, the toolset that built the binaries. The embedded redistributable is 14.50.35719, and the current detection accepts anything at or above 14.40.33810.0. A user with 14.40 or 14.50 installed would therefore skip the runtime install and could load v145-built native code against a runtime older than it was built for.
  Evidence: `C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt` contains `14.52.37025`. `Installer/Redist/VC_redist.x64.exe` reports file version `14.50.35719.0`. The CI runner image (`windows-2025-vs2026`) may use a different toolset version; Milestone 8 checks it.

- Observation: Microsoft's "latest" Visual C++ alias (`https://aka.ms/vc14/vc_redist.x64.exe`) served 14.52.37025.0 (18,863,152 bytes) on 2026-12-19. The version-specific link `https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe` served a newer build, 14.52.37029.0. The "latest" alias can therefore lag behind, and its bytes change over time. This confirms why the old `VCRedistPackage.wxs` comment refused to hash-pin the alias, and why this plan pins the version-specific link instead.
  Evidence: in Artifacts and Notes.

- Observation (pre-existing, fixed by this plan): `src/Vixen.DeployBundle/ASPNetCorePackage.wxs` searches for ASP.NET Core with `MajorVersion="6"` but requires `ASP_NET_VER >= v10.0.3`. The search returns the highest installed 6.x version (or nothing), so an installed ASP.NET Core 10.x is never detected and the bundle always runs the ASP.NET Core installer.

- Observation (pre-existing, intentionally not fixed): `src/Vixen.Installer/Vixen.Installer.wixproj` names its middle environment `Staging`, while `Vixen.DeployBundle.wixproj`, `EnvironmentInclude.wxi`, `VixenFolders.wxs`, and `release_build.yml` use `Development`. On a DevBuild the inner MSI therefore gets the default name `Vixen.Installer.msi`. The bundle still works because it consumes the MSI through a project reference (`$(Vixen.Installer.TargetPath)`). The user chose to leave this alone; see Decision Log.

- Observation: The Windows Sandbox tooling depends on the embedded redistributable. `sandbox/start-sandbox.ps1` creates `Installer\Redist`, `sandbox/vixen.template.wsb` maps it into the sandbox read-only, and `sandbox/scripts/startup.bat` runs `C:\Dev\Vixen\Installer\Redist\VC_redist.x64.exe` to pre-install the runtime. `startup.bat` also hard-codes its own copies of the two .NET 10.0.3 download URLs, so the sandbox and the bundle can already drift apart. Deleting the file without updating the sandbox breaks the sandbox. Also, `startup.bat` always pre-installs all three runtimes, so it cannot exercise the "missing runtimes" or "no network" scenarios this issue must test. Milestone 4 makes the sandbox install exactly what the bundle declares, by reading the bundle's `.wxs` sources (see Decision Log), and adds switches for a prerequisite-free sandbox and a sandbox without networking.

- Observation: The bundle's .NET pins are 13 patch releases old. The bundle installs .NET Desktop and ASP.NET Core 10.0.3 (February 2026). The current .NET 10 patch is 10.0.16 (released 2026-12-08), and every release from 10.0.6 to 10.0.16 is marked as a security release with CVE fixes. Because detection accepts `>= v10.0.3`, a machine with 10.0.3 also never gets a newer runtime from the bundle.
  Evidence: `https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json` on 2026-12-19 reports `latest-release: 10.0.16`, with `security: true` for 10.0.6 through 10.0.16. Sizes, hashes, and signatures for 10.0.16 are in Artifacts and Notes.

- Observation: The .NET runtime installers are Authenticode-signed with the subject `CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US`, not `CN=Microsoft Corporation, ...` like the Visual C++ redistributable. A signer check written as `Subject -like 'CN=Microsoft Corporation,*'` would wrongly fail both .NET packages. The verification script therefore checks the organization field (`O=Microsoft Corporation`) of a valid signature.
  Evidence: `Get-AuthenticodeSignature` on `windowsdesktop-runtime-10.0.16-win-x64.exe` and `aspnetcore-runtime-10.0.16-win-x64.exe`, 2026-12-19.

- Observation (M2): `msiexec /a` against the MSI copied into the evidence root fails with 1603 (Error 1311, source file `cab1.cab` not found). The MSI's payload cabinet is written next to the MSI inside `extract\WixAttachedContainer\`. Running the administrative install from that folder succeeds (exit 0, 663 files, about 163 MB). The copied MSI has the same SHA-256 as the extracted one.
  Evidence: `msiexec-admin.log` in the evidence folder (first failing run, then successful rerun from `extract\WixAttachedContainer`).

- Observation (M2): The v5 baseline bundle is 67,999,729 bytes, SHA-256 `F4F0303553EE6389894B75F182A9D04EF27096A139DC74F1E4397426C9D32B79`. `wix burn extract` with the WiX 7.0.1 CLI reads the v5 bundle without problems, so no WiX 5 side-by-side install was needed. Its manifest (`ba\manifest.xml`, `EngineVersion="5.0.0.0"`) embeds `VC_redist.x64.exe` (18,558,944 bytes, `Packaging="embedded"`). The .NET 10.0.3 Desktop and ASP.NET Core packages are external, and the `aspnetcore` package has `ASP_NET_VER >= v10.0.3`. Also, the MSI is only 315,773 bytes, and the rest of the payload sits in `cab1.cab` (47,679,244 bytes).

- Observation: The `VIX-4059` branch (worktree `C:\Dev\Vixen-wt2`, 6 commits ahead of and 8 behind `master` on 2026-12-19) changes no installer, packaging, props, or workflow files. Its only changes are documentation under `docs/`. A rebase of VIX-4061 work onto or into it should not conflict in installer files. Its `docs/licensing/audit.md` section "Planned x64-only installer for SignPath review" records the old 14.50.35719 values, so the VIX-4059 owner must update it after the rebase (Milestone 8).

- Observation (M3): The WiX 7.0.1 Deploy build succeeded with no authoring changes beyond the planned ones (`AcceptEula` reached both projects; no theme, `Permanent`, or schema changes were needed). The only WiX warning is the baseline `WIX1076` (ICE60), identical to v5. The bundle is 68,017,719 bytes (v5 baseline: 67,999,729). The first build attempt failed with unrelated `CS2001` (missing WPF-generated `.g.cs` in `CustomPropEditor`, a parallel-build race) and passed on an identical rerun.
  Evidence: `%USERPROFILE%\VixenEvidence\vix-4061\m3\build.log`.


- Observation (M5): Both the v5 and the v7 MSI contain 158 `.pdb` files (662 application files, equal to the whole of `Release\Output`), although `VixenReleasePackage.wxs` has `<Exclude Files="**\*.pdb"/>`. The exclude does not take effect under either WiX version, so this predates VIX-4061 and the plan's expectation of no `.pdb` in the MSI is not met. The user decided to keep shipping the `.pdb` files and to remove the exclude in Milestone 6 (see Decision Log).
  Evidence: `v5\msi-files.csv`, `v7\msi-files.csv`, and `docs/plans/installer/vix-4061-installer-evidence.md`.

- Observation (root cause of the `.pdb` finding): WiX resolves every `Exclude` pattern the same way it resolves the `Include` pattern. It turns each one into a list of absolute file paths, then drops included paths that exactly equal an excluded path. It does not match an `Exclude` pattern relative to the `Include` folder. A relative directory part (here `**`) is replaced by the folder of the `.wxs` source file, so `**\*.pdb` lists the `.pdb` files under `src\Vixen.Installer\`. There are none, so nothing is removed and WiX prints no warning. The `Include` is the absolute `$(var.PublishFolder)\**` (`$(SolutionDir)Release\Output`), so its paths can never equal the excluded ones. An exclude that actually worked would need the same absolute prefix, `$(var.PublishFolder)\**\*.pdb`. Milestone 6 does not use it, because the user chose to keep shipping the symbols. The same rule applies to the Glyphicons font exclude that Milestone 6 adds, which is why that one uses the absolute prefix. `Release\Output` holds 158 `.pdb` files, 12,568,600 bytes uncompressed.
  Evidence: `HarvestFilesCommand.cs` in the WiX source at tag v5.0.2 (`src/wix/WixToolset.Core/`). There, `var included = this.GetWildcardFiles(harvestFile, inclusions); var excluded = this.GetWildcardFiles(harvestFile, exclusions); resolvedFiles = included.Except(excluded, comparer)`, with the comparer `x?.Path == y?.Path`, and `if (... directoryPortion == "**") directoryPortion = sourceDirectory;`. The WiX v7 note that relative `Files` paths resolve against the source file gives the same result. The FireGiant `Exclude` schema page's example uses a full prefix (`!(bindpath.X)\**.pdb`).

- Observation (root cause of the `WIX1076` ICE60 warning): ICE60 is one of Windows Installer's *Internal Consistency Evaluators* (ICEs). These validation rules run against the finished MSI, and WiX reports their findings as `WIX1076` warnings. ICE60 requires every file that has a version in the MSI `File` table to also have a language, unless the file is registered in the `Font` table. The file behind the generated ID `fls7AkblNa.K.W_QNFU88aHRlEku.U` is `wwwroot\fonts\glyphicons-halflings-regular.ttf`, the Bootstrap 3 "Glyphicons" web font that the WebServer module serves to browsers. It comes from `src/Vixen.Modules/App/WebServer/wwwroot/fonts/`. While binding, WiX reads each file's version and language through Windows Installer's `MsiGetFileVersion`. That function returns a version for a TrueType font (`1.9.0.0` here) but no language, and WiX stores both as returned. It is the only one of the 662 MSI files with a version and no language. It must not be registered as a font, because the `Font` table installs system fonts into `C:\Windows\Fonts`, and this file is a web asset that the browser loads from the install folder. The warning has no runtime effect, because Windows Installer looks at a file's language only when deciding whether to overwrite an existing file of equal version. The harvesting `Files` element has no attribute that sets a language. An explicitly authored `File` element does, `DefaultLanguage`, and WiX keeps an authored `DefaultLanguage` when the file reports a version but no language (it then writes warning `DefaultLanguageUsedForVersionedFile`).
  Evidence: a query of the `File` table of `Release\Setup\Test\en-US\Vixen-Test-0.0.0-Setup-64bit.msi` on 2026-12-20 (script in Milestone 6). It returned `glyphicons-halflings-regular.ttf  Version 1.9.0.0  Language (empty)` as the only versioned row without a language. The sibling `.eot`, `.svg`, `.woff`, and `.woff2` files are unversioned. The WiX v5.0.2 source of `UpdateFileFacadesCommand.cs` contains `Installer.GetFileVersion(fileInfo.FullName, out version, out language);` and `if (!String.IsNullOrEmpty(facade.Language) && String.IsNullOrEmpty(language)) this.Messaging.Write(WarningMessages.DefaultLanguageUsedForVersionedFile(...)); else facade.Language = language;`.
- Observation (M6): `Subdirectory` on a `Component` was accepted, so the Decision Log fallback was not needed. The explicit font `File` with `DefaultLanguage="0"` replaced ICE60 with warning `WIX1101` (the neutral language was used on purpose), which is suppressed in `Vixen.Installer.wixproj`; the rebuilt log has no WiX warnings. The rebuilt MSI still has 662 files (158 `.pdb`), and the `.ttf` row has Version 1.9.0.0 and Language 0 in the same directory as its four siblings. The MSI ProductCode changed (`{94FFF9B9-...}`) because the MSI content changed, which is normal. About 49 of the 158 `.pdb` files differ in size between the v5 build and this one (8 did in the Milestone 5 build), which I did not inspect.
  Evidence: `%USERPROFILE%\VixenEvidence\vix-4061\v7\msi-file-table-proof.txt` and `build.log`.

- Observation (M7, scenario C): with all three runtimes already installed, the log shows `execute: None` for each, yet Burn still acquires them (`Acquiring package` and `Verified acquired payload`), because the packages are cached (`cache: Vital`, default `Cache="keep"`). A machine that has every runtime still needs internet access and about 90 MB of download. The v5 baseline's .NET packages set no `Cache` either, so they probably behaved the same; not tested on v5. The user asked for a fix: `Cache="remove"` on the three ExePackages. Retest: no `Acquiring package` lines for present prerequisites, only Vixen installs; missing prerequisites still download and install; an offline sandbox with pre-installed runtimes installs cleanly.
  Evidence: `scenario-C.log` (before) and `scenario-C-cache-remove.log` (after) in the evidence archive.

- Observation (M7, scenario D): with no network the setup fails on the first download with `0x80072ee7`, and the dialog reads "Setup Failed ... 0x80072ee7 - Unspecified error" with no mention of the network. Burn cleans up its cache and registration, and no Vixen install remains. The user asked for a clearer message. The `0x80072ee7 - Unspecified error` line comes from the bootstrapper application and cannot be changed from the theme, so `FailureHyperlinkLogText` was reworded to add "If setup could not download a required component, check your internet connection and then retry setup." Retest by the user: the new text is shown in the no-network sandbox.
  Evidence: `scenario-D.log` and the user's screenshot of the original dialog.

- Observation (M4): Windows PowerShell 5.1 leaves `$PSScriptRoot` empty inside a `param()` default value, so the script text in this plan failed under 5.1 (`Join-Path` empty-string error) while passing under PowerShell 7. `Build/Verify-InstallerPrerequisites.ps1` therefore declares `$BundleSourceDir` and `$DownloadDir` without defaults and computes them after the `param` block. With that change it passes under both shells.
  Evidence: runs of the script under `powershell` 5.1 and `pwsh` on 2026-12-20, three PASS rows each. A copy of the bundle sources with one character of the Visual C++ hash changed produced `HashOk False` and `FAIL` on that row.

## Decision Log

- Decision: Upgrade to WiX 7.0.1 (the SDK and all three extensions), not 7.0.0.
  Rationale: 7.0.1 is the newest release, and its release notes say it was issued to avoid a vulnerable .NET assembly. There is no reason to adopt the older patch.
  Date/Author: 2026-12-19, Claude.

- Decision: Record WiX v7 EULA acceptance in the repository as `<AcceptEula>wix7</AcceptEula>` inside a new property group in `src/Directory.Build.props`, conditioned on `'$(MSBuildProjectExtension)' == '.wixproj'`. The user, as maintainer, accepts the OSMF EULA on the project's behalf.
  Rationale: `src/Directory.Build.props` is already the single place that every Vixen project, including both `.wixproj` files, inherits from (VIX-4063 established this). One central line makes local, Rider, and CI builds behave identically with no per-developer step and no workflow secret. Gating on `.wixproj` keeps the property out of C# and C++ evaluations. Whether the project owes the maintenance fee is a separate legal question for the maintainer and VIX-4059; it does not affect the build.
  Date/Author: 2026-12-19, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Pin the Visual C++ redistributable to 14.52.37029.0, downloaded from `https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe`, with `Size="18863624"` and the SHA-512 recorded in Artifacts and Notes. Raise the detection minimum from `v14.40.33810.0` to `v14.52.37029.0`.
  Rationale: The C++ projects are built with MSVC 14.52.37025, and the runtime must be at least as new as the toolset. 14.52.37029 is the newest Microsoft build and is newer than the toolset. Keeping detection at the pinned version means any machine that skips the install already has a runtime at least as new as the one that was tested. Newer compatible runtimes (for example 14.53) still satisfy `>=` and are skipped. The user originally chose a byte-identical 14.50.35719 pin, then switched to this option after the toolset finding. The trade-off is that the payload now differs from the old embedded file, and the Milestone 5 evidence records that as a deliberate change. If Milestone 8 finds the CI runner builds with a toolset newer than 14.52.37029, stop and re-pin before release.
  Date/Author: 2026-12-19, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Use the version-specific `aka.ms/vs/18/release/<version>/` link as the `DownloadUrl`, not the `download.visualstudio.microsoft.com` address it redirects to. Record the redirect target as evidence.
  Rationale: The `aka.ms` versioned link is the Microsoft-published, human-readable form that names the version. Burn follows HTTP redirects. Integrity does not depend on the URL, because Burn rejects any file whose size or SHA-512 differs from the authored values. If Microsoft ever retires the alias, the recorded CDN address is a drop-in fallback that the verification script can confirm.
  Date/Author: 2026-12-19, Claude.

- Decision: Delete `Installer/Redist/VC_redist.x64.exe` (and with it the `Installer/Redist/` folder) once the bundle and the sandbox no longer reference it.
  Rationale: The issue requires that the bundle embed no Visual C++ redistributable. Keeping an unused 18.5 MB Microsoft binary in the source tree would also need its own licensing disposition in VIX-4059. The file is not tracked by Git LFS (`git lfs ls-files` lists nothing under `Installer/Redist`), so `git rm` removes it normally, and history keeps the old copy.
  Date/Author: 2026-12-19, Claude.

- Decision: Give the Visual C++ `ExePackage` explicit exit-code handling: `0` success, `1638` success, `3010` scheduleReboot, `1641` forceReboot. Give it the explicit package `Id="VCRedist_x64"`.
  Rationale: `1638` is what the Visual C++ installer returns when a newer version is already installed. Detection should prevent that case, but if detection ever misses (for example a future runtime registered under a different upgrade code), treating 1638 as success avoids failing the whole Vixen install. Writing `3010` and `1641` explicitly preserves today's restart behavior regardless of how Burn combines authored and default exit codes. The explicit `Id` makes the Burn log and the extracted manifest readable ("VCRedist_x64" instead of a generated identifier). The package is permanent and is never uninstalled by the bundle, so changing its identifier has no upgrade impact.
  Date/Author: 2026-12-19, Claude.

- Decision: Update the .NET Desktop and ASP.NET Core prerequisites from 10.0.3 to 10.0.16, using Microsoft's published URLs, sizes, and SHA-512 hashes from the .NET release metadata, and raise both detection minimums from `v10.0.3` to `v10.0.16`.
  Rationale: 10.0.4 through 10.0.16 include eleven security releases. Raising the detection minimum means a machine with an older 10.0.x runtime receives the patched runtime when Vixen is installed or upgraded, which matches the Visual C++ approach (detection equals the pin). Vixen is framework-dependent and rolls forward to the newest installed 10.0.x patch, so the newer runtime needs no application change. The cost is a one-time download (about 71 MB for both) for users who are on an older patch. Microsoft ships a .NET patch monthly, so these pins will age again. The `Installer/README.md` "Prerequisite pins" section documents how to refresh them, and the release metadata URL is the authoritative source.
  Date/Author: 2026-12-19, Claude, in answer to the user's question whether the .NET packages need updating.

- Decision: The Windows Sandbox installs its prerequisites from the bundle's own declarations, not from a separate list. `Build/Verify-InstallerPrerequisites.ps1` gains an `-Install` switch. The sandbox maps `Build\` and `src\Vixen.DeployBundle\` read-only and runs that script from `startup.bat`. The script reads each `ExePackagePayload` (URL, size, SHA-512), verifies the download, then runs it with the owning `ExePackage`'s `InstallArguments`, in the order of the bundle's `Chain`.
  Rationale: The user asked for the sandbox to use the same download as the installer, so that `Installer/Redist` can be removed cleanly. Reading the `.wxs` files makes the bundle the single source of truth for all three prerequisites. It removes the hard-coded 10.0.3 URLs from `startup.bat` too, so a future pin change cannot leave the sandbox testing a different runtime from the one users get. Reusing the verification script means one parser and one verification path, so the sandbox also proves every download's integrity each time it starts. The sandbox runs Windows PowerShell 5.1 (PowerShell 7 is not installed there), so the script must stay 5.1-compatible.
  Date/Author: 2026-12-19, user request; design by Claude.

- Decision: Fix the ASP.NET Core detection by changing `MajorVersion="6"` to `MajorVersion="10"` in `src/Vixen.DeployBundle/ASPNetCorePackage.wxs`.
  Rationale: The issue requires preserved "compatible-runtime detection", and the Milestone 7 "compatible newer runtime" test would fail with the current value, because an installed ASP.NET Core 10.x is never detected.
  Date/Author: 2026-12-19, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Do not fix the `Staging` vs `Development` environment-name mismatch in `Vixen.Installer.wixproj` in this issue.
  Rationale: The user chose to leave it out of scope. It affects only the inner MSI's file name on DevBuilds, and the bundle consumes the MSI by project reference. Record it in the final Jira comment as a known pre-existing item.
  Date/Author: 2026-12-19, user (Jeff Uchitjil).

- Decision: Keep `UpgradeCode` (not the new WiX v6+ `Id` attribute) on both `Package` and `Bundle`, and keep every GUID in `EnvironmentInclude.wxi` and `VixenFolders.wxs` unchanged.
  Rationale: Upgrading over a WiX v5-built installation depends on the MSI `UpgradeCode` (used by `MajorUpgrade`) and the bundle `UpgradeCode` (used by Burn's related-bundle detection) staying identical. Changing them would install side by side instead of upgrading. Changing component GUIDs would break shortcut cleanup (VIX-3560 fixed exactly that).
  Date/Author: 2026-12-19, Claude.

- Decision: Do the toolset upgrade (Milestone 3) separately from the payload change (Milestone 4).
  Rationale: Two independent risks are easier to diagnose apart. Milestone 3 changes only the WiX version and EULA, and its bundle should be functionally identical to the v5 baseline (still embedding 14.50.35719). Milestone 4 then changes only prerequisite delivery and detection. A failure in either milestone points directly at its cause.
  Date/Author: 2026-12-19, Claude.

- Decision: Add `Build/Verify-InstallerPrerequisites.ps1` as a manual and release-time verification tool, and do not wire it into CI.
  Rationale: The acceptance criteria require that each prerequisite be verified by size, SHA-512, and Microsoft signature. At install time, Burn verifies size and hash. The Authenticode signature is checked once, when a pin is authored or changed, by this script. Running it in CI would add roughly 90 MB of downloads and an external network dependency to every build, for a value that only changes when someone edits a `.wxs` file. The script's results go into the evidence report.
  Date/Author: 2026-12-19, Claude.

- Decision: Store the evidence as a Markdown report at `docs/plans/installer/vix-4061-installer-evidence.md` (hashes, manifest excerpts, payload comparison summary, test results). Attach bulky raw artifacts (extracted manifests, full diffs, Burn logs) to VIX-4061 in Jira and link them from VIX-4059.
  Rationale: The user selected this option. The Markdown file rebases into the VIX-4059 branch together with the code, so the audit can cite a file path. Logs and extracted XML are too large and noisy for the repository.
  Date/Author: 2026-12-19, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Resolve the two pre-existing MSI items, the `.pdb` exclude that does nothing and the ICE60 warning, in this issue as a new Milestone 6, placed before the sandbox tests. Do not add them to the VIX-4061 description's scope. Report them in the Milestone 9 validation comment instead.
  Rationale: The user asked to clean up these outlying installer issues while the WiX setup is being reworked, and said the original scope need not change. Doing this before the sandbox tests means Milestone 7 tests the payload that will actually ship.
  Date/Author: 2026-12-20, user (Jeff Uchitjil).

- Decision: Set `Cache="remove"` on the three prerequisite ExePackages so that a prerequisite that is already installed is not downloaded, and reword `FailureHyperlinkLogText` so that a failed download points to the internet connection.
  Rationale: The user does not want to prevent an offline install on a machine that already has the runtimes, and wants a clearer message when a download fails. Scenario C showed that with the default `Cache="keep"` Burn downloaded all three present packages. After the change the same scenario downloads nothing, and a missing package is still downloaded and installed. The theme cannot see the error code, so the failure text is general rather than specific to network errors.
  Date/Author: 2026-12-20, user and Claude.

- Decision: Validate CI on the pull request, not on a fork run, and let the user rebase into the VIX-4059 branch after the merge to master. Milestone 8 is reduced to checking the pull request build.
  Rationale: A fork run of `release_build.yml` would try to update Jira and trigger a web rebuild, which are not wanted. CI runs the same build command used locally, has no signing step, and does not use the sandbox or `Verify-InstallerPrerequisites.ps1`, which are local development tools. The user resolves any rebase conflicts.
  Date/Author: 2026-12-20, user (Jeff Uchitjil).

- Decision: Keep shipping the `.pdb` files. Delete the line `<Exclude Files="**\*.pdb"/>` from `src/Vixen.Installer/VixenReleasePackage.wxs` instead of repairing it. Whether to move to embedded PDBs is left to a separate, future issue. (Embedded PDBs store the debug symbols inside each assembly, through the MSBuild setting `DebugType` `embedded`, so there are no separate `.pdb` files.)
  Rationale: Every released Vixen installer has shipped the symbols, because the exclude never worked. They make the stack traces in Vixen's logs on user machines show source file names and line numbers, which helps when diagnosing user reports. Excluding them now would take away diagnostics users already have. Keeping a line that looks like it excludes them, but does not, misleads anyone reading the authoring, so it is removed. The resulting MSI payload is identical to today's: a "removal" that changes nothing. Embedded PDBs would keep the diagnostics and remove 158 files from the MSI, but they change every project's build output, which is outside this installer issue. This supersedes the first Milestone 6 draft of 2026-12-20, which repaired the exclude to `$(var.PublishFolder)\**\*.pdb`.
  Date/Author: 2026-12-20, user (Jeff Uchitjil).

- Decision: Resolve ICE60 by giving the one affected file a language rather than suppressing the check. Exclude `wwwroot\fonts\glyphicons-halflings-regular.ttf` from the `Files` harvest and author it explicitly as a `File` with `DefaultLanguage="0"` (0 is the Windows "language neutral" identifier), in a `Component` with `Directory="INSTALLFOLDER"` and `Subdirectory="wwwroot\fonts"`. If WiX then prints its `DefaultLanguageUsedForVersionedFile` warning, suppress only that warning number in `Vixen.Installer.wixproj` with `SuppressSpecificWarnings` and a comment. If ICE60 still reports the file with language `0`, fall back to `<SuppressIces>ICE60</SuppressIces>` in `Vixen.Installer.wixproj` with a comment naming the file, and record the fallback here.
  Rationale: A language-neutral value is accurate for a font, and the MSI then passes ICE validation cleanly. Unlike a blanket `SuppressIces`, this approach still lets ICE60 report any future versioned file that lacks a language. The `DefaultLanguageUsedForVersionedFile` warning only fires for a versioned file with an explicitly authored `DefaultLanguage`, which only this file has, so suppressing that warning hides nothing else. Registering the file in the `Font` table would install it into `C:\Windows\Fonts`, which is wrong for a web asset. Deleting the `.ttf` from the WebServer module would change the web UI's font fallback for browsers without WOFF support, and that is a module change outside installer scope. If the WebServer module ever drops or renames the font, the explicit `File` fails the build with a file-not-found error. That loud failure is intended.
  Date/Author: 2026-12-20, Claude, at the user's request to find a resolution.

- Decision: Testing strategy is "No Unit Tests (manual and build verification only)".
  Rationale: The change touches WiX source, MSBuild props, a PowerShell verification script, sandbox scripts, and Markdown. No C# logic changes, and `src/Vixen.Tests/` has no installer test harness. Proof comes from clean Deploy builds, `wix burn extract` inspection, the prerequisite verification script, a file-by-file payload comparison against the v5 baseline, and scripted Windows Sandbox install scenarios.
  Date/Author: 2026-12-19, Claude.

## Outcomes & Retrospective

Milestones 1 to 7 are complete. Milestone 7 passed all six sandbox scenarios; two findings were fixed at the user's request and retested: Burn no longer downloads prerequisites that are already installed (`Cache="remove"`), and the failure text now points to the internet connection when a download fails. Milestone 5 found the v7 bundle 26.8% smaller than v5, three external Microsoft payloads, an unchanged upgrade code, and the same two x86 helper files as v5. Milestone 6 removed the non-working `.pdb` exclude (symbols are still shipped), fixed ICE60 for the Glyphicons font, and rebuilt the bundle (49,796,904 bytes; 49,798,308 bytes after the Milestone 7 changes). Milestones 8 and 9 are finished outside this plan, by the user's decision: the pull request build result, the final VIX-4061 description alignment, the validation comment and the evidence handoff to VIX-4059 are recorded in Jira after the pull request build completes, and this plan is not updated again.

## Context and Orientation

Development environment: JetBrains Rider Air with the Rider MCP tools (`get_file_problems` for inspections, `build_solution_start` for builds) and the Gortex MCP code graph. Gortex indexes C# symbols, not WiX/MSBuild XML, PowerShell, or YAML, so this plan targets files by repository path. Read and edit these files with ordinary file tools. Before editing, run `git status` from the repository root and confirm the tree is clean apart from this plan.

Terms used in this plan:

*WiX Toolset* is the open-source toolkit that compiles XML source files (`.wxs`) into Windows Installer packages. It is consumed as NuGet packages through an MSBuild "SDK": the first line of a WiX project file, for example `<Project Sdk="WixToolset.Sdk/5.0.0">`, selects the WiX version. *Extensions* (`WixToolset.Bal.wixext`, `WixToolset.Netfx.wixext`, `WixToolset.Util.wixext`) add XML elements under their own namespaces (`bal:`, `netfx:`, `util:`). Their versions are set centrally in `Directory.Packages.props` at the repository root, and the projects reference them without versions. WiX versions 4 through 7 all use the XML namespace `http://wixtoolset.org/schemas/v4/wxs`; the "v4" in the URI is not the toolset version, so it does not change.

An *MSI package* is a Windows Installer database that installs files, shortcuts, and registry values, and registers the product under "Installed apps". `src/Vixen.Installer/Vixen.Installer.wixproj` (`OutputType` `Package`) builds it from every file in `$(SolutionDir)$(Configuration)\Output` (`src/Vixen.Installer/VixenReleasePackage.wxs`). That file uses a WiX `Files` element, which *harvests*, meaning it adds every file matching a wildcard pattern to the MSI without listing each one. The MSI deliberately includes the `.pdb` debug-symbol files. Until Milestone 6, the element also carries a `.pdb` exclude that matches nothing (see Surprises & Discoveries), and Milestone 6 deletes it. It also builds the Start-menu and optional desktop shortcuts (`src/Vixen.Installer/VixenFolders.wxs`). `MajorUpgrade` makes a newer MSI with the same `UpgradeCode` replace an older one. It does not replace one with the *same* version, so upgrade tests must use two different version numbers.

A *bundle* (also called a *Burn bundle*, after WiX's engine named Burn) is a setup `.exe` that installs a *chain* of packages in order. `src/Vixen.DeployBundle/Vixen.DeployBundle.wixproj` (`OutputType` `Bundle`) builds it. `src/Vixen.DeployBundle/VixenBundles.wxs` defines the `Bundle` element and the chain: `VCRedistPackage`, `NetCorePackage`, `ASPNetCorePackage`, then `VixenPackage` (the MSI, defined in `SetupMsiPackage.wxs`). Each prerequisite is an `ExePackage` with a *DetectCondition* (a Burn expression; when true, the package counts as already present and is skipped), an *InstallCondition* (`VersionNT64`, true on 64-bit Windows), quiet install arguments, and `Permanent="yes"` (the bundle never uninstalls it). A *search* element evaluates before detection and fills the variable the condition reads. `util:ProductSearch` with an `UpgradeCode` reads the version of an installed MSI product family, and `netfx:DotNetCoreSearch` reads the highest installed .NET runtime of a given major version.

A prerequisite's file can be *embedded* (compressed into the bundle `.exe`, as Visual C++ is today through `Compressed="yes"` and `SourceFile=`) or *external*. An external prerequisite is described by an `ExePackagePayload` child with `Name`, `DownloadUrl`, `Size`, and `Hash`: Burn downloads the file at install time and refuses to run it unless its byte size and SHA-512 hash match exactly. `NetCorePackage.wxs` and `ASPNetCorePackage.wxs` already use this pattern, and Milestone 4 converts `VCRedistPackage.wxs` to it.

The *bootstrapper application* (BA) is the user interface of the bundle. Vixen uses WiX's standard one (`bal:WixStandardBootstrapperApplication` in `VixenBundles.wxs`) with the `hyperlinkSidebarLicense` layout, overridden by the custom theme file `src/Vixen.DeployBundle/VixenTheme.xml` and the strings in `src/Vixen.DeployBundle/Package.en-us.wxl`. Since WiX v5 the BA runs as a separate helper process (`wixstdba.exe`) carried inside the bundle. VIX-4059 asks whether any such helper is an x86 binary; Milestone 5 answers that by inspecting each extracted file's PE header (the Portable Executable header that records a Windows binary's processor architecture: `Amd64` for x64, `I386` for x86).

The *OSMF EULA* is the license agreement WiX v7 requires builders to accept (see Surprises & Discoveries). `AcceptEula` is the MSBuild property that records acceptance.

*Deploy* is the solution configuration that builds everything as Release plus the two installer projects. Debug and Release do not build the installers. The installer output lands in `Release\Setup\<Environment>\`, where `<Environment>` is `Test` (the default from `src/Directory.Build.props`), `Development`, or `Production`. The bundle is `Vixen-Test-<App_Version>-Setup-64bit.exe` for Test builds. The inner MSI is built to the same folder (in a culture subfolder such as `en-us` when localized); find it with `Get-ChildItem -Recurse -Filter *.msi`. `App_Version` (default `0.0.0`) becomes both the MSI and the bundle version.

*Windows Sandbox* is a disposable Windows virtual machine built into Windows Pro and Enterprise. `sandbox/start-sandbox.ps1`, run from the repository root, starts it with `Release\Setup` mapped to `C:\Dev\Vixen\Release\Setup` inside the sandbox and runs `sandbox/scripts/startup.bat` at logon. Closing the sandbox discards everything, so every test scenario starts clean.

*CI* is GitHub Actions under `.github/workflows/`. Only `release_build.yml` builds the installer (`msbuild Vixen.sln ... -p:Configuration=Deploy -p:Platform=x64 ...` on `windows-2025-vs2026`). It runs on pushes to `master`, on version tags, or by manual `workflow_dispatch`, and on forks only when the repository variable `CAN_RUN_RELEASE_ACTION` is `true`. `compile_test.yml` builds Release only, so it exercises no WiX code.

Files in scope, all repository-relative:

    Directory.Packages.props                              WiX package versions (lines 45-48)
    src/Directory.Build.props                             central props; gets AcceptEula
    src/Vixen.Installer/Vixen.Installer.wixproj           MSI project; SDK version on line 1
    src/Vixen.DeployBundle/Vixen.DeployBundle.wixproj     bundle project; SDK version on line 1
    src/Vixen.DeployBundle/VCRedistPackage.wxs            Visual C++ prerequisite (rewritten)
    src/Vixen.DeployBundle/ASPNetCorePackage.wxs          ASP.NET Core prerequisite (10.0.16 + MajorVersion fix)
    src/Vixen.DeployBundle/NetCorePackage.wxs             .NET Desktop prerequisite (10.0.16)
    src/Vixen.Installer/VixenReleasePackage.wxs           MSI file harvest (broken .pdb exclude removed + glyphicons font, Milestone 6)
    src/Vixen.DeployBundle/VixenBundles.wxs               bundle + chain (unchanged unless v7 requires)
    src/Vixen.DeployBundle/VixenTheme.xml                 custom BA theme (ported only if v7 requires)
    Installer/Redist/VC_redist.x64.exe                    embedded redistributable (deleted)
    Installer/README.md                                   installer build docs
    Build/Verify-InstallerPrerequisites.ps1               new verification script
    sandbox/start-sandbox.ps1, sandbox/vixen.template.wsb, sandbox/scripts/startup.bat, sandbox/README.md
    docs/plans/installer/vix-4061-installer-evidence.md   new evidence report

Out of scope: the licensing audit and the NShape/QM remediation (VIX-4059), the `Staging` naming mismatch, any C# change, and any change to `release_build.yml` unless Milestone 3 shows that CI needs one (it should not, because the EULA is accepted through `src/Directory.Build.props`).

Line endings: `.wxs`, `.wixproj`, `.props`, `.xml`, `.md`, and `.wsb` files use the repository's LF default. PowerShell `.ps1` and `.bat` files use CRLF (commit `9f9c2b125` "isolate PowerShell to CRLF"; check `.gitattributes` and match it). Indent with tabs where the file already uses tabs.

## Plan of Work

### Milestone 1 — JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

Scope: update VIX-4061's description so it states the decided requirements, acceptance criteria, and test plan. This milestone changes no repository files, so skip `git status` and `commit-msg`. Do not transition the issue status.

Call `mcp__atlassian__editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4061"`, `contentFormat: "markdown"`, and `fields` containing `description` equal to the Markdown below. Then call `mcp__atlassian__getJiraIssue` with the same key and confirm the description matches.

    ## Summary

    Upgrade the Vixen installer build from WiX Toolset v5 to WiX v7 (7.0.1) and produce the supported x64-only release bundle with no embedded Microsoft binaries. This work is tracked separately from the VIX-4059 licensing audit and will be rebased into that branch before final licensing and signing sign-off.

    ## Scope

    * Upgrade `WixToolset.Sdk` and the Bal, Netfx, and Util extensions to 7.0.1. Remove the unused `WixToolset.Heat` package version (Heat no longer exists in WiX v7).
    * Accept the WiX v7 OSMF EULA (`wix7`) centrally with `<AcceptEula>wix7</AcceptEula>` in `src/Directory.Build.props`, applied to `.wixproj` projects only.
    * Confirm that the x86 removal delivered by VIX-4063 holds: only the x64 Vixen build and installer, with historical x86 releases and evidence left untouched.
    * Replace the embedded Visual C++ redistributable with the version-pinned external Microsoft x64 download `https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe` (14.52.37029.0, 18,863,624 bytes, SHA-512 recorded in the bundle source). The pin must be at least as new as the MSVC toolset that builds Vixen's C++ components (14.52.37025). Raise detection to `>= 14.52.37029`. Delete `Installer/Redist/VC_redist.x64.exe`.
    * Update the .NET Desktop and ASP.NET Core prerequisites from 10.0.3 to the current security patch, 10.0.16, and raise their detection minimums to 10.0.16.
    * Preserve compatible-runtime detection, quiet installation, and restart behavior. Treat Visual C++ exit code 1638 (newer version already installed) as success. Fix the ASP.NET Core detection to search major version 10 (it searched 6).
    * Add `Build/Verify-InstallerPrerequisites.ps1`, which reads the external prerequisites declared in the bundle sources, downloads each one, and verifies size, SHA-512, and a valid Microsoft Corporation Authenticode signature. With `-Install`, it then runs them with the bundle's install arguments.
    * Make the Windows Sandbox install its prerequisites through that script from the bundle sources, so the sandbox and the bundle share one definition and `Installer/Redist` can be removed. Add switches for prerequisite-free and offline sandboxes.
    * Verify the bundle, MSI, prerequisite manifest, staging inputs, and per-file architectures. Write the evidence report `docs/plans/installer/vix-4061-installer-evidence.md`.
    * Out of scope: the licensing audit and NShape/QM remediation (VIX-4059), and the pre-existing `Staging`/`Development` environment-name mismatch in `Vixen.Installer.wixproj`.

    ## Acceptance Criteria

    * Both installer projects build with WiX 7.0.1 and the recorded `wix7` EULA acceptance. A local `Deploy|x64` build and the CI `release_build` workflow complete with no WiX errors.
    * The supported installer and release workflow expose only the x64 Vixen build.
    * The Visual C++ prerequisite is acquired from the pinned Microsoft x64 URL and verified by size and SHA-512 at install time. `Build/Verify-InstallerPrerequisites.ps1` reports PASS (size, SHA-512, valid Microsoft Corporation signature) for all three Microsoft prerequisites: Visual C++ 14.52.37029, .NET Desktop 10.0.16, and ASP.NET Core 10.0.16.
    * No file under `Installer/Redist` remains in the source tree, and nothing references it. The sandbox's prerequisite URLs come only from the bundle sources.
    * The extracted bundle contains no Visual C++ redistributable and no x86 Vixen prerequisite entries. Any x86 binary that WiX itself requires is identified and documented in the evidence report.
    * The installer installs on clean 64-bit Windows, upgrades in place over a WiX v5-built installation (one "Installed apps" entry remains, at the new version), and uninstalls cleanly.
    * Clean-environment checks pass for missing runtimes (all three downloaded and installed), compatible newer runtimes (skipped), unavailable prerequisite downloads (actionable error message, no Vixen files and no Vixen entry in "Installed apps"), and launch after install (Liquid effect and QM audio analysis load).
    * The evidence report holds the bundle manifest excerpt, file hashes, the extracted payload comparison against the WiX v5 baseline, per-file architectures, and test results. Raw artifacts are attached to this issue and linked from the VIX-4059 audit.
    * The completed work is rebased into the VIX-4059 branch before final licensing and signing sign-off.

    ## Test Plan

    Build a WiX v5 baseline bundle (version 0.0.1) from master before any change. Build the WiX v7 bundle (version 0.0.2). Extract both with `wix burn extract`, administratively extract both MSIs, and compare file lists and hashes. Run the prerequisite verification script. In Windows Sandbox, test: clean install with no runtimes; install with newer compatible runtimes already present; install with networking disabled and no runtimes; upgrade from the v5 baseline; launch and exercise Liquid and QM; uninstall. Collect Burn logs for every scenario.

Validation and Acceptance: `getJiraIssue` returns the description above, and the status is unchanged.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Capture the WiX v5 baseline

Target Model Tier: Mid-Reasoning

Scope: before changing anything, build the current WiX v5 bundle at a known version and extract it, so later milestones have a baseline to compare against and an older installation to upgrade over. This milestone changes no repository files. All outputs go to an evidence folder outside the repository.

From the repository root in a Developer PowerShell for VS (PowerShell 7), on a branch named `VIX-4061` created from current `master` (`git switch -c VIX-4061 master`, after confirming `git status` is clean apart from this plan):

    $Evidence = Join-Path $env:USERPROFILE 'VixenEvidence\vix-4061'
    New-Item -ItemType Directory -Force -Path "$Evidence\v5" | Out-Null
    Remove-Item -Recurse -Force Release\Setup -ErrorAction SilentlyContinue
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -p:App_Version=0.0.1 -p:Assembly_Version=0.0.1.0 -v:m -fl "-flp:logfile=$Evidence\v5\build.log"
    Copy-Item Release\Setup\Test\Vixen-Test-0.0.1-Setup-64bit.exe "$Evidence\v5\"
    Get-ChildItem Release\Setup\Test -Recurse -Filter *.msi | Copy-Item -Destination "$Evidence\v5\"

Expect `Build succeeded.` and the bundle `Vixen-Test-0.0.1-Setup-64bit.exe`. Record the bundle's size and SHA-256 with `Get-FileHash -Algorithm SHA256`.

Install the `wix` command-line tool, version 7.0.1, as a .NET global tool, and accept its EULA for your user (the CLI checks acceptance the same way the build does):

    dotnet tool install --global wix --version 7.0.1
    wix eula accept wix7
    wix --version

Expect `7.0.1` (possibly followed by a build suffix). If `wix` is already installed at another version, use `dotnet tool update --global wix --version 7.0.1`.

Extract the baseline bundle and its MSI:

    wix burn extract "$Evidence\v5\Vixen-Test-0.0.1-Setup-64bit.exe" -o "$Evidence\v5\extract" -oba "$Evidence\v5\ba"
    $msi = Get-ChildItem "$Evidence\v5" -Filter *.msi | Select-Object -First 1
    Start-Process msiexec -Wait -ArgumentList '/a', "`"$($msi.FullName)`"", '/qn', "TARGETDIR=`"$Evidence\v5\msi-admin`""

`-o` receives the chained payloads (the MSI and, in the baseline, `VC_redist.x64.exe`). `-oba` receives the bootstrapper application container, which includes Burn's manifest (an XML file that lists every package, search, condition, and payload; it is usually a file named `manifest.xml` or a payload named `0`; find it with `Get-ChildItem -Recurse "$Evidence\v5\ba" | Select-String -List '<BurnManifest'`). `msiexec /a` performs an administrative install, which only unpacks the MSI's files into a folder without installing anything. If WiX 7's `burn extract` cannot read the v5 bundle, install WiX 5.0.2 side by side with `dotnet tool install wix --version 5.0.2 --tool-path "$Evidence\wix5"`, use `"$Evidence\wix5\wix.exe"` for the baseline extraction only, and record that in Surprises & Discoveries.

Produce a baseline file inventory with SHA-256 hashes for later comparison:

    Get-ChildItem "$Evidence\v5\msi-admin" -Recurse -File | ForEach-Object { [pscustomobject]@{ Path = $_.FullName.Substring("$Evidence\v5\msi-admin".Length + 1); Size = $_.Length; Sha256 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash } } | Export-Csv "$Evidence\v5\msi-files.csv" -NoTypeInformation

Validation and Acceptance: `$Evidence\v5` contains the bundle, the MSI, `extract\`, `ba\` (including the Burn manifest), `msi-admin\`, `msi-files.csv`, and `build.log`. The manifest lists the Visual C++ package with an embedded payload. `git status` shows no repository changes other than this plan. Keep `$Evidence\v5\Vixen-Test-0.0.1-Setup-64bit.exe`; Milestone 7 uses it for the upgrade test.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — WiX v7 toolset upgrade with recorded EULA acceptance

Target Model Tier: Mid-Reasoning

Scope: both installer projects build with WiX 7.0.1. The resulting bundle is functionally identical to the baseline and still embeds the 14.50.35719 redistributable. Only the toolset, the extension versions, the EULA acceptance, and any authoring that WiX v7 strictly requires change.

In `src/Vixen.Installer/Vixen.Installer.wixproj` and `src/Vixen.DeployBundle/Vixen.DeployBundle.wixproj`, change line 1 from `<Project Sdk="WixToolset.Sdk/5.0.0">` to `<Project Sdk="WixToolset.Sdk/7.0.1">`. Change nothing else in either file.

In `Directory.Packages.props`, delete the line `<PackageVersion Include="WixToolset.Heat" Version="5.0.0" />` and change the versions of `WixToolset.Bal.wixext`, `WixToolset.Netfx.wixext`, and `WixToolset.Util.wixext` from `5.0.2` to `7.0.1`.

In `src/Directory.Build.props`, insert this property group immediately after the existing `.vcxproj` property group (the one that sets `PlatformToolset`), indented with tabs like its neighbors:

    <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.wixproj'">
        <!-- WiX Toolset v7 requires explicit acceptance of its Open Source Maintenance Fee EULA
             before it will build (error WIX7015). The Vixen maintainers accept the "wix7" EULA
             for this project; see https://docs.firegiant.com/wix/osmf/ (VIX-4061). -->
        <AcceptEula>wix7</AcceptEula>
    </PropertyGroup>

Confirm that the property reaches the WiX projects:

    msbuild src\Vixen.DeployBundle\Vixen.DeployBundle.wixproj -getProperty:AcceptEula -getProperty:InstallerPlatform
    msbuild src\Vixen.Installer\Vixen.Installer.wixproj -getProperty:AcceptEula -getProperty:InstallerPlatform

Expect `wix7` and `x64` from each command. If `AcceptEula` comes back empty, the WiX 7 SDK evaluated before `Directory.Build.props`. In that case, move the same `<AcceptEula>wix7</AcceptEula>` line into the first `PropertyGroup` of each `.wixproj`, record the fallback in the Decision Log, and remove the props group.

Build with a log:

    $Evidence = Join-Path $env:USERPROFILE 'VixenEvidence\vix-4061'
    New-Item -ItemType Directory -Force -Path "$Evidence\m3" | Out-Null
    Remove-Item -Recurse -Force Release\Setup -ErrorAction SilentlyContinue
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -v:m -fl "-flp:logfile=$Evidence\m3\build.log"

Expect `Build succeeded.` and `Release\Setup\Test\Vixen-Test-0.0.0-Setup-64bit.exe`. Then run `Select-String -Path "$Evidence\m3\build.log" -Pattern 'error WIX|warning WIX'` and compare the warnings against `$Evidence\v5\build.log`. The baseline already had `WIX1076` (ICE60). Record any new WiX warning in Surprises & Discoveries; fix it only if the fix is confined to installer authoring and does not change install behavior.

If the build fails, use the WiX error code to decide what to change, and touch only what the error names:

- `WIX7015` means the EULA was not accepted; recheck the `-getProperty` output.
- A schema or attribute error in `VixenTheme.xml` means the WiX v7 standard bootstrapper changed its theme format. In that case, obtain the upstream `HyperlinkSidebarLicense` theme for both WiX v5.0.2 and v7.0.1 (from the `wixtoolset/wix` GitHub repository, tags `v5.0.2` and `v7.0.1`, under `src/ext/Bal/stdbas/Resources/`), diff the two, and apply the same upstream changes to `VixenTheme.xml`. Keep Vixen's customizations: the `AddDesktopShortcut` checkbox, the window size, and the logo controls.
- A `YesNoType` error on `Permanent="true"` in `VCRedistPackage.wxs` means v7 accepts only `yes`/`no`. Change it to `Permanent="yes"`. Milestone 4 rewrites this file anyway.

Record every such change in the Decision Log with the error text.

Update `Installer/README.md`. In the Overview, after the first sentence, add: "The installer projects use WiX Toolset v7 (7.0.1). WiX v7 requires acceptance of its Open Source Maintenance Fee EULA; the project accepts it centrally through `<AcceptEula>wix7</AcceptEula>` in `src/Directory.Build.props`, so no per-developer step is needed to build. To use the `wix` command-line tool directly (for example `wix burn extract`), install it with `dotnet tool install --global wix --version 7.0.1` and run `wix eula accept wix7` once."

Run Rider `get_file_problems` on every edited file (`Directory.Packages.props`, `src/Directory.Build.props`, both `.wixproj` files, and any edited `.wxs` or `.xml` file) and resolve problems introduced by this milestone. If Rider cannot inspect a file because it is not part of a project, record that in Artifacts and Notes, as the VIX-4063 work did.

Smoke-test quickly in Windows Sandbox (`.\sandbox\start-sandbox.ps1` from the repository root; it still pre-installs the runtimes at this point): run `C:\Dev\Vixen\Release\Setup\Test\Vixen-Test-0.0.0-Setup-64bit.exe`. Confirm that the welcome page shows the Vixen side logo, the license link, the license checkbox, and the "Create desktop shortcut" checkbox, that installation completes, and that Vixen launches. The full test matrix is Milestone 7.

Commit with a message produced by the `commit-msg` skill (`.agents/skills/commit-msg/SKILL.md`), for example subject `VIX-4061 Upgrade installer projects to WiX v7`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — External Visual C++ prerequisite, .NET 10.0.16 update, ASP.NET Core detection fix, verification script, sandbox update

Target Model Tier: Mid-Reasoning

Scope: the bundle embeds no Microsoft binary. Visual C++ 14.52.37029 is downloaded from its pinned URL. The .NET Desktop and ASP.NET Core prerequisites move to the 10.0.16 security patch. ASP.NET Core 10 detection works. One script proves all three pins and installs them in the sandbox from the bundle's own declarations. The source tree no longer contains `Installer/Redist`, and the sandbox can start without prerequisites or without networking.

Replace the entire content of `src/Vixen.DeployBundle/VCRedistPackage.wxs` with the following (tab-indented, LF line endings). The SHA-512 value must be one unbroken lowercase string; it is split here only for width, so join the two halves with no space:

    <?xml version="1.0" encoding="UTF-8"?>
    <Wix xmlns="http://wixtoolset.org/schemas/v4/wxs"
         xmlns:util="http://wixtoolset.org/schemas/v4/wxs/util">
      <Fragment>
        <util:ProductSearch
            Id="VCREDIST_x64"
            Variable="VC_VER_x64"
            UpgradeCode="36F68A90-239C-34DF-B58C-64B30153CE35"
            Result="version" />

        <!--
        The Visual C++ runtime is downloaded at install time from a version-specific Microsoft URL
        and verified by Burn against Size and Hash (SHA-512) before it runs. Do not use the
        "latest" alias (https://aka.ms/vc14/vc_redist.x64.exe): its bytes change with each
        Microsoft release, which would break hash verification.

        The pinned version must be the same as or newer than the MSVC toolset that builds the
        C++ projects (Box2D, QMLibrary, LiquidLiquidFunWrapper). When changing the pin, update
        DownloadUrl, Size, Hash, the DetectCondition minimum and DisplayName together, then run
        Build/Verify-InstallerPrerequisites.ps1. (VIX-4061)
        -->

        <PackageGroup Id="VCRedistPackage">
          <ExePackage Id="VCRedist_x64"
                      DisplayName="Microsoft Visual C++ v14 Redistributable (x64) 14.52.37029"
                      DetectCondition="VC_VER_x64 &gt;= v14.52.37029.0"
                      PerMachine="yes"
                      InstallArguments="/install /quiet /norestart"
                      InstallCondition="VersionNT64"
                      Permanent="yes">
            <ExePackagePayload Name="VC_redist.x64.exe"
                               DownloadUrl="https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe"
                               Size="18863624"
                               Hash="e38e75ccd3c4c38713afb452fa70f56a78006cdac14c9404836fa43fb02e5cec
                                     8b0fe20f7f492c20c5a7f4bf7cc6007c69a711d11e9869da41763b8e224fa399" />
            <ExitCode Value="0" Behavior="success" />
            <ExitCode Value="1638" Behavior="success" />
            <ExitCode Value="3010" Behavior="scheduleReboot" />
            <ExitCode Value="1641" Behavior="forceReboot" />
          </ExePackage>
        </PackageGroup>
      </Fragment>
    </Wix>

`1638` is returned when a newer Visual C++ runtime is already installed. `3010` means "succeeded, restart required", and the bundle offers a restart at the end. `1641` means the installer itself started a restart. Before relying on this content, re-run the fingerprint commands in Concrete Steps against the URL and confirm that the size and SHA-512 still match. Microsoft does not change the bytes behind a versioned URL, but this is the moment to catch a mistake.

Update the two .NET prerequisites to 10.0.16. The values below come from Microsoft's .NET 10 release metadata (`https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json`, the `windowsdesktop` and `aspnetcore-runtime` file entries with `rid` `win-x64` and an `.exe` name). They were re-verified by download on 2026-12-19. Before editing, check that metadata's `latest-release`. If a newer 10.0.x has shipped, use its values instead, re-run the fingerprint steps, and update the Decision Log and Artifacts and Notes.

In `src/Vixen.DeployBundle/NetCorePackage.wxs`, change only these attribute values:

    ExePackage  DisplayName      "Microsoft Windows .NET Desktop Runtime 10.0.16 (x64)"
    ExePackage  DetectCondition  "DOT_NET_VER &gt;= v10.0.16"
    Payload     DownloadUrl      "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe"
    Payload     Name             "windowsdesktop-runtime-10.0.16-win-x64.exe"
    Payload     Size             "60025416"
    Payload     Hash             "1e4789b5cae57483bf4f2f1e8fe7580e0fec466fb440eefd39230765b2eed77f32bcbe661ca3bc68450446ffb082798c3e628a0388f53096a738a464bf13d58d"

In `src/Vixen.DeployBundle/ASPNetCorePackage.wxs`, change `MajorVersion="6"` to `MajorVersion="10"` on the `netfx:DotNetCoreSearch` element, and change only these attribute values:

    ExePackage  DisplayName      "Microsoft ASP.NET Core Runtime 10.0.16 (x64)"
    ExePackage  DetectCondition  "ASP_NET_VER &gt;= v10.0.16"
    Payload     DownloadUrl      "https://builds.dotnet.microsoft.com/dotnet/aspnetcore/Runtime/10.0.16/aspnetcore-runtime-10.0.16-win-x64.exe"
    Payload     Name             "aspnetcore-runtime-10.0.16-win-x64.exe"
    Payload     Size             "11315560"
    Payload     Hash             "168a5b85912e6c62ab53bffe8b8e286205afca5b9c03a82e53c2e0395fa47c45b8892fea3a9cee1f4677b47751acde2ccacecd85fd977715c7352b430ab7e764"

Keep `PerMachine`, `InstallArguments`, `InstallCondition`, `Permanent`, and the `ExitCode` children unchanged in both files.

Delete the embedded file: `git rm Installer/Redist/VC_redist.x64.exe`. The folder `Installer/Redist/` then disappears from the working tree because it has no other files.

Create `Build/Verify-InstallerPrerequisites.ps1` (CRLF line endings, matching the other `Build/*.ps1` scripts) with the content below. It has two users. Developers run it with PowerShell 7 to verify the pins. The Windows Sandbox runs it with `-Install` under Windows PowerShell 5.1 (the only PowerShell in the sandbox) to install exactly what the bundle installs. Keep it 5.1-compatible: no `??`, no ternary operator, no `-Parallel`, and pass `-UseBasicParsing` to `Invoke-WebRequest`.

    <#
    .SYNOPSIS
        Verifies, and optionally installs, the external prerequisites declared in the Vixen bundle.
    .DESCRIPTION
        Walks the bundle Chain in src/Vixen.DeployBundle/VixenBundles.wxs. For every ExePackage
        in each referenced PackageGroup whose ExePackagePayload has a DownloadUrl, downloads the
        file and checks that its size and SHA-512 match the authored Size and Hash, and that it
        carries a valid Authenticode signature whose organization is Microsoft Corporation.
        With -Install, each verified file is then run with its ExePackage InstallArguments, in
        Chain order; the Windows Sandbox uses this so it installs exactly what the bundle installs.
        A file that fails verification is never run. Exits 1 if any check or install fails.
        Compatible with Windows PowerShell 5.1 and PowerShell 7. (VIX-4061)
    #>
    [CmdletBinding()]
    param(
        [string]$BundleSourceDir = (Join-Path $PSScriptRoot '..\src\Vixen.DeployBundle'),
        [string]$DownloadDir = (Join-Path ([System.IO.Path]::GetTempPath()) 'vixen-prerequisites'),
        [switch]$Install
    )
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    New-Item -ItemType Directory -Force -Path $DownloadDir | Out-Null
    $ns = @{ w = 'http://wixtoolset.org/schemas/v4/wxs' }

    $groups = @{}
    foreach ($file in Get-ChildItem -Path $BundleSourceDir -Filter *.wxs) {
        foreach ($match in @(Select-Xml -Path $file.FullName -XPath '//w:PackageGroup' -Namespace $ns)) {
            $groups[$match.Node.GetAttribute('Id')] = $match.Node
        }
    }
    $chain = @(Select-Xml -Path (Join-Path $BundleSourceDir 'VixenBundles.wxs') -XPath '//w:Chain/w:PackageGroupRef' -Namespace $ns |
        ForEach-Object { $_.Node.GetAttribute('Id') })

    $results = New-Object System.Collections.Generic.List[object]
    foreach ($groupId in $chain) {
        if (-not $groups.ContainsKey($groupId)) { throw "PackageGroup '$groupId' referenced by the Chain was not found." }
        foreach ($package in @($groups[$groupId].ChildNodes | Where-Object { $_.LocalName -eq 'ExePackage' })) {
            foreach ($payload in @($package.ChildNodes | Where-Object { $_.LocalName -eq 'ExePackagePayload' -and $_.GetAttribute('DownloadUrl') })) {
                $target = Join-Path $DownloadDir $payload.GetAttribute('Name')
                Invoke-WebRequest -Uri $payload.GetAttribute('DownloadUrl') -OutFile $target -UseBasicParsing
                $item = Get-Item $target
                $hash = (Get-FileHash -Path $target -Algorithm SHA512).Hash
                $signature = Get-AuthenticodeSignature -FilePath $target
                $sizeOk = $item.Length -eq [int64]$payload.GetAttribute('Size')
                $hashOk = $hash -ieq $payload.GetAttribute('Hash')
                $signatureOk = ($signature.Status -eq 'Valid') -and ($signature.SignerCertificate.Subject -match '(^|,\s*)O=Microsoft Corporation(,|$)')
                $result = 'FAIL'
                if ($sizeOk -and $hashOk -and $signatureOk) { $result = 'PASS' }
                $exitCode = $null
                if ($Install -and $result -eq 'PASS') {
                    $process = Start-Process -FilePath $target -ArgumentList $package.GetAttribute('InstallArguments') -Wait -PassThru
                    $exitCode = $process.ExitCode
                    if (@(0, 1638, 3010) -notcontains $exitCode) { $result = 'INSTALL-FAILED' }
                }
                $results.Add([pscustomobject]@{
                    Group     = $groupId
                    Name      = $payload.GetAttribute('Name')
                    Version   = $item.VersionInfo.ProductVersion
                    Size      = $item.Length
                    SizeOk    = $sizeOk
                    HashOk    = $hashOk
                    Signature = $signature.Status
                    Signer    = $signature.SignerCertificate.Subject
                    ExitCode  = $exitCode
                    Result    = $result
                })
            }
        }
    }
    $results | Format-Table -AutoSize | Out-String -Width 4096 | Write-Output
    if ($results.Count -eq 0) { Write-Error 'No ExePackagePayload with a DownloadUrl was found in the bundle Chain.'; exit 1 }
    $failed = @($results | Where-Object { $_.Result -ne 'PASS' })
    if ($failed.Count -gt 0) { Write-Error "$($failed.Count) prerequisite(s) failed."; exit 1 }
    exit 0

The `Hash` attribute in each `.wxs` file must be one unbroken string, because Burn does not strip whitespace, and the script compares it exactly. The signer check matches the organization field because the Visual C++ redistributable is signed `CN=Microsoft Corporation, O=Microsoft Corporation, ...` while the .NET installers are signed `CN=.NET, O=Microsoft Corporation, ...`. Exit codes 0, 1638 (newer version already present), and 3010 (restart required) count as a successful install.

Update the sandbox so it installs the same prerequisite downloads as the bundle, takes them from the same declarations, no longer depends on `Installer\Redist`, and can run the Milestone 7 scenarios:

- In `sandbox/vixen.template.wsb`, delete the `MappedFolder` block for `{{REPO_ROOT}}\Installer\Redist`. Add two read-only mapped folders, so the script's default `-BundleSourceDir` (`..\src\Vixen.DeployBundle` relative to the script) resolves inside the sandbox exactly as it does in the repository:

      <MappedFolder>
          <HostFolder>{{REPO_ROOT}}\Build</HostFolder>
          <SandboxFolder>c:\Dev\Vixen\Build</SandboxFolder>
          <ReadOnly>true</ReadOnly>
      </MappedFolder>
      <MappedFolder>
          <HostFolder>{{REPO_ROOT}}\src\Vixen.DeployBundle</HostFolder>
          <SandboxFolder>c:\Dev\Vixen\src\Vixen.DeployBundle</SandboxFolder>
          <ReadOnly>true</ReadOnly>
      </MappedFolder>

  Also replace `<Networking>true</Networking>` with `<Networking>{{NETWORKING}}</Networking>`, and replace `c:\Dev\Vixen\scripts\startup.bat` in the second `<Command>` with `c:\Dev\Vixen\scripts\{{STARTUP}}`.
- In `sandbox/scripts/startup.bat`, delete all six download and install blocks (the two `REM Download`, the two `REM Install` for the .NET runtimes, and the `REM Install VC Redist` block). Replace them with one block, so the sandbox carries no URLs or versions of its own:

      REM Install the bundle's prerequisites from its own declarations (src\Vixen.DeployBundle\*.wxs),
      REM verified by size, SHA-512 and Microsoft signature before each one runs.
      powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Vixen\Build\Verify-InstallerPrerequisites.ps1 -Install -DownloadDir C:\users\WDAGUtilityAccount\Downloads\prerequisites
      if errorlevel 1 echo PREREQUISITE INSTALL FAILED - see output above & pause

  Keep the final `appwiz.cpl` and `explorer "c:\Dev\Vixen"` blocks.
- Add `sandbox/scripts/startup-clean.bat`, which installs nothing and only opens `appwiz.cpl` and `explorer "c:\Dev\Vixen"` (the last two blocks of `startup.bat`), so a sandbox can start with no runtimes.
- In `sandbox/start-sandbox.ps1`, add a `param([switch]$NoPrerequisites, [switch]$NoNetwork)` block at the top. Remove `"$repoRoot\Installer\Redist"` from `$requiredFolders`. Extend the template replacement so that `{{NETWORKING}}` becomes `Disable` when `-NoNetwork` is given and `Default` otherwise, and `{{STARTUP}}` becomes `startup-clean.bat` when either switch is given (a no-network sandbox cannot download prerequisites) and `startup.bat` otherwise. Windows Sandbox accepts `Default` and `Disable` for `Networking`.
- In `sandbox/README.md`, change "The sandbox will install the basic .NET Desktop runtime, ASP Core runtime, and the C++ Redistibutable." to "The sandbox installs the same Visual C++, .NET Desktop and ASP.NET Core runtimes that the installer bundle declares, by running `Build/Verify-InstallerPrerequisites.ps1 -Install` against `src/Vixen.DeployBundle`. Each download is verified by size, SHA-512 and Microsoft signature before it runs, and changing a pin in the bundle changes the sandbox automatically.", and add a short paragraph documenting `-NoPrerequisites` (clean machine, no runtimes) and `-NoNetwork` (no networking and no runtimes), with an example such as `.\sandbox\start-sandbox.ps1 -NoPrerequisites`.

Update `Installer/README.md`. In the Overview, replace "install the required dependencies of the .NET Runtimes and the C++ libraries" with "download and install the required Microsoft prerequisites (the Visual C++ runtime, the .NET Desktop runtime and the ASP.NET Core runtime) from version-pinned Microsoft URLs, verified by size and SHA-512". Add a subsection `## Prerequisite pins` that states: the three pins live in `src/Vixen.DeployBundle/VCRedistPackage.wxs`, `NetCorePackage.wxs`, and `ASPNetCorePackage.wxs`; the bundle embeds no Microsoft binaries, so installing on a machine that lacks a runtime requires internet access; the Visual C++ pin must be at least as new as the MSVC toolset that builds the C++ projects; the .NET pins take their URL, size and SHA-512 from Microsoft's release metadata at `https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json` (the `windowsdesktop` and `aspnetcore-runtime` `win-x64` `.exe` entries) and should be refreshed to the latest security patch before each production release; the Windows Sandbox reads the same pins, so no other file needs editing; and after changing any pin, run `pwsh -File Build/Verify-InstallerPrerequisites.ps1` and expect every row to be `PASS`.

Verify:

    pwsh -File Build/Verify-InstallerPrerequisites.ps1

Expect three rows in chain order: `VCRedistPackage` / `VC_redist.x64.exe` 14.52.37029.0 (signer `CN=Microsoft Corporation, O=Microsoft Corporation, ...`), `NetCorePackage` / `windowsdesktop-runtime-10.0.16-win-x64.exe` 10.0.16.x, and `ASPNetCorePackage` / `aspnetcore-runtime-10.0.16-win-x64.exe` 10.0.16.x (both signed `CN=.NET, O=Microsoft Corporation, ...`). Each must show `SizeOk True`, `HashOk True`, `Signature Valid`, and `Result PASS`, with exit code 0. `VixenPackage` (the MSI) has no download and produces no row. To prove the script can fail, temporarily change one character of the Visual C++ `Hash` in `VCRedistPackage.wxs`, rerun the script, expect `FAIL` on that row and exit code 1, then restore the file so that `git diff` shows no hash change. Also run it once under Windows PowerShell 5.1 (`powershell -NoProfile -File Build/Verify-InstallerPrerequisites.ps1`) and expect the same PASS table; this proves it will run in the sandbox. Do not run `-Install` on the development machine.

Confirm that nothing still references the deleted folder, and that no prerequisite URL is duplicated outside the bundle sources:

    git grep -n -I -e "Installer\\\\Redist" -e "Installer/Redist" -- . ":!docs/plans"
    git grep -n -I -e "builds.dotnet.microsoft.com" -e "aka.ms/vs/" -e "aka.ms/vc14" -- . ":!docs/plans"

Expect no output from the first command. The second command should match only `src/Vixen.DeployBundle/*.wxs` (plus the "do not use" comment in `VCRedistPackage.wxs`) and, if it gives an example, `Installer/README.md`. In particular, nothing under `sandbox/` may match.

Prove that the sandbox uses the bundle's downloads: start `.\sandbox\start-sandbox.ps1` (default mode). The startup window should print the same three-row table with `ExitCode` 0 (or 3010) and `Result PASS`, and "Installed apps" should then list Microsoft Visual C++ v14 Redistributable (x64) 14.52.37029, Microsoft Windows Desktop Runtime 10.0.16 (x64), and Microsoft ASP.NET Core 10.0.16 (x64).

Build:

    $Evidence = Join-Path $env:USERPROFILE 'VixenEvidence\vix-4061'
    New-Item -ItemType Directory -Force -Path "$Evidence\v7" | Out-Null
    Remove-Item -Recurse -Force Release\Setup -ErrorAction SilentlyContinue
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -p:App_Version=0.0.2 -p:Assembly_Version=0.0.2.0 -v:m -fl "-flp:logfile=$Evidence\v7\build.log"

Expect `Build succeeded.` and `Release\Setup\Test\Vixen-Test-0.0.2-Setup-64bit.exe`, about 18 MB smaller than the baseline (the exact figure goes into the evidence in Milestone 5). WiX errors such as `WIX0103` (file not found) or schema errors on `ExePackagePayload` mean the authoring is wrong; compare it with `NetCorePackage.wxs`, which uses the same pattern. Copy the bundle and MSI to `$Evidence\v7\` exactly as in Milestone 2.

Run Rider `get_file_problems` on every edited or created file and resolve problems introduced by this milestone; record files Rider cannot inspect. Check line endings with `git diff --check` and `git ls-files --eol Build/Verify-InstallerPrerequisites.ps1 sandbox/scripts/startup-clean.bat`.

Commit via the `commit-msg` skill, for example subject `VIX-4061 Download pinned VC++ redistributable instead of embedding it`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 5 — Bundle verification and evidence report

Target Model Tier: Mid-Reasoning

Scope: prove, from the built artifacts, what the WiX v7 bundle contains and how it differs from the v5 baseline, and write it all into `docs/plans/installer/vix-4061-installer-evidence.md`. This milestone creates that file and changes no other repository file except this plan's living sections.

Extract the v7 bundle and MSI exactly as Milestone 2 did for v5, replacing `v5` with `v7` and `0.0.1` with `0.0.2`, including the administrative MSI extraction and `msi-files.csv`.

Then gather the following and put each in the evidence report.

Bundle identity: file name, size, and SHA-256 of both bundles, and the size difference. Also record the MSI name, size, and SHA-256 for both.

Burn manifest: from `$Evidence\v7\ba`, locate the manifest (`Select-String -List '<BurnManifest'`). Record, as an indented excerpt: the `RelatedBundle` upgrade code, which must equal `9f299a6c-...`/`59c1ae78-...`/`38db4df3-d2ee-4f0b-a8ff-9e86bd84e187` for Production/Development/Test respectively and must match the v5 manifest; every `ExePackage` with its detect and install conditions and exit codes; every `Payload` element with its `FilePath`, `FileSize`, `Hash`, `DownloadUrl`, and `Packaging` (`external` for downloads, `embedded` for contained files); and the searches (`ProductSearch` for `VCREDIST_x64`, and the two `DotNetCoreSearch` entries, the ASP.NET one now with major version 10). Acceptance: exactly three external Microsoft payloads, with the URLs, sizes, and hashes authored in the `.wxs` files; no `VC_redist` payload with embedded packaging; no package whose condition is `NOT VersionNT64` or whose name contains `x86`; and the MSI as the only embedded package.

Container contents and architectures: list every file under `$Evidence\v7\extract` and `$Evidence\v7\ba`, and run the PE architecture check on all `.exe` and `.dll` files there and on the bundle itself:

    $files = @(Get-Item "$Evidence\v7\Vixen-Test-0.0.2-Setup-64bit.exe") + @(Get-ChildItem "$Evidence\v7\extract","$Evidence\v7\ba" -Recurse -File -Include *.exe,*.dll)
    foreach ($f in $files) {
        $fs = [System.IO.File]::OpenRead($f.FullName)
        try { $m = [System.Reflection.PortableExecutable.PEReader]::new($fs).PEHeaders.CoffHeader.Machine; [pscustomobject]@{ Machine = $m; Size = $f.Length; File = $f.FullName.Substring($Evidence.Length + 1) } }
        catch { [pscustomobject]@{ Machine = 'not-PE'; Size = $f.Length; File = $f.FullName.Substring($Evidence.Length + 1) } }
        finally { $fs.Dispose() }
    }

Record the table. The bundle engine is expected to be `Amd64` (VIX-4063 already observed this). Any `I386` file is a WiX-supplied x86 helper. The issue allows such a helper, but each one must be named in the report with its role (for example, the standard bootstrapper application process or a detection helper), its size, and its SHA-256, so that VIX-4059 can list it in the SignPath manifest. Do the same for the v5 extraction, so the report shows whether the helper set changed between WiX v5 and v7.

Prerequisite verification: paste the full output of `pwsh -File Build/Verify-InstallerPrerequisites.ps1`, with the date and time, and record the `download.visualstudio.microsoft.com` address that each versioned URL redirects to (`curl.exe -sIL <url>`; the last `Location:` line).

Extracted payload comparison: compare the two MSI inventories:

    $a = Import-Csv "$Evidence\v5\msi-files.csv"; $b = Import-Csv "$Evidence\v7\msi-files.csv"
    Compare-Object $a $b -Property Path | Sort-Object Path | Format-Table -AutoSize
    $joined = foreach ($x in $a) { $y = $b | Where-Object Path -eq $x.Path; if ($y -and $y.Sha256 -ne $x.Sha256) { [pscustomobject]@{ Path = $x.Path; v5 = $x.Sha256; v7 = $y.Sha256 } } }
    $joined | Format-Table -AutoSize

Expected result: the same set of paths, with no added or removed application files, because Milestones 3 and 4 do not change application code or `Release\Output`. Files whose hash differs should be explainable: the versioned Vixen assemblies differ because the baseline was built with `Assembly_Version` 0.0.1.0 and v7 with 0.0.2.0, and non-deterministic native builds may also differ. List every differing path and classify each one ("version stamp only" or "unexpected"). Investigate anything unexpected before continuing. Also confirm that the staging input `Release\Output` contains no `.pdb` in the MSI (the `Exclude Files="**\*.pdb"` rule) and that the MSI file count equals the non-`.pdb` file count of `Release\Output`. (This expectation proved wrong: the exclude never worked. Milestone 6 keeps the `.pdb` files on purpose and removes the exclude.)

Source and staging inputs: record the commit hash built, the `msbuild -version` output, the `dotnet --version` output, the MSVC toolset (`Microsoft.VCToolsVersion.default.txt`), and the WiX SDK version from the build log (`Select-String -Path "$Evidence\v7\build.log" -Pattern 'WixToolset.Sdk' -List`).

Create `docs/plans/installer/vix-4061-installer-evidence.md` with these sections, in prose with indented excerpts: Summary (one paragraph: what was built, the WiX version, and the headline result), Build inputs, Bundle and MSI identity (v5 vs v7), Burn manifest excerpt, Container contents and architectures (including any x86 helper and its role), Microsoft prerequisites (the verification output and redirect targets), Extracted payload comparison, Installer test results (left as a heading for Milestone 7), and Raw artifacts (a list of what will be attached to VIX-4061 in Milestone 9). Zip the raw artifacts for attachment: `Compress-Archive -Path "$Evidence\v5\ba","$Evidence\v7\ba","$Evidence\v5\msi-files.csv","$Evidence\v7\msi-files.csv","$Evidence\v5\build.log","$Evidence\v7\build.log" -DestinationPath "$Evidence\vix-4061-evidence.zip"`.

Commit via the `commit-msg` skill, for example subject `VIX-4061 Add installer evidence report`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 6 — Remove the non-working `.pdb` exclude and resolve the ICE60 warning

Target Model Tier: Mid-Reasoning

Scope: Milestone 5 and the builds exposed two MSI items that VIX-4061 did not cause. Both exist the same way in the WiX v5 baseline. First, `src/Vixen.Installer/VixenReleasePackage.wxs` contains `<Exclude Files="**\*.pdb"/>`, which looks as if it keeps `.pdb` files out of the MSI but does nothing: the MSI installs all 158 `.pdb` files from `Release\Output`. A `.pdb` is a debug-symbol file that the compiler writes next to each assembly; these total about 12.6 MB. The symbols are wanted, because they give the stack traces in Vixen's logs on user machines their file names and line numbers, and every release so far has shipped them. So this milestone deletes the misleading line and keeps the symbols. Whether to switch to embedded PDBs, which put the symbols inside each assembly and would remove 158 files from the MSI, is left to a separate future issue. Second, every Deploy build prints:

    VixenReleasePackage.wxs(10): Warning WIX1076 : ICE60: The file fls7AkblNa.K.W_QNFU88aHRlEku.U is not a Font, and its version is not a companion file reference. It should have a language specified in the Language column.

At the end of this milestone, the authoring no longer contains a `.pdb` exclude, and the MSI still contains every `.pdb` file, exactly as before. The build prints no ICE60 warning and no new WiX warning that is not suppressed with a stated reason. The 0.0.2 bundle has been rebuilt, and the evidence report describes that rebuilt bundle. The sandbox tests in Milestone 7 then exercise the payload that will ship. The milestone changes `src/Vixen.Installer/VixenReleasePackage.wxs`, possibly `src/Vixen.Installer/Vixen.Installer.wixproj` (only for the warning suppressions described below), `docs/plans/installer/vix-4061-installer-evidence.md`, and this plan. It does not change the VIX-4061 Jira description; Milestone 9 reports the outcome in the validation comment. Start with `git status`, which must be clean apart from this plan.

Why the `.pdb` exclude does nothing: when WiX harvests a `Files` element, it turns the `Include` pattern and each `Exclude` pattern into lists of absolute file paths, and then removes included paths that are exactly equal to an excluded path. A relative directory part, such as the leading `**` in `**\*.pdb`, is resolved against the folder of the `.wxs` file (`src\Vixen.Installer\`), not against the `Include` folder. So the exclude lists the `.pdb` files in the source folder, of which there are none, and removes nothing, silently. Deleting it therefore changes nothing in the MSI. It only stops the authoring from implying that the symbols are excluded. The same matching rule is why the new font exclude below must start with `$(var.PublishFolder)`.

Why ICE60 fires and how it is resolved: ICE60 is a Windows Installer validation rule (an *Internal Consistency Evaluator*, or ICE; WiX runs these on every MSI it builds and reports failures as `WIX1076`). It requires every file with a version to have a language, unless the file is registered as a system font. The file is `wwwroot\fonts\glyphicons-halflings-regular.ttf`, the Bootstrap 3 web font that the WebServer module serves to browsers. Windows Installer reads a version (`1.9.0.0`) from the font but no language, and `Files` harvesting cannot set one. The file is therefore excluded from the harvest and authored explicitly as a `File` element with `DefaultLanguage="0"` (language neutral). Registering it as a font would wrongly install it into `C:\Windows\Fonts`. See the Decision Log for the rejected alternatives.

In `src/Vixen.Installer/VixenReleasePackage.wxs`, replace the `Feature` element with the following, keeping the file's tab indentation and LF line endings:

    <Feature Id="Release">
        <Files Include="$(var.PublishFolder)\**">
            <!-- WiX resolves an Exclude pattern to absolute paths, so it must use the same prefix as
                 Include; a relative pattern resolves against this source folder and matches nothing.
                 .pdb files are intentionally installed for file and line numbers in stack traces.
                 (VIX-4061) -->
            <Exclude Files="$(var.PublishFolder)\wwwroot\fonts\glyphicons-halflings-regular.ttf"/>
        </Files>
        <!-- The Glyphicons web font has a TrueType version but no language, which fails ICE60 when
             harvested. It is a web asset, not a system font, so it is authored here with a neutral
             language instead of being registered in the Font table. (VIX-4061) -->
        <Component Id="GlyphiconsTtfComponent" Directory="INSTALLFOLDER" Subdirectory="wwwroot\fonts">
            <File Id="GlyphiconsTtf" Source="$(var.PublishFolder)\wwwroot\fonts\glyphicons-halflings-regular.ttf" DefaultLanguage="0"/>
        </Component>
        <ComponentRef Id="DesktopApplicationShortcut"/>
        <ComponentRef Id="ApplicationShortcut"/>
    </Feature>

`INSTALLFOLDER` is the install directory defined in `src/Vixen.Installer/VixenFolders.wxs`. The harvested files go there too, because it is the package's default directory. `Subdirectory="wwwroot\fonts"` makes WiX create (or reuse) the same `wwwroot\fonts` directory that the harvest creates for the sibling `.eot`, `.svg`, `.woff`, and `.woff2` files. If WiX rejects `Subdirectory` on `Component`, record the error text in Surprises & Discoveries. Then replace the whole `Component` with a stand-alone `File` placed directly in the `Feature`, `<File Id="GlyphiconsTtf" Directory="INSTALLFOLDER" Subdirectory="wwwroot\fonts" Source="$(var.PublishFolder)\wwwroot\fonts\glyphicons-halflings-regular.ttf" DefaultLanguage="0"/>`, and rebuild. WiX creates a component for a stand-alone file automatically, and it accepts `Subdirectory` on `File` only when the `File` is not inside a `Component`.

Rebuild the 0.0.2 bundle, keeping the Milestone 5 artifacts for reference:

    $Evidence = Join-Path $env:USERPROFILE 'VixenEvidence\vix-4061'
    if (Test-Path "$Evidence\v7") { Remove-Item -Recurse -Force "$Evidence\v7-m5" -ErrorAction SilentlyContinue; Rename-Item "$Evidence\v7" 'v7-m5' }
    New-Item -ItemType Directory -Force -Path "$Evidence\v7" | Out-Null
    Remove-Item -Recurse -Force Release\Setup -ErrorAction SilentlyContinue
    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -p:App_Version=0.0.2 -p:Assembly_Version=0.0.2.0 -v:m -fl "-flp:logfile=$Evidence\v7\build.log"
    Copy-Item Release\Setup\Test\Vixen-Test-0.0.2-Setup-64bit.exe "$Evidence\v7\"
    Get-ChildItem Release\Setup\Test -Recurse -Filter *.msi | Copy-Item -Destination "$Evidence\v7\"
    Select-String -Path "$Evidence\v7\build.log" -Pattern 'error WIX|warning WIX'

Expect `Build succeeded.` and no `ICE60` line. A parallel-build `CS2001` failure in `CustomPropEditor` is a known unrelated race (see Surprises & Discoveries for Milestone 3); rerun the same command. If a warning named `DefaultLanguageUsedForVersionedFile` appears for `GlyphiconsTtf`, note its number (`WIXnnnn`) and suppress only that number in `src/Vixen.Installer/Vixen.Installer.wixproj`. Add it to the first `PropertyGroup` as `<SuppressSpecificWarnings>nnnn</SuppressSpecificWarnings>`, using the number without the `WIX` prefix, with an XML comment above it that says the warning reports the intended neutral language of the Glyphicons font (VIX-4061). Then rebuild. If ICE60 still names the font with language `0`, use the Decision Log fallback: remove the explicit `Component`, the font `Exclude` and its comment, and any `SuppressSpecificWarnings`, so that the `Files` element has no children; add `<SuppressIces>ICE60</SuppressIces>` with a comment naming the file and the reason; rebuild; and record the fallback in the Decision Log. Any other new WiX warning must be recorded in Surprises & Discoveries and explained before continuing.

Prove the MSI content directly from its `File` table, using the Windows Installer COM object (no extra tools needed):

    $msi = Get-ChildItem "$Evidence\v7" -Filter *.msi | Select-Object -First 1
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $db = $installer.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $installer, @($msi.FullName, 0))
    $view = $db.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $db, @('SELECT `File`.`FileName`, `File`.`Version`, `File`.`Language`, `Component`.`Directory_` FROM `File`, `Component` WHERE `File`.`Component_` = `Component`.`Component`'))
    [void]$view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null)
    $msiFiles = while ($r = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)) {
        $c = foreach ($i in 1..4) { $r.GetType().InvokeMember('StringData', 'GetProperty', $null, $r, [int]$i) }
        [pscustomobject]@{ FileName = ($c[0] -split '\|')[-1]; Version = $c[1]; Language = $c[2]; Directory = $c[3] }
    }
    $staged = Get-ChildItem Release\Output -Recurse -File
    "MSI files: $(@($msiFiles).Count)  .pdb in MSI: $(@($msiFiles | Where-Object FileName -like '*.pdb').Count)  Release\Output files: $(@($staged).Count)  .pdb in Release\Output: $(@($staged | Where-Object Extension -eq '.pdb').Count)"
    $msiFiles | Where-Object { $_.Version -and -not $_.Language } | Format-Table -AutoSize
    $msiFiles | Where-Object FileName -like 'glyphicons*' | Format-Table -AutoSize

Expect the MSI file count to equal the `Release\Output` file count, and the two `.pdb` counts to be equal (662 files and 158 `.pdb` when this plan was written). Also expect no rows from the versioned-without-language query, and five `glyphicons-halflings-regular.*` rows that all share one `Directory` value. The `.ttf` row must show `Version 1.9.0.0` and `Language 0`. Before the change, the same script on the Milestone 5 MSI printed `MSI files: 662  .pdb in MSI: 158`, and the `.ttf` row had an empty language. So the file set is unchanged, and only the font's language differs.

Then redo the Milestone 5 extraction and comparison for the rebuilt bundle: `wix burn extract` into `$Evidence\v7\extract` and `$Evidence\v7\ba`, run the administrative MSI extraction from `extract\WixAttachedContainer` (see the Milestone 2 discovery about `cab1.cab`), create `$Evidence\v7\msi-files.csv`, run the PE architecture check, and run the manifest acceptance checks. The prerequisite authoring has not changed, so the three external payloads, the upgrade code, and the WiX helper set must be the same as in the Milestone 5 report; say so in the report rather than re-running `Build/Verify-InstallerPrerequisites.ps1`. Run the Milestone 5 `Compare-Object` against `v5\msi-files.csv`. Expect only the expected pair of MSI file names, and no application path that exists in only one of the two (the `.pdb` files are in both). The hash differences among the remaining files must be the same version-stamp and rebuild classes recorded in Milestone 5.

Update `docs/plans/installer/vix-4061-installer-evidence.md` so it describes the rebuilt bundle. Change the Summary, Build inputs (the new commit), Bundle and MSI identity (new sizes and SHA-256 values, and the new size change against v5), the `cab1.cab` size in the Burn manifest excerpt, and the Extracted payload comparison. In the Summary, replace "which contradicts the plan's expectation" with a statement that the `.pdb` files are shipped on purpose. Replace the "Finding (pre-existing ...)" paragraph with a short section titled "Pre-existing installer items resolved". It explains, in plain words, why the `.pdb` exclude never worked, that the symbols are kept on purpose for file and line numbers in stack traces and the exclude was deleted, that embedded PDBs are left to a separate issue, why ICE60 fired, the fix (or the fallback taken), and the `File` table proof above. Also change "Left for Milestone 6." to "Left for Milestone 7." and "attached to VIX-4061 in Milestone 8" to "attached to VIX-4061 in Milestone 9". Rebuild the evidence archive from the refreshed folders with `Compress-Archive -Force` and the path list from Milestone 5.

Run Rider `get_file_problems` on `src/Vixen.Installer/VixenReleasePackage.wxs` (and on `Vixen.Installer.wixproj` if it changed), and resolve problems in the changed lines only; record it if Rider cannot inspect the file. Check line endings with `git diff --check`.

Validation and Acceptance: `VixenReleasePackage.wxs` contains no `.pdb` exclude (`git grep -n "pdb" -- src/Vixen.Installer` matches only the explanatory comment). The Deploy build log has no `ICE60` and no unexplained WiX warning. The MSI `File` table still has every file of `Release\Output`, the `.pdb` files included, and gives `glyphicons-halflings-regular.ttf` language `0` in the same directory as its siblings. The payload comparison against v5 shows the same file set, with only the known version-stamp and rebuild differences. The evidence report and Surprises & Discoveries record the outcome, including any fallback. Milestone 7, scenario A, confirms on a real install that the `.pdb` files and the font are present.

Commit via the `commit-msg` skill, for example subject `VIX-4061 Remove non-working .pdb exclude and fix ICE60 in the MSI`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 7 — Clean-environment installer tests in Windows Sandbox

Target Model Tier: Mid-Reasoning

Scope: exercise the WiX v7 bundle in clean Windows instances and record results. A human must run the sandbox and the installer UI; the agent prepares the exact steps, then records what the user reports. Do not claim a result the user did not report. This milestone changes only the evidence report and this plan.

Prerequisites: `Release\Setup\Test\Vixen-Test-0.0.2-Setup-64bit.exe` from the Milestone 6 rebuild is present. The Milestone 4 build of 0.0.2 predates the Milestone 6 authoring change, so do not test with it. For scenario E, copy the baseline into the mapped folder: `Copy-Item "$Evidence\v5\Vixen-Test-0.0.1-Setup-64bit.exe" Release\Setup\Test\`. Run each scenario in a fresh sandbox started from the repository root, and close the sandbox afterwards. In every scenario, run the setup with a log, for example `C:\Dev\Vixen\Release\Setup\Test\Vixen-Test-0.0.2-Setup-64bit.exe /log C:\Dev\Vixen\Release\Setup\Test\logs\scenario-A.log`. The `Release` folder is mapped read-write, so logs land on the host; create `Release\Setup\Test\logs` first. If the folder is read-only, as `Release\Setup` is in the template, write logs to `C:\Dev\Vixen\Release\sandbox-logs\` instead, which is mapped read-write.

Scenario A, missing runtimes (`.\sandbox\start-sandbox.ps1 -NoPrerequisites`): run the v7 setup and accept the license. Expect the progress page to show the Visual C++, .NET Desktop, and ASP.NET Core packages being acquired and installed, then Vixen. In the log, expect `Detected package: VCRedist_x64, state: Absent` and later `Applied execute package: VCRedist_x64, result: 0x0`. Vixen installs to `C:\Program Files\Vixen Lights\Vixen Test`, and the Start-menu and desktop shortcuts launch it. Confirm the Milestone 6 change on the real install: `@(Get-ChildItem 'C:\Program Files\Vixen Lights\Vixen Test' -Recurse -Filter *.pdb).Count` returns the `.pdb` count of `Release\Output` (158 when this plan was written), because the symbols are shipped on purpose, and `Test-Path 'C:\Program Files\Vixen Lights\Vixen Test\wwwroot\fonts\glyphicons-halflings-regular.ttf'` returns `True`. Also record whether the Install button shows a UAC shield (wixtoolset/issues#9321, cosmetic).

Scenario B, launch and native components (continue in scenario A's sandbox): in Vixen, open the Timed Sequence Editor, add and render a Liquid effect (this loads `LiquidLiquidFunWrapper.dll` and Box2D through the Visual C++ runtime), and run a QM-based audio analysis such as beat/bar detection on an audio file (this loads `QMLibrary.dll`). Expect no `BadImageFormatException`, no "could not load file or assembly" error, and no missing `VCRUNTIME140*.dll` or `MSVCP140*.dll` error. While this sandbox is open, also record the installed Visual C++ product's registry entry, to confirm the upgrade code the search uses: `Get-ChildItem HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall, HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall | Get-ItemProperty | Where-Object DisplayName -like '*Visual C++*' | Select-Object DisplayName, DisplayVersion, PSChildName`. Then confirm in the Burn log of a second run of the same setup (choose Repair, or run again) that `VC_VER_x64` was set to a version of at least 14.52.37029 (`Setting version variable 'VC_VER_x64' to value '14.52.37029...'`). If the variable is empty, the `36F68A90-...` upgrade code does not match the 14.52 runtime MSI. In that case, stop and record it, because detection would never succeed and the runtime would be reinstalled on every run.

Scenario C, compatible newer runtimes already present (`.\sandbox\start-sandbox.ps1 -NoPrerequisites`): before running Vixen's setup, install newer or equal runtimes manually from an elevated PowerShell in the sandbox: the latest .NET 10 Desktop runtime (`https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe`, run with `/install /quiet /norestart`), the latest ASP.NET Core 10 runtime (`https://aka.ms/dotnet/10.0/aspnetcore-runtime-win-x64.exe`), and Visual C++ 14.52.37029 or newer (`https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe`). Record the versions installed. Then run the v7 setup. Expect all three prerequisites to be detected as `Present` in the log and not acquired (no download lines for them), and only Vixen to install. The `aka.ms/dotnet/10.0` links serve the latest 10.0 patch, which must be 10.0.16 or newer to satisfy the raised detection minimum. If Microsoft has shipped a newer patch since 2026-12-19, this scenario also proves that a newer compatible runtime is accepted.

Scenario D, unavailable prerequisite downloads (`.\sandbox\start-sandbox.ps1 -NoNetwork`): run the v7 setup. Expect it to fail during acquisition of the first missing prerequisite with an error page whose message names a download or network failure (record the exact wording and error code from the log, for example `0x80072ee7`). Then verify that no partial Vixen installation exists: `Test-Path 'C:\Program Files\Vixen Lights\Vixen Test'` returns `False`, "Installed apps" (`appwiz.cpl`) shows no "Vixen Test" entry, and `Get-ChildItem HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall | Get-ItemProperty | Where-Object DisplayName -like 'Vixen*'` returns nothing. If the message is not actionable (for example a bare hexadecimal code with no hint about the network), record it as a finding for the user to decide on. Do not change the theme strings in this milestone.

Scenario E, upgrade over a WiX v5-built installation (`.\sandbox\start-sandbox.ps1 -NoPrerequisites`, so the v5 baseline installs its own older runtimes): run `Vixen-Test-0.0.1-Setup-64bit.exe` (the v5 baseline). Expect it to install Visual C++ 14.50.35719 (embedded), .NET Desktop and ASP.NET Core 10.0.3, and Vixen 0.0.1. Launch Vixen once and close it. Then run `Vixen-Test-0.0.2-Setup-64bit.exe`. Expect the v7 setup to recognize the existing installation (the log shows a related bundle detected with `operation: MajorUpgrade` or `Upgrade`). Because the detection minimums were raised, expect it to download and install Visual C++ 14.52.37029 and the 10.0.16 .NET runtimes (the log shows them `Absent` relative to the new minimums), and then to finish. Afterwards, expect "Installed apps" to show exactly one "Vixen Test" entry at version 0.0.2, the files under `C:\Program Files\Vixen Lights\Vixen Test` to carry the 0.0.2 versions (`(Get-Item 'C:\Program Files\Vixen Lights\Vixen Test\Vixen.Application.exe').VersionInfo.FileVersion` returns `0.0.2.0`), the shortcuts to still work, and Vixen to launch.
Scenario F, uninstall (continue in scenario E's sandbox, or use scenario A's): uninstall "Vixen Test" from Settings → Apps. Expect the install folder, the Start-menu folder entry, and the desktop shortcut to be removed, and the `HKCU\Software\Vixen Lights\Vixen Test` values to be gone. The Microsoft runtimes remain installed, which is expected because they are permanent packages.

Record each scenario's outcome, the user who ran it, the date, and the log file names in the evidence report's Installer test results section, and add the logs to `$Evidence\vix-4061-evidence.zip` (`Compress-Archive -Update`). Update Progress and Outcomes & Retrospective.

Validation and Acceptance: scenarios A through F pass as described, or every deviation is recorded with the user's decision.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 8 — CI validation on the pull request and rebase into the VIX-4059 branch

Target Model Tier: Mid-Reasoning

Scope: show that CI builds the WiX v7 installer and confirm the CI toolset does not outrun the Visual C++ pin. By the user's decision (recorded in the Decision Log), CI is validated on the pull request, not on a fork run. A fork run of `release_build.yml` would try to update Jira and trigger a web rebuild, which are not wanted. The CI build runs the same build command used locally. It has no signing step, and the sandbox and `Build/Verify-InstallerPrerequisites.ps1` are local development tools that CI does not use. Pushing, merging and rebasing are the user's actions. The user will rebase into the VIX-4059 branch after this work is merged to master and will resolve any conflicts. The agent does not push, merge or rebase unless the user explicitly asks. This branch is part of the private discovery work and must not be pushed to public remotes without the user's direction.

CI: when the pull request build runs, check three things and record them in the evidence report. First, the build job succeeds on a clean runner, which restores WiX 7.0.1 and accepts the `wix7` EULA from `src/Directory.Build.props`, and its log contains no `error WIX` and no `WIX7015`. Second, the installer bundle is about 49.8 MB. A much larger bundle would mean the VC++ redistributable is embedded again. Third, find the CI toolset in the job log by searching for `VC\Tools\MSVC\` and reading the version folder. If it is newer than 14.52.37029, the pin must be raised (repeat the Milestone 4 pin steps with the newer version) before release. Do not create a GitHub release from a branch run.

Rebase: done by the user after the merge to master. Tell the VIX-4059 owner that `docs/licensing/audit.md` ("Planned x64-only installer for SignPath review") still records the superseded 14.50.35719 pin, and that it should cite `docs/plans/installer/vix-4061-installer-evidence.md` for the delivered 14.52.37029 values. That edit belongs to VIX-4059, not to this issue.

Validation and Acceptance: the pull request build succeeds with the WiX v7 installer, the bundle size is as expected, and the CI toolset is not newer than the pin (or the pin was raised).

STOP HERE for manual review and commit execution before proceeding.

### Milestone 9 — Final JIRA alignment, validation comment, and evidence handoff

Target Model Tier: Low-Reasoning / Fast

Scope: make VIX-4061 reflect what was delivered, attach the raw evidence, and link it from VIX-4059. This milestone changes no repository files. Do not transition either issue's status.

If any decision changed during Milestones 2–8 (for example a re-pinned Visual C++ version, a theme port, or the EULA fallback into the `.wixproj` files), update the matching lines of the Milestone 1 description with `mcp__atlassian__editJiraIssue` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4061"`, `contentFormat: "markdown"`). Do not add the Milestone 6 items (the `.pdb` exclude, ICE60) to the description's scope. By the user's decision they are reported only in the comment below.

Ask the user to attach `$Evidence\vix-4061-evidence.zip` to VIX-4061 in the Jira web UI, because the MCP connector may not support attachments. If an attachment operation is available through `mcp__atlassian__discover`, it may be used instead.

Add one comment to VIX-4061 with `mcp__atlassian__addOrEditJiraIssueComment` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4061"`, `contentFormat: "markdown"`), filling the angle-bracket placeholders from the evidence report:

    ## Validation results

    **Toolset:** WiX 7.0.1 (SDK, Bal, Netfx, Util). EULA `wix7` accepted in `src/Directory.Build.props`. Heat package version removed.

    **Builds:** local Deploy x64 <result>; CI release_build <run URL> <result>. No WiX errors. WiX warnings: <none, or each one with its reason and whether it is suppressed>.

    **Pre-existing installer items (found during this work, resolved here although outside the original scope):**
    * The `<Exclude Files="**\*.pdb"/>` in `VixenReleasePackage.wxs` never worked: the WiX v5 and v7 MSIs both contain all 158 `.pdb` files. Cause: WiX resolves an `Exclude` pattern to absolute paths, and the relative `**\*.pdb` resolved against the `.wxs` source folder, so it matched nothing. The symbols are wanted, because they give file and line numbers in user stack traces, and every release has shipped them. So the misleading exclude was deleted, and the MSI content is unchanged (<n> files, including <n> `.pdb`). Moving to embedded PDBs, which would lower the file count, is left for a separate issue.
    * `WIX1076` ICE60 on `fls7AkblNa.K.W_QNFU88aHRlEku.U`: the file is `wwwroot\fonts\glyphicons-halflings-regular.ttf` (the WebServer module's Bootstrap web font). Windows Installer reads a version from a TrueType font but no language, and ICE60 requires a language on every versioned file that is not a system font. <Resolution taken: authored explicitly with `DefaultLanguage="0"` (language neutral), so the warning is gone [and the resulting `WIXnnnn` DefaultLanguageUsedForVersionedFile warning is suppressed for that reason] — OR — ICE60 suppressed in `Vixen.Installer.wixproj` because <reason>.> No runtime effect either way. The file is still installed and served.

    **Prerequisites:** `Build/Verify-InstallerPrerequisites.ps1` <date>: VC++ 14.52.37029 <PASS>, .NET Desktop 10.0.16 <PASS>, ASP.NET Core 10.0.16 <PASS> (size, SHA-512, Microsoft signature). MSVC toolset local <version>, CI <version>.

    **Bundle:** v5 <size> bytes -> v7 <size> bytes. Three external Microsoft payloads, MSI is the only embedded package, no embedded VC++, no x86 Vixen packages. WiX helper binaries: <list with architecture>.

    **Payload comparison:** <n> files in both MSIs (`.pdb` included), <0> added, <0> removed, <n> differing by version stamp only.

    **Installer tests (Windows Sandbox):** A missing runtimes <result>; B Liquid/QM launch <result>; C newer runtimes skipped <result>; D offline: <message>, no partial install <result>; E upgrade over v5 <result>; F uninstall <result>.

    **Evidence:** `docs/plans/installer/vix-4061-installer-evidence.md` (rebased into VIX-4059); raw artifacts attached as `vix-4061-evidence.zip`.

    **Known, out of scope:** `Vixen.Installer.wixproj` `Staging` vs `Development` naming (DevBuild MSI name only).

Then add a short comment to VIX-4059 with the same tool (`issueIdOrKey: "VIX-4059"`):

    Installer evidence for the SignPath review is complete in VIX-4061: see `docs/plans/installer/vix-4061-installer-evidence.md` (now in this branch) and the `vix-4061-evidence.zip` attachment on VIX-4061. The delivered Visual C++ pin is 14.52.37029 (supersedes the 14.50.35719 values in `docs/licensing/audit.md`).

Read both issues back with `getJiraIssue` and `listJiraIssueComments` to confirm.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Run all commands from the repository root (`C:\Dev\Vixen`, or the worktree being used) in a Developer PowerShell for VS with PowerShell 7, so `msbuild`, `dotnet`, `curl.exe`, and (after Milestone 2) `wix` are on `PATH`. Define `$Evidence = Join-Path $env:USERPROFILE 'VixenEvidence\vix-4061'` in each new shell. The exact commands for each step are in the milestones above. Update this section with any command that has to change during implementation.

To fingerprint a candidate Visual C++ pin (used in Milestone 4, and again whenever the pin changes):

    $u = 'https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe'
    $d = Join-Path $env:TEMP 'vcredist-pin'; New-Item -ItemType Directory -Force $d | Out-Null
    curl.exe -sL -o "$d\VC_redist.x64.exe" $u
    $f = Get-Item "$d\VC_redist.x64.exe"
    $f.VersionInfo.FileVersion; $f.Length
    (Get-FileHash $f -Algorithm SHA512).Hash.ToLower()
    $s = Get-AuthenticodeSignature $f; $s.Status; $s.SignerCertificate.Subject

Expected for the pin in this plan:

    14.52.37029.0
    18863624
    e38e75ccd3c4c38713afb452fa70f56a78006cdac14c9404836fa43fb02e5cec8b0fe20f7f492c20c5a7f4bf7cc6007c69a711d11e9869da41763b8e224fa399
    Valid
    CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US

## Validation and Acceptance

The change is accepted when all of the following hold. A clean `Deploy|x64` build with WiX 7.0.1 succeeds locally and in CI with no WiX errors, and with the EULA accepted only through `src/Directory.Build.props`. `Build/Verify-InstallerPrerequisites.ps1` reports PASS for all three Microsoft prerequisites (Visual C++ 14.52.37029, .NET Desktop and ASP.NET Core 10.0.16) under both PowerShell 7 and Windows PowerShell 5.1, and fails when a hash is corrupted. `Installer/Redist` is gone. No prerequisite URL exists outside `src/Vixen.DeployBundle`, and a default-mode sandbox installs exactly those three runtimes through the script. The extracted bundle has exactly three external Microsoft payloads, embeds only the Vixen MSI plus WiX's own bootstrapper files, and contains no Visual C++ redistributable and no x86 Vixen package. Every x86 binary in it is a documented WiX helper. The extracted MSI has the same file set as the WiX v5 baseline, `.pdb` files included, and every hash difference is explained. The MSI authoring has no `.pdb` exclude that implies otherwise, and the Deploy build prints no ICE60 warning and no WiX warning without a recorded reason. In Windows Sandbox, scenarios A through F pass: install with missing runtimes, Liquid and QM load, compatible newer runtimes are skipped, an offline install fails with a clear message and leaves no Vixen files or "Installed apps" entry, the upgrade over a v5 installation leaves one entry at the new version, and uninstall is clean. The evidence report holds all of the above, the raw artifacts are attached to VIX-4061, and the work is in the VIX-4059 branch. There are no unit tests to add; see the Decision Log.

## Idempotence and Recovery

Every repository edit is a small, git-tracked change, so `git diff` shows it exactly and `git restore <file>` undoes it. `Installer/Redist/VC_redist.x64.exe` is removed with `git rm` and can be restored from history with `git restore --source=master -- Installer/Redist/VC_redist.x64.exe` if the external download has to be abandoned. In that case also restore `VCRedistPackage.wxs` and the sandbox files from `master`. Build outputs (`Release\`, `Debug\`, `obj\`) are git-ignored and safe to delete. The evidence folder `$Evidence` lives outside the repository. Re-running any milestone's build or extraction overwrites its own subfolder (`v5`, `m3`, `v7`) and is safe; delete the subfolder first for a clean result. Windows Sandbox discards all state when closed, so any scenario can be repeated from a fresh start. The prerequisite verification script only downloads into a temporary folder and never modifies the repository. If the WiX v7 upgrade has to be rolled back, revert the Milestone 3, 4, and 6 commits. The Milestone 6 change is a single edit to `src/Vixen.Installer/VixenReleasePackage.wxs` (and possibly `Vixen.Installer.wixproj`), and `git revert` of that commit alone restores the old harvest behavior. Nothing in this plan changes upgrade codes or component GUIDs, so installations made by either version remain upgradeable.

## Artifacts and Notes

Pre-change survey and fingerprints (2026-12-19):

    master at 0beac6231; VIX-4063 merged; VIX-4059 branch 787a21334 (worktree C:\Dev\Vixen-wt2), no installer-file overlap
    WixToolset.Sdk 5.0.0 (both .wixproj); Bal/Netfx/Util 5.0.2; WixToolset.Heat 5.0.0 declared, unused
    nuget.org latest: WixToolset.Sdk / Bal / Netfx / Util 7.0.1
    MSVC toolset (local): 14.52.37025 (Microsoft.VCToolsVersion.default.txt)

    Embedded Installer/Redist/VC_redist.x64.exe (to be deleted):
      FileVersion 14.50.35719.0, 18,558,944 bytes, valid Microsoft Corporation signature
      SHA-512 b618f601a1989a696c8efa0208efd977a3bfe9a8df8ace8fae9eef20262240e7eefcb67ce466fe166bdc606d80d594d2de80b3b4e530749aab8e99f5cecd86d4
      Byte-identical to https://aka.ms/vs/18/release/14.50.35719/VC_redist.x64.exe
        -> download.visualstudio.microsoft.com/download/pr/6f02464a-5e9b-486d-a506-c99a17db9a83/8995548D.../VC_redist.x64.exe

    New pin https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe:
      -> https://download.visualstudio.microsoft.com/download/pr/b017f968-2c4c-48cf-a327-865f04052b2b/9C02C9ED120F671B900E6B9471D890E3B2414117A7E53F4AE2E855466FA2B7C9/VC_redist.x64.exe
      FileVersion 14.52.37029.0, 18,863,624 bytes, valid Microsoft Corporation signature
      SHA-512 e38e75ccd3c4c38713afb452fa70f56a78006cdac14c9404836fa43fb02e5cec8b0fe20f7f492c20c5a7f4bf7cc6007c69a711d11e9869da41763b8e224fa399
      SHA-256 9c02c9ed120f671b900e6b9471d890e3b2414117a7e53f4ae2e855466fa2b7c9

    "Latest" alias https://aka.ms/vc14/vc_redist.x64.exe on 2026-12-19:
      FileVersion 14.52.37025.0, 18,863,152 bytes (not used; shows the alias lags and changes)

    .NET 10 release metadata (builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json), 2026-12-19:
      latest-release 10.0.16 (2026-12-08); 10.0.6 through 10.0.16 all security=true; bundle currently pins 10.0.3
    windowsdesktop-runtime-10.0.16-win-x64.exe (downloaded and verified 2026-12-19):
      https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe
      ProductVersion 10.0.16.50000, 60,025,416 bytes, Valid, CN=.NET, O=Microsoft Corporation
      SHA-512 1e4789b5cae57483bf4f2f1e8fe7580e0fec466fb440eefd39230765b2eed77f32bcbe661ca3bc68450446ffb082798c3e628a0388f53096a738a464bf13d58d
    aspnetcore-runtime-10.0.16-win-x64.exe (downloaded and verified 2026-12-19):
      https://builds.dotnet.microsoft.com/dotnet/aspnetcore/Runtime/10.0.16/aspnetcore-runtime-10.0.16-win-x64.exe
      ProductVersion 10.0.16.36719, 11,315,560 bytes, Valid, CN=.NET, O=Microsoft Corporation
      SHA-512 168a5b85912e6c62ab53bffe8b8e286205afca5b9c03a82e53c2e0395fa47c45b8892fea3a9cee1f4677b47751acde2ccacecd85fd977715c7352b430ab7e764
    Both SHA-512 values match the release metadata.

## Interfaces and Dependencies

There are no C# API changes. At the end of the plan, the build surface is as follows. `src/Vixen.Installer/Vixen.Installer.wixproj` and `src/Vixen.DeployBundle/Vixen.DeployBundle.wixproj` use `WixToolset.Sdk/7.0.1`. `Directory.Packages.props` pins `WixToolset.Bal.wixext`, `WixToolset.Netfx.wixext`, and `WixToolset.Util.wixext` at `7.0.1` and no longer lists `WixToolset.Heat`. `src/Directory.Build.props` sets `AcceptEula` to `wix7` for `.wixproj` projects only. The bundle chain is unchanged (`VCRedistPackage`, `NetCorePackage`, `ASPNetCorePackage`, `VixenPackage`). `VCRedistPackage` holds one `ExePackage` with `Id="VCRedist_x64"`, an external `ExePackagePayload` (pinned URL, `Size`, SHA-512 `Hash`), the detection minimum `v14.52.37029.0`, and exit codes 0/1638 success, 3010 scheduleReboot, 1641 forceReboot. `NetCorePackage` and `ASPNetCorePackage` pin 10.0.16 with detection minimums `v10.0.16`, and `ASPNetCorePackage` searches `MajorVersion="10"`. All `UpgradeCode` and component GUID values are unchanged. `Installer/Redist/` no longer exists. In `src/Vixen.Installer/VixenReleasePackage.wxs`, the `Files` harvest has no `.pdb` exclude (the symbols are shipped on purpose) and excludes only the Glyphicons `.ttf`. The `.ttf` is authored as `File Id="GlyphiconsTtf"` with `DefaultLanguage="0"` in `Component Id="GlyphiconsTtfComponent"` under `INSTALLFOLDER\wwwroot\fonts`, unless Milestone 6 recorded the `SuppressIces` fallback instead.

`Build/Verify-InstallerPrerequisites.ps1` takes optional `-BundleSourceDir` (default `src/Vixen.DeployBundle`, relative to the script), `-DownloadDir` (default a temporary folder), and the `-Install` switch. It walks the bundle `Chain`, writes a table with columns `Group, Name, Version, Size, SizeOk, HashOk, Signature, Signer, ExitCode, Result`, and exits 0 when every row is `PASS`, or 1 otherwise. It runs under Windows PowerShell 5.1 and PowerShell 7. `sandbox/start-sandbox.ps1` accepts `-NoPrerequisites` and `-NoNetwork`. In default mode, the sandbox installs prerequisites only through that script, reading `src/Vixen.DeployBundle` from a read-only mapped folder.

Toolchain assumptions: Visual Studio 2026 or Build Tools with the v145 C++ toolset (local 14.52.37025), full MSBuild, the .NET SDK per `global.json` (10.0.103, roll forward to the latest feature band), PowerShell 7, Windows Sandbox enabled, and the `wix` .NET global tool 7.0.1 for extraction. The WiX SDK and extensions are restored from nuget.org by the normal `-t:restore`; no WiX installation on the machine is needed to build.

---

Revision note (2026-12-19): Initial plan authored from the VIX-4061 description, the related VIX-4059 audit plan and VIX-4063 plan, a repository survey, and verified external facts (WiX v7 EULA and versions, the Visual C++ pinned download, the local MSVC toolset). The user resolved the blocking questions: accept the `wix7` EULA centrally in `src/Directory.Build.props`; pin Visual C++ 14.52.37029 (changed from an initial 14.50.35719 choice after the 14.52 toolset finding); fix ASP.NET Core detection; leave the `Staging` naming alone; keep the evidence as a repository report plus Jira attachments.

Revision note (2026-12-19): At the user's request, the sandbox now installs its prerequisites from the bundle's own `.wxs` declarations. `Build/Verify-InstallerPrerequisites.ps1` gained `-Install`, walks the bundle `Chain`, stays Windows PowerShell 5.1-compatible, and is mapped into the sandbox together with `src/Vixen.DeployBundle`. `startup.bat` no longer carries any URLs, so `Installer/Redist` can be removed with no remaining consumer. The user asked whether the .NET packages need updating. They do: the pins were 10.0.3 while 10.0.16 is current, with eleven security releases in between, so Milestone 4 now updates both to 10.0.16 (verified URLs, sizes, SHA-512 values, and signatures) and raises their detection minimums. Corrected the script's signer check to match `O=Microsoft Corporation`, because the .NET installers are signed `CN=.NET`. The Milestone 1 Jira text, scenarios C and E, the Milestone 8 comment, Interfaces, Validation, and Artifacts and Notes were updated to match.

Revision note (2026-12-20): After Milestone 5, the user asked for two pre-existing installer defects to be resolved in this issue without changing the original scope: the `.pdb` files that the MSI ships despite its exclude, and the `WIX1076` ICE60 warning that every build prints. Research found the causes. WiX resolves `Exclude` patterns to absolute paths, so the relative `**\*.pdb` resolved against the `.wxs` folder and matched nothing. ICE60 is caused by the WebServer module's `glyphicons-halflings-regular.ttf`, which has a TrueType version but no language. Added Milestone 6, which fixes the exclude, authors the font with a neutral language (with a recorded fallback), rebuilds the 0.0.2 bundle, and refreshes the evidence report. The former Milestones 6 to 8 are renumbered 7 to 9, and every cross-reference was updated. Added `.pdb` checks to sandbox scenarios A and E, and a "pre-existing installer defects" entry to the Milestone 9 Jira comment (not to the description). Also updated Surprises & Discoveries, the Decision Log, Context and Orientation, Validation, Interfaces, and Idempotence to match.

Revision note (2026-12-20, later): The user reversed the `.pdb` part of Milestone 6. The symbols give user stack traces their file and line numbers, and every release has shipped them, so excluding them would be a regression. Milestone 6 now deletes the non-working `<Exclude Files="**\*.pdb"/>` so the authoring no longer implies that symbols are excluded, and keeps the MSI file set unchanged. Embedded PDBs are deferred to a separate issue. Updated the Decision Log (the repaired-exclude decision is superseded), Milestone 6's wxs content and expected counts (MSI file count equal to all of `Release\Output`, `.pdb` included), scenario A (expects the `.pdb` files to be present), scenario E (no `.pdb` check), the Milestone 9 Jira comment, Context, Validation, and Interfaces. The ICE60 resolution is unchanged.
