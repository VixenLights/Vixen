# Release audio player resources deterministically and guard the default-device lookup (VIX-4073)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds.

This document must be maintained in accordance with `.agents/PLANS.md` (path from the repository root).

## Purpose / Big Picture

When Vixen loads an audio file for a sequence, its audio player opens the file, decodes the whole file into memory, and creates a native tempo/pitch processor called SoundTouch. Today none of these is released when the player is closed: the file stays locked, the decoded audio stays in memory, and the native SoundTouch instance stays allocated until the .NET garbage collector happens to finalize them. Users who open and close several large sequences see memory climb and cannot rename or delete an audio file that Vixen has loaded. Separately, when Windows changes its default audio device and there is no render device left at all, one notification handler calls a Windows API that throws, and that exception is not caught.

After this change, the audio file is released as soon as it has been decoded into memory (so it can be renamed or deleted while the sequence is open), the decoded audio and the native processor are released as soon as the player is disposed, and a default-device change with no device present is handled quietly with no device marked as default. You can see it working by running the new unit tests (they fail before the change and pass after) and by the manual checks in Milestone 5.

## Progress

- [x] (2026-12-28) Analysis: read the issue, the audio player sources, the existing tests and the VIX-4069 plan; wrote this ExecPlan.
- [x] (2026-12-28) Milestone 1: JIRA issue specification sync (corrected the VIX-4073 description to match the findings).
- [x] (2026-12-28) Milestone 2: Unit tests written first (TDD); baseline audio filter had 25 passing tests, and after adding the 10 tests 27 passed and 8 failed as expected; no production change.
- [x] (2026-12-28) Milestone 3: CachedSoundSource overrides Dispose(bool). Removed the hiding `Dispose` methods, the `IDisposable` re-declaration and the finalizer. Release build succeeded; audio tests: 35 total, 30 passed, 5 failed as expected (3 `MarkDefaultDevice_*`, `CreateCache_ReleasesSourceFile`, `Dispose_ReleasesCachedSoundSource`). Rider inspection: no problems.
- [x] (2026-12-28) Milestone 4: SoundTouchSource is IDisposable with use-after-dispose guards; CoreAudioPlayer has CreateCache and ReleaseFileResources, a rewritten GetCodec/CloseFile/CleanupPlayback (output disposed first), and CleanUpWaveSource is deleted. Release build succeeded; audio tests: 35 total, 32 passed, 3 failed as expected (the `MarkDefaultDevice_*` tests, which need Milestone 5). Gortex edit was unavailable (worktree view still building), so native Edit was used.
- [x] (2026-12-28) Milestone 5 code: added `AudioOutputManager.MarkDefaultDevice` and guarded `UpdateDefaultAudioDevice` with try/catch. Incremental Release build of `Vixen_Tests` succeeded; full suite: 1333 total, 1333 passed, 0 failed (baseline 1323 + 10 new). Rider inspection: no problems. Not run: full `-t:Rebuild` of the solution.
- [x] (2026-12-28) Milestone 5 manual checks, run by the user in a Release build: (a) memory after repeated open/close: pass. Task Manager showed delayed reductions, consistent with lazy garbage collection (MemoryStream.Dispose makes the buffer collectable but does not free it). A full dump of the idle process (dotnet-dump, `dumpheap -live -stat`) showed 0 reachable CoreAudioPlayer, CachedSoundSource, SoundTouchSource, SoundTouch and AudioFileReader instances; 2 of each remained in the heap as uncollected garbage (918 MB of 1.23 GB heap unreachable, about 166 MB of it decoded audio buffers) and the finalization queue was empty. Not checked: whether the 2 remaining SoundTouch objects had their finalizers suppressed; (b) rename while open: pass; (c) MP3/WAV/AIFF/OGG play, pause, resume, seek, stop and speed change: pass; (d) device removal and re-enable: pass.
- [x] (2026-12-28) Milestone 6: JIRA final sync. The delivered work matched the Milestone 1 description, so the description was not changed. Posted the validation comment (id 40706) on VIX-4073. Status (New Ticket) and Fix Version (empty) unchanged.

## Surprises & Discoveries

