# VIX-4061 installer evidence: WiX v5 baseline vs WiX v7

This report records what the Vixen installer bundle contains before (WiX v5, Visual C++ redistributable embedded) and after (WiX v7, all Microsoft prerequisites downloaded) the VIX-4061 change. It is produced by Milestone 5 of `docs/plans/installer/vix-4061-wix-v7-installer-upgrade.md`. Every figure below comes from the built artifacts, kept outside the repository in `%USERPROFILE%\VixenEvidence\vix-4061` (`v5`, `v7`).

## Summary

The Test-environment bundle was built with WiX Toolset 7.0.1 (`WixToolset.Sdk/7.0.1`) from commit `a505829c9` plus the Milestone 6 installer changes (committed next) and compared with the WiX 5 baseline built before the change. The v7 bundle is 49,796,904 bytes, which is 18,202,825 bytes (26.8%) smaller than the v5 bundle (67,999,729 bytes), because the Visual C++ redistributable is no longer embedded. The bundle carries exactly three external Microsoft payloads (Visual C++ 14.52.37029.0, .NET Desktop Runtime 10.0.16, ASP.NET Core Runtime 10.0.16), each with a pinned URL, size and SHA-512 hash, and the MSI is the only embedded package. The related-bundle upgrade code is unchanged. The bundle engine is `Amd64`. The only x86 files are the same two .NET-detection helpers that WiX v5 also shipped. The MSI file set is identical to the baseline (same 662 application files). No unexpected content changes were found. Both MSIs contain 158 `.pdb` files, which are shipped on purpose for file and line numbers in stack traces. The ICE60 validation warning that the baseline build printed is gone (see Pre-existing installer items resolved).

## Build inputs

    Commit built          a505829c936e9bbc9eed0af282d925b48ef1d825 (branch VIX-4061) plus the uncommitted Milestone 6 edits to VixenReleasePackage.wxs and Vixen.Installer.wixproj
    Baseline commit       1fab5c703 (VIX-4061 Capture WiX v5 installer baseline, built with WiX 5, App_Version 0.0.1)
    msbuild -version      18.13.1.56102
    dotnet --version      10.0.404
    WiX SDK               WixToolset.Sdk/7.0.1 (wix CLI 7.0.1+642f1a0, EngineVersion 7.0.1.0 in the manifest)
    MSVC toolset          14.52.37025 (Microsoft.VCToolsVersion.default.txt, Visual Studio 18 Community)
    Build command         msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -p:App_Version=0.0.2 -p:Assembly_Version=0.0.2.0

The Visual C++ pin (14.52.37029.0) is at least the MSVC toolset (14.52.37025), as required. The Burn manifest reports `EngineVersion="5.0.0.0"` for the baseline and `7.0.1.0` for v7.

## Bundle and MSI identity (v5 vs v7)

    Bundle   v5  Vixen-Test-0.0.1-Setup-64bit.exe  67,999,729 bytes  SHA-256 F4F0303553EE6389894B75F182A9D04EF27096A139DC74F1E4397426C9D32B79
    Bundle   v7  Vixen-Test-0.0.2-Setup-64bit.exe  49,796,904 bytes  SHA-256 EAD414BEB2FF5D8CF414BFED558C766238A11127A654FF6F7C47771B7CAB552D
    Change       -18,202,825 bytes (-26.8%)

    MSI      v5  Vixen-Test-0.0.1-Setup-64bit.msi  315,773 bytes  SHA-256 32833E786D63D960CC82E2EDEBA9A22F91CACC726683A36FCD1DAC9832A08FF4
    MSI      v7  Vixen-Test-0.0.2-Setup-64bit.msi  315,715 bytes  SHA-256 320829041AC59FCF8434AAE836B580DC709C7BD69E5A828D861B6917AA840349

The v7 bundle file in the evidence folder is byte-identical to `Release\Setup\Test\Vixen-Test-0.0.2-Setup-64bit.exe`.

## Burn manifest excerpt

