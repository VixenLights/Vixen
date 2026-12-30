# Rename the WPF property grid DLLs so upgrades keep them (VIX-4082)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root. It was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md` and revised with `.agents/skills/revise-active-plan/SKILL.md`.

## Purpose / Big Picture

After upgrading an existing Vixen installation to DevBuild-1573 or later, opening the Custom Prop Editor crashes with "Could not load file or assembly 'System.Windows.Controls.WpfPropertyGrid'". The upgrade deletes two DLLs and does not install the new copies, because the new copies have a lower version than the old ones.

This change gives both DLLs new names, so Windows Installer has no older file to compare them with:

- `System.Windows.Controls.WpfPropertyGrid.dll` becomes `WpfPropertyGrid.dll`.
- `System.Windows.Controls.WpfPropertyGrid.Themes.dll` becomes `WpfPropertyGrid.Themes.dll`.

Afterwards an upgrade from any earlier build installs both DLLs, the Custom Prop Editor opens, and the DLLs carry the same version as the rest of Vixen. No production release contains the defect yet, but without a fix every 3.13 user who upgrades to the next release would hit it.

To see it working, install DevBuild-1572 in a sandbox, upgrade it to a build with this change, and open the Custom Prop Editor.

## Progress

- [x] (2026-12-30) Analyzed VIX-4082, found the root cause, and confirmed it from the Windows Installer log and the installed files on the reporter's machine.
- [x] (2026-12-30) Agreed with the user to rename the assemblies instead of pinning their version. Prototyped the rename and the unit tests in a scratch copy outside the repository.
- [x] (2026-12-30) Milestone 1: Synced the JIRA issue description (VIX-4082).
- [x] (2026-12-30) Milestone 2: Added the failing assembly tests. Result: 8 tests, 7 failed with "Could not load file or assembly 'WpfPropertyGrid'" as expected, 1 passed (KaxamlTheme_LoadsItsResources). Build needed one retry after a stale DiscreteColorPicker intermediate file (CS2001); the retry passed.
- [x] (2026-12-30) Milestone 3: Renamed the assemblies to WpfPropertyGrid and WpfPropertyGrid.Themes, and changed 10 resource paths and the Kaxaml.cs path. Results: old-path grep prints nothing; WpfPropertyGridAssemblyTests 8 of 8 passed; full suite 1375 of 1375 passed. User reported that the Custom Prop Editor and the Singing Faces Lyric Browser work as expected. The user also tested property grid edits in the Custom Prop Editor, and they worked as expected. The Lyric Browser never materializes a property grid, so checklist item 7's vendor-details step has no grid to check. Checklist items 2 to 6 are covered by the Custom Prop Editor report; item 7 is covered only as far as the browser opening.
- [ ] Milestone 4: Build and inspect the test installers.
- [ ] Milestone 5: Validate upgrades in the sandbox.
- [ ] Milestone 6: Final JIRA alignment and validation comment.

## Surprises & Discoveries

- Observation: The merged property descriptor code is not at fault. The same commit (45fe2f211, VIX-4065, first shipped in DevBuild-1573) also deleted the hand-written `Properties/AssemblyInfo.cs` files that pinned both DLLs to version 2010.11.10. The DLLs now take the Vixen build version, which is lower.

- Observation: Windows Installer skipped both new DLLs because the installed copies had a higher version, then removed the installed copies.
  Evidence, from the log of the 0.0.1569 to 0.0.1584 upgrade on 2026-12-30:

        Action start 12:17:07: CostFinalize.
        Disallowing installation of component: {589FA5B9-21D7-5A63-9601-3BDAFC7F5026} since the same component with higher versioned keyfile exists
        Disallowing installation of component: {75F8E1C3-922A-5633-A3D0-099C63178377} since the same component with higher versioned keyfile exists
        Doing action: RemoveExistingProducts
        Executing op: FileRemove(,FileName=System.Windows.Controls.WpfPropertyGrid.dll,,ComponentId={75F8E1C3-922A-5633-A3D0-099C63178377})
        Executing op: FileRemove(,FileName=System.Windows.Controls.WpfPropertyGrid.Themes.dll,,ComponentId={589FA5B9-21D7-5A63-9601-3BDAFC7F5026})

  The installed 0.0.1584 folder has the matching `.pdb` and `.deps.json` files and neither DLL.