- Observation: the issue says the Dispose calls on the wave source and speed control are "commented out", which suggests uncommenting them. They cannot be uncommented: `_waveSource` is typed `IWaveProvider` (it holds NAudio's `SampleToWaveProvider16/24` or `SampleToWaveProvider`, which have no Dispose), and `SoundTouchSource` does not implement `IDisposable`.
  Evidence: `src/Vixen.Common/AudioPlayer/SampleProvider/SoundTouchSource.cs` declares `internal sealed class SoundTouchSource : ISampleProvider`; `src/Vixen.Common/AudioPlayer/Extensions.cs` `ToWaveSourceProvider` returns those NAudio converter types.
- Observation: `SoundTouchSource` owns a `SoundTouch.SoundTouch` instance, which wraps a native handle (`soundtouch_createInstance`) and is `IDisposable` with a finalizer. The issue does not mention this third per-file resource.
  Evidence: `src/Vixen.Common/AudioPlayer/SoundTouch/SoundTouch.cs`, `DestroyInstance()` and `~SoundTouch()`.
- Observation: a `CoreAudioPlayer` cannot "load another file". `Filename` is a get-only property set in the constructor. `GetCodec` overwrites `_cachedSoundSource` only when the player reloads its own file, which happens when `Play` is called after `Dispose` (or after a failed load) because `InitializeDevice` calls `Load()` whenever `_waveSource` is null. The only production creator, `Audio.LoadMedia` in `src/Vixen.Modules/Media/Audio/Audio.cs`, sets `_audioSystem = null` right after `Dispose()`, so this path is latent.
  Evidence: `CoreAudioPlayer.InitializeDevice`, `Audio.cs` lines 189-194 and 242.
- Observation: disposing `CachedSoundSource` through `IDisposable` already works, because the class re-declares `IDisposable` in its base list (`: WaveStream, IDisposable`). That re-implementation maps `IDisposable.Dispose` to the hiding `public new void Dispose()`. The broken paths are a `Stream`- or `WaveStream`-typed reference and `Close()`. Those run `Stream.Dispose()` → `Close()` → the virtual `Dispose(bool)`, which the class does not override.
  Evidence: `src/Vixen.Common/AudioPlayer/Source/CachedSoundSource.cs`; the existing test `Read_AfterDispose_ThrowsObjectDisposedException` passes because it calls `Dispose()` on the concrete type.
- Observation: the VIX-4069 plan recorded that NAudio's `WasapiPlayer.Dispose` skips joining its playback thread only when called on that thread (from a `PlaybackStopped` handler). From any other thread it waits for the playback thread to end. So the audio output must be disposed before the decoded audio and the native SoundTouch instance are released, or the playback thread could read freed memory.
  Evidence: `docs/plans/general/vix-4069-naudio-3-upgrade.md`, Progress entry for Milestone 4.
- Observation: the native SoundTouch DLL is not copied by `src/Vixen.Common/AudioPlayer/AudioPlayer.csproj`, and no existing test constructs `SoundTouchSource`. Unit tests must therefore avoid creating `SoundTouchSource` (and so must not call `CoreAudioPlayer.GetCodec` or its constructor).
- Observation: `src/Vixen.Common/AudioPlayer` has no `InternalsVisibleTo`. The existing `CoreAudioPlayerOwnershipTests` reach private members by reflection and build players with `RuntimeHelpers.GetUninitializedObject`. The new tests follow the same pattern.

## Decision Log

- Decision: release the `AudioFileReader` immediately after `CachedSoundSource` copies it, in a new private static helper `CreateCache(string fileName)`.
  Rationale: nothing reads the reader after caching; releasing it early also frees the file lock while the sequence is open. A static helper is a seam the tests can reach by reflection without touching the native SoundTouch DLL.
  Date/Author: 2026-12-28 / Claude (analysis).
- Decision: make `SoundTouchSource` implement `IDisposable` and dispose its `SoundTouch` instance.
  Rationale: it is the only owner of the native handle. The class is `internal sealed`, so this does not change the public API.
  Date/Author: 2026-12-28 / Claude (analysis).
- Decision: in `CoreAudioPlayer.CleanupPlayback`, dispose the audio output first, then release the per-file resources, and set the per-file fields to null.
  Rationale: `WasapiPlayer.Dispose` waits for the playback thread when called from another thread (see Surprises). Clearing the fields makes `Duration`, `Position` and `NumberSamples` return zero after disposal instead of reading a disposed stream, and makes a later reload start clean.
  Date/Author: 2026-12-28 / Claude (analysis).
- Decision: in `CachedSoundSource`, override `protected Dispose(bool)`, remove the hiding `new` methods, the redundant `IDisposable` re-declaration and the finalizer.
  Rationale: this is the standard Stream disposal pattern, so every path (`Dispose()`, `Close()`, `using`, `IDisposable`) reaches one method. The class holds only managed resources (a `MemoryStream`), so the finalizer serves no purpose. The public surface is unchanged: `Dispose()` is still available, inherited from `Stream`.
  Date/Author: 2026-12-28 / Claude (analysis).
- Decision: extract the default-flag update in `AudioOutputManager` into a private static helper `MarkDefaultDevice(IEnumerable<AudioDevice> devices, string defaultDeviceId)` and test it by reflection.
  Rationale: `AudioOutputManager` creates a COM device enumerator in its constructor and cannot be built in a unit test. The pure helper carries the new "no default" behavior.
  Date/Author: 2026-12-28 / Claude (analysis).
- Decision: Milestone 1 only corrects statements in the existing VIX-4073 description that the analysis disproved or refined. It keeps the existing technical style and structure.
  Rationale: explicit user instruction ("milestone 1 only makes necessary changes to the issue to keep it in line with your findings").
  Date/Author: 2026-12-28 / user.
- Decision: testing strategy is TDD (test-first). All seams either exist today (`CachedSoundSource`, the `CoreAudioPlayer` private fields and `Dispose`) or are private static helpers that the test locates by name, failing with a clear assertion until the helper exists.
  Rationale: the logic under test is pure non-UI C#; no WinForms control is involved.
  Date/Author: 2026-12-28 / Claude (analysis).

## Outcomes & Retrospective

Milestones 1-5 code are complete. The 10 new tests failed or were missing before the fix (8 failed) and all pass now; the full suite is 1333 passed, 0 failed. The audio file is released once decoded, the cache and SoundTouch instance are released on dispose (after the audio output), `CachedSoundSource` releases its cache on every disposal path, and `UpdateDefaultAudioDevice` no longer throws when no render device exists. Gortex `edit` was unavailable while the worktree view was building, so Milestones 4 and 5 used native edits. Remaining: the manual checks in Milestone 5 and Milestone 6 (JIRA sync).

## Context and Orientation

Vixen is a Windows desktop application (.NET 10) for sequencing light shows to music. Audio playback lives in the project `src/Vixen.Common/AudioPlayer/AudioPlayer.csproj`, namespace `Common.AudioPlayer`. It uses the NAudio library (version 3.4, upgraded in VIX-4069). The relevant files are:

- `src/Vixen.Common/AudioPlayer/CoreAudioPlayer.cs`: the player. `PlayerFactory.CreateNew(fileName)` creates it with the internal constructor, which calls `Load()` → `OpenFile()` → `GetCodec()`. `GetCodec` builds the "pipeline": an `AudioFileReader` (opens and decodes the file), a `CachedSoundSource` (copies the entire decoded audio into a `MemoryStream`), a `SoundTouchSource` (tempo/rate change using the native SoundTouch library), and finally an NAudio sample-to-wave converter stored in `_waveSource`. The audio output device (`_soundOut`, an NAudio `IWavePlayer`, in practice a `WasapiPlayer`) plays `_waveSource`. `Dispose()` calls `CleanupPlayback()`, which calls `CleanUpWaveSource()` (today it only sets `_waveSource = null`) and then `CleanupSoundOut()` (disposes the output under `_soundOutLock`). `CloseFile()` is called when `OpenFile` fails, and also only nulls `_waveSource`.
- `src/Vixen.Common/AudioPlayer/Source/CachedSoundSource.cs`: `public sealed class CachedSoundSource : WaveStream, IDisposable`. It holds `private readonly Stream _cache` (a `MemoryStream`), with `public new void Dispose()`, `private new void Dispose(bool)`, a finalizer, and `CheckForDisposed()`, which `Read` and the `Position` setter call.
- `src/Vixen.Common/AudioPlayer/SampleProvider/SoundTouchSource.cs`: `internal sealed class SoundTouchSource : ISampleProvider` with `private SoundTouch.SoundTouch _soundTouch` and `private readonly object _lockObject`. `Read(Span<float>)` uses the native instance under `_lockObject` unless tempo and rate are both 1, in which case it reads straight from the source (`PassThroughRead`). The `Tempo`, `Rate` and `SetPitch` setters call the native instance.
- `src/Vixen.Common/AudioPlayer/SoundTouch/SoundTouch.cs`: wraps the native handle. Its `Dispose()` destroys the handle and suppresses the finalizer.
- `src/Vixen.Common/AudioPlayer/FileReader/AudioFileReader.cs`: `WaveStream` that opens the file (`WaveFileReader`, `MediaFoundationReader`, `AiffFileReader` or `VorbisWaveReader`). Its `Dispose(bool)` disposes the inner reader, which releases the file.
- `src/Vixen.Common/AudioPlayer/AudioOutputManager.cs`: singleton that tracks output devices. `AudioOutputList` is an `ObservableCollection<AudioDevice>`. `GetAudioOutput` and `RefreshAudioOutputProxy` wrap `_mmDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)` in try/catch, because it throws when no render device exists. `UpdateDefaultAudioDevice` does not, and then dereferences `.ID`. That method is called from `_mmNotificationClient_DefaultDeviceChanged`, which NAudio raises on a COM worker thread (the client is created with `useSynchronizationContext: false`).
- `src/Vixen.Common/AudioPlayer/AudioDevice.cs`: `public class AudioDevice(string deviceFriendlyName, string deviceId, bool isDefault = false)` with settable `Id` and `IsDefault`.
- `src/Vixen.Modules/Media/Audio/Audio.cs`: the only production consumer. It creates the player in `LoadMedia` and calls `Stop()`, `Dispose()` and then `_audioSystem = null` when media is unloaded.
- Tests: `src/Vixen.Tests/AudioPlayer/` (xUnit). `AudioTestSupport.cs` provides `TempAudioDirectory` (a temporary folder deleted on dispose) and `AudioTestFiles.WritePcm16Wav(directory, samples, channels)` plus `AudioTestFiles.StereoPcm16Samples` (four stereo 16-bit frames = 16 bytes). `CachedSoundSourceTests.cs` and `CoreAudioPlayerOwnershipTests.cs` show the conventions: file-scoped namespace `Vixen.Tests.AudioPlayer`, tabs, XML doc on each test, reflection via `BindingFlags.Instance | BindingFlags.NonPublic`, and uninitialized players via `RuntimeHelpers.GetUninitializedObject` with `_soundOutLock` set to `new Lock()`.

Terms: "dispose" means calling `Dispose()` to release a resource now instead of waiting for the garbage collector. "Finalizer" is a `~ClassName()` method the garbage collector runs eventually. "Hiding" (`new` modifier) declares a method with the same name as a base-class method without overriding it, so calls through a base-typed reference still run the base method. "TDD" means writing the tests first and watching them fail before changing production code. "Seam" means a place where a test can reach the logic without the rest of the system (here, private static helpers called by reflection).

Build and test commands (from the repository root, PowerShell). The test project depends on C++/CLI projects, so it must be built with full MSBuild before `dotnet test`:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

To run only the audio tests, append `--filter "FullyQualifiedName~Vixen.Tests.AudioPlayer"`. Full rebuild:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

Code intelligence: this repository is indexed by Gortex (MCP server `gortex`). Before editing a symbol, call `change(operation:"impact")`; edit with Gortex `edit`; after editing, call `change(operation:"detect")` and then `change` with `tests`, `guards` and `contract` on the returned symbol IDs. Rider MCP is also available. Every code-modifying milestone must run Rider file inspections (`mcp__rider__get_file_problems` on each touched file) and fix only the warnings in lines it changed.

## Plan of Work

### Milestone 1 — JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

Scope: correct the VIX-4073 description so that it matches the analysis. Change only what the findings require: the inaccurate statements in problems 1 and 2, the requirement for the SoundTouch processor and disposal order, the acceptance criteria that described an impossible scenario ("opens another file") or a weaker outcome than the fix gives (file released only on dispose), and the test plan entries that follow from those. Problem 3 and the "no change" requirement stay as they are. No repository files change, so skip `git status` and `commit-msg`. Do not change the summary, status or Fix Version (leave Fix Version empty).

Concrete steps: call `mcp__atlassian__editJiraIssue` with `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4073`, markdown content format, and the description set to the payload below, copied without the four-space indentation. Keep the summary `Fix audio player disposal leaks and unguarded default-device lookup`.

    ## Summary

    Three problems in Vixen's audio player code were found during the NAudio 3 upgrade (VIX-4069). They existed before that work and were left out of it to keep that change focused.

    1. CoreAudioPlayer never disposes the objects it creates for a loaded file. GetCodec creates an AudioFileReader (which holds the open file), a CachedSoundSource (which holds the whole decoded file in a MemoryStream) and a SoundTouchSource (which owns a native SoundTouch instance). The reader is no longer needed once CachedSoundSource has copied it, but it is never disposed. CloseFile, CleanUpWaveSource and Dispose only set \_waveSource to null. The commented-out Dispose calls cannot simply be restored, because neither \_waveSource (an NAudio sample-to-wave converter) nor SoundTouchSource implements IDisposable. The file handle, the decoded audio and the native SoundTouch instance stay allocated until the garbage collector finalizes them. When a player reloads its file (Play after Dispose, or after a failed load), GetCodec overwrites \_cachedSoundSource and \_speedControl without disposing the previous ones.
    2. CachedSoundSource declares "public new void Dispose()" and "private new void Dispose(bool)". These hide the Stream disposal methods instead of overriding them. Disposing through a Stream or WaveStream reference, or through Close(), runs the base version, which does not dispose the internal MemoryStream or set the disposed flag. Disposing through IDisposable or the concrete type works today only because the class re-declares IDisposable.
    3. AudioOutputManager.UpdateDefaultAudioDevice calls GetDefaultAudioEndpoint with no exception handling and dereferences the result. GetAudioOutput and RefreshAudioOutputProxy already catch the exception and treat it as no default device. UpdateDefaultAudioDevice runs from the default-device-changed handler, which is raised on a COM worker thread, so an unhandled exception there could terminate the process. This has not been reproduced.

    ## Requirements

    * Dispose the AudioFileReader as soon as CachedSoundSource has copied it.
    * Make SoundTouchSource disposable so that its native SoundTouch instance is released.
    * In CoreAudioPlayer, dispose the CachedSoundSource and SoundTouchSource and clear the per-file fields when the file is closed or reloaded or the player is disposed. Dispose the audio output before these, so the playback thread never reads released data.
    * Make CachedSoundSource override Dispose(bool) instead of hiding the Dispose methods, so every disposal path releases the cache.
    * Guard GetDefaultAudioEndpoint in UpdateDefaultAudioDevice the same way the other call sites do, and clear the default flag on all devices when there is no default.
    * No change to playback behavior, preferences or public API beyond the disposal fix.

    ## Acceptance Criteria

    * Given a CachedSoundSource, when it is disposed through Stream, WaveStream, IDisposable or Close(), then later reads throw ObjectDisposedException.
    * Given a CoreAudioPlayer that has loaded a file, then the source file can be deleted or renamed while the player is still open.
    * Given a CoreAudioPlayer that has loaded a file, when the player is disposed, then its decoded audio cache and SoundTouch processor are released and its Duration reports zero.
    * Given no active render device, when the default device changes, then no exception is thrown and the device list shows no default.
    * Given the unit test suite is run, then all tests pass, including the new tests.

    ## Test Plan

    * Unit tests (xUnit, src/Vixen.Tests/AudioPlayer): CachedSoundSource disposal through Stream, WaveStream, IDisposable and Close(); AudioFileReader released after caching (the source file can be deleted); CoreAudioPlayer disposal releases the cache and disposes the audio output first; default-device flag update with a matching, an unknown and no default device.
    * Manual: play and stop several large files in the Timed Sequence Editor, including a changed playback speed, and check the process memory and file locks; rename an audio file while its sequence is open; remove the last audio output device while Vixen is open and confirm there is no crash.

Validation and acceptance: read VIX-4073 back with `mcp__atlassian__getJiraIssue` (view `evidence`). Confirm that the four sections match the payload, that the summary is unchanged, that Fix Version is empty and that the status is unchanged (New Ticket). Mark Milestone 1 done in `Progress`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Unit tests first (TDD)

Target Model Tier: Low-Reasoning / Fast

Scope: add ten tests. Do not modify any production file in this milestone. Before adding them, run the audio test filter and record the current passing count in `Progress` (VIX-4069 left the full suite at 1323 passed).

Step 1. Append these four tests inside the existing class `CachedSoundSourceTests` in `src/Vixen.Tests/AudioPlayer/CachedSoundSourceTests.cs` (namespace `Vixen.Tests.AudioPlayer`; the existing usings `Common.AudioPlayer.Source`, `NAudio.Wave` and `Xunit` are sufficient):

    /// <summary>
    /// Verifies disposing through a Stream reference releases the cache.
    /// </summary>
    [Fact]
    public void Dispose_ThroughStreamReference_ReleasesCache()
    {
    	using var source = new WaveFileReader(WriteStereoWav());
    	var cached = new CachedSoundSource(source);
    	Stream stream = cached;

    	stream.Dispose();

    	Assert.Throws<ObjectDisposedException>(() => cached.Read(new byte[4], 0, 4));
    }

    /// <summary>
    /// Verifies disposing through a WaveStream reference releases the cache.
    /// </summary>
    [Fact]
    public void Dispose_ThroughWaveStreamReference_ReleasesCache()
    {
    	using var source = new WaveFileReader(WriteStereoWav());
    	var cached = new CachedSoundSource(source);
    	WaveStream waveStream = cached;

    	waveStream.Dispose();

    	Assert.Throws<ObjectDisposedException>(() => cached.Read(new byte[4], 0, 4));
    }

    /// <summary>
    /// Verifies Close releases the cache.
    /// </summary>
    [Fact]
    public void Close_ReleasesCache()
    {
    	using var source = new WaveFileReader(WriteStereoWav());
    	var cached = new CachedSoundSource(source);

    	cached.Close();

    	Assert.Throws<ObjectDisposedException>(() => cached.Read(new byte[4], 0, 4));
    }

    /// <summary>
    /// Verifies disposing through IDisposable releases the cache.
    /// </summary>
    [Fact]
    public void Dispose_ThroughIDisposable_ReleasesCache()
    {
    	using var source = new WaveFileReader(WriteStereoWav());
    	var cached = new CachedSoundSource(source);
    	IDisposable disposable = cached;

    	disposable.Dispose();

    	Assert.Throws<ObjectDisposedException>(() => cached.Read(new byte[4], 0, 4));
    }

Step 2. Create `src/Vixen.Tests/AudioPlayer/CoreAudioPlayerDisposalTests.cs`:

    using System.Reflection;
    using System.Runtime.CompilerServices;
    using Common.AudioPlayer;
    using Common.AudioPlayer.Source;
    using NAudio.Wave;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Verifies that the audio player releases its per-file resources.
    /// </summary>
    public sealed class CoreAudioPlayerDisposalTests : IDisposable
    {
    	private readonly TempAudioDirectory _directory = new();

    	/// <inheritdoc />
    	public void Dispose() => _directory.Dispose();

    	private string WriteStereoWav() =>
    		AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2);

    	/// <summary>
    	/// Verifies that building the cache releases the source file.
    	/// </summary>
    	[Fact]
    	public void CreateCache_ReleasesSourceFile()
    	{
    		var path = WriteStereoWav();
    		var method = typeof(CoreAudioPlayer).GetMethod("CreateCache", BindingFlags.Static | BindingFlags.NonPublic);
    		Assert.True(method != null, "CoreAudioPlayer.CreateCache(string) does not exist yet.");

    		using var cache = (CachedSoundSource) method!.Invoke(null, [path])!;
    		File.Delete(path);

    		Assert.False(File.Exists(path));
    		// AudioFileReader converts to 32-bit float: 4 stereo frames * 2 channels * 4 bytes.
    		Assert.Equal(32, cache.Length);
    	}

    	/// <summary>
    	/// Verifies that disposing the player releases the cache and resets the duration.
    	/// </summary>
    	[Fact]
    	public void Dispose_ReleasesCachedSoundSource()
    	{
    		var player = CreateUninitializedPlayer();
    		using var source = new WaveFileReader(WriteStereoWav());
    		var cache = new CachedSoundSource(source);
    		SetField(player, "_cachedSoundSource", cache);

    		player.Dispose();

    		Assert.Null(GetField(player, "_cachedSoundSource"));
    		Assert.Equal(TimeSpan.Zero, player.Duration);
    		Assert.Throws<ObjectDisposedException>(() => cache.Read(new byte[4], 0, 4));
    	}

    	/// <summary>
    	/// Verifies that the audio output is disposed while the cache is still readable.
    	/// </summary>
    	[Fact]
    	public void Dispose_DisposesOutputBeforeReleasingCache()
    	{
    		var player = CreateUninitializedPlayer();
    		using var source = new WaveFileReader(WriteStereoWav());
    		var cache = new CachedSoundSource(source);
    		var cacheReadableWhenOutputDisposed = false;
    		var output = new CallbackWavePlayer(() =>
    		{
    			cache.Position = 0;
    			cacheReadableWhenOutputDisposed = cache.Read(new byte[4], 0, 4) == 4;
    		});
    		SetField(player, "_cachedSoundSource", cache);
    		SetField(player, "_soundOut", output);

    		player.Dispose();

    		Assert.Equal(1, output.DisposeCount);
    		Assert.True(cacheReadableWhenOutputDisposed);
    	}

    	private static CoreAudioPlayer CreateUninitializedPlayer()
    	{
    		var player = (CoreAudioPlayer) RuntimeHelpers.GetUninitializedObject(typeof(CoreAudioPlayer));
    		SetField(player, "_soundOutLock", new Lock());
    		return player;
    	}

    	private static object? GetField(object target, string fieldName)
    	{
    		var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!;
    		return field.GetValue(target);
    	}

    	private static void SetField(object target, string fieldName, object? value)
    	{
    		var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!;
    		field.SetValue(target, value);
    	}

    	private sealed class CallbackWavePlayer(Action onDispose) : IWavePlayer
    	{
    		public int DisposeCount { get; private set; }
    		public float Volume { get; set; }
    		public WaveFormat OutputWaveFormat => WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
    		public PlaybackState PlaybackState => PlaybackState.Stopped;
    		public event EventHandler<StoppedEventArgs>? PlaybackStopped { add { } remove { } }

    		public void Dispose()
    		{
    			DisposeCount++;
    			onDispose();
    		}

    		public void Init(IWaveProvider waveProvider)
    		{
    		}

    		public void Pause()
    		{
    		}

    		public void Play()
    		{
    		}

    		public void Stop()
    		{
    		}
    	}
    }