From `v7\ba\manifest.xml`. The related bundle (upgrade code for the Test environment) is unchanged; v5 wrote the attribute as `Id`, v7 writes it as `Code`, with the same GUID:

    v5: <RelatedBundle Id="{38DB4DF3-D2EE-4F0B-A8FF-9E86BD84E187}" Action="Upgrade" />
    v7: <RelatedBundle Code="{38DB4DF3-D2EE-4F0B-A8FF-9E86BD84E187}" Action="Upgrade" />

Searches (the two .NET searches are `NetFxNetCoreSearch` entries in `BootstrapperExtensionData.xml`, both `MajorVersion="10"`; the ASP.NET one was 6 in the old authoring):

    <MsiProductSearch Id="VCREDIST_x64" Variable="VC_VER_x64" UpgradeCode="{36F68A90-239C-34DF-B58C-64B30153CE35}" Type="version" />
    <ExtensionSearch Variable="DOT_NET_VER" ExtensionId="Wix4NetfxBootstrapperExtension_X64" />   RuntimeType="2" (Desktop) Platform="1" MajorVersion="10"
    <ExtensionSearch Variable="ASP_NET_VER" ExtensionId="Wix4NetfxBootstrapperExtension_X64" />   RuntimeType="1" (ASP.NET Core) Platform="1" MajorVersion="10"

Payloads (the three external ones and the two embedded ones; hashes are exactly the values authored in the `.wxs` files):

    VCRedist_x64   VC_redist.x64.exe  FileSize=18863624  Packaging=external
      DownloadUrl=https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe
      Hash=e38e75ccd3c4c38713afb452fa70f56a78006cdac14c9404836fa43fb02e5cec8b0fe20f7f492c20c5a7f4bf7cc6007c69a711d11e9869da41763b8e224fa399
    windowsdesktop-runtime-10.0.16-win-x64.exe  FileSize=60025416  Packaging=external
      DownloadUrl=https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe
      Hash=1e4789b5cae57483bf4f2f1e8fe7580e0fec466fb440eefd39230765b2eed77f32bcbe661ca3bc68450446ffb082798c3e628a0388f53096a738a464bf13d58d
    aspnetcore-runtime-10.0.16-win-x64.exe  FileSize=11315560  Packaging=external
      DownloadUrl=https://builds.dotnet.microsoft.com/dotnet/aspnetcore/Runtime/10.0.16/aspnetcore-runtime-10.0.16-win-x64.exe
      Hash=168a5b85912e6c62ab53bffe8b8e286205afca5b9c03a82e53c2e0395fa47c45b8892fea3a9cee1f4677b47751acde2ccacecd85fd977715c7352b430ab7e764
    Vixen-Test-0.0.2-Setup-64bit.msi  FileSize=315715  Packaging=embedded (container WixAttachedContainer)
    cab1.cab                          FileSize=47666129 Packaging=embedded (container WixAttachedContainer)

Packages, in chain order:

    ExePackage VCRedist_x64   Permanent=yes Vital=yes InstallCondition="VersionNT64"
      DetectCondition="VC_VER_x64 >= v14.52.37029.0"  InstallArguments="/install /quiet /norestart"
      ExitCodes: 0 success, 1638 success, 3010 scheduleReboot, 1641 forceReboot
    ExePackage windowsdesktop_runtime_10.0.16_win_x64.exe   Permanent=yes Vital=yes InstallCondition="VersionNT64"
      DetectCondition="DOT_NET_VER >= v10.0.16"  InstallArguments="/norestart /quiet"  ExitCodes: 0 success
    ExePackage aspnetcore_runtime_10.0.16_win_x64.exe       Permanent=yes Vital=yes InstallCondition="VersionNT64"
      DetectCondition="ASP_NET_VER >= v10.0.16"  InstallArguments="/norestart /quiet"  ExitCodes: 0 success
    MsiPackage Vixen_Test_0.0.2_Setup_64bit.msi  ProductCode={94FFF9B9-12A6-49FA-985B-3D0634FDC2B7} Version=0.0.2
      UpgradeCode={38DB4DF3-D2EE-4F0B-A8FF-9E86BD84E187}, RelatedPackage (same code) MaxVersion=0.0.2 exclusive => upgrade, MinVersion=0.0.2 exclusive => detect newer