- Observation: These are the only two files at risk today. Comparing every `.dll` and `.exe` in installed production 3.13.4 with the current Release output found no other file whose version went down.

- Observation: The rename works, and a missed resource path reproduces the reported error. In the scratch copy, all 8 tests from Milestone 2 passed with the rename, and 7 of 8 failed without it. With the rename in place but two old resource paths put back, the project still compiled, and the tests failed with the same exception as the bug report:

        System.IO.FileNotFoundException : Could not load file or assembly 'System.Windows.Controls.WpfPropertyGrid, Culture=neutral, PublicKeyToken=null'.

  The scratch copy did not run the application or an installer. Milestones 3 to 5 cover those.

- Observation: A used build folder contaminates a local installer. The installer packages every file in `Release\Output`, and a rebuild does not delete files that are no longer produced. The developer's folder still holds `MessagePack.dll` and others that the CI build no longer contains, and it would also keep the old property grid DLLs. Milestone 4 therefore starts from an empty output folder.

- Observation: The bug does not appear when running from a build folder or after a clean installation, because it needs an older installation to upgrade.

## Decision Log

- Decision (superseded): Pin `AssemblyVersion` and `FileVersion` to 2010.11.10.0 in both project files.
  Rationale: It was the smallest fix, but the pin could never be removed.
  Date/Author: 2026-12-30, Claude.

- Decision: Rename both assemblies and let them use the Vixen version. This replaces the pin.
  Rationale: Windows Installer compares versions only when a file is already installed at the same path. New names avoid the comparison, whether the old DLLs are present, missing, or at the lower version. It also removes the special version. The dependency on the assembly name is limited to 2 project properties and 10 resource paths, all inside the two property grid projects.
  Date/Author: 2026-12-30, user (Jeff Uchitjil) on analysis from Claude.

- Decision: Use the names `WpfPropertyGrid` and `WpfPropertyGrid.Themes`.
  Rationale: They match the project names, and neither has been shipped before. The old file names must not be used again, because someone can always upgrade from a build that has the 2010.11.10 files.
  Date/Author: 2026-12-30, Claude; the user accepted the names.

- Decision: Keep the C# namespaces (`System.Windows.Controls.WpfPropertyGrid` and below) and the XML namespace `http://schemas.denisvuyka.wordpress.com/wpfpropertygrid`.
  Rationale: Namespaces do not affect the file name or the installer. Keeping them means the Custom Prop Editor and Timing Track Browser need no source changes.
  Date/Author: 2026-12-30, Claude.

- Decision: Do not change the installer.
  Rationale: The rename is enough for this issue. A bundle-supplied `REINSTALLMODE=muso` overrides a value authored as an ordinary MSI property, but a custom action could set `amus` at run time to install every file regardless of version. That is untested and affects every file, so it belongs in a separate hardening issue. It would also protect against a future NuGet downgrade, which this change does not.
  Date/Author: 2026-12-30, Claude. This corrects the first version of the plan, which said the installer could not be made to do this.

- Decision: Test first with unit tests, then upgrade published builds in a sandbox.
  Rationale: The unit tests catch wrong names and missed resource paths, which compile but fail at run time. They create WPF objects only, never WinForms controls. Only a real upgrade exercises Windows Installer, and a sandbox can start from the exact published builds without touching the developer's installations.
  Date/Author: 2026-12-30, user and Claude.

## Outcomes & Retrospective

Not started. Complete this section after Milestone 6.

## Context and Orientation

The environment is JetBrains Rider with its MCP tools, plus the Gortex code graph. Gortex indexes C# symbols but not project files, so edit the `.csproj` files by path. Shell commands are PowerShell, run from the repository root `C:\Dev\Vixen`. Python is not installed.