Step 3. Create `src/Vixen.Tests/AudioPlayer/AudioOutputManagerDefaultDeviceTests.cs`:

    using System.Reflection;
    using Common.AudioPlayer;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Verifies how the default flag is applied to the output device list.
    /// </summary>
    public sealed class AudioOutputManagerDefaultDeviceTests
    {
    	/// <summary>
    	/// Verifies that only the device matching the default id is flagged.
    	/// </summary>
    	[Fact]
    	public void MarkDefaultDevice_MatchingId_FlagsOnlyThatDevice()
    	{
    		var devices = CreateDevices();

    		InvokeMarkDefaultDevice(devices, "b");

    		Assert.Equal(new[] { false, false, true }, devices.Select(x => x.IsDefault));
    	}

    	/// <summary>
    	/// Verifies that an unknown default id clears every flag.
    	/// </summary>
    	[Fact]
    	public void MarkDefaultDevice_UnknownId_ClearsAllFlags()
    	{
    		var devices = CreateDevices();

    		InvokeMarkDefaultDevice(devices, "missing");

    		Assert.All(devices, x => Assert.False(x.IsDefault));
    	}

    	/// <summary>
    	/// Verifies that no default device clears every flag.
    	/// </summary>
    	[Fact]
    	public void MarkDefaultDevice_NoDefault_ClearsAllFlags()
    	{
    		var devices = CreateDevices();

    		InvokeMarkDefaultDevice(devices, null);

    		Assert.All(devices, x => Assert.False(x.IsDefault));
    	}

    	private static List<AudioDevice> CreateDevices() =>
    	[
    		new AudioDevice("Windows Default", AudioOutputManager.DefaultDevicePlaceholder),
    		new AudioDevice("Speakers", "a", isDefault: true),
    		new AudioDevice("Headphones", "b")
    	];

    	private static void InvokeMarkDefaultDevice(IEnumerable<AudioDevice> devices, string? defaultDeviceId)
    	{
    		var method = typeof(AudioOutputManager).GetMethod("MarkDefaultDevice", BindingFlags.Static | BindingFlags.NonPublic);
    		Assert.True(method != null, "AudioOutputManager.MarkDefaultDevice(IEnumerable<AudioDevice>, string) does not exist yet.");
    		method!.Invoke(null, [devices, defaultDeviceId]);
    	}
    }

