# VIX-4072: Give new profiles a usable Video effect cache file type and stop silent transparent Video output

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. Maintain this document in accordance with `.agents/PLANS.md` (repository root).

## Purpose / Big Picture

The Video effect turns a video file into lighting by first asking FFmpeg (an external command-line video converter shipped beside Vixen as `ffmpeg.exe`) to write every video frame as a still image into a cache folder, and then sampling those images while rendering. The image format of those cached frames is a profile-wide setting named "cache file type" shown in the main window's Options dialog, with the choices `bmp` and `png`.

Today a brand-new profile has no value for that setting. The Options dialog shows a blank combo box, FFmpeg is told to write files named like `00001.` with no extension, FFmpeg refuses and writes nothing, and the Video effect still reports the video as found. The user sees a transparent effect in the sequencer and nothing on the matrix preview, with no error. Selecting `bmp` by hand fixes it, which is why the problem looks like an FFmpeg problem when it is not.

After this change a new profile uses `bmp` automatically, existing profiles that saved a blank or unknown value are repaired to `bmp` when they load, the Options dialog can only hold a supported value and shows the saved value when reopened, and a Video effect whose conversion produces no frames shows an actionable error instead of rendering silently transparent. You can see it working by launching Vixen in Windows Sandbox with an empty profile, adding a Video effect to a matrix, and watching the video appear in both the effect thumbnail and the preview without touching the Options dialog.

## Progress

- [x] (2026-12-29 10:00 -06:00) Read VIX-4072, the Video effect cache path, the system configuration load/save path, the Options dialog, `.agents/PLANS.md`, and the related VIX-3981 Video plan.
- [x] (2026-12-29 10:00 -06:00) Confirmed the root cause and the FFmpeg failure mode with the shipped `Release\Output\ffmpeg.exe` (see Surprises & Discoveries). No production or test source has been changed by this planning work.
- [x] (2026-12-29 10:06 -06:00) Milestone 1: Made the minimal VIX-4072 description update (corrected step 3, added two acceptance criteria, added a short test plan). Status unchanged, no comment added, no repository files changed.
- [x] (2026-12-29) Milestone 2: Added the failing (test-first) unit tests for cache-type normalization, the `SystemConfig` default, the XML read/write repair, and the cached-frame helper. The test build fails only with the expected missing-member errors (see Surprises & Discoveries).
- [x] (2026-12-29) Milestone 3: Added `VideoEffectCacheFileTypes`, defaulted and normalized the setting in `SystemConfig`, repaired blank values on read, and documented `VixenSystem.VideoEffect_CacheFileType`. `Vixen.Core` builds (exit 0). Temporarily disabled the three `GetCachedFrames` tests (restored from git afterwards). Filtered run: 25 passed, 0 failed.
- [x] (2026-12-29) Milestone 4: Made the Options dialog combo box a fixed `DropDownList` populated from `VideoEffectCacheFileTypes.Supported`, selecting the saved value on load and writing the selected item on OK. `Vixen.Application` builds (exit 0). Manual Options-dialog validation is still pending (not run in this session).
- [x] (2026-12-29) Milestone 5: Added `VideoCacheCleanup.GetCachedFrames` (exact-extension, name-ordered), made the Video effect rebuild an empty cache folder once, and report a zero-frame conversion instead of rendering transparent output. Full `Vixen_Tests` build succeeds and the full suite passes (1361 passed, 0 failed). Full Release Rebuild succeeds. Scenario E (zero-frame error) is pending manual validation in Milestone 6.
- [x] (2026-12-29) Milestone 6: Manual validation in Windows Sandbox with a blank profile. Scenarios A through E all passed with the expected results: new profile defaults to bmp and renders; png persists across reopen and restart; a blank SystemConfig.xml value is repaired to bmp; an emptied cache folder is rebuilt; a zero-frame conversion shows an error and renders nothing.
- [x] (2026-12-29) Milestone 7: Final JIRA alignment and validation comment. Description unchanged (no requirement changed since Milestone 1). Added the validation comment (comment id 40709) with a user-facing summary and validation results. Status and Fix Version left unchanged.

## Surprises & Discoveries

- Observation: A new profile never sets the cache file type. The `bmp` fallback exists only inside the XML reader, which never runs when no `SystemConfig.xml` file exists yet.
  Evidence: `VixenSystem.LoadSystemConfig()` in `src/Vixen.Core/Sys/VixenSystem.cs` (around line 270) does `SystemConfig = _LoadSystemConfig(systemDataPath) ?? new SystemConfig();`. The `SystemConfig()` constructor in `src/Vixen.Core/Sys/SystemConfig.cs` sets `Identity`, `IsPreviewThreaded`, `AllowFilterEvaluation`, and `DefaultUpdateInterval` but not `VideoEffect_CacheFileType`, so it is `null`. Only `XmlSystemConfigFilePolicy.ReadVideoEffectOptions()` (`src/Vixen.Core/IO/Xml/SystemConfig/XmlSystemConfigFilePolicy.cs`, around line 160) supplies `"bmp"`, and only when an existing file lacks the element.

- Observation: Once a profile with a `null` value is saved, the blank value becomes permanent, because the writer emits an empty element and the reader accepts any present element verbatim.
  Evidence: `WriteVideoEffectOptions()` does `new XElement("VideoEffectCacheFileType", null)`, which serializes as `<VideoEffectCacheFileType />`. On the next load `identityElement` is not null, so `identityElement.Value` (`""`) is stored. Saving happens whenever the user presses OK in Options (`VixenApplication.optionsToolStripMenuItem_Click` calls `VixenSystem.SaveSystemConfigAsync()`) and on normal configuration saves.

- Observation: The Options dialog combo box overwrites its designer default with the blank value, and it is a free-text combo box, so blank or misspelled values can also be typed and saved.
  Evidence: `OptionsDialog.Designer.cs` sets `cmbBoxVideoEffectCacheFileType.Text = "bmp"` and uses the default `DropDownStyle` (editable). `OptionsDialog_Load` then assigns `cmbBoxVideoEffectCacheFileType.Text = VixenSystem.VideoEffect_CacheFileType;` (blank for a new profile), and `btnOK_Click` writes `.Text` back unchanged.