Vixen is a .NET 10 Windows desktop application. The *property grid* is a third-party WPF control kept in source form in `src/Vixen.Common/WpfPropertyGrid` and `src/Vixen.Common/WpfPropertyGrid.Themes`. An *assembly* is a compiled .NET DLL, and its name comes from `AssemblyName` in the project file.

Two modules use the property grid. The Custom Prop Editor (`src/Vixen.Modules/App/CustomPropEditor`) shows it on four tabs. The Timing Track Browser (`src/Vixen.Modules/App/TimingTrackBrowser`), which users know as the Singing Faces Lyric Browser, uses it for vendor details. Both refer to it through project references, C# namespaces, and the XML namespace, none of which contain the assembly name in their source.

A *resource path* looks like `/AssemblyName;component/Folder/File.xaml` and loads a file embedded in the named assembly. The compiler does not check it, so a wrong name fails only when the control loads.

`src/Directory.Build.props` sets `<Version>$(Assembly_Version)</Version>` for every project, and the release workflow passes a value such as 0.0.1584.0. The two property grid projects no longer override it, so after the rename they follow the Vixen version with no further change.

The installer is an *MSI* (a Windows Installer package) inside a setup executable called a *bundle*. `src/Vixen.Installer/VixenReleasePackage.wxs` packages every file in `Release\Output`, so it needs no edit. During an upgrade Windows Installer works in this order:

1. It compares versions and skips any file whose installed copy has a higher version.
2. It removes the old product, including those higher-versioned files.
3. It installs the new files, except the skipped ones.

The build's `Environment` value selects the product. "Test" (the local default), "Development" (published DevBuilds), and "Production" are separate products, and a setup upgrades only its own product.

## Plan of Work

No public C# API or data model changes. The changes are 2 project properties, 10 resource paths, and one new test file.

If a milestone changes repository files, stop at the end, review the diff, and give a commit message that follows `.agents/skills/commit-msg/SKILL.md` with the VIX-4082 prefix. Do not commit unless the user asks.

### Milestone 1: JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

This milestone puts the root cause, requirements, and test plan on VIX-4082. It changes no repository files.

Read the issue with `mcp__atlassian__getJiraIssue`, using `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4082`, and `responseContentFormat` `html`. Then call `mcp__atlassian__editJiraIssue` with the same `cloudId` and `issueIdOrKey`, `contentFormat` `html`, and one `fields` entry named `Description`. The value is the HTML below followed by the complete existing description, unchanged, so the stack trace is kept. If the description already starts with "Problem", replace that earlier block instead of adding a second one. Do not change the status or set a Fix Version.

    <h2>Problem</h2>
    <p>After upgrading an existing installation to DevBuild-1573 or later, opening the Custom Prop Editor crashes because System.Windows.Controls.WpfPropertyGrid.dll is missing. System.Windows.Controls.WpfPropertyGrid.Themes.dll is missing too. Clean installations are not affected.</p>
    <h2>Root cause</h2>
    <p>VIX-4065 removed the AssemblyInfo files that pinned both DLLs to version 2010.11.10, so they now use the lower Vixen build version. During an upgrade, Windows Installer skips the new DLLs because the installed ones have a higher version, and then removes the installed ones with the old product. The merged property descriptor code is not the cause.</p>
    <h2>Requirements</h2>
    <ul><li>Rename the assemblies to WpfPropertyGrid and WpfPropertyGrid.Themes, so there is no older file to compare with.</li><li>Both DLLs carry the same version as the rest of Vixen.</li><li>Namespaces and the behavior of the property grid do not change.</li></ul>
    <h2>Acceptance criteria</h2>
    <ul><li>Upgrading from a build before 1573, from an affected build, and from production 3.13u4 installs both renamed DLLs and leaves no files with the old names.</li><li>No file in the package is skipped or missing after an upgrade.</li><li>The Custom Prop Editor opens, and its property grids show and edit values.</li><li>The Singing Faces Lyric Browser opens.</li></ul>
    <h2>Test plan</h2>
    <ul><li>Unit tests check the assembly names and versions, and load every property grid resource.</li><li>In a sandbox, reproduce the defect by upgrading DevBuild-1572 to DevBuild-1584.</li><li>Upgrade that affected installation, an unaffected DevBuild-1572, and 3.13u4 to builds with the fix, and upgrade once more between two builds with the fix.</li><li>Test a clean installation and an uninstall.</li></ul>
    <h2>Workaround</h2>
    <p>Uninstall Vixen, then install the same build again.</p>
    <h2>Original report</h2>