Step 4. Build and run the audio tests (commands in Context and Orientation). Expected outcome before any production change: the build succeeds. Of the 10 new tests, these 8 fail:

- `Dispose_ThroughStreamReference_ReleasesCache`, `Dispose_ThroughWaveStreamReference_ReleasesCache`, `Close_ReleasesCache` — "Assert.Throws() Failure: No exception was thrown".
- `CreateCache_ReleasesSourceFile` — "CoreAudioPlayer.CreateCache(string) does not exist yet."
- `Dispose_ReleasesCachedSoundSource` — the field is not null.
- the three `MarkDefaultDevice_*` tests — "AudioOutputManager.MarkDefaultDevice(...) does not exist yet."

These 2 pass already and pin existing behavior: `Dispose_ThroughIDisposable_ReleasesCache` (because of the IDisposable re-declaration) and `Dispose_DisposesOutputBeforeReleasingCache` (today the cache is never released). All pre-existing tests still pass. Run Rider inspections on the three test files and fix only warnings in the new lines.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — CachedSoundSource overrides Dispose(bool)

Target Model Tier: Mid-Reasoning

Scope: `src/Vixen.Common/AudioPlayer/Source/CachedSoundSource.cs` only.

Change the declaration to `public sealed class CachedSoundSource : WaveStream` (remove the redundant `IDisposable`). Delete `public new void Dispose()`, `private new void Dispose(bool)` and the finalizer `~CachedSoundSource()`. Add:

    /// <summary>
    /// Releases the in-memory cache. Every disposal path (Dispose, Close, using, IDisposable) arrives here.
    /// </summary>
    /// <param name="disposing">True when called from Dispose or Close; false when called from a finalizer.</param>
    protected override void Dispose(bool disposing)
    {
    	if (!_disposed)
    	{
    		if (disposing)
    		{
    			_cache.Dispose();
    		}

    		_disposed = true;
    	}

    	base.Dispose(disposing);
    }