- Observation: With a blank extension, FFmpeg fails before writing any frame, but the Video effect does not check the result and marks the video as detected with an empty frame list, which renders nothing.
  Evidence: running the shipped FFmpeg with the exact argument shape built by `Ffmpeg.MakeScaledThumbNails` (`src/Vixen.Common/ffmpeg/ffmpeg.cs`) and an empty `cacheFileType`:

      ffmpeg.exe -y -ss 0 -i test.mp4 -an -t 1 -vf "scale=20:-1, rotate=0*(PI/180)" -r 20 "out\%5d."
      [out#0] Error initializing the muxer for ...\out\%5d.: Invalid argument
      Error opening output files: Invalid argument
      (output folder contains 0 files)

  `Video.ProcessMovie()` (`src/Vixen.Modules/Effect/Video/Video.cs`, around lines 659-716) then runs `Directory.GetFiles(_tempFilePath, "*." + cacheFileExt)` (zero results) and sets `_videoFileDetected = true`. `InitialRender` returns immediately when `_moviePicturesFileList` is empty, so every frame is transparent and no error is shown.

- Observation: A failed conversion poisons its cache folder for that settings combination. The folder is created before FFmpeg runs and is skipped on later renders because it already exists, so even a transient FFmpeg failure would keep producing transparent output until the cache is cleared.
  Evidence: `ProcessMovie()` only calls `Ffmpeg.MakeScaledThumbNails` inside `if (!Directory.Exists(_tempFilePath))`, immediately after `Directory.CreateDirectory(_tempFilePath)`.

- Observation (Milestone 2, 2026-12-29): The test-first build (`msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m`) fails with exactly the expected errors and nothing else: `CS0103` for `VideoEffectCacheFileTypes` at `VideoEffectCacheFileTypesTests.cs` lines 20, 35, 45, 46, and `CS0117` for `VideoCacheCleanup.GetCachedFrames` at `VideoCacheCleanupTests.cs` lines 124, 137, 154. The `SystemConfig` and XML policy tests compile because `VideoEffect_CacheFileType` already exists. Rider also reports the same unresolved symbols and some allocation hints; these are expected until Milestones 3 and 5.

- Observation (out of scope, recorded for a follow-up ticket): `ClearEffectCacheOnExit` has the same constructor-versus-reader mismatch. A new profile gets `false` from the constructor, but a profile file missing the element reads as `true`.
  Evidence: `SystemConfig()` does not set `ClearEffectCacheOnExit`; `ReadClearEffectCacheOnExit()` uses `identityElement == null ? true : ...`. This plan does not change it because VIX-4072 does not ask for it and changing it alters cache-clearing behavior for new users.

## Decision Log

- Decision: Use `bmp` as the default and fallback cache file type.
  Rationale: The XML reader already falls back to `bmp`, the designer default is `bmp`, the tooltip describes `bmp` as fastest, and VIX-4072 confirms `bmp` renders correctly with the shipped FFmpeg. Choosing it keeps existing behavior for every profile that has a valid value.
  Date/Author: 2026-12-29 / Claude

- Decision: Enforce the invariant in the `SystemConfig.VideoEffect_CacheFileType` property itself (normalizing setter plus a default backing field) instead of only at the constructor or only in the reader.
  Rationale: Every path (new profile, XML read, Options dialog, any future caller through `VixenSystem.VideoEffect_CacheFileType`) flows through this property. Normalizing there makes it impossible to hold a blank or unsupported value, and saving then writes a valid value, which repairs existing broken profiles on their next save without a separate migration.
  Date/Author: 2026-12-29 / Claude

- Decision: Put the list of supported formats and the normalization rule in a new public static class `Vixen.Sys.VideoEffectCacheFileTypes` in `Vixen.Core`.
  Rationale: Three assemblies need the same rule: `Vixen.Core` (configuration), `Vixen.Application` (Options dialog items), and the Video effect module. `Vixen.Core` is referenced by all three. Public visibility is needed because `Vixen.Application` and the module do not have internal access to `Vixen.Core` for production code. The public API must get XML documentation (use `.agents/skills/csharp-docs/SKILL.md`).
  Date/Author: 2026-12-29 / Claude

- Decision: Normalize case and an optional leading dot (`"PNG"`, `".png"` become `"png"`), and map blank or unknown values (for example `"gif"`) to `bmp`, logging a warning only for non-blank unknown values read from disk.
  Rationale: FFmpeg picks the image encoder from the file extension and the Video effect filters cached files by extension, so only formats Vixen has validated may be used. Silently replacing a blank value is the intended repair; an unknown non-blank value most likely came from a hand edit and is worth one log line.
  Date/Author: 2026-12-29 / Claude

- Decision: Change the Options dialog combo box to `ComboBoxStyle.DropDownList` and select the item that matches the saved value.
  Rationale: A fixed list prevents typing blank or unsupported values, and selecting by item makes the dialog show the saved value whenever it is reopened, satisfying the third acceptance criterion.
  Date/Author: 2026-12-29 / Claude

- Decision: In the Video effect, treat a cache folder with zero frames of the current type as invalid: delete it and convert again once; if the new conversion still yields zero frames, delete the folder, report an error, and do not render.
  Rationale: This satisfies "a missing or blank cache format does not silently produce transparent output" for every cause (bad format, broken or replaced FFmpeg, unreadable video), and it self-heals folders left behind by earlier failed conversions, including those created by this bug. Deleting through the existing `VideoCacheCleanup.DeleteResolvedCacheDirectory` keeps the VIX-3981 guarantee that the shared cache root is never deleted.
  Date/Author: 2026-12-29 / Claude

- Decision: Report the zero-frame failure the same way `ProcessMovie()` already reports conversion exceptions: an NLog error plus a `MessageBoxForm` posted to `VixenSystem.UIContext`.
  Rationale: It matches the established pattern in the same method, keeps the change small, and gives the user an actionable message. Several broken Video effects can each show a message, which is the same as the existing conversion-error behavior; de-duplicating messages is out of scope.
  Date/Author: 2026-12-29 / Claude

- Decision: Do not change `Ffmpeg.MakeScaledThumbNails` (no exit-code checking, no signature change).
  Rationale: Checking the produced frames covers every failure mode including FFmpeg exiting successfully with no output, and avoids changing a public method in `Vixen.Common` used by other callers.
  Date/Author: 2026-12-29 / Claude

- Decision: Keep the initial JIRA update minimal: correct reproduction step 3, append two acceptance criteria, and add a short test plan, leaving every other part of the reporter's description verbatim. Put the root-cause summary in the Milestone 7 validation comment instead of the description.
  Rationale: The original description is accurate apart from those gaps, and the user asked to keep the issue aligned with as little churn as possible. The detailed diagnosis already lives in this plan.
  Date/Author: 2026-12-29 / Claude

- Decision: Use test-first unit tests for the pure, non-UI logic and manual verification for the WinForms Options dialog and the end-to-end render.
  Rationale: The repository forbids unit tests that instantiate WinForms controls. Normalization, the `SystemConfig` default, XML read/write, and the frame-listing helper are pure C# and can be tested before implementation. `Vixen.Core` and the Video module already grant `InternalsVisibleTo("Vixen.Tests")`, and `Vixen.Tests.csproj` already references the Video module (added by VIX-3981).
  Date/Author: 2026-12-29 / Claude

## Outcomes & Retrospective

Not started. Fill this in at the end of each milestone and at completion, comparing the result against the Purpose section.

## Context and Orientation

Vixen is a Windows desktop lighting sequencer built with .NET 10, mostly WinForms with some WPF. The solution is `Vixen.sln` at the repository root and builds only for `x64`. Release builds land in `Release\Output`, which also contains `ffmpeg.exe` and `Vixen.Application.exe`.

A profile is a user's data folder (by default `Documents\Vixen 3`). Its `SystemData\SystemConfig.xml` file stores profile-wide settings. In code, that file is represented by the internal class `Vixen.Sys.SystemConfig` in `src/Vixen.Core/Sys/SystemConfig.cs`. The static class `Vixen.Sys.VixenSystem` in `src/Vixen.Core/Sys/VixenSystem.cs` loads it in `LoadSystemConfig()` and exposes individual settings as public static properties, including `VideoEffect_CacheFileType`, which simply forwards to `SystemConfig.VideoEffect_CacheFileType`.

Reading and writing `SystemConfig.xml` is done by `Vixen.IO.Xml.SystemConfig.XmlSystemConfigFilePolicy` in `src/Vixen.Core/IO/Xml/SystemConfig/XmlSystemConfigFilePolicy.cs`. Its base class `SystemConfigFilePolicy` (`src/Vixen.Core/IO/Policy/SystemConfigFilePolicy.cs`) calls protected methods in a fixed order; the two relevant ones are `ReadVideoEffectOptions()` and `WriteVideoEffectOptions()`, which handle the XML element `VideoEffectCacheFileType`. The policy class is `internal`, not sealed, with a public constructor `XmlSystemConfigFilePolicy(Sys.SystemConfig systemConfig, XElement content)`, so a test can subclass it to call the protected methods.

The Options dialog is `OptionsDialog` in `src/Vixen.Application/OptionsDialog.cs` with layout in `src/Vixen.Application/OptionsDialog.Designer.cs`. It is opened from the main window by `VixenApplication.optionsToolStripMenuItem_Click` (`src/Vixen.Application/VixenApplication.cs`), which saves the system configuration when the dialog returns OK. The cache type control is the combo box `cmbBoxVideoEffectCacheFileType` inside the group box `grpVideoEffectCache`.

The Video effect lives in `src/Vixen.Modules/Effect/Video/Video.cs` (namespace `VixenModules.Effect.Video`). Its cache root is the static `TempPath` field, `%TEMP%\Vixen\VideoEffect`. For each combination of settings it computes an MD5 "settings hash" in `CalculateSettingsHash()` (the hash includes `VixenSystem.VideoEffect_CacheFileType`) and stores frames in the subfolder `TempPath\<hash>` held in `_tempFilePath`. A zero-byte "pairing file" named `<InstanceId>.<hash>` in `TempPath` records which effect uses which folder; VIX-3981 moved the cleanup of these into `src/Vixen.Modules/Effect/Video/VideoCacheCleanup.cs`, an `internal static class` with `RemovePairingFiles`, `RemoveUnpairedCacheDirectories`, and `DeleteResolvedCacheDirectory(string cacheRoot, string cacheKey)`. `DeleteResolvedCacheDirectory` refuses blank keys and paths outside the root, so it can never delete the shared root.

`Video.ProcessMovie()` does the conversion: it computes sizes, calls `CalculateSettingsHash()` and `PopulateTempPath()`, takes a per-folder `SemaphoreSlim` so only one effect builds a given folder, creates the folder and calls `Ffmpeg.MakeScaledThumbNails(...)` if the folder does not exist, updates the pairing file, then lists frames into `_moviePicturesFileList` and sets `_videoFileDetected = true`. `RenderEffect` and `RenderEffectByLocation` return immediately when `_videoFileDetected` is false; `InitialRender` returns immediately when `_moviePicturesFileList` is empty.

Unit tests live in `src/Vixen.Tests` (xUnit v3, `using Xunit;`, implicit usings, tabs, Arrange/Act/Assert comments). Existing related tests are `src/Vixen.Tests/Effect/Video/VideoCacheCleanupTests.cs` (namespace `Vixen.Tests.Effect.Video`, uses a GUID-named folder under `Path.GetTempPath()` and deletes it in `Dispose`). `src/Vixen.Core/Vixen.Core.csproj` declares `<InternalsVisibleTo Include="Vixen.Tests" />` and `src/Vixen.Modules/Effect/Video/Video.csproj` declares the same through an `AssemblyAttribute`.

Windows Sandbox is a disposable Windows virtual machine built into Windows. The repository's `sandbox\start-sandbox.ps1` (documented in `sandbox\README.md`) starts one, installs the runtimes the installer declares, and maps the host's `Release` folder read-write at `C:\Dev\Vixen\Release` inside the sandbox. Because the mapping is read-write, anything written under that path inside the sandbox changes the host; this plan copies the build to a sandbox-local folder before testing.

## Plan of Work

Milestone 1 (JIRA only) makes the smallest description change that keeps VIX-4072 in line with this plan: it corrects one reproduction step, adds two acceptance criteria, and adds a short test plan, leaving the rest of the reporter's text untouched. No repository files change.

Milestone 2 writes the unit tests first. They describe the new class `VideoEffectCacheFileTypes`, the `SystemConfig` default, the XML repair behavior, and a new `VideoCacheCleanup.GetCachedFrames` helper. The test project will not compile until Milestone 3 and 5 add those members; that compile failure is the expected test-first result.

Milestone 3 adds `src/Vixen.Core/Sys/VideoEffectCacheFileTypes.cs`, gives `SystemConfig.VideoEffect_CacheFileType` a `bmp` default and a normalizing setter, makes `XmlSystemConfigFilePolicy.ReadVideoEffectOptions()` rely on that setter (with a warning for unknown non-blank values), and adds XML documentation to `VixenSystem.VideoEffect_CacheFileType`. After this milestone every profile, new or old, has a valid value and saving writes it to disk.

Milestone 4 changes the Options dialog so the combo box is a fixed list populated from `VideoEffectCacheFileTypes.Supported`, selects the saved value on load, and writes the selected item on OK.

Milestone 5 adds `VideoCacheCleanup.GetCachedFrames` and restructures the cache-building block of `Video.ProcessMovie()` so an empty folder is rebuilt once and a conversion that still produces no frames is reported and not rendered.

Milestone 6 validates everything by hand in Windows Sandbox with an empty profile, including an upgrade scenario with a broken `SystemConfig.xml`.

Milestone 7 updates JIRA with the results.

## Milestones

### [x] Milestone 1: JIRA Issue Specification Sync

Target Model Tier: Low-Reasoning / Fast

Context: JIRA issue `VIX-4072` on site `vixenlights.atlassian.net` (Bug, "Video effect cache file type is blank in a new profile"). Use the Atlassian MCP `getJiraIssue` and `editJiraIssue` tools. Do not set Fix Version, do not transition the status, and do not add a comment in this milestone.

Plan of Work: Keep the issue in line with this plan while changing as little as possible. The existing description already states the symptom, steps, expected result, and the three original acceptance criteria correctly; they stay word for word. Only three things differ from what planning found, so only those change: step 3 names the wrong screen (the cache file type is in the main window's Options dialog, not in the Video effect's options), the acceptance criteria do not cover existing profiles that already saved a blank value or the free-text combo box that lets a blank value be saved, and the issue has no test plan (required by `.agents/PLANS.md`). The diagnosis is not added to the description; it lives in this plan, and the final validation comment in Milestone 7 points to it. Do not reword, reorder, or reformat anything else. Do not change repository files.

Concrete Steps:

First read the live description with `getJiraIssue` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4072"`, `responseContentFormat: "markdown"`). If it no longer contains the original step 3 text and the three original acceptance criteria shown in the reference text below, someone has edited it since 2026-12-29: apply the three edits to the current text and do not replace it with the reference text.

Then call `editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4072"`, `contentFormat: "markdown"`, and `fields: { "description": <payload> }`, where the payload is the current description with exactly these three edits.

Edit 1, in "Steps to reproduce", replace step 3:

    old: 3. Open the Video effect options and observe the blank cache file type.
    new: 3. Open the Options dialog from the main window and observe the blank Video Effect Cache file type.

Edit 2, in "Acceptance criteria", keep the three existing bullets unchanged and append these two bullets after them:

    * Existing profiles whose saved cache format is blank or unsupported load and save as a supported format (bmp).
    * The cache file type option offers only supported formats (bmp, png) and cannot be left blank.

Edit 3, insert this section between "Acceptance criteria" and the closing line "Discovered during VIX-4064 FFmpeg recipient validation.":

    ## Test plan

    * Unit tests: cache format normalization, SystemConfig default, SystemConfig.xml read/write of missing, blank, and unknown values, and cached-frame listing.
    * Manual, Windows Sandbox with a blank profile: Video effect on a matrix renders without visiting Options; a chosen format persists across reopen and restart; a blank saved value is repaired; a conversion that produces no frames shows an error instead of transparent output.

For reference, the resulting description (four-space indentation removed) is:

    ## Summary

    In a new profile, the Video effect cache file type appeared blank. Rendering produced a transparent effect raster and no matrix preview output without an obvious error. Selecting BMP produced nonempty frames and the video appeared in both views. The same empty output was observed with the shipped FFmpeg executable.

    ## Steps to reproduce

    1. Create a new profile and configure a matrix.
    2. Add a Video effect and render it before selecting a cache file type.
    3. Open the Options dialog from the main window and observe the blank Video Effect Cache file type.
    4. Select BMP and render again.

    ## Expected result

    A usable cache file type is selected, and the video renders, or an actionable error explains how to resolve the missing format.

    ## Acceptance criteria

    * New profiles use a supported Video effect cache format.
    * A missing or blank cache format does not silently produce transparent output.
    * An explicitly selected cache format remains selected when options are reopened.
    * Existing profiles whose saved cache format is blank or unsupported load and save as a supported format (bmp).
    * The cache file type option offers only supported formats (bmp, png) and cannot be left blank.

    ## Test plan

    * Unit tests: cache format normalization, SystemConfig default, SystemConfig.xml read/write of missing, blank, and unknown values, and cached-frame listing.
    * Manual, Windows Sandbox with a blank profile: Video effect on a matrix renders without visiting Options; a chosen format persists across reopen and restart; a blank saved value is repaired; a conversion that produces no frames shows an error instead of transparent output.

    Discovered during VIX-4064 FFmpeg recipient validation.

Validation and Acceptance: Read the issue back with `getJiraIssue` and compare it with the reference text above: the Summary, steps 1, 2 and 4, Expected result, the first three acceptance criteria, and the closing line must be unchanged; step 3, the two new acceptance criteria, and the Test plan section must be present. The status must be unchanged and there must be no new comment.

STOP HERE for manual review and commit execution before proceeding. (No repository files change in this milestone, so no `git status` review or commit message is needed.)

### [x] Milestone 2: Unit tests (test-first)

Target Model Tier: Low-Reasoning / Fast

Context: Test project `src/Vixen.Tests/Vixen.Tests.csproj` (xUnit v3). It already references `Vixen.Core` and the Video module, and both grant internals access to `Vixen.Tests`, so no project file changes are needed. Indent with tabs. Do not modify any production file in this milestone.

Plan of Work: Create three new test files and extend one existing file, exactly as below.

Concrete Steps:

Create `src/Vixen.Tests/Sys/VideoEffectCacheFileTypesTests.cs`:

    using Vixen.Sys;
    using Xunit;

    namespace Vixen.Tests.Sys;

    public sealed class VideoEffectCacheFileTypesTests
    {
    	[Theory]
    	[InlineData(null, "bmp")]
    	[InlineData("", "bmp")]
    	[InlineData("   ", "bmp")]
    	[InlineData("bmp", "bmp")]
    	[InlineData("BMP", "bmp")]
    	[InlineData(" png ", "png")]
    	[InlineData(".png", "png")]
    	[InlineData("gif", "bmp")]
    	public void Normalize_ReturnsSupportedLowerCaseTypeOrDefault(string? value, string expected)
    	{
    		// Act
    		var result = VideoEffectCacheFileTypes.Normalize(value);

    		// Assert
    		Assert.Equal(expected, result);
    	}

    	[Theory]
    	[InlineData("bmp", true)]
    	[InlineData("PNG", true)]
    	[InlineData(null, false)]
    	[InlineData("", false)]
    	[InlineData("jpg", false)]
    	public void IsSupported_RecognizesOnlySupportedTypes(string? value, bool expected)
    	{
    		// Act
    		var result = VideoEffectCacheFileTypes.IsSupported(value);

    		// Assert
    		Assert.Equal(expected, result);
    	}

    	[Fact]
    	public void Supported_ListsBmpThenPng_AndDefaultIsBmp()
    	{
    		// Assert
    		Assert.Equal(new[] { "bmp", "png" }, VideoEffectCacheFileTypes.Supported);
    		Assert.Equal("bmp", VideoEffectCacheFileTypes.Default);
    	}
    }

Create `src/Vixen.Tests/Sys/SystemConfigVideoEffectCacheFileTypeTests.cs`:

    using Xunit;
    using SystemConfigModel = Vixen.Sys.SystemConfig;

    namespace Vixen.Tests.Sys;

    public sealed class SystemConfigVideoEffectCacheFileTypeTests
    {
    	[Fact]
    	public void NewSystemConfig_DefaultsToBmp()
    	{
    		// Act
    		var config = new SystemConfigModel();

    		// Assert
    		Assert.Equal("bmp", config.VideoEffect_CacheFileType);
    	}

    	[Theory]
    	[InlineData(null)]
    	[InlineData("")]
    	[InlineData("tiff")]
    	public void SettingBlankOrUnsupportedValue_StoresBmp(string? value)
    	{
    		// Arrange
    		var config = new SystemConfigModel { VideoEffect_CacheFileType = "png" };

    		// Act
    		config.VideoEffect_CacheFileType = value;

    		// Assert
    		Assert.Equal("bmp", config.VideoEffect_CacheFileType);
    	}

    	[Fact]
    	public void SettingSupportedValue_StoresNormalizedValue()
    	{
    		// Arrange
    		var config = new SystemConfigModel();

    		// Act
    		config.VideoEffect_CacheFileType = "PNG";

    		// Assert
    		Assert.Equal("png", config.VideoEffect_CacheFileType);
    	}
    }

Create `src/Vixen.Tests/IO/Xml/XmlSystemConfigVideoEffectOptionsTests.cs`. The alias avoids the clash between the namespace `Vixen.IO.Xml.SystemConfig` and the class `Vixen.Sys.SystemConfig`:

    using System.Xml.Linq;
    using Vixen.IO.Xml.SystemConfig;
    using Xunit;
    using SystemConfigModel = Vixen.Sys.SystemConfig;

    namespace Vixen.Tests.IO.Xml;

    public sealed class XmlSystemConfigVideoEffectOptionsTests
    {
    	private const string ElementName = "VideoEffectCacheFileType";

    	[Theory]
    	[InlineData(null, "bmp")]
    	[InlineData("", "bmp")]
    	[InlineData("png", "png")]
    	[InlineData("PNG", "png")]
    	[InlineData("jpg", "bmp")]
    	public void ReadVideoEffectOptions_StoresSupportedTypeOrBmp(string? storedValue, string expected)
    	{
    		// Arrange
    		var content = new XElement("SystemConfig");
    		if (storedValue != null)
    		{
    			content.Add(new XElement(ElementName, storedValue));
    		}
    		var config = new SystemConfigModel { VideoEffect_CacheFileType = "png" };
    		var policy = new TestablePolicy(config, content);

    		// Act
    		policy.ReadVideoOptions();

    		// Assert
    		Assert.Equal(expected, config.VideoEffect_CacheFileType);
    	}

    	[Fact]
    	public void WriteVideoEffectOptions_AfterBlankValue_WritesBmp()
    	{
    		// Arrange
    		var content = new XElement("SystemConfig");
    		var config = new SystemConfigModel { VideoEffect_CacheFileType = "" };
    		var policy = new TestablePolicy(config, content);

    		// Act
    		policy.WriteVideoOptions();

    		// Assert
    		Assert.Equal("bmp", content.Element(ElementName)?.Value);
    	}

    	private sealed class TestablePolicy(SystemConfigModel config, XElement content)
    		: XmlSystemConfigFilePolicy(config, content)
    	{
    		public void ReadVideoOptions() => ReadVideoEffectOptions();

    		public void WriteVideoOptions() => WriteVideoEffectOptions();
    	}
    }

Append these tests inside the existing class in `src/Vixen.Tests/Effect/Video/VideoCacheCleanupTests.cs` (the class already provides the `_cacheRoot` field and deletes it in `Dispose`):

    	[Fact]
    	public void GetCachedFrames_WhenDirectoryDoesNotExist_ReturnsEmpty()
    	{
    		// Act
    		var frames = VideoCacheCleanup.GetCachedFrames(Path.Combine(_cacheRoot, "missing"), "bmp");

    		// Assert
    		Assert.Empty(frames);
    	}

    	[Fact]
    	public void GetCachedFrames_WhenDirectoryIsEmpty_ReturnsEmpty()
    	{
    		// Arrange
    		var cacheDirectory = Directory.CreateDirectory(Path.Combine(_cacheRoot, "0123456789ABCDEF0123456789ABCDEF")).FullName;

    		// Act
    		var frames = VideoCacheCleanup.GetCachedFrames(cacheDirectory, "bmp");

    		// Assert
    		Assert.Empty(frames);
    	}

    	[Fact]
    	public void GetCachedFrames_ReturnsOnlyExactExtensionInNameOrder()
    	{
    		// Arrange
    		var cacheDirectory = Directory.CreateDirectory(Path.Combine(_cacheRoot, "0123456789ABCDEF0123456789ABCDEF")).FullName;
    		File.WriteAllText(Path.Combine(cacheDirectory, "00002.bmp"), string.Empty);
    		File.WriteAllText(Path.Combine(cacheDirectory, "00001.bmp"), string.Empty);
    		File.WriteAllText(Path.Combine(cacheDirectory, "00003.png"), string.Empty);
    		File.WriteAllText(Path.Combine(cacheDirectory, "00004.bmpx"), string.Empty);

    		// Act
    		var frames = VideoCacheCleanup.GetCachedFrames(cacheDirectory, "bmp");

    		// Assert
    		Assert.Equal(
    			new[] { Path.Combine(cacheDirectory, "00001.bmp"), Path.Combine(cacheDirectory, "00002.bmp") },
    			frames);
    	}

Then build the test target (from the repository root, PowerShell):

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m

Validation and Acceptance: This is test-first. The build must FAIL, and only with errors in the new tests caused by the members that do not exist yet: `CS0103` "The name 'VideoEffectCacheFileTypes' does not exist in the current context" in `VideoEffectCacheFileTypesTests.cs` and `CS0117` "'VideoCacheCleanup' does not contain a definition for 'GetCachedFrames'" in `VideoCacheCleanupTests.cs`. Any other compile error (for example an ambiguous `SystemConfig` reference) is a mistake in this milestone and must be fixed here. Do NOT modify production files in this milestone. Record the error list in Surprises & Discoveries. Run the Rider file inspection on the four touched test files and fix any introduced warnings or `.editorconfig` violations that are not caused by the missing members. Review `git status --short` (only the four test files should be listed) and draft a commit message with `.agents/skills/commit-msg/SKILL.md`.

STOP HERE for manual review and commit execution before proceeding.

### [x] Milestone 3: Default and normalize the cache file type in the system configuration

Target Model Tier: Mid-Reasoning

Context: `src/Vixen.Core/Sys/VideoEffectCacheFileTypes.cs` (new), `src/Vixen.Core/Sys/SystemConfig.cs`, `src/Vixen.Core/IO/Xml/SystemConfig/XmlSystemConfigFilePolicy.cs`, `src/Vixen.Core/Sys/VixenSystem.cs`. The new class and `VixenSystem.VideoEffect_CacheFileType` are public API: follow `.agents/skills/csharp-docs/SKILL.md`. Follow `.agents/skills/dotnet-best-practices/SKILL.md` for the code itself. Before editing, run Gortex `change(operation:"impact")` on `SystemConfig.VideoEffect_CacheFileType` and `XmlSystemConfigFilePolicy.ReadVideoEffectOptions`; the only consumers found during planning are `VixenSystem.VideoEffect_CacheFileType`, `OptionsDialog`, the XML policy, and `Video.CalculateSettingsHash`/`ProcessMovie`.

Plan of Work:

Create `src/Vixen.Core/Sys/VideoEffectCacheFileTypes.cs`. Put `#nullable enable` on the first line so the `string?` annotations do not raise CS8632 if `Vixen.Core` has nullable annotations disabled. The class shape (add full XML docs per the csharp-docs skill; summaries below are the minimum content):

    #nullable enable
    namespace Vixen.Sys
    {
    	/// <summary>Image formats the Video effect may use for its cached frames, and the rule that turns any stored value into one of them.</summary>
    	public static class VideoEffectCacheFileTypes
    	{
    		/// <summary>Bitmap frames: fastest to write and read, largest on disk.</summary>
    		public const string Bmp = "bmp";
    		/// <summary>PNG frames: smaller on disk, slightly slower.</summary>
    		public const string Png = "png";
    		/// <summary>The type used for new profiles and for blank or unsupported values.</summary>
    		public const string Default = Bmp;
    		/// <summary>Supported types in display order.</summary>
    		public static IReadOnlyList<string> Supported { get; } = [Bmp, Png];

    		/// <summary>Returns true when the value names a supported type, ignoring case, surrounding white space, and one leading dot.</summary>
    		public static bool IsSupported(string? value) => TryCanonicalize(value) != null;

    		/// <summary>Returns the lower-case supported type named by the value, or <see cref="Default"/> when the value is null, blank, or unsupported.</summary>
    		public static string Normalize(string? value) => TryCanonicalize(value) ?? Default;

    		private static string? TryCanonicalize(string? value)
    		{
    			if (string.IsNullOrWhiteSpace(value))
    			{
    				return null;
    			}

    			var candidate = value.Trim().TrimStart('.').ToLowerInvariant();
    			return Supported.Contains(candidate) ? candidate : null;
    		}
    	}
    }

`IReadOnlyList<string>.Contains` needs `System.Linq`; implicit usings provide it. If the collection-expression initializer does not compile for `IReadOnlyList<string>` in this project's language version, use `new[] { Bmp, Png }`.

In `src/Vixen.Core/Sys/SystemConfig.cs`, replace the auto-property `public string VideoEffect_CacheFileType { get; set; }` with a backing field initialized to `VideoEffectCacheFileTypes.Default` and a setter that stores `VideoEffectCacheFileTypes.Normalize(value)`. Do not touch the constructor or any other member (the `ClearEffectCacheOnExit` mismatch is out of scope; see Surprises & Discoveries).

    private string _videoEffectCacheFileType = VideoEffectCacheFileTypes.Default;

    public string VideoEffect_CacheFileType
    {
    	get => _videoEffectCacheFileType;
    	set => _videoEffectCacheFileType = VideoEffectCacheFileTypes.Normalize(value);
    }

In `XmlSystemConfigFilePolicy.ReadVideoEffectOptions()`, read the element value (null when the element is missing), log `Logging.Warn` when the value is non-blank and `!VideoEffectCacheFileTypes.IsSupported(value)` (message: the stored value and that `bmp` will be used), and assign the raw value to `_systemConfig.VideoEffect_CacheFileType` so the property normalizes it. `WriteVideoEffectOptions()` needs no change because the property can no longer be blank.

    protected override void ReadVideoEffectOptions()
    {
    	string storedValue = _content.Element(ELEMENT_VIDEO_EFFECT_CACHE_FILE_TYPE)?.Value;
    	if (!string.IsNullOrWhiteSpace(storedValue) && !VideoEffectCacheFileTypes.IsSupported(storedValue))
    	{
    		Logging.Warn($"Unsupported Video effect cache file type '{storedValue}' in system config; using '{VideoEffectCacheFileTypes.Default}'.");
    	}
    	_systemConfig.VideoEffect_CacheFileType = storedValue;
    }

In `src/Vixen.Core/Sys/VixenSystem.cs`, keep the `VideoEffect_CacheFileType` getter and setter bodies and add XML documentation stating that the value is always one of `VideoEffectCacheFileTypes.Supported`, that blank or unsupported assignments store `VideoEffectCacheFileTypes.Default`, and that the change is persisted on the next system configuration save.

Concrete Steps (repository root, PowerShell):

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m

The build will still fail, now only with the `CS0117` errors for `VideoCacheCleanup.GetCachedFrames` (added in Milestone 5). To run this milestone's tests now, temporarily comment out the three `GetCachedFrames` tests, build, and run:

    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter "FullyQualifiedName~VideoEffectCacheFileTypesTests|FullyQualifiedName~SystemConfigVideoEffectCacheFileTypeTests|FullyQualifiedName~XmlSystemConfigVideoEffectOptionsTests"

Then restore the commented tests before stopping (they must be in the committed file).

Validation and Acceptance: The filtered run reports 25 passed, 0 failed (14 in `VideoEffectCacheFileTypesTests`, 5 in `SystemConfigVideoEffectCacheFileTypeTests`, 6 in `XmlSystemConfigVideoEffectOptionsTests`; adjust the expected count if xUnit reports theory rows differently and record it). Run the Rider file inspection on the four touched production files and resolve warnings only on lines you changed. Run Gortex `change(operation:"detect")` and use its symbol IDs with `change(operation:"tests")`, `change(operation:"guards")`, and `change(operation:"contract")`. Review `git status --short` and draft the commit message with the commit-msg skill.

STOP HERE for manual review and commit execution before proceeding.

### [x] Milestone 4: Options dialog shows and keeps a supported value

Target Model Tier: Mid-Reasoning

Context: `src/Vixen.Application/OptionsDialog.cs` and `src/Vixen.Application/OptionsDialog.Designer.cs`. This is WinForms UI; no unit tests (repository rule). Verify manually.

Plan of Work: In `OptionsDialog.Designer.cs`, inside the `cmbBoxVideoEffectCacheFileType` block of `InitializeComponent`, add `cmbBoxVideoEffectCacheFileType.DropDownStyle = ComboBoxStyle.DropDownList;`, remove the line `cmbBoxVideoEffectCacheFileType.Items.AddRange(new object[] { "bmp", "png" });`, and remove `cmbBoxVideoEffectCacheFileType.Text = "bmp";` (the items now come from code and a drop-down list cannot hold free text). Touch no other designer line. In `OptionsDialog_Load`, replace the `.Text = ...` assignment with:

    cmbBoxVideoEffectCacheFileType.Items.Clear();
    foreach (var cacheFileType in VideoEffectCacheFileTypes.Supported)
    {
    	cmbBoxVideoEffectCacheFileType.Items.Add(cacheFileType);
    }
    cmbBoxVideoEffectCacheFileType.SelectedItem = VideoEffectCacheFileTypes.Normalize(Vixen.Sys.VixenSystem.VideoEffect_CacheFileType);

In `btnOK_Click`, replace the `.Text` read with `VideoEffectCacheFileTypes.Normalize(cmbBoxVideoEffectCacheFileType.SelectedItem as string)`. Add `using Vixen.Sys;` if it is not already present (or fully qualify). Leave the tooltip text unchanged.

Concrete Steps (repository root):

    msbuild Vixen.sln -m -t:restore -t:Build -p:Configuration=Release -p:Platform=x64 -v:m

Validation and Acceptance: The build succeeds with no new warnings in the two files. Launch `Release\Output\Vixen.Application.exe` on your normal profile, open the Options dialog from the main window, and confirm the Video Effect Cache file type is a non-editable drop-down showing the profile's current value (`bmp` or `png`) with exactly two choices. Choose the other value, press OK, reopen, and confirm it is still selected; then set it back. Run the Rider file inspection on both files and Gortex `change(operation:"detect")` / `tests` / `guards` / `contract`. Review `git status --short` and draft the commit message with the commit-msg skill.

STOP HERE for manual review and commit execution before proceeding.

### [x] Milestone 5: Video effect never renders silently transparent when no frames were cached

Target Model Tier: Mid-Reasoning

Context: `src/Vixen.Modules/Effect/Video/VideoCacheCleanup.cs` and `Video.ProcessMovie()` in `src/Vixen.Modules/Effect/Video/Video.cs`. This is cache-building code guarded by a per-folder `SemaphoreSlim`; read the full current `ProcessMovie()` body with Gortex `read(operation:"source")` before editing, and keep the semaphore, the pairing-file update, and the existing exception handling intact. No public or protected API changes. Run Gortex `change(operation:"impact")` on `Video.ProcessMovie` first.

Plan of Work: Add to `VideoCacheCleanup`:

    internal static string[] GetCachedFrames(string cacheDirectory, string cacheFileExtension)
    {
    	ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
    	ArgumentException.ThrowIfNullOrWhiteSpace(cacheFileExtension);

    	if (!Directory.Exists(cacheDirectory))
    	{
    		return [];
    	}

    	var extension = "." + cacheFileExtension;
    	return Directory.EnumerateFiles(cacheDirectory, "*" + extension, SearchOption.TopDirectoryOnly)
    		.Where(file => string.Equals(Path.GetExtension(file), extension, StringComparison.OrdinalIgnoreCase))
    		.OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
    		.ToArray();
    }

The exact-extension filter is needed because Windows matches a three-letter search pattern such as `*.bmp` against longer extensions such as `.bmpx`.

In `Video.ProcessMovie()`, change only the block that starts at `SemaphoreSlim semaphore = ...` and ends at `_videoFileDetected = true;`. Declare `string[] cachedFrames = [];` before `semaphore.Wait()`. Inside the existing `try`, replace the single `if (!Directory.Exists(_tempFilePath)) { ... }` with this sequence: if the folder exists but `VideoCacheCleanup.GetCachedFrames(_tempFilePath, cacheFileExt)` is empty, call `VideoCacheCleanup.DeleteResolvedCacheDirectory(TempPath, _settingsHash)` (an earlier conversion failed; convert again); then keep the existing create-folder-and-call-FFmpeg block unchanged; then set `cachedFrames = VideoCacheCleanup.GetCachedFrames(_tempFilePath, cacheFileExt);` and, if it is empty, call `VideoCacheCleanup.DeleteResolvedCacheDirectory(TempPath, _settingsHash)` so the next render tries again. Keep the existing `finally` exactly as it is.

Immediately after the `finally`, before the pairing-file loop, add the failure branch:

    if (cachedFrames.Length == 0)
    {
    	_moviePicturesFileList = [];
    	_videoFileDetected = false;
    	Logging.Error($"FFmpeg produced no '{cacheFileExt}' frames for {_videoPathAndFilename} in {_tempFilePath}.");
    	VixenSystem.UIContext.Post(_ =>
    	{
    		new MessageBoxForm($"The Video effect could not create any '{cacheFileExt}' frames for {_videoPathAndFilename}, so it will not render.\n\nCheck that ffmpeg.exe is present in the Vixen program folder and that the Video Effect Cache file type in the Options dialog is set to bmp or png, then render the effect again.",
    			"Video Conversion Produced No Frames", MessageBoxButtons.OK, SystemIcons.Error).ShowDialog();
    	}, null);
    	return;
    }

Match the type of `_moviePicturesFileList` when clearing it (if it is a `List<string>`, use `[]` or `new List<string>()`). Replace the later `_moviePicturesFileList = [.. Directory.GetFiles(_tempFilePath, $"*.{cacheFileExt}", ...).OrderBy(f => f)];` with `_moviePicturesFileList = [.. cachedFrames];`, and compute `CacheSize` from `cachedFrames`. Everything else (pairing file, `_videoFileDetected = true`) stays.

Concrete Steps (repository root, PowerShell):

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/"

Validation and Acceptance: The test target builds with no errors. The full suite reports 0 failed; the three new `GetCachedFrames` tests pass, and every existing `VideoCacheCleanupTests` test still passes. Record the total passed count. Run the Rider file inspection on both files and resolve warnings only on changed lines. Run Gortex `change(operation:"detect")` / `tests` / `guards` / `contract`. Then run a full Release rebuild so Milestone 6 uses current binaries:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

Review `git status --short` and draft the commit message with the commit-msg skill.

STOP HERE for manual review and commit execution before proceeding.

### [x] Milestone 6: Manual validation in Windows Sandbox with a blank profile

Target Model Tier: Mid-Reasoning

Context: Windows Sandbox gives a clean machine and a clean user, so Vixen starts with no profile, no `%TEMP%\Vixen\VideoEffect` cache, and no saved settings. Use the repository tooling in `sandbox\`. Requires the Release rebuild from Milestone 5. No repository files change except this plan.

Plan of Work: Start the sandbox, copy the build to a sandbox-local folder, generate a test video with the shipped FFmpeg, and run the scenarios below. Record each result in Progress and anything unexpected in Surprises & Discoveries.

Concrete Steps:

On the host, from the repository root in PowerShell:

    .\sandbox\start-sandbox.ps1

Wait for the startup script to finish installing prerequisites. Inside the sandbox, open PowerShell and copy the build so nothing writes into the host's mapped `Release` folder, then create a ten-second test video:

    robocopy C:\Dev\Vixen\Release\Output C:\VixenTest /E /NFL /NDL
    C:\VixenTest\ffmpeg.exe -hide_banner -f lavfi -i testsrc=duration=10:size=320x240:rate=30 -pix_fmt yuv420p "$env:USERPROFILE\Desktop\vix4072.mp4"
    C:\VixenTest\Vixen.Application.exe

Scenario A (new profile default, acceptance criteria 1 and 5): Accept or create the default profile when Vixen first starts. Before opening Options, use Display Setup to add a matrix prop (for example 32 by 16 pixels) with a controller patch and a preview that shows it. Create a new sequence at least ten seconds long, add a Video effect on the matrix, set its file to `Desktop\vix4072.mp4`, and let it render. Expect the colored test pattern in the effect's sequencer thumbnail and, when playing, in the preview. Expect `%TEMP%\Vixen\VideoEffect\<hash>\` to contain `00001.bmp` and following files.

Scenario B (Options shows and keeps the value, acceptance criteria 3 and 4): Open the Options dialog. Expect a non-editable drop-down showing `bmp` with choices `bmp` and `png` only. Select `png`, press OK, reopen, expect `png`. Close Vixen and check `%USERPROFILE%\Documents\Vixen 3\SystemData\SystemConfig.xml` contains `<VideoEffectCacheFileType>png</VideoEffectCacheFileType>`. Restart Vixen, reopen Options, expect `png`. Re-render the Video effect and expect the video to appear and the new hash folder to contain `.png` frames.

Scenario C (repair of an already-broken profile, acceptance criterion 2): Close Vixen. Edit `SystemConfig.xml` so the element reads `<VideoEffectCacheFileType />`. Start Vixen, open Options, expect `bmp`; render the Video effect, expect output. Press OK in Options, close Vixen, and expect the file now contains `<VideoEffectCacheFileType>bmp</VideoEffectCacheFileType>`.

Scenario D (empty cache folder is rebuilt): Close the sequence. Delete every frame file inside the effect's `%TEMP%\Vixen\VideoEffect\<hash>\` folder but keep the folder. Reopen the sequence and let the effect render. Expect the folder to be refilled and the video to appear, with no error message.

Scenario E (conversion that produces no frames shows an error instead of transparent output, acceptance criterion 5): Close Vixen. In `C:\VixenTest` only, rename `ffmpeg.exe` to `ffmpeg.real.exe` and copy `C:\Windows\System32\hostname.exe` to `C:\VixenTest\ffmpeg.exe` (a harmless program that exits at once and writes no frames). Delete `%TEMP%\Vixen\VideoEffect`. Start Vixen and open the sequence. Expect the "Video Conversion Produced No Frames" message naming the video and cache type, a log error in the Vixen log, and no leftover empty `<hash>` folder. If Vixen instead shows the existing "Error Converting Video" message because the video information lookup also uses `ffmpeg.exe`, record that in Surprises & Discoveries; it still satisfies the criterion (an actionable error rather than silent transparent output). Restore `ffmpeg.real.exe` to `ffmpeg.exe` afterwards. Close the sandbox when done; it discards everything.

Validation and Acceptance: Scenarios A to E behave as described. Optionally, to show the bug before the fix, run Scenario A in a sandbox against a Release build of `master`: the Options combo box is blank and the effect renders transparent with no message.

STOP HERE for manual review and commit execution before proceeding. (Only this plan file changes; commit it with the plan updates if desired, using the commit-msg skill.)

### [x] Milestone 7: Final JIRA alignment and validation comment

Target Model Tier: Low-Reasoning / Fast

Context: JIRA issue `VIX-4072` on `vixenlights.atlassian.net`. Do not transition status and do not set Fix Version.

Plan of Work: Only if a requirement, acceptance criterion, or test step changed during Milestones 2 to 6 (check the Decision Log), edit just the affected lines of the description with `editJiraIssue`, preserving everything else verbatim as in Milestone 1. If nothing changed, leave the description alone. Then add a comment with the results; the comment, not the description, carries the short root-cause summary.

Concrete Steps: Call `addOrEditJiraIssueComment` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4072"`, `contentFormat: "markdown"`, and a body built from this template with the bracketed values filled from Progress (remove the four-space indentation):

    ## Cause

    A new profile never set the cache file type (the bmp fallback only ran when reading an existing SystemConfig.xml), and saving then stored an empty value permanently. FFmpeg rejected the extensionless output pattern and wrote no frames, and the Video effect rendered the empty frame list as transparent without an error. Details: docs/plans/effects/vix-4072-video-cache-file-type-default.md.

    ## Validation results

    * Build: `msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64` [result].
    * Unit tests: `dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build` [N passed, 0 failed]. New coverage: VideoEffectCacheFileTypesTests, SystemConfigVideoEffectCacheFileTypeTests, XmlSystemConfigVideoEffectOptionsTests, VideoCacheCleanupTests.GetCachedFrames_*.
    * Windows Sandbox, blank profile:
      * New profile renders a Video effect on a matrix in the effect raster and preview without visiting Options: [result].
      * Options shows bmp; png persists across reopen and restart: [result].
      * SystemConfig.xml with an empty VideoEffectCacheFileType element is repaired to bmp: [result].
      * Emptied cache folder is rebuilt: [result].
      * Conversion producing no frames shows an error instead of transparent output: [result and which message appeared].

    ## Changes

    * New `Vixen.Sys.VideoEffectCacheFileTypes` (supported types, default bmp, normalization).
    * `SystemConfig.VideoEffect_CacheFileType` defaults to bmp and normalizes blank/unsupported values; the XML reader logs unknown values.
    * Options dialog uses a fixed bmp/png list and shows the saved value.
    * Video effect rebuilds empty cache folders once and reports conversions that produce no frames.

    Follow-up noted (not changed): `ClearEffectCacheOnExit` defaults to false for a new profile but true when the element is missing from an existing file.

Validation and Acceptance: Read the issue back and confirm the comment is present and the status is unchanged.

STOP HERE for manual review and commit execution before proceeding. (No repository files change in this milestone.)

## Concrete Steps

All commands run from the repository root (`C:\Dev\Vixen`) in PowerShell. Build the unit-test target with full MSBuild (the test project depends on C++/CLI projects that `dotnet` alone cannot build), then run tests without rebuilding:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/"

To run only this plan's tests, append:

    --filter "FullyQualifiedName~VideoEffectCacheFileTypesTests|FullyQualifiedName~SystemConfigVideoEffectCacheFileTypeTests|FullyQualifiedName~XmlSystemConfigVideoEffectOptionsTests|FullyQualifiedName~VideoCacheCleanupTests"

Full application build:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

Windows Sandbox (host):

    .\sandbox\start-sandbox.ps1

Update this section with actual transcripts as milestones complete.

## Validation and Acceptance

The change is accepted when all of the following hold. In a blank Windows Sandbox profile, a Video effect on a matrix shows the video in both the sequencer thumbnail and the preview without anyone opening the Options dialog. The Options dialog shows `bmp` for a new profile, offers only `bmp` and `png`, and shows whichever was last saved after reopening the dialog and after restarting Vixen. A `SystemConfig.xml` with a blank `VideoEffectCacheFileType` element loads as `bmp` and is saved back as `bmp`. A cache folder with no frames is rebuilt, and a conversion that produces no frames shows an error and leaves no empty folder, instead of rendering transparent output. The new unit tests fail to compile before Milestones 3 and 5 (test-first) and pass afterwards, and the full `Vixen.Tests` suite reports 0 failed.

## Idempotence and Recovery

All code steps are additive or small in-place edits and can be repeated; rerunning the builds and tests is safe. The tests use GUID-named folders under the system temp folder and delete them, so they never touch the real `%TEMP%\Vixen\VideoEffect` cache. The normalization repairs blank profiles only when the profile is next saved, and the saved value is a value older Vixen builds already understand, so opening the profile with an older build afterwards is safe. Manual testing happens in Windows Sandbox on a copy of the build (`C:\VixenTest`); the FFmpeg substitution in Scenario E is done only in that copy and the sandbox discards everything when closed. If a milestone goes wrong, `git restore` the files listed in that milestone and redo it.

## Artifacts and Notes

FFmpeg behavior with a blank cache type, observed with `Release\Output\ffmpeg.exe` (version 7.1) during planning:

    [out#0] Error initializing the muxer for ...\out\%5d.: Invalid argument
    Error opening output file ...\out\%5d..
    Error opening output files: Invalid argument
    0 files written

Current XML round trip that makes the blank permanent:

    write: new XElement("VideoEffectCacheFileType", null)  ->  <VideoEffectCacheFileType />
    read:  element present, Value == ""                     ->  VideoEffect_CacheFileType = ""

## Interfaces and Dependencies

No new packages or project references. At the end of the work these must exist:

In `src/Vixen.Core/Sys/VideoEffectCacheFileTypes.cs`, namespace `Vixen.Sys`:

    public static class VideoEffectCacheFileTypes
    {
    	public const string Bmp = "bmp";
    	public const string Png = "png";
    	public const string Default = Bmp;
    	public static IReadOnlyList<string> Supported { get; }
    	public static bool IsSupported(string? value);
    	public static string Normalize(string? value);
    }

In `src/Vixen.Core/Sys/SystemConfig.cs` (internal class, unchanged signature): `public string VideoEffect_CacheFileType { get; set; }` now never returns null, blank, or an unsupported value.

In `src/Vixen.Core/Sys/VixenSystem.cs` (unchanged signature, new XML docs): `public static string VideoEffect_CacheFileType { get; set; }`.

In `src/Vixen.Modules/Effect/Video/VideoCacheCleanup.cs`, namespace `VixenModules.Effect.Video`:

    internal static string[] GetCachedFrames(string cacheDirectory, string cacheFileExtension);

`Ffmpeg.MakeScaledThumbNails` in `src/Vixen.Common/ffmpeg/ffmpeg.cs` is intentionally unchanged.

Architecture summary for reviewers. Detected environment: JetBrains Rider Air with Rider MCP (file inspections) plus the Gortex code graph. Core strategy: enforce a single invariant ("the cache type is always a supported value") at the configuration property that every path uses, constrain the UI to that set, and add a defensive check at the point of use so any future failure is reported instead of rendering silently. Testing strategy: test-first unit tests for the pure logic (`VideoEffectCacheFileTypes`, `SystemConfig`, XML policy via a test subclass, `VideoCacheCleanup.GetCachedFrames`); manual verification for the WinForms Options dialog and the end-to-end render, because WinForms controls must not be instantiated in unit tests. Subsystems touched: `Vixen.Core` system configuration (load, normalize, save), `Vixen.Application` Options dialog (display and persist), and the Video effect module (cache build and render gating).

Revision note (2026-12-29): At the user's request, Milestone 1 now makes only the minimal JIRA description changes needed to match this plan (correct reproduction step 3 to name the main Options dialog, append two acceptance criteria for repairing existing blank profiles and restricting the option to bmp/png, and add a short test plan), keeping all other reporter text verbatim. The root-cause summary moved from the description to the Milestone 7 validation comment, and Milestone 7 edits the description only if later milestones change a requirement. Progress, Plan of Work, and the Decision Log were updated to match.