Acceptance: reading the issue again shows the new sections, followed by the full original report and stack trace.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2: Add the failing assembly tests

Target Model Tier: Low-Reasoning / Fast

This milestone adds tests that describe the renamed assemblies. Do not modify production files here.

Create `src/Vixen.Tests/Common/WpfPropertyGrid/WpfPropertyGridAssemblyTests.cs` with tabs, LF line endings, and the content below. The test project uses xUnit v3. `StaFact` and `StaTheory` come from the already referenced `Xunit.StaFact` package and run on the kind of thread WPF needs. The `WpfApplication` alias avoids a clash with the existing `Vixen.Tests.Application` namespace.

    using System.Collections;
    using System.Reflection;
    using System.Resources;
    using System.Text;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.WpfPropertyGrid.Controls;
    using System.Windows.Controls.WpfPropertyGrid.Themes;
    using System.Windows.Media;
    using Xunit;
    using WpfApplication = System.Windows.Application;

    namespace Vixen.Tests.Common.WpfPropertyGrid;

    public class WpfPropertyGridAssemblyTests
    {
    	// Do not go back to the names with this prefix. Earlier releases installed those files with
    	// version 2010.11.10, and an upgrade drops a file whose version is lower (VIX-4082).
    	private const string OldNamePrefix = "System.Windows.Controls.";

    	public static TheoryData<string> AssemblyNames => ["WpfPropertyGrid", "WpfPropertyGrid.Themes"];

    	[Theory]
    	[MemberData(nameof(AssemblyNames))]
    	public void AssemblyVersion_MatchesVixenCore(string assemblyName)
    	{
    		Assert.Equal(Assembly.Load("Vixen.Core").GetName().Version, Assembly.Load(assemblyName).GetName().Version);
    	}

    	[Theory]
    	[MemberData(nameof(AssemblyNames))]
    	public void CompiledXaml_DoesNotUseOldAssemblyNameInResourcePaths(string assemblyName)
    	{
    		var resources = ReadCompiledXaml(assemblyName);

    		Assert.NotEmpty(resources);
    		Assert.All(resources, r => Assert.DoesNotContain($"{OldNamePrefix}{assemblyName};component", r.Value));
    	}

    	[StaTheory]
    	[MemberData(nameof(AssemblyNames))]
    	public void CompiledXaml_AllResourceDictionariesLoad(string assemblyName)
    	{
    		foreach (var name in ReadCompiledXaml(assemblyName).Keys)
    		{
    			var uri = new Uri($"/{assemblyName};component/{Path.ChangeExtension(name, ".xaml")}", UriKind.Relative);

    			Assert.IsType<ResourceDictionary>(WpfApplication.LoadComponent(uri), exactMatch: false);
    		}
    	}

    	[StaFact]
    	public void KaxamlTheme_LoadsItsResources()
    	{
    		var theme = new KaxamlTheme();

    		Assert.True(theme.Count + theme.MergedDictionaries.Count > 0);
    	}

    	[StaFact]
    	public void SearchTextBox_TemplateLoadsItsImages()
    	{
    		// Arrange
    		var searchBox = new SearchTextBox();
    		searchBox.Resources.MergedDictionaries.Add((ResourceDictionary)WpfApplication.LoadComponent(
    			new Uri("/WpfPropertyGrid;component/Themes/Generic.xaml", UriKind.Relative)));

    		// Act
    		searchBox.ApplyTemplate();
    		searchBox.Measure(new Size(200, 30));

    		// Assert
    		var images = Descendants(searchBox).OfType<Image>().ToList();
    		Assert.NotEmpty(images);
    		Assert.All(images, i => Assert.True(i.Source is { Width: > 0 }));
    	}

    	private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    	{
    		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
    		{
    			var child = VisualTreeHelper.GetChild(parent, i);
    			yield return child;
    			foreach (var descendant in Descendants(child))
    			{
    				yield return descendant;
    			}
    		}
    	}

    	private static Dictionary<string, string> ReadCompiledXaml(string assemblyName)
    	{
    		var assembly = Assembly.Load(assemblyName);
    		using var stream = assembly.GetManifestResourceStream($"{assemblyName}.g.resources");
    		Assert.NotNull(stream);
    		using var reader = new ResourceReader(stream);
    		var result = new Dictionary<string, string>();
    		foreach (DictionaryEntry entry in reader)
    		{
    			if (entry.Key is string name && name.EndsWith(".baml", StringComparison.Ordinal) && entry.Value is Stream content)
    			{
    				using var text = new StreamReader(content, Encoding.UTF8);
    				result.Add(name, text.ReadToEnd());
    			}
    		}
    		return result;
    	}
    }