Keep `_disposed` and `CheckForDisposed()` as they are. Update the class's XML docs if they mention the removed members (the `csharp-docs` skill applies). Public API effect: `Dispose()` and `Close()` remain available, inherited from `Stream`, so callers compile unchanged.

Validation: build and run the audio tests. The four `CachedSoundSourceTests` disposal tests and the three earlier `CachedSoundSourceTests` pass. The CoreAudioPlayer and MarkDefaultDevice failures from Milestone 2 remain (5 failing). Run Rider inspections on the file. Run the Gortex post-edit checks (`change` detect, tests, guards, contract).

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — Release per-file resources in CoreAudioPlayer and SoundTouchSource

Target Model Tier: Mid-Reasoning

Scope: `src/Vixen.Common/AudioPlayer/SampleProvider/SoundTouchSource.cs` and `src/Vixen.Common/AudioPlayer/CoreAudioPlayer.cs`.

In `SoundTouchSource`, declare `internal sealed class SoundTouchSource : ISampleProvider, IDisposable` and add a `private bool _disposed` field. Add `public void Dispose()`, which takes `lock (_lockObject)`, returns if `_disposed` is already set, disposes `_soundTouch` and sets `_disposed = true`. Inside the existing `lock` in `Read`, before touching `_soundTouch`, add `ObjectDisposedException.ThrowIf(_disposed, this);`. Add the same guard at the start of the `Tempo` and `Rate` setters and of `SetPitch`. This turns use after dispose into a managed exception instead of a native call on a destroyed handle. `PassThroughRead` does not touch the native instance and needs no guard.