Acceptance checks: exactly three external Microsoft payloads, all with URLs, sizes and hashes as authored; no `VC_redist` payload with embedded packaging; no package with a `NOT VersionNT64` condition or an `x86` name; the MSI is the only embedded package. All hold.

## Container contents and architectures

v7 files under `extract` and `ba`, with the PE machine type:

    Amd64   49,796,904  Vixen-Test-0.0.2-Setup-64bit.exe (bundle engine)
    Amd64      509,368  ba\wixstdba.exe
    Amd64      193,464  ba\Wix4NetfxBootstrapperExtension_X64\netfxbe.dll
    Amd64      366,888  ba\...\x64\hostfxr.dll
    Amd64      166,320  ba\...\x64\netcoresearch.exe
    Arm64      351,016  ba\...\arm64\hostfxr.dll
    Arm64      166,320  ba\...\arm64\netcoresearch.exe
    I386       300,824  ba\...\x86\hostfxr.dll      SHA-256 E58D77B12B2099CDE55793EFC0D88EAF5AA9108296D860A78E6A28EED72CB633
    I386       142,256  ba\...\x86\netcoresearch.exe SHA-256 C359DF21A53BEC1D6307EB41AE6D8997C013BD1C0FA18A96B52FC03C25A612A5
    (non-PE: extract\WixAttachedContainer\cab1.cab and the MSI, plus manifest, XML, theme, logo and icon files)

x86 helpers: two, both in the WiX .NET bootstrapper extension (`Wix4NetfxBootstrapperExtension_X64`). `x86\netcoresearch.exe` and `x86\hostfxr.dll` belong to the .NET runtime search helper, which WiX ships for all three platforms. I did not trace whether the x86 copy is ever run on a 64-bit machine; Vixen searches only for x64 runtimes. They must be listed in the SignPath manifest for VIX-4059 (hashes above).

Change from WiX v5: the helper set is identical (the same two x86 files, plus x64 and arm64 variants). The sizes and hashes of every WiX-supplied file changed, which is expected for a new WiX version. The one removed file is `VC_redist.x64.exe` (18,558,944 bytes, an `I386` Microsoft-signed binary that was embedded in the v5 container). One file was added, `ba\WixBundle.ico` (a duplicate of the logo image in the bootstrapper application container). The v5 and v7 listings are in `v5\pe-architecture.csv` and `v7\pe-architecture.csv`.

## Microsoft prerequisites

Output of `pwsh -File Build/Verify-InstallerPrerequisites.ps1` on 2026-12-20 09:28 (-06:00), exit code 0:

    Group             Name                                       Version           Size SizeOk HashOk Signature Signer                                                                  Result
    VCRedistPackage   VC_redist.x64.exe                          14.52.37029.0 18863624   True   True     Valid CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US  PASS
    NetCorePackage    windowsdesktop-runtime-10.0.16-win-x64.exe 10.0.16.50000 60025416   True   True     Valid CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US                   PASS
    ASPNetCorePackage aspnetcore-runtime-10.0.16-win-x64.exe     10.0.16.36719 11315560   True   True     Valid CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US                   PASS

Redirects (`curl.exe -sIL`):

    https://aka.ms/vs/18/release/14.52.37029/VC_redist.x64.exe
      -> 301 https://download.visualstudio.microsoft.com/download/pr/b017f968-2c4c-48cf-a327-865f04052b2b/9C02C9ED120F671B900E6B9471D890E3B2414117A7E53F4AE2E855466FA2B7C9/VC_redist.x64.exe -> 200
    https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe (latest 10.0 patch, for scenario C)
      -> 301 https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe -> 200

On this date 10.0.16 is still the latest .NET 10.0 patch. The negative test (one corrupted hash character gives `FAIL` and exit code 1) and the Windows PowerShell 5.1 run were done in Milestone 4. The full script output is in `v7\prerequisite-verification.txt`.

## Extracted payload comparison

The administrative extraction of each MSI gives 663 files (662 application files plus the MSI copy). `Compare-Object` on the file paths shows only the expected pair of MSI names; the application file set is identical, with no files added or removed.