Build and run the tests with the commands under Concrete Steps. Expect 8 tests, 7 failed and 1 passed. The failures say that `WpfPropertyGrid` or `WpfPropertyGrid.Themes` could not be found. `KaxamlTheme_LoadsItsResources` passes, because the old name is still consistent with itself; it guards Milestone 3.

Run Rider file inspections (`get_file_problems`) on the new file and resolve anything reported.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3: Rename the assemblies

Target Model Tier: Mid-Reasoning

This milestone is the fix. Make only these edits, all under `src/Vixen.Common`:

1. In `WpfPropertyGrid/WpfPropertyGrid.csproj`, set `AssemblyName` to `WpfPropertyGrid`. Above it add the comment `<!-- Do not rename back to System.Windows.Controls.WpfPropertyGrid; upgrades would drop the DLL. (VIX-4082) -->`.
2. In `WpfPropertyGrid.Themes/WpfPropertyGrid.Themes.csproj`, set `AssemblyName` to `WpfPropertyGrid.Themes`, with the same comment naming `System.Windows.Controls.WpfPropertyGrid.Themes`.
3. In `WpfPropertyGrid/Themes/Generic.xaml`, change all 7 `Source` paths from `/System.Windows.Controls.WpfPropertyGrid;component/` to `/WpfPropertyGrid;component/`.
4. In `WpfPropertyGrid/Themes/SearchTextBox.xaml`, make the same change to both image paths (`search.png` and `clear.png`).
5. In `WpfPropertyGrid.Themes/Kaxaml.cs`, change the path in `KaxamlTheme.InitializeComponent` to `/WpfPropertyGrid.Themes;component/Kaxaml/Theme.xaml`. Run the Gortex `change` impact check on this method before editing it.

Do not change `RootNamespace`, any namespace, or any `XmlnsDefinition` attribute. The rename needs no edit in the modules, the solution file, or the installer.

Confirm that no old resource path is left. This must print nothing:

    git grep -n "System.Windows.Controls.WpfPropertyGrid[A-Za-z.]*;component" -- src ":!src/Vixen.Tests"

Rebuild, then run the new tests, expecting 8 passed. Run the full suite, expecting no failures. Run Rider file inspections on the edited files and resolve anything the edits introduced.

Finally start `Release\Output\Vixen.Application.exe` and go through the application checklist under Validation and Acceptance. This gives early warning of a display problem, but does not prove the upgrade.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4: Build and inspect the test installers

Target Model Tier: Mid-Reasoning

This milestone produces the three setups for the sandbox and changes no repository files. They use high build numbers so they cannot be confused with published builds:

- Development 0.0.9001, which upgrades published DevBuilds.
- Development 0.0.9002, which upgrades 0.0.9001.
- Production 3.14.0, which upgrades 3.13u4. Delete it after testing and do not share it, because it looks like a real release.