In `CoreAudioPlayer`:

1. Add `private static CachedSoundSource CreateCache(string fileName)`, which does `using var reader = new AudioFileReader(fileName); return new CachedSoundSource(reader);` with XML docs explaining that the reader is released once its audio has been copied.
2. Add `private void ReleaseFileResources()`, which sets `_waveSource = null`, then calls `_speedControl?.Dispose()` and sets `_speedControl = null`, then calls `_cachedSoundSource?.Dispose()` and sets `_cachedSoundSource = null`. Clear `_waveSource` first so that `BytesPerSample` cannot divide by zero while the others are being cleared.
3. Rewrite `GetCodec`. Call `ReleaseFileResources()` first, so a reload never overwrites live objects. Then `var cache = CreateCache(filename);`. Inside a try block, `var speedControl = new SoundTouchSource(cache.ToSampleProvider(), 20);`. If that throws, dispose `cache` and rethrow. Assign `_cachedSoundSource = cache; _speedControl = speedControl;` and return `speedControl.ToWaveSourceProvider(cache.WaveFormat.BitsPerSample)`. Keep the existing outer try/catch that wraps exceptions in `InvalidOperationException`.
4. In `CloseFile`, replace the commented-out line and the null assignment with `ReleaseFileResources();` (keep the try/catch and log message). Delete the two commented-out Dispose lines in `OpenFile`.
5. Change `CleanupPlayback` to call `CleanupSoundOut();` first and `ReleaseFileResources();` second. Delete `CleanUpWaveSource` (it has no other caller; confirm with Gortex `relations` usages first).