475 of the 662 application paths have different hashes between v5 and v7 (plus the MSI itself):

    .json  158  *.deps.json                      same size in all 158 (not inspected; consistent with the version stamp change)
    .pdb   158  debug symbols                    109 same size, 49 different size (not inspected; rebuilt symbols)
    .dll   158  153 managed Vixen assemblies     FileVersion 0.0.1.0 -> 0.0.2.0 (version stamp only)
                  1 Module.Controller.Renard.dll FileVersion 0.0.0.0 -> 0.0.2.0 (it had no version stamp in v5; same size)
                  2 System.Windows.Controls.WpfPropertyGrid(.Themes).dll   FileVersion 2010.11.10 both, same size (rebuilt in-repo assembly, non-deterministic metadata)
                  2 native C++ DLLs: QMLibrary.dll, Module.Effect.LiquidLiquidFunWrapper.dll   same size, no version resource (non-deterministic native build, timestamps)
    .exe     1  Vixen.Application.exe            version stamp only

Classification: 153 + 1 + 158 (json) + 1 (exe) are "version stamp only"; the pdb differences go with them; the WpfPropertyGrid and two native DLLs are rebuild differences (same size and version, no source change). No difference is unexpected. The full path list is `v7\msi-hash-diffs.txt`.

## Pre-existing installer items resolved

Two items existed identically in the WiX v5 baseline and were fixed in Milestone 6, without changing the installer's content.

The `.pdb` exclude. `VixenReleasePackage.wxs` had `<Exclude Files="**\*.pdb"/>`, which looks as if it keeps debug symbols out of the MSI, but both the v5 and the v7 MSI contained all 158 `.pdb` files. WiX turns the `Include` and `Exclude` patterns into absolute file paths and removes exact matches. A relative `**` resolves against the folder of the `.wxs` file, not the `Include` folder, so the exclude matched nothing. The symbols are wanted, because they give stack traces in Vixen's logs on user machines their file names and line numbers, and every release has shipped them. So the exclude was deleted rather than repaired. Whether to embed the symbols in each assembly is left to a separate issue.

The ICE60 warning. The baseline build printed `WIX1076 ... ICE60 ... is not a Font, and its version is not a companion file reference`. The file is `wwwroot\fonts\glyphicons-halflings-regular.ttf`, a Bootstrap web font served by the WebServer module. It has a version (1.9.0.0) but no language, which ICE60 rejects. It is now excluded from the harvest (with an exclude path that uses the same absolute prefix as the include) and authored as an explicit `File` with `DefaultLanguage="0"` (language neutral), not registered as a system font. That produced a new warning, `WIX1101` (the neutral language was used on purpose), which is suppressed in `Vixen.Installer.wixproj` with a comment. The rebuilt Deploy log contains no WiX warning or error.

Proof from the `File` table of the rebuilt MSI (`v7\msi-file-table-proof.txt`):

    MSI files: 662  .pdb in MSI: 158  Release\Output files: 662  .pdb in Release\Output: 158
    Files with a version but no language: none
    glyphicons-halflings-regular.ttf   Version 1.9.0.0  Language 0   (same Directory as the .eot, .svg, .woff and .woff2 siblings)

The prerequisite authoring did not change in Milestone 6: the manifest still has the same three external payloads, upgrade code and conditions as above, and the WiX helper set is the same (the PE table above was regenerated for the rebuilt bundle, and only the bundle's own hash changed).

## Installer test results

Left for Milestone 7.

## Raw artifacts

To be attached to VIX-4061 in Milestone 9 as `vix-4061-evidence.zip`, built from `%USERPROFILE%\VixenEvidence\vix-4061`:

    v5\ba, v7\ba                      Burn manifests and bootstrapper application containers
    v5\msi-files.csv, v7\msi-files.csv  MSI file inventories with SHA-256
    v5\build.log, v7\build.log        full MSBuild logs
    v5\pe-architecture.csv, v7\pe-architecture.csv   PE machine-type tables
    v7\msi-hash-diffs.txt             paths whose hashes differ from v5
    v7\msi-file-table-proof.txt       MSI File table counts and Glyphicons rows
    v7\prerequisite-verification.txt  prerequisite script output