Never install these on a normal machine. A real DevBuild has a lower number and would refuse to install over them.

First move the used output folder aside, so the package contains only files from this build. Use the commands under Concrete Steps to build each setup, copy it to `%USERPROFILE%\VixenEvidence\vix-4082`, and list its files as a manifest. The three builds share an output folder, so run them one after another.

Check the output of each build before continuing. It must contain `WpfPropertyGrid.dll` and `WpfPropertyGrid.Themes.dll` with the version of that build, and no file whose name starts with `System.Windows.Controls.WpfPropertyGrid`.

Download the published starting points into the same folder: DevBuild-1572 (the last build before the defect), DevBuild-1584 (affected), and 3.13u4 (current production). Save the check script below as `Check-Upgrade.ps1` beside them. It was tried on the reporter's affected 0.0.1584 installation and correctly reported a failure, including the four "Disallowing installation" log lines.

    param([string]$InstallDir, [string]$Manifest, [string]$ExpectedVersion)
    $problems = @()
    $newNames = 'WpfPropertyGrid.dll', 'WpfPropertyGrid.Themes.dll'
    foreach ($name in $newNames) {
    	$file = Get-Item "$InstallDir\$name" -ErrorAction Ignore
    	if (-not $file) { $problems += "missing: $name" }
    	elseif ("$($file.VersionInfo.FileVersionRaw)" -ne $ExpectedVersion) { $problems += "wrong version: $name $($file.VersionInfo.FileVersionRaw)" }
    }
    Get-ChildItem $InstallDir -Filter 'System.Windows.Controls.WpfPropertyGrid*' | ForEach-Object { $problems += "old file left behind: $($_.Name)" }
    Get-Content $Manifest | Where-Object { -not (Test-Path -LiteralPath "$InstallDir\$_") } | ForEach-Object { $problems += "not installed: $_" }
    $log = Get-ChildItem $env:TEMP -Filter '*_Vixen.Installer.msi.log' | Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $log) { $problems += 'no installer log found' }
    else {
    	"log: $($log.Name)"
    	Select-String -LiteralPath $log.FullName -Pattern 'Disallowing installation' | ForEach-Object { $problems += "skipped: $($_.Line)" }
    }
    if ($problems) { $problems; 'RESULT: FAIL' } else { 'RESULT: PASS' }

STOP HERE for manual review before proceeding.

### Milestone 5: Validate upgrades in the sandbox

Target Model Tier: The user runs this; an agent prepares the files and records the results.

This milestone proves the fix with Windows Installer. Use Windows Sandbox or a virtual machine with a snapshot. The setups download the .NET and Visual C++ runtimes if needed, so the sandbox needs internet access. Share the evidence folder with the sandbox read-only; a sample Windows Sandbox configuration is under Artifacts and Notes. Closing Windows Sandbox discards everything in it, so save the results before closing.

Close Vixen before each setup. After each upgrade in the scenarios, except the one to 1584, run the check script and the application checklist.

**Scenario A: reproduce, repair, and upgrade again**

1. In a new sandbox, install DevBuild-1572 and confirm the Custom Prop Editor opens.
2. Upgrade to DevBuild-1584. Confirm that both old DLLs are missing and that the Custom Prop Editor crashes. This shows the sandbox reproduces the bug, so do not continue if it does not.
3. Upgrade to 0.0.9001. This covers installations that are already affected.
4. Upgrade to 0.0.9002. This covers every later upgrade.

**Scenario B: upgrade with the old DLLs present**

1. In a new sandbox, install DevBuild-1572 and confirm both old DLLs have version 2010.11.10.0.
2. Upgrade to 0.0.9001. This is the exact condition that causes the bug.

**Scenario C: production upgrade**

1. In a new sandbox, install 3.13u4, start it, and save a small custom prop.
2. Upgrade to 3.14.0. Also open the saved prop and confirm its details are unchanged.

**Scenario D: clean installation and uninstall**

1. In a new sandbox, install 0.0.9001, then run the check script and the application checklist.
2. Uninstall it and confirm that no property grid DLL is left in the install folder.

