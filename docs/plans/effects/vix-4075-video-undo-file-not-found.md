# VIX-4075: Undo and Redo of a Video effect file change no longer raise "file not found"

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. Maintain this document in accordance with `.agents/PLANS.md` (repository root).

## Purpose / Big Picture

The Video effect turns a video file into lighting. When a user picks a video for the effect in the sequence editor, Vixen copies that video into its own Video module data folder (a folder inside the active profile's data, named after the effect, that Vixen owns) and the effect remembers only the bare file name, for example `clip.mp4`. Every later use of the video reads the copy from the module data folder, never the original.

Today, after changing the video of a Video effect, choosing Undo (or Redo) in the sequence editor shows an application error saying the previous video cannot be found, and the path in the message is inside the Vixen program folder. After this change, Undo restores the previous video and Redo restores the newer one, with no error, even if the original files have since been moved or deleted, because both operations simply reuse the copies Vixen already holds. You can see it working by selecting one video, then another, then pressing Ctrl+Z and Ctrl+Y in the sequence editor and watching the Filename field switch between the two names without any error dialog.

## Progress

- [x] (2026-12-29) Planning: read VIX-4075 (no comments), the Video effect (`src/Vixen.Modules/Effect/Video/Video.cs`), the property undo action, the effect editor form that records property undo, the Video path editor, the Picture effect's equivalent logic, and the existing Video tests. Root cause confirmed by reading code (see Surprises & Discoveries). No production or test source has been changed by planning.
- [x] (2026-12-29 13:15 CST) Milestone 1: Minimal JIRA description sync for VIX-4075 (three edits applied; read-back verified; status In Progress, Fix Version empty, no comment).
- [x] (2026-12-29) Milestone 2: Unit tests (test-first) for `Video.ConvertPath`. Test build fails only with the expected eight CS0117 errors; see Surprises & Discoveries.
- [x] (2026-12-29) Milestone 3: Production fix in `Video.cs`, inspections, automated and manual validation. Automated: build succeeded; filtered run 6 passed, 0 failed; full suite 1367 total, 0 failed; Rider shows no errors in `Video.cs` and no warnings on changed lines. Manual: Scenario A passed; Scenario B passed; Scenario C passed using Rotate Video instead of Video Quality, because `Quality` is hidden unless the effect targets locations (`UpdateQualityAttribute`).
- [x] (2026-12-29) Milestone 4: Final JIRA alignment and validation comment. Description left unchanged (no Decision Log entry required an edit); validation comment posted as comment 40711.

## Surprises & Discoveries

- Observation: Undo and Redo feed the effect's own stored value back through the public `FileName` setter, and that setter assumes every value is a path to copy from.
  Evidence: `EffectsPropertyModifiedUndoAction.Undo()` and `Redo()` in `src/Vixen.Modules/Editor/TimedSequenceEditor/Undo/EffectsPropertyModifiedUndoAction.cs` call `value.Item2.Descriptor.GetValue(owner)` and then `Descriptor.SetValue(owner, storedValue)`. The stored value was captured by `FormEffectEditor` (`src/Vixen.Modules/Editor/TimedSequenceEditor/Forms/FormEffectEditor.cs`, around line 156) from `e.OldValue`, which is the getter result, i.e. the bare file name. The setter in `Video.cs` is `_data.FileName = CopyLocal(value);`, and `CopyLocal` does:

      string name = Path.GetFileName(path);                 // "clip.mp4"
      string destPathFilename = Path.Combine(VideoPath, name); // "<module data>\clip.mp4"
      if (path != destPathFilename)                         // "clip.mp4" != full path -> true
          File.Copy(path, destPathFilename, true);          // relative "clip.mp4" -> current directory

  The current directory of the running application is the Vixen program folder, so `File.Copy` throws `FileNotFoundException` naming `<program folder>\clip.mp4`, which is exactly the message in the issue.

- Observation: The Picture effect already solved the same problem; the Video effect never received the fix.
  Evidence: `Picture.FileName` (`src/Vixen.Modules/Effect/Picture/Picture.cs`, around line 231) calls `ConvertPath(value)`, which returns empty values unchanged, copies only when `Path.IsPathRooted(path)` is true, and otherwise returns the value as-is. `Glediator` and `Shapes` use the same pattern.

- Observation: The issue's expectation that the restored file "keeps pointing at the folder it was originally chosen from" cannot hold, and resolution is not shown anywhere in the editor.
  Evidence: the effect stores only the bare name (`VideoData.FileName`) and always reads `Path.Combine(VideoPath, _data.FileName)` in `SetupRender()`. The only video facts shown in the property grid are `Video Length (sec)` (read-only, Advanced Settings); `VideoData.VideoSize` (resolution) is not a displayed property.

- Observation: Changing the file (including via Undo or Redo) re-reads the video's length on the next render and, as a side effect, resets Video Quality to 50.
  Evidence: the setter sets `_getNewVideoInfo = true`; `ProcessMovie()` then calls `GetVideoInformation()`, which sets `VideoQuality = 50` and `VideoLength` from FFmpeg. This is existing behavior for any file change and is not changed by this plan (see Decision Log).

- Observation: Milestone 2 test-first build fails only as expected. `msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m` reports exactly eight errors, one per call site, all in `VideoFileNameConversionTests.cs` at lines 22, 36, 50, 64, 77, 78, 83 and 84: `error CS0117: 'Video' does not contain a definition for 'ConvertPath'`.
  Evidence: build output saved at `C:\Users\jeffu\AppData\Local\Temp\claude\s\164601277115\scratchpad\m2build.txt`. Rider reports the same missing symbol, plus `Ambiguous invocation` errors on `Assert.Equal` at the call sites. These are cascades from the unresolved call and disappear with Milestone 3. Rider also gives one weak hint on the `$"VIX-4075-{Guid.NewGuid():N}"` line (string allocation). It is kept as written in the plan: the string-concatenation rewrite triggers a different hint, and the hint has no effect on the build.

- Observation: Gortex `change(operation:"impact")` on `Video.CopyLocal` reported zero direct dependents, but text search shows one caller: the `FileName` setter (`Video.cs`, the `_data.FileName = CopyLocal(value);` line). The graph does not appear to count the property setter as a dependent. The setter is now `ConvertPath(value, VideoPath)`. After the change, `change(operation:"detect")` reports risk HIGH with 6 affected symbols, all in the Video effect and its new tests, because `FileName` is a public property. The contract check returns `warn` for that blast radius only.
  Evidence: `git diff` on `Video.cs` shows 37 insertions and 3 deletions, all in the planned places.

- Observation: `VideoPath` is a `static readonly` copy of `VideoDescriptor.ModulePath` taken when the `Video` type is first used, so tests cannot redirect it by setting `VideoDescriptor.ModulePath`. This is why the fix extracts a pure helper that takes the folder as a parameter.
  Evidence: `private static readonly string VideoPath = VideoDescriptor.ModulePath;` near the top of `Video.cs`.

## Decision Log

- Decision: Fix the Video effect setter, not the generic undo action.
  Rationale: The undo action correctly restores the value the getter returned; the defect is that the Video setter cannot accept its own getter's value. Picture, Glediator and Shapes already accept bare names, so fixing Video makes it consistent and also protects any other code that assigns a stored name (presets, effect defaults, scripting).
  Date/Author: 2026-12-29 / planning.

- Decision: Replace the private `CopyLocal(string)` with `internal static string ConvertPath(string? path, string moduleDataPath)` in the `Video` class, mirroring Picture's `ConvertPath` but taking the folder as a parameter.
  Rationale: A pure static helper with the folder as an argument can be unit tested with temporary folders, without constructing the effect and without the `static readonly VideoPath` global. `Video.csproj` already grants `InternalsVisibleTo("Vixen.Tests")`. Keeping the name `ConvertPath` matches Picture, Glediator and Shapes.
  Date/Author: 2026-12-29 / planning.

- Decision: Null or empty input returns `string.Empty` (Picture returns the input unchanged).
  Rationale: `FileName` is a non-nullable `string` under `#nullable enable`, and `SetupRender()` tests `_data.FileName == ""`; storing `string.Empty` keeps that check valid. Previously an empty value threw from `File.Copy`.
  Date/Author: 2026-12-29 / planning.

- Decision: Keep the existing ordinal `path != destPathFilename` comparison and the overwrite-on-copy behavior for rooted paths.
  Rationale: Minimal change. Case-insensitive path comparison and the Video Quality reset on file change are pre-existing behaviors unrelated to this bug.
  Date/Author: 2026-12-29 / planning.

- Decision: Test-first. Unit tests target only the pure helper; the WinForms/WPF editor and undo stack are verified manually.
  Rationale: The helper is non-UI and its contract is fully defined here, so tests can be written first (they fail to compile until Milestone 3 adds the method). The undo flow runs through WinForms forms and must not be instantiated in unit tests.
  Date/Author: 2026-12-29 / planning.

- Decision: Milestone 1 makes only the minimal JIRA description changes: replace the one Scope bullet and the one acceptance criterion that conflict with the design (original-folder path, resolution shown), and add a short Test plan. Everything else stays verbatim. The root cause goes in the Milestone 4 comment, not the description.
  Rationale: User request; the reporter's summary, the other scope bullets, and the first two acceptance criteria are already correct.
  Date/Author: 2026-12-29 / planning.

## Outcomes & Retrospective

Completed 2026-12-29 across four milestones.

- JIRA VIX-4075: the description now matches the plan (Scope bullet 2 and acceptance criterion 3 replaced, Test plan added). A validation comment (40711) was added. Status is still In Progress and Fix Version is empty.
- Code: `Video.cs` replaces `CopyLocal` with `ConvertPath`. The `FileName` setter accepts a stored bare name and copies only rooted paths. Undo and Redo reuse the copies Vixen already holds.
- Tests: 6 new `VideoFileNameConversionTests` pass. The full `Vixen.Tests` suite is 1367 total, 0 failed.
- Manual: Scenarios A and B passed. Scenario C passed using Rotate Video, because Video Quality is hidden for string targets. The plan records this correction.
- Commits on `VIX-4075`: `b2d78e170` (tests) and `abe743b2f` (fix and plan update). Milestone 4 is not committed yet.

Remaining work: none on the code. Commit the Milestone 4 plan update when you want it.

## Context and Orientation

The Video effect lives in `src/Vixen.Modules/Effect/Video/`. `Video.cs` holds class `VixenModules.Effect.Video.Video`, which derives from `PixelEffectBase`. Its serialized settings live in `VideoData.cs` (`VideoData.FileName` is a bare file name such as `clip.mp4`). `VideoDescriptor.cs` declares `public static string ModulePath`, marked `[ModuleDataPath]`; at startup Vixen sets it to the Video module data folder, and `Video.cs` caches it as `private static readonly string VideoPath`.

The property `Video.FileName` uses the editor `VideoPathEditor` (`src/Vixen.Modules/Editor/EffectEditor/Editors/VideoPathEditor.cs`), which shows an open-file dialog and returns the full path the user chose (for example `C:\Users\Public\Videos\clip.mp4`). The setter copies that file into `VideoPath` and stores only `clip.mp4`. During rendering, `SetupRender()` builds `_videoPathAndFilename = Path.Combine(VideoPath, _data.FileName)` and the effect reads only that copy.

"Undo action" means an object on the sequence editor's undo stack that knows how to reverse one edit. When a property is changed in the effect editor docked in the sequence editor, `FormEffectEditor` (`src/Vixen.Modules/Editor/TimedSequenceEditor/Forms/FormEffectEditor.cs`) records the old value returned by the property getter in an `EffectsPropertyModifiedUndoAction` (`src/Vixen.Modules/Editor/TimedSequenceEditor/Undo/EffectsPropertyModifiedUndoAction.cs`). Undo and Redo swap the stored value with the current one by calling the property setter through its `PropertyDescriptor`. For `FileName` the stored value is therefore always a bare name, which the current setter cannot handle (see Surprises & Discoveries).

Unit tests live in `src/Vixen.Tests/` (xUnit v3, implicit usings and nullable enabled). Existing Video tests are in `src/Vixen.Tests/Effect/Video/VideoCacheCleanupTests.cs` (namespace `Vixen.Tests.Effect.Video`), which already references the Video project.

## Plan of Work

Milestone 1 (JIRA only) aligns VIX-4075 with this plan by replacing one Scope bullet and one acceptance criterion and adding a Test plan section. No repository files change.

Milestone 2 adds `src/Vixen.Tests/Effect/Video/VideoFileNameConversionTests.cs`, which tests the new `Video.ConvertPath` helper. The test project will not compile until Milestone 3; that compile failure is the expected test-first result.

Milestone 3 replaces `CopyLocal` with `ConvertPath` in `src/Vixen.Modules/Effect/Video/Video.cs`, makes the `FileName` setter call it, documents both members, runs inspections and the full test suite, and validates Undo and Redo by hand in the sequence editor.

Milestone 4 updates JIRA with the results.

## Milestones

### [ ] Milestone 1: JIRA Issue Specification Sync

Target Model Tier: Low-Reasoning / Fast

Context: JIRA issue `VIX-4075` on site `vixenlights.atlassian.net` (Bug, "Undoing a file change in the Video effect raises a \"file not found\" error"). Use the Atlassian MCP `getJiraIssue` and `editJiraIssue` tools. Do not set Fix Version, do not transition the status, and do not add a comment in this milestone.

Plan of Work: Change as little as possible. The Summary, the first and third Scope bullets, and the first two acceptance criteria already match this plan and stay word for word. Two lines conflict with how the Video effect works and must be replaced: the second Scope bullet says the restored file keeps pointing at the original folder, but the effect always uses Vixen's own copy in its data folder; the third acceptance criterion expects the original folder path and a displayed resolution, but the editor shows only the file name and Video Length. The issue also has no test plan, which `.agents/PLANS.md` requires. Do not reword, reorder, or reformat anything else. Do not change repository files.

Concrete Steps:

First read the live description with `getJiraIssue` (`cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4075"`, `responseContentFormat: "markdown"`). If it no longer contains the two "old" lines below, someone has edited it since 2026-12-29: apply the edits to the current text where they still make sense and do not replace it with the reference text.

Then call `editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4075"`, `contentFormat: "markdown"`, and `fields: { "description": <payload> }`, where the payload is the current description with exactly these three edits.

Edit 1, in "Scope", replace the second bullet:

    old: * The restored file keeps pointing at the folder it was originally chosen from.
    new: * Undo and Redo reuse the copy of the video that Vixen kept when the file was chosen, so they work even if the original file has since been moved or deleted.

Edit 2, in "Acceptance Criteria", replace the third bullet:

    old: * Given the Undo above, when I open the effect, then the file path still points to the original folder and the video duration and resolution are shown.
    new: * Given the Undo above, when the effect is redrawn, then it plays the original video and its Video Length (sec) matches the original video.

Edit 3, append this section after "Acceptance Criteria":

    ## Test plan

    * Unit tests: converting a chosen video path and a previously stored file name into the stored file name, including empty values and an undo/redo round trip after the original files are deleted.
    * Manual, sequence editor: change a Video effect's file, then Undo and Redo, with the original files present and after deleting them; Undo of another Video property still works.

For reference, the resulting description (four-space indentation removed) is:

    ## Summary

    After changing the media file of a Video effect in the sequence editor, choosing Undo shows an application error instead of restoring the previous file. The message says the previous video file cannot be found, and it names a path inside the Vixen program folder rather than the folder the video actually came from. The problem is also present in the current development build, so it is not new.

    ## Scope

    * Undo (and Redo) of a media file change on a Video effect restores the previously selected file without an error.
    * Undo and Redo reuse the copy of the video that Vixen kept when the file was chosen, so they work even if the original file has since been moved or deleted.
    * Undo of other Video effect property changes continues to work as it does today.

    ## Acceptance Criteria

    * Given a Video effect that uses a video file from a folder outside the Vixen program folder, when I select a different file and then choose Undo, then the effect shows the original file again and no error appears.
    * Given the same effect after Undo, when I choose Redo, then the effect shows the newer file again and no error appears.
    * Given the Undo above, when the effect is redrawn, then it plays the original video and its Video Length (sec) matches the original video.

    ## Test plan

    * Unit tests: converting a chosen video path and a previously stored file name into the stored file name, including empty values and an undo/redo round trip after the original files are deleted.
    * Manual, sequence editor: change a Video effect's file, then Undo and Redo, with the original files present and after deleting them; Undo of another Video property still works.

Validation and Acceptance: Read the issue back with `getJiraIssue` and compare it with the reference text above: the Summary, Scope bullets 1 and 3, and acceptance criteria 1 and 2 must be unchanged; the replaced Scope bullet, the replaced acceptance criterion, and the Test plan section must be present. The status must still be In Progress, Fix Version empty, and there must be no new comment. Tick Milestone 1 in `Progress` with a timestamp.

STOP HERE for manual review and commit execution before proceeding. (Only this plan's `Progress` changes in this milestone; no source files change.)

### [ ] Milestone 2: Unit tests (test-first)

Target Model Tier: Low-Reasoning / Fast

Context: Test project `src/Vixen.Tests/Vixen.Tests.csproj` (xUnit v3; `ImplicitUsings` and `Nullable` enabled; already references `src/Vixen.Modules/Effect/Video/Video.csproj`, whose internals are visible to `Vixen.Tests`). Follow the style of `src/Vixen.Tests/Effect/Video/VideoCacheCleanupTests.cs`: file-scoped namespace, tabs, `// Arrange / // Act / // Assert` comments, a unique temporary root per test class deleted in `Dispose()`. Do not modify any production file in this milestone.

Plan of Work: Create one new file, `src/Vixen.Tests/Effect/Video/VideoFileNameConversionTests.cs`, describing the contract of `internal static string ConvertPath(string? path, string moduleDataPath)` on class `VixenModules.Effect.Video.Video`. Because the test namespace `Vixen.Tests.Effect.Video` makes the bare identifier `Video` resolve to that namespace, refer to the effect class through the alias `VideoEffect`.

Concrete Steps: Create the file with exactly this content (remove the four-space indentation; indent with tabs):

    using Xunit;
    using VideoEffect = VixenModules.Effect.Video.Video;

    namespace Vixen.Tests.Effect.Video;

    public sealed class VideoFileNameConversionTests : IDisposable
    {
    	private readonly string _root = Path.Combine(Path.GetTempPath(), $"VIX-4075-{Guid.NewGuid():N}");
    	private readonly string _moduleDataPath;
    	private readonly string _sourcePath;

    	public VideoFileNameConversionTests()
    	{
    		_moduleDataPath = Directory.CreateDirectory(Path.Combine(_root, "ModuleData")).FullName;
    		_sourcePath = Directory.CreateDirectory(Path.Combine(_root, "Source")).FullName;
    	}

    	[Fact]
    	public void ConvertPath_WhenBareFileName_ReturnsNameWithoutCopying()
    	{
    		// Act
    		var result = VideoEffect.ConvertPath("clip.mp4", _moduleDataPath);

    		// Assert
    		Assert.Equal("clip.mp4", result);
    		Assert.Empty(Directory.GetFiles(_moduleDataPath));
    	}

    	[Fact]
    	public void ConvertPath_WhenRootedPathOutsideModuleFolder_CopiesFileAndReturnsName()
    	{
    		// Arrange
    		var source = WriteFile(_sourcePath, "clip.mp4", "source");

    		// Act
    		var result = VideoEffect.ConvertPath(source, _moduleDataPath);

    		// Assert
    		Assert.Equal("clip.mp4", result);
    		Assert.Equal("source", File.ReadAllText(Path.Combine(_moduleDataPath, "clip.mp4")));
    	}

    	[Fact]
    	public void ConvertPath_WhenRootedPathInsideModuleFolder_ReturnsNameWithoutCopying()
    	{
    		// Arrange
    		var existing = WriteFile(_moduleDataPath, "clip.mp4", "existing");

    		// Act
    		var result = VideoEffect.ConvertPath(existing, _moduleDataPath);

    		// Assert
    		Assert.Equal("clip.mp4", result);
    		Assert.Single(Directory.GetFiles(_moduleDataPath));
    		Assert.Equal("existing", File.ReadAllText(existing));
    	}

    	[Theory]
    	[InlineData(null)]
    	[InlineData("")]
    	public void ConvertPath_WhenNullOrEmpty_ReturnsEmpty(string? path)
    	{
    		// Act
    		var result = VideoEffect.ConvertPath(path, _moduleDataPath);

    		// Assert
    		Assert.Equal(string.Empty, result);
    		Assert.Empty(Directory.GetFiles(_moduleDataPath));
    	}

    	[Fact]
    	public void ConvertPath_UndoAndRedoOfFileChange_RestoreStoredNamesAfterOriginalsAreDeleted()
    	{
    		// Arrange: choose a first video, then a second one, then delete the originals.
    		var first = WriteFile(_sourcePath, "first.mp4", "first");
    		var second = WriteFile(_sourcePath, "second.mp4", "second");
    		var original = VideoEffect.ConvertPath(first, _moduleDataPath);
    		var changed = VideoEffect.ConvertPath(second, _moduleDataPath);
    		File.Delete(first);
    		File.Delete(second);

    		// Act: Undo and Redo assign the stored names back.
    		var undone = VideoEffect.ConvertPath(original, _moduleDataPath);
    		var redone = VideoEffect.ConvertPath(changed, _moduleDataPath);

    		// Assert
    		Assert.Equal("first.mp4", undone);
    		Assert.Equal("second.mp4", redone);
    		Assert.Equal("first", File.ReadAllText(Path.Combine(_moduleDataPath, "first.mp4")));
    		Assert.Equal("second", File.ReadAllText(Path.Combine(_moduleDataPath, "second.mp4")));
    	}

    	public void Dispose()
    	{
    		if (Directory.Exists(_root))
    		{
    			Directory.Delete(_root, true);
    		}
    	}

    	private static string WriteFile(string directory, string name, string content)
    	{
    		var path = Path.Combine(directory, name);
    		File.WriteAllText(path, content);
    		return path;
    	}
    }

Then, from the repository root in a Developer PowerShell (full MSBuild is required because the test project depends on C++/CLI projects), build the test target:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m

Validation and Acceptance: The build must fail, and the only errors must be `CS0117: 'Video' does not contain a definition for 'ConvertPath'` in `VideoFileNameConversionTests.cs` (one per call site, eight in total). Any other error means the test file was mistyped; fix the test file, not production code. Record the error lines in `Surprises & Discoveries`. Run the Rider file inspection (`get_file_problems`) on the new file; the unresolved `ConvertPath` is expected, resolve anything else. Tick Milestone 2 in `Progress`. When committing, follow `.agents/skills/commit-msg/SKILL.md` (prefix `VIX-4075`); print the message, do not commit unless asked.

STOP HERE for manual review and commit execution before proceeding.

### [ ] Milestone 3: Video effect accepts its own stored file name

Target Model Tier: Mid-Reasoning

Context: Only `src/Vixen.Modules/Effect/Video/Video.cs` changes (file has `#nullable enable`; tabs; LF line endings). Read the `FileName` property (around line 215) and `CopyLocal` (around line 548) first. Before editing, run Gortex `change(operation:"impact")` on `VixenModules.Effect.Video.Video.FileName` and `Video.CopyLocal`; `CopyLocal` has exactly one caller, the `FileName` setter. Use `.agents/skills/csharp-docs/SKILL.md` for the XML documentation, because the behavior of the public `FileName` property changes.

Plan of Work: Delete the private `CopyLocal(string path)` method and add, in the same place, the internal static helper below. Change the `FileName` setter from `_data.FileName = CopyLocal(value);` to `_data.FileName = ConvertPath(value, VideoPath);`, leaving the other setter lines (`IsDirty`, `_getNewVideoInfo`, `_processVideo`, `OnPropertyChanged()`) unchanged. Add an XML `<summary>` to `FileName` (it has none today). Do not change anything else in the file; in particular keep the Video Quality reset in `GetVideoInformation()` (see Decision Log).

The helper, to be placed where `CopyLocal` was (remove the four-space indentation; indent with tabs):

    /// <summary>
    /// Converts a value assigned to <see cref="FileName"/> into the bare file name the effect stores.
    /// </summary>
    /// <param name="path">
    /// Either a full path chosen by the user, or a bare file name previously stored by the effect,
    /// for example one restored by Undo or Redo in the sequence editor.
    /// </param>
    /// <param name="moduleDataPath">The Video module data folder that holds the effect's copy of each video.</param>
    /// <returns>
    /// The bare file name, or <see cref="string.Empty"/> when <paramref name="path"/> is <see langword="null"/> or empty.
    /// </returns>
    /// <remarks>
    /// A rooted path outside <paramref name="moduleDataPath"/> is copied into it, overwriting a file of the same name.
    /// A bare file name is returned unchanged and nothing is copied, because the video is already in the module data folder.
    /// </remarks>
    /// <exception cref="FileNotFoundException"><paramref name="path"/> is rooted and the file does not exist.</exception>
    internal static string ConvertPath(string? path, string moduleDataPath)
    {
    	if (string.IsNullOrEmpty(path))
    	{
    		return string.Empty;
    	}

    	if (!Path.IsPathRooted(path))
    	{
    		return path;
    	}

    	string name = Path.GetFileName(path);
    	string destPathFilename = Path.Combine(moduleDataPath, name);
    	if (path != destPathFilename)
    	{
    		File.Copy(path, destPathFilename, true);
    	}

    	return name;
    }

The summary for `FileName`, placed directly above the existing attributes:

    /// <summary>
    /// Gets or sets the name of the video file, relative to the Video module data folder.
    /// </summary>
    /// <remarks>
    /// Assigning a full path copies that video into the module data folder and stores its file name.
    /// Assigning a bare file name, such as the value this property returned earlier, stores it unchanged.
    /// </remarks>

Concrete Steps: From the repository root in a Developer PowerShell:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/" --filter "FullyQualifiedName~VideoFileNameConversionTests"
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

Expect the build to succeed with no new warnings in `Video.cs`, the filtered run to report 6 passed, 0 failed, and the full run to report 0 failed (record the total). Run Rider file inspections (`get_file_problems`) on `Video.cs` and resolve warnings only on changed lines. Run Gortex `change(operation:"detect")`, then `tests`, `guards`, and `contract` on the returned symbol IDs, and note anything unexpected.

Then build Release (`msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m`), launch `Release/Output/VixenApplication.exe` with a profile that has a pixel matrix, and verify by hand. Put two short video files, `first.mp4` and `second.mp4`, in a folder outside the Vixen program folder, for example `C:\Users\Public\Videos\VIX-4075\`.

    Scenario A (Undo/Redo with originals present):
      1. Open a sequence, add a Video effect on the matrix, open it in the Effect Editor.
      2. Choose first.mp4 for Filename. Wait for the effect to render; note Video Length (sec).
      3. Choose second.mp4. Wait for it to render.
      4. Ctrl+Z. Expect: no error dialog; Filename shows first.mp4; the effect re-renders the first video
         and Video Length (sec) equals the value noted in step 2.
      5. Ctrl+Y. Expect: no error dialog; Filename shows second.mp4 and the second video renders.
    Scenario B (originals deleted): repeat A, but delete the VIX-4075 folder after step 3. Expect the same results.
    Scenario C (other properties): change Video Quality, then Ctrl+Z. Expect the previous value returns with no error.
      Correction (2026-12-29): `Video Quality` is only shown when the effect targets locations (`UpdateQualityAttribute`), so for string targets use another visible property, for example Rotate Video, and expect the same result. Rotate Video was used for this check and passed.

Note: after an Undo or Redo of Filename, Video Quality resets to 50 once the effect re-renders; this is existing behavior for every file change and is not a failure.

Validation and Acceptance: build succeeds; 6 new tests pass and the full suite has 0 failures; inspections clean on changed lines; Scenarios A, B and C pass. Record results and timestamps in `Progress` and any surprise in `Surprises & Discoveries`. Output a commit message following `.agents/skills/commit-msg/SKILL.md` (prefix `VIX-4075`); do not commit unless asked.

STOP HERE for manual review and commit execution before proceeding.

### [ ] Milestone 4: Final JIRA alignment and validation comment

Target Model Tier: Low-Reasoning / Fast

Context: JIRA issue `VIX-4075` on `vixenlights.atlassian.net`. Use `editJiraIssue` only if needed and `addOrEditJiraIssueComment`. Do not set Fix Version and do not transition the status.

Plan of Work: Only if a requirement, acceptance criterion, or test step changed during Milestones 2 and 3 (check the Decision Log), edit just the affected lines of the description, preserving everything else verbatim as in Milestone 1. Otherwise leave the description alone. Then add a user-facing validation comment.

Concrete Steps: Call `addOrEditJiraIssueComment` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4075"`, `contentFormat: "markdown"`, and this body, filling in the bracketed values from `Progress`:

    ## Validation

    **Cause:** Undo and Redo hand the Video effect back the file name it had stored, but the effect treated every value as a new file to copy and looked for it in the Vixen program folder. The effect now recognizes its own stored file name and reuses the copy it already keeps.

    * Unit tests: 6 new tests pass; full suite [N] passed, 0 failed.
    * Manual: changing a Video effect's file and then using Undo and Redo restores each video with no error, including after the original files were deleted; Video Length matches the restored video; Undo of other Video settings still works.

Validation and Acceptance: Read the issue back; the comment is present, the description is unchanged unless a Decision Log entry required an edit, status and Fix Version are unchanged. Tick Milestone 4 and write `Outcomes & Retrospective`.

STOP HERE for manual review and commit execution before proceeding. (Only this plan changes; no source files change.)

## Concrete Steps

All commands run from the repository root `C:\Dev\Vixen-wt1` (or wherever the repository is checked out) in a Developer PowerShell for Visual Studio, so that `msbuild` is on the path.

    git status                       # expect only the files named by the current milestone
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

Update this section with actual transcripts as milestones complete.

## Validation and Acceptance

The change is accepted when, in the sequence editor, changing a Video effect's file and then pressing Undo restores the previous file with no error dialog, Redo restores the newer file with no error dialog, both still work after the original video files are deleted, the restored effect renders the right video with a matching Video Length (sec), and Undo of other Video settings is unaffected. The new `VideoFileNameConversionTests` fail to compile before Milestone 3 (test-first) and all 6 pass afterwards, and the full `Vixen.Tests` suite reports 0 failed.

## Idempotence and Recovery

The JIRA edits are idempotent if applied to the text they expect; Milestone 1 tells the executor to re-read first. The tests use a unique temporary folder per test class and delete it in `Dispose()`. The production change is a single-file edit that `git restore src/Vixen.Modules/Effect/Video/Video.cs` fully reverts. The manual scenarios copy videos into the profile's Video module data folder; that is the normal behavior of the effect and needs no cleanup.

## Artifacts and Notes

The failing call path, for reference:

    FormEffectEditor (records e.OldValue = "first.mp4")
      -> EffectsPropertyModifiedUndoAction.Undo()
        -> PropertyDescriptor.SetValue(video, "first.mp4")
          -> Video.FileName set -> CopyLocal("first.mp4")
            -> File.Copy("first.mp4", "<module data>\first.mp4", true)
              -> FileNotFoundException: Could not find file '<program folder>\first.mp4'

## Interfaces and Dependencies

No new types, packages, or projects. At the end of Milestone 3, `src/Vixen.Modules/Effect/Video/Video.cs` contains, in class `VixenModules.Effect.Video.Video`:

    internal static string ConvertPath(string? path, string moduleDataPath)

and no longer contains `private string CopyLocal(string path)`. The public `FileName` property keeps its signature, attributes, and editor; only its setter body (one line) and XML documentation change.