Do not change `Stop`, `Play`, `PlaybackDeviceOnPlaybackStopped` or the public members. Observable effects: after `Dispose`, `Duration`, `Position` and `NumberSamples` report zero, and `PlaybackRate` returns 1, instead of reading released data. `Play` after `Dispose` still reloads the file, as before. `Audio.cs` discards the player after `Dispose`, so the Timed Sequence Editor is unaffected.

Validation: build and run the audio tests. `CreateCache_ReleasesSourceFile`, `Dispose_ReleasesCachedSoundSource` and `Dispose_DisposesOutputBeforeReleasingCache` pass. Only the three `MarkDefaultDevice_*` tests still fail. Run Rider inspections on both files. Run the Gortex post-edit checks.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 5 — Guard the default-device lookup and validate end to end

Target Model Tier: Mid-Reasoning

Scope: `src/Vixen.Common/AudioPlayer/AudioOutputManager.cs`, then full validation.

Add `private static void MarkDefaultDevice(IEnumerable<AudioDevice> devices, string defaultDeviceId)`. It sets `device.IsDefault = defaultDeviceId != null && device.Id == defaultDeviceId` for each device. The file is not in a nullable context, so the parameter is plain `string` and may be null. Rewrite `UpdateDefaultAudioDevice`: get the endpoint in a try/catch exactly like `RefreshAudioOutputProxy` (on any exception treat it as null), then call `MarkDefaultDevice(AudioOutputList, endpoint?.ID)`. Do not change the event handlers or `RefreshAudioOutputProxy`.