If the check script reports a failure, copy the installer log out of the sandbox before closing it. Record each scenario's result in this plan.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 6: Final JIRA alignment and validation comment

Target Model Tier: Low-Reasoning / Fast

If the requirements or test plan changed, update the description as in Milestone 1. Then call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4082`, and the `commentBody` below. Replace each bracketed item with the actual result, and state plainly anything that failed or was not run. Do not change the status or set a Fix Version.

    **Fix:** the property grid DLLs are now named WpfPropertyGrid.dll and WpfPropertyGrid.Themes.dll and use the Vixen version. Upgrades no longer drop them.

    **Validation**

    - New assembly tests: [failed before the fix, passed after]
    - Full unit test suite: [passed / total]
    - Defect reproduced in the sandbox, 1572 to 1584: [result]
    - Upgrade of an affected 1584 installation: [result]
    - Upgrade from 1572: [result]
    - Upgrade from 3.13u4: [result]
    - Upgrade between two builds with the fix: [result]
    - Clean installation and uninstall: [result]

    Upgrading to a build with this fix repairs an affected installation.

Once the results are recorded, ask the user before deleting the test setups or the output folder that was moved aside.

Acceptance: the comment is on the issue and matches the results recorded in this plan. Complete `Outcomes & Retrospective`.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Run everything from `C:\Dev\Vixen` in PowerShell with `msbuild` on the path (a Visual Studio developer prompt). Use full MSBuild for the build, because `dotnet` cannot build the C++ projects the tests depend on.

Build the tests, then run the new ones (Milestones 2 and 3):

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$PWD\\" --filter "FullyQualifiedName~WpfPropertyGridAssemblyTests"

Run the full suite with the same `dotnet test` command without `--filter`.

Prepare for the installer builds (Milestone 4):

    $evidence = "$env:USERPROFILE\VixenEvidence\vix-4082"
    New-Item -ItemType Directory -Force $evidence | Out-Null
    Rename-Item Release Release.before-vix-4082
    gh release download DevBuild-1572 --repo VixenLights/Vixen --dir $evidence --pattern "*Setup-64bit.exe"
    gh release download DevBuild-1584 --repo VixenLights/Vixen --dir $evidence --pattern "*Setup-64bit.exe"
    gh release download 3.13u4 --repo VixenLights/Vixen --dir $evidence --pattern "*Setup-64bit.exe"

`Release.before-vix-4082` is not covered by `.gitignore`. If it shows in `git status`, do not add it.

Build the first setup, copy it, and write its manifest:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -p:PlatformTarget=x64 -p:Environment=Development -p:App_Version=0.0.9001 -p:Assembly_Version=0.0.9001.0 -v:m
    Copy-Item Release\Setup\Development\Vixen-DevBuild-0.0.9001-Setup-64bit.exe $evidence
    $out = (Resolve-Path Release\Output).Path
    Get-ChildItem $out -Recurse -File | ForEach-Object { $_.FullName.Substring($out.Length + 1) } | Set-Content "$evidence\manifest-0.0.9001.txt"
    Get-ChildItem $out -Filter "*WpfPropertyGrid*.dll" | ForEach-Object { "$($_.Name) $($_.VersionInfo.FileVersionRaw)" }

Expect exactly:

    WpfPropertyGrid.dll 0.0.9001.0
    WpfPropertyGrid.Themes.dll 0.0.9001.0

Repeat for the other two, changing the values and the matching file names:

    0.0.9002:  -p:Environment=Development -p:App_Version=0.0.9002 -p:Assembly_Version=0.0.9002.0   Release\Setup\Development\Vixen-DevBuild-0.0.9002-Setup-64bit.exe
    3.14.0:    -p:Environment=Production -p:App_Version=3.14.0 -p:Assembly_Version=3.14.9001.0     Release\Setup\Production\Vixen-3.14.0-Setup-64bit.exe

In the sandbox, after an upgrade to 0.0.9001 (Milestone 5):

    powershell -ExecutionPolicy Bypass -File C:\VixenTest\Check-Upgrade.ps1 -InstallDir "C:\Program Files\Vixen Lights\Vixen Development" -Manifest C:\VixenTest\manifest-0.0.9001.txt -ExpectedVersion 0.0.9001.0

For production, use the folder `C:\Program Files\Vixen Lights\Vixen`, the 3.14.0 manifest, and version 3.14.9001.0. Expect:

    RESULT: PASS

To confirm the defect after the 1572 to 1584 upgrade, list the DLLs. Expect no output:

    Get-ChildItem "C:\Program Files\Vixen Lights\Vixen Development\System.Windows.Controls.WpfPropertyGrid*.dll"

## Validation and Acceptance

The change is accepted when all of the following hold:

- `WpfPropertyGridAssemblyTests` has 7 failures before Milestone 3 and none after it.
- The full unit test suite passes.
- The sandbox reproduces the defect when upgrading 1572 to 1584.
- The check script prints `RESULT: PASS` after every upgrade to a build with the fix, and after the clean installation.
- The application checklist passes each time it is run.

Application checklist:

1. Start Vixen. No error is shown.
2. Open the Custom Prop Editor and create a new prop with File > New.
3. On the Prop Info tab, open General, Physical, and Vendor. Each shows a property grid with names and values in the normal dark theme.
4. Edit a text value on General, and change the bulb type on Physical. Both changes stay after switching tabs.
5. Add a light to the prop, select it, and open Element Info. Its properties are shown and can be edited.
6. Select two lights and change a value they share. Both lights are updated. This covers the VIX-4065 change.
7. In a timed sequence, import marks with the Singing Faces Lyric Browser option. The browser opens, and vendor details are shown. If the online service is unavailable, record this step as not run.

A clean installation alone, or running from `Release\Output`, does not prove the fix, because both worked before it.

## Idempotence and Recovery

The builds and tests can be repeated safely. To undo the fix, revert the five edited files.

The sandbox keeps the upgrade tests away from the developer's installations. To repeat a scenario, start a new sandbox. Restore the original output folder by moving the new `Release` folder away and renaming `Release.before-vix-4082` back to `Release`.

If a build fails because the old property grid DLL cannot be found, clear the stale intermediate output with a `Rebuild` of the solution.

## Artifacts and Notes

Sample Windows Sandbox configuration. Save it as `vix-4082.wsb` and set `HostFolder` to the real evidence folder. The folder appears in the sandbox as `C:\VixenTest`.

    <Configuration>
    	<Networking>Enable</Networking>
    	<MappedFolders>
    		<MappedFolder>
    			<HostFolder>C:\Users\YOUR_NAME\VixenEvidence\vix-4082</HostFolder>
    			<SandboxFolder>C:\VixenTest</SandboxFolder>
    			<ReadOnly>true</ReadOnly>
    		</MappedFolder>
    	</MappedFolders>
    </Configuration>

The upgrade log quoted above is `%TEMP%\Vixen_Development_20261230121702_000_Vixen.Installer.msi.log` on the reporter's machine. It is a temporary file, so the lines that matter are copied into this plan.

The rule to remember is that the file version of an installed DLL must never go down between releases while it keeps its name. This applies equally to downgrading a NuGet package.

## Interfaces and Dependencies

No packages, interfaces, or C# signatures change. At the end, the two projects produce `WpfPropertyGrid.dll` and `WpfPropertyGrid.Themes.dll`, their namespaces are unchanged, and `Vixen.Tests.Common.WpfPropertyGrid.WpfPropertyGridAssemblyTests` exists in `src/Vixen.Tests`.

## Revision Notes

- 2026-12-30: Initial plan, which pinned both DLLs to version 2010.11.10.0.
- 2026-12-30: Replaced the pin with an assembly rename at the user's request, so the DLLs can share the Vixen version. Replaced the version test with tests that also load every resource. Replaced the local "Vixen Test" upgrade with sandbox upgrades from published builds, including production. Corrected the statement about forcing the installer to overwrite files. No milestone had been started.