Validation:

1. Run the full test commands from Context and Orientation. Expect the Milestone 2 baseline plus 10 passing and 0 failed (if the baseline was 1323, then 1333 passed).
2. Full Release rebuild with 0 errors and no new warnings in the touched files.
3. Manual checks in a Release build of Vixen, recorded in `Progress`:
   a) Open a sequence with a large MP3, play, change the playback speed, stop, close the sequence. Repeat with three or four different large files. Process memory in Task Manager should drop back after each close instead of climbing steadily.
   b) While a sequence with a WAV file is open, rename the WAV file in Explorer. It succeeds. Rename it back.
   c) Play, pause, resume, seek and stop each of MP3, WAV, AIFF and OGG, as before.
   d) Disable or unplug every audio output device while Vixen is open, then re-enable one. Vixen does not crash, and the Options audio device list shows the change.

Run Rider inspections on `AudioOutputManager.cs` and the Gortex post-edit checks. Update `Outcomes & Retrospective`.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 6 — JIRA final sync and validation comment

Target Model Tier: Low-Reasoning / Fast

Scope: align the VIX-4073 description with what was delivered and post the validation results. No repository files change, so skip `git status` and `commit-msg`. Do not change the status or Fix Version.

Concrete steps:

1. Compare the delivered work with the Milestone 1 description. If anything changed, update the description with `mcp__atlassian__editJiraIssue` (cloudId `vixenlights.atlassian.net`, issue `VIX-4073`).
2. Post a comment with `mcp__atlassian__addOrEditJiraIssueComment` (same cloudId and issue). Fill each bracket from `Progress` and remove the four-space indentation:

    ## Validation results

    - Release rebuild: [errors] errors, no new warnings in the changed files.
    - Unit tests: [passed] passed, 0 failed (10 new tests in src/Vixen.Tests/AudioPlayer; 8 failed before the fix).
    - Changes: the audio file is released as soon as it is decoded; the decoded audio and the SoundTouch processor are released when the player is disposed, after the audio output; CachedSoundSource disposal works through every path; a default-device change with no render device is handled and leaves no default flagged.
    - Manual tests: [pass/fail per item: memory after repeated open/close, rename while open, MP3/WAV/AIFF/OGG playback with speed change, device removal].

Validation and acceptance: read VIX-4073 back with `mcp__atlassian__getJiraIssue` and `mcp__atlassian__listJiraIssueComments`. Confirm that the comment is present and that the status and Fix Version are unchanged. Mark Milestone 6 done in `Progress`.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Each milestone lists its commands. Run every command from the repository root (`C:\Dev\Vixen-wt1` or your clone) in PowerShell. A passing test run ends with a line like:

    Passed!  - Failed:     0, Passed:  1333, Skipped:     0, Total:  1333

Update this section with any command that turned out different in practice.

## Validation and Acceptance

The change is accepted when all of the following hold:

- The full test suite reports the baseline plus 10 passed and 0 failed. The 8 tests listed in Milestone 2 failed before Milestones 3-5 and pass after them.
- The Release rebuild has 0 errors and no new warnings in the changed files.
- The manual checks in Milestone 5 pass: memory is released after closing sequences, an audio file can be renamed while its sequence is open, all formats play with speed change as before, and removing every output device does not crash Vixen.

## Idempotence and Recovery

All steps are plain source edits; rebuilding and re-running tests is safe. Each milestone stops for a commit, so `git checkout -- <file>` or reverting the milestone commit restores the previous state. The JIRA edits can be repeated; re-applying the same description is harmless. No user settings or files on disk change format.

## Artifacts and Notes

Current disposal path (before the change), from `CoreAudioPlayer.cs`:

    public void Dispose() { CleanupPlayback(); }
    private void CleanupPlayback() { CleanUpWaveSource(); CleanupSoundOut(); }
    private void CleanUpWaveSource() { //_speedControl?.Dispose();   _waveSource = null; }

Target disposal path:

    Dispose -> CleanupPlayback -> CleanupSoundOut()          (disposes WasapiPlayer; joins its playback thread)
                               -> ReleaseFileResources()     (_waveSource = null; SoundTouchSource.Dispose; CachedSoundSource.Dispose)

## Interfaces and Dependencies

No packages change. At the end of the work these signatures exist:

    // src/Vixen.Common/AudioPlayer/Source/CachedSoundSource.cs
    public sealed class CachedSoundSource : WaveStream
        protected override void Dispose(bool disposing);

    // src/Vixen.Common/AudioPlayer/SampleProvider/SoundTouchSource.cs
    internal sealed class SoundTouchSource : ISampleProvider, IDisposable
        public void Dispose();

    // src/Vixen.Common/AudioPlayer/CoreAudioPlayer.cs (private, reached by tests through reflection)
    private static CachedSoundSource CreateCache(string fileName);
    private void ReleaseFileResources();

    // src/Vixen.Common/AudioPlayer/AudioOutputManager.cs (private, reached by tests through reflection)
    private static void MarkDefaultDevice(IEnumerable<AudioDevice> devices, string defaultDeviceId);

The public API of `CoreAudioPlayer`, `IPlayer`, `AudioOutputManager` and `AudioDevice` is unchanged.
