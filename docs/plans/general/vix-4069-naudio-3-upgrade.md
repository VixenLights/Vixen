# Upgrade NAudio to 3.4 and NAudio.Vorbis to 3.0 (VIX-4069)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root, and it was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md`.

## Purpose / Big Picture

Vixen plays the music for a light show through NAudio, an open-source .NET audio library. Vixen is pinned to NAudio 2.3.0 and NAudio.Vorbis 1.5.0 (the Ogg Vorbis decoder). The current releases are NAudio 3.4.0 and NAudio.Vorbis 3.0.0. That is a new major version with breaking changes and new recommended playback APIs. After this work, Vixen builds against the current releases, uses NAudio's current playback and device-notification APIs instead of the deprecated ones, and has unit tests that pin the behavior of its audio-decoding pipeline.

A user sees the same behavior as before, with these differences:

- MP3, WAV, AIFF and OGG files load and play in the Timed Sequence Editor.
- Pause, resume, seek and playback-speed changes work.
- The waveform draws.
- The audio-device list in Options updates when headphones are plugged in or unplugged.

Two user-visible improvements come with it:

- Vixen's volume now controls only Vixen's own entry in the Windows volume mixer, instead of the device's system-wide master volume.
- A user who chose exclusive mode for audio still hears audio when the device cannot accept the file's format directly. Vixen falls back to shared mode for that playback and logs a warning.

## Progress

- [x] (2026-12-27) Read VIX-4069. Inventoried every NAudio usage. Checked NuGet versions and dependencies. Read the NAudio 3 migration guide, release notes and the 3.4 source signatures. Recorded the user decisions: move to WasapiPlayer, and fall back to shared mode.
- [x] (2026-12-27) Milestone 1: Synced the VIX-4069 description (Summary, Requirements, Acceptance Criteria, Test Plan). The edit response confirms the new description; summary unchanged, status unchanged (Accepted), Fix Version left empty.
- [x] (2026-12-27) Milestone 2: Characterization tests on NAudio 2.3. Baseline was 1300 passed. Added six test files under `src/Vixen.Tests/AudioPlayer/` (23 new cases). The suite now reports 1323 passed, 0 failed. No production file changed. Awaiting manual review and commit.
- [x] (2026-12-27) Milestone 3: Upgraded to NAudio 3.4.0 / NAudio.Vorbis 3.0.0 and migrated Span Read and the notification client. Release build: 0 errors; the only NAudio warning is CS0618 for WasapiOut (removed in M4). Tests: 1323 passed, 0 failed, no test files changed. Awaiting manual review, smoke test and commit.
- [x] (2026-12-27) Milestone 4: Replaced WasapiOut with WasapiPlayerBuilder and added the shared-mode fallback in CoreAudioPlayer. Pre-check of WasapiPlayer.cs on NAudio main confirmed Dispose skips the join on the play thread and Volume uses session volume in both modes. Release build: 0 errors, no NAudio obsolete warnings. Tests: 1323 passed, 0 failed. Manual verification passed (see Milestone 5).
- [x] (2026-12-28) Milestone 5: End-to-end validation. Automated part (2026-12-27): Release and Debug full rebuilds exit 0 with 0 errors and no NAudio/WasapiOut/WaveBuffer CS0618 warnings (70 unrelated warning lines in each). Tests: 1323 passed, 0 failed. Release\Output holds one copy each of NAudio.Core, Wasapi, WinMM, Midi, Vorbis, NVorbis and System.Numerics.Tensors; project.assets.json resolves them to 3.4.0, 3.4.0, 3.4.0, 3.4.0, 3.0.0, 0.10.5 and 9.0.0. File-version manifest (captured by the user, identical in Release\Output and Debug\Output): NAudio.Core, NAudio.Midi, NAudio.Wasapi and NAudio.WinMM 3.4.0.0; NAudio.Vorbis 3.0.0.0; NVorbis 0.10.5.0; System.Numerics.Tensors 9.0.24.52809. No 2.3.0 or 1.5.0 files remain. Manual smoke tests (2026-12-28, user): startup with no assembly-load errors, MP3, WAV, AIFF and Ogg Vorbis playback, waveform, speed change, device list and device removal, shared and exclusive mode, and the volume mixer all passed. `announce.ogg` is Ogg Opus and fails on both the old and new builds (see Surprises & Discoveries). Removing the active device stops playback, and the next play uses the fallback device.
- [x] (2026-12-28) Milestone 6: JIRA final sync and validation comment. The VIX-4069 description already matched the delivered work, so it was left unchanged. The validation comment was posted (comment 40705). Status (Accepted) and Fix Version (empty) are unchanged.

## Surprises & Discoveries

- Observation: Ogg Opus files with the `.ogg` extension do not play, before or after the upgrade.
  Evidence (2026-12-28): `announce.ogg` starts with `OggS` followed by `OpusHead`, and `VorbisWaveReader` throws "Could not initialize container!". NVorbis (0.10.4 before, 0.10.5 after) decodes only Vorbis. The user confirmed the file also fails on the older release. Opus support is a follow-up and is out of scope.

- Observation: removing the audio device in use stops playback, and the next play uses the fallback device. Nothing subscribes to `AudioOutputManager.RefreshAudioOutput`, so the render thread failure raises `PlaybackStopped` and `CoreAudioPlayer` cleans up. The Milestone 5 wording "playback continues on a valid device" meant the next play.

- Observation: Windows shows Vixen's entry in the volume mixer (Settings > System > Sound > Volume mixer) only while audio is playing. The slider on that entry changes Vixen's volume on both the old and new builds.

- Observation: "latest" is a major-version jump. NuGet also lists a stray `NAudio.Wasapi` 22.0.0. It is a mis-versioned old build (netstandard2.0/UAP, depends on NAudio.Core 2.2.0) and must not be used.
  Evidence (NuGet flat-container, 2026-12-27): NAudio.Core, NAudio.WinMM and NAudio.Wasapi stable 3.4.0 (3.5.0-preview.1 exists). NAudio.Vorbis stable 3.0.0, whose nuspec reads "NAudio.Vorbis 3.0 requires NAudio 3 and .NET 9" and depends on NAudio.Core >= 3.0.1 and NVorbis 0.10.5. The NAudio.Wasapi 22.0.0 nuspec has description "Package Description" and targets .NETStandard2.0.

- Observation: NAudio 3 adds dependencies. NAudio.WinMM 3.4.0 depends on the new `NAudio.Midi` 3.4.0 package. NAudio.Core 3.4.0 (net9.0) depends on `System.Numerics.Tensors` 9.0.0. Expect `NAudio.Midi.dll`, and possibly `System.Numerics.Tensors.dll`, to appear in the build output. Both are MIT licensed, which matters for the licence review in VIX-4059.

- Observation: the breaking changes that affect Vixen, as verified against the NAudio `main` source:
  - `IWaveProvider.Read(Span<byte>)` and `ISampleProvider.Read(Span<float>)` replace the array forms.
  - `WaveStream` still derives from `System.IO.Stream`, so `Read(byte[],int,int)` remains abstract and `Read(Span<byte>)` is virtual.
  - `IMMNotificationClient` and `MMDeviceEnumerator.RegisterEndpointNotificationCallback` are internal. They are replaced by `MMDeviceEnumerator.CreateNotificationClient(bool useSynchronizationContext = true)`, which returns `MMDeviceNotificationClient` with these events:
    - `DeviceStateChanged` (args `DeviceStateChangedEventArgs`: `DeviceId`, `NewState`)
    - `DeviceAdded` and `DeviceRemoved` (args `DeviceNotificationEventArgs`: `DeviceId`)
    - `DefaultDeviceChanged` (args `DefaultDeviceChangedEventArgs`: `DeviceId`, `Flow`, `Role`)
    - `PropertyValueChanged`
  - `WasapiOut` is `[Obsolete("Use WasapiPlayerBuilder to create a WasapiPlayer instead...")]`. Its `Volume` sets the device's endpoint master volume (system-wide). `WasapiPlayer.Volume` sets the app's session volume.
  - Exclusive mode no longer resamples: `Init` throws `NotSupportedException` for a format the device cannot take.
  - `WaveBuffer` is `[Obsolete]`; the replacement is `MemoryMarshal.Cast`.
  - These are unchanged:
    - `IWavePlayer` (`Play`, `Stop`, `Pause`, `Init`, `Volume`, `PlaybackState`, `OutputWaveFormat`, `PlaybackStopped`)
    - `StoppedEventArgs(Exception? exception = null)`
    - `SampleChannel`, `SampleToWaveProvider`, `SampleToWaveProvider16`, `SampleToWaveProvider24`
    - `ToSampleProvider()` and `ToMono()`
    - `WaveFileReader`, `AiffFileReader`, `MediaFoundationReader`, `BlockAlignReductionStream`
    - `WaveFormatConversionStream.CreatePcmStream` (still in NAudio.WinMM)
    - `AudioClientShareMode { Shared, Exclusive }`, `DataFlow`, `Role`, `DeviceState`, `PropertyKey`
    - `VorbisWaveReader(string)` in namespace `NAudio.Vorbis`

- Observation: `src/Vixen.Common/AudioPlayer/AudioPlayer.csproj` contains `<None Remove="C:\Users\jeffu\.nuget\packages\naudio.vorbis\1.5.0\contentFiles\any\netstandard2.0\README.md" />`. It is a machine-specific path that goes stale with the upgrade.

- Observation: `AudioOutputManager` never unregistered its COM notification callback and never disposed its `MMDeviceEnumerator`. The new client unregisters on `Dispose`, so `AudioOutputManager.Dispose` now disposes it.

## Decision Log

- Decision: Move playback from `WasapiOut` to `WasapiPlayer` (built with `WasapiPlayerBuilder`).
  Rationale: The ticket asks for alignment with NAudio's current direction. `WasapiOut` is obsolete. `WasapiPlayer` implements the same `IWavePlayer` interface, so `CoreAudioPlayer` and its ownership tests keep working. Volume becomes session volume, which no longer changes the system-wide volume; that is an improvement.
  Date/Author: 2026-12-27, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: When the user chose exclusive mode and the output fails to initialize, log a warning and recreate the output in shared mode for that playback.
  Rationale: NAudio 3 removed the built-in resampler for exclusive mode, so a mismatched format would otherwise play nothing (today's `Init` catch logs and returns). A device busy in exclusive use by another app is handled the same way. Shared mode always converts formats.
  Date/Author: 2026-12-27, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: Keep the separate packages `NAudio.Core`, `NAudio.Wasapi` and `NAudio.WinMM` at 3.4.0, rather than the `NAudio` meta-package.
  Rationale: It keeps the current explicit references and adds nothing extra. NAudio.WinMM stays because the WAV path uses `WaveFormatConversionStream` (ACM codecs) for non-PCM WAV files such as µ-law.
  Date/Author: 2026-12-27, Claude.

- Decision: Create the notification client with `useSynchronizationContext: false`.
  Rationale: Today the callbacks arrive on a COM worker thread without marshaling. Passing `false` preserves that exactly and avoids a dependency on which thread first calls `AudioOutputManager.Instance()`. Changing threading is out of scope.
  Date/Author: 2026-12-27, Claude.

- Decision: Delete Vixen's own `MMNotificationClient` and four event-args classes, and use NAudio's types.
  Rationale: Their only consumer is `AudioOutputManager`. NAudio 3 ships types with identical names in `NAudio.CoreAudioApi`, and keeping both would make name resolution confusing.
  Date/Author: 2026-12-27, Claude.

- Decision: Keep the array `Read(float[],int,int)` overloads on Vixen's concrete classes as forwarders to the Span form.
  Rationale: Vixen's own callers use them: `CachedSampleSource`, `MaxPeakProvider` (holds a concrete `CachedSoundSampleProvider`) and `Audio.GetMonoSamples`. Keeping the overloads limits churn, and it lets the Milestone 2 tests compile unchanged before and after the upgrade.
  Date/Author: 2026-12-27, Claude.

- Decision: Leave the pre-existing leaks and quirks out of scope:
  - undisposed `AudioFileReader`, `CachedSoundSource` and `_waveSource` in `CoreAudioPlayer`
  - `CachedSoundSource` hiding `Dispose` with `new`
  - `ReadRaw` dividing the offset by 4
  - `UpdateDefaultAudioDevice` not guarding `GetDefaultAudioEndpoint`
  Rationale: The AGENTS.md scoped-change rule. They are not required by the upgrade. They are recorded here for a follow-up issue.
  Date/Author: 2026-12-27, Claude.

- Decision: Testing strategy is TDD in characterization form. Milestone 2 adds tests that pass on NAudio 2.3, and they must pass unchanged after Milestones 3 and 4. Output devices and notifications are verified manually.
  Rationale: The upgrade must preserve decoding behavior, and tests written first prove that it does. Device I/O needs real audio hardware and cannot run on CI.
  Date/Author: 2026-12-27, Claude.

## Outcomes & Retrospective

Vixen now builds against NAudio 3.4.0 and NAudio.Vorbis 3.0.0 with no NAudio obsolete warnings, and uses `WasapiPlayer` instead of `WasapiOut`. Release and Debug rebuilds have 0 errors. The suite reports 1323 passing tests, including the 23 characterization tests written on NAudio 2.3 and kept unchanged through Milestones 3 and 4.

Manual testing passed for MP3, WAV, AIFF and Ogg Vorbis playback, the waveform, speed changes, the device list, shared and exclusive mode, and the Windows volume mixer. The mixer slider for Vixen's entry works. New transitive packages are NAudio.Midi 3.4.0 and System.Numerics.Tensors 9.0.0 (file version 9.0.24.52809), both MIT licensed. The Release and Debug output folders contain only the 3.4.0 and 3.0.0 files.

Gaps and follow-ups, none of them caused by this work:
- Ogg Opus files are not supported, before or after the upgrade.
- Removing the active device stops playback; the next play uses the fallback device.
- The pre-existing leaks and quirks listed in the Decision Log remain for a follow-up issue.
- `MonoSampleProvider` was also cleaned up in its own commit (`6df7124a3`).

## Context and Orientation

**Development environment.**

- JetBrains Rider Air with the Rider MCP tools:
  - `mcp__rider__get_file_problems` for file inspections
  - `mcp__rider__build_solution_start` for builds
- The Gortex MCP code graph. Gortex indexes C# but not MSBuild XML. If Gortex serves this worktree, run `change(operation:"impact")` before editing a C# symbol and `change(operation:"detect")` afterwards. Otherwise use native read and edit tools.
- Shell commands are PowerShell, run from the repository root `C:\Dev\Vixen-wt1`. Python is not installed; do not use it.
- Work on branch `VIX-4069`, created from `master` if it does not exist. Run `git status` before editing and confirm the tree is clean apart from this plan.

**Terms.** Vixen is a .NET 10 Windows desktop app (`net10.0-windows`, x64 only, set in `src/Directory.Build.props`).

- *Central package management*: every NuGet version is declared once in `Directory.Packages.props` at the repository root, and projects list `<PackageReference Include="Name" />` without a version.
- *WASAPI*: the Windows audio output API.
- *Shared mode*: Windows mixes Vixen with other apps and converts formats.
- *Exclusive mode*: Vixen owns the device, and the device must accept the stream's format exactly.
- *Sample provider*: NAudio's `ISampleProvider`, a source of 32-bit float samples.
- *Wave provider*: `IWaveProvider`, a source of raw bytes.
- *Wave stream*: `WaveStream`, a seekable `System.IO.Stream` that is also a wave provider.
- *Span*: `Span<T>`, a .NET view over a contiguous region of memory that replaces the "array, offset, count" triple.

**Where NAudio is used.** Only `src/Vixen.Common/AudioPlayer/AudioPlayer.csproj` references the NAudio packages (lines 13–16). Other projects get NAudio through project references:

- `src/Vixen.Modules/Media/Audio/Audio.csproj`
- `TimedSequenceEditor.csproj`
- `src/Vixen.Tests/Vixen.Tests.csproj`

The installer (`src/Vixen.Installer/VixenReleasePackage.wxs`) harvests every file in the publish folder, so new or renamed DLLs need no installer change. There are no binding redirects for NAudio.

**The playback pipeline**, in `src/Vixen.Common/AudioPlayer/CoreAudioPlayer.cs` (`GetCodec`):

1. `FileReader/AudioFileReader.cs` is a Vixen copy of NAudio's reader. It is a `WaveStream` and an `ISampleProvider` that picks a decoder by file extension:
   - `.wav`: `WaveFileReader`. Non-PCM/float encodings go through `WaveFormatConversionStream.CreatePcmStream` plus `BlockAlignReductionStream`.
   - `.mp3`: `MediaFoundationReader`.
   - `.aiff`/`.aif`: `AiffFileReader`.
   - `.ogg`: `NAudio.Vorbis.VorbisWaveReader`.
   - Anything else: `MediaFoundationReader`.
   It converts to float through `SampleChannel`.
2. `Source/CachedSoundSource.cs` reads the whole file into memory and is a seekable `WaveStream`.
3. `SampleProvider/SoundTouchSource.cs` applies tempo and rate changes (SoundTouch library) and runs on the audio render thread.
4. `Extensions.ToWaveSourceProvider(bits)` turns samples back into bytes (`SampleToWaveProvider*`).
5. That `IWaveProvider` is handed to an `IWavePlayer` created by `AudioOutputManager.GetAudioOutput()`.

`CoreAudioPlayer` guards the output with `_soundOutLock` and `CleanupSoundOut`. `src/Vixen.Tests/AudioPlayer/CoreAudioPlayerOwnershipTests.cs` (2 tests, with a fake `TestWavePlayer : IWavePlayer`) pins the rule that a stale `PlaybackStopped` callback must not dispose the current output.

**The waveform pipeline**, in `src/Vixen.Modules/Media/Audio/Audio.cs`:

- `SampleProvider/CachedSampleSource.cs` decodes a whole file into `float[] AudioData` with `AudioFileReader`.
- `SampleProvider/CachedSoundSampleProvider.cs` is an `ISampleProvider` over that array.
- `src/Vixen.Modules/Media/Audio/SampleProviders/MaxPeakProvider.cs` reads it through the concrete type.
- `src/Vixen.Modules/Media/Audio/SampleProviders/MonoSampleProvider.cs` wraps it with NAudio's `ToMono()`.

**Device management**, in `src/Vixen.Common/AudioPlayer/AudioOutputManager.cs`, a singleton:

- It owns an `MMDeviceEnumerator` and an `MMNotificationClient` (`MMNotificationClient.cs`, a Vixen class implementing NAudio's `IMMNotificationClient`). Device add, remove, state and default changes refresh `AudioOutputList`.
- `GetAudioOutput()` resolves the configured device (or the Windows default) and returns `new WasapiOut(device, shareMode, true, latency)`.
- `AudioPreferences.cs` persists `AudioClientShareMode`, latency and device ID as XML in `%AppData%\Vixen\AudioDevice.settings`.
- Four event-args files in the same folder (`DefaultDeviceChangedEventArgs.cs`, `DeviceNotificationEventArgs.cs`, `DevicePropertyChangedEventArgs.cs`, `DeviceStateChangedEventArgs.cs`) serve only `MMNotificationClient`.

**Build and test commands**, from the repository root. Vixen.Tests depends on C++/CLI projects that `dotnet test` cannot build, so build with full MSBuild first:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

To run a full rebuild:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

## Plan of Work

### Milestone 1 — JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

Scope: write the final requirements, acceptance criteria and test plan into VIX-4069. No repository files change, so skip `git status` and `commit-msg`. Do not change the status or Fix Version (leave Fix Version empty).

Concrete steps: call `mcp__atlassian__editJiraIssue` with these parameters:

- `cloudId`: `vixenlights.atlassian.net`
- `issueIdOrKey`: `VIX-4069`
- markdown content format
- the description set to the payload below, copied without the four-space indentation. Keep the summary `Update NAudio to latest version`.

    ## Summary

    Upgrade Vixen's audio library NAudio from 2.3.0 to 3.4.0 (NAudio.Core, NAudio.Wasapi, NAudio.WinMM) and NAudio.Vorbis from 1.5.0 to 3.0.0. NAudio 3 is a major release with breaking API changes, so Vixen's audio code is migrated to the current NAudio APIs: span-based Read methods, the event-based device notification client, and WasapiPlayer in place of the obsolete WasapiOut.

    ## Requirements

    - Pin NAudio.Core, NAudio.Wasapi and NAudio.WinMM to 3.4.0 and NAudio.Vorbis to 3.0.0. Do not use the stray NAudio.Wasapi 22.0.0 listing.
    - Migrate all custom sample/wave providers to the NAudio 3 span-based Read signatures and remove use of the obsolete WaveBuffer.
    - Replace Vixen's custom IMMNotificationClient implementation with NAudio's MMDeviceNotificationClient; unregister it on dispose.
    - Create audio output with WasapiPlayerBuilder instead of WasapiOut, honoring the configured device, latency and shared/exclusive preference.
    - If exclusive mode cannot initialize for a file (unsupported format or device busy), log a warning and fall back to shared mode for that playback.
    - Existing audio preferences (device, latency, shared/exclusive) keep working without migration.
    - Add unit tests covering the audio decoding pipeline.

    ## Acceptance Criteria

    - Given a Release build, when it completes, then it has no errors and no NAudio obsolete warnings, and the output contains NAudio 3.4.0 and NAudio.Vorbis 3.0.0.
    - Given MP3, WAV, AIFF and OGG files, when each is loaded into a sequence, then it plays, pauses, resumes, seeks and stops as before and the waveform renders.
    - Given a changed playback speed, when audio plays, then tempo/rate changes are audible as before.
    - Given Vixen is playing, when the Vixen volume is used, then only Vixen's entry in the Windows volume mixer changes, not the device master volume.
    - Given exclusive mode is selected and the device cannot accept the file's format, when playback starts, then audio plays in shared mode and a warning is logged.
    - Given Vixen is open, when an audio device is plugged in or removed, then the device list in Options updates.
    - Given the unit test suite is run, then all tests pass, including the new audio pipeline tests.

    ## Test Plan

    - Unit tests (xUnit, src/Vixen.Tests/AudioPlayer): AudioFileReader (PCM WAV format, float conversion, length, seeking, byte reads, raw reads, mu-law WAV through ACM), CachedSoundSource, CachedSampleSource/CachedSoundSampleProvider, ToWaveSourceProvider, MonoSampleProvider. Written first against NAudio 2.3 and kept passing after the upgrade.
    - Manual: playback of each format in the Timed Sequence Editor including pause/resume/seek/speed; shared and exclusive mode; device plug/unplug and default device change; Windows volume mixer check.

Validation and acceptance: read VIX-4069 back with `mcp__atlassian__getJiraIssue` (view `evidence`). Confirm that the four sections are present, Fix Version is empty and the status is unchanged.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Characterization tests on NAudio 2.3

Target Model Tier: Low-Reasoning / Fast

Scope: add unit tests for the pure, non-UI audio pipeline classes, while Vixen is still on NAudio 2.3. Do NOT modify any production file in this milestone. These are characterization tests (tests that record current behavior), so every new test is expected to PASS now. They must keep passing unchanged after Milestones 3 and 4, which is how they prove the upgrade preserved behavior.

The tests use only APIs that exist in both NAudio 2.3 and 3.4:

- `WaveFileWriter(string, WaveFormat)`, `Stream.Write(byte[],int,int)`, `WaveFileReader(string)`, `WaveFormat`
- the array `Read` overloads on Vixen's concrete classes, which Milestone 3 keeps

Do not call `Read` through the `ISampleProvider` or `IWaveProvider` interfaces in tests.

Test project conventions:

- project `src/Vixen.Tests/Vixen.Tests.csproj`, xUnit v3 (`using Xunit;`), Moq available but not needed
- file-scoped namespace `Vixen.Tests.AudioPlayer`
- tabs for indentation, `ImplicitUsings` on, XML doc `<summary>` on classes and tests (as in `CoreAudioPlayerOwnershipTests.cs`)

The test project already compiles against `VixenModules.Media.Audio` (see `src/Vixen.Tests/Sequencer/WaveformAlignmentRenderingTests.cs`). If `MonoSampleProvider` does not resolve, add `<ProjectReference Include="..\Vixen.Modules\Media\Audio\Audio.csproj" />` to the test project.

Create `src/Vixen.Tests/AudioPlayer/AudioTestSupport.cs`:

    using NAudio.Wave;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Creates and deletes a private temporary directory for generated audio files.
    /// </summary>
    internal sealed class TempAudioDirectory : IDisposable
    {
    	/// <summary>
    	/// Creates a new empty temporary directory.
    	/// </summary>
    	public TempAudioDirectory()
    	{
    		DirectoryPath = Directory.CreateTempSubdirectory("vixen-audio-tests-").FullName;
    	}

    	/// <summary>
    	/// Gets the full path of the temporary directory.
    	/// </summary>
    	public string DirectoryPath { get; }

    	/// <inheritdoc />
    	public void Dispose()
    	{
    		try
    		{
    			Directory.Delete(DirectoryPath, true);
    		}
    		catch (IOException)
    		{
    		}
    		catch (UnauthorizedAccessException)
    		{
    		}
    	}
    }

    /// <summary>
    /// Writes small WAV files with known content and compares decoded samples.
    /// </summary>
    internal static class AudioTestFiles
    {
    	/// <summary>
    	/// Sample rate used for generated PCM files.
    	/// </summary>
    	public const int SampleRate = 44100;

    	/// <summary>
    	/// Four interleaved stereo 16-bit frames (left, right, left, right, ...).
    	/// </summary>
    	public static readonly short[] StereoPcm16Samples = { 16384, -16384, 8192, -8192, 0, 0, 32767, -32768 };

    	/// <summary>
    	/// <see cref="StereoPcm16Samples"/> scaled to float by dividing by 32768.
    	/// </summary>
    	public static readonly float[] StereoPcm16AsFloat = { 0.5f, -0.5f, 0.25f, -0.25f, 0f, 0f, 32767f / 32768f, -1f };

    	/// <summary>
    	/// The mu-law byte that decodes to a linear value of zero.
    	/// </summary>
    	public const byte MuLawSilence = 0xFF;

    	/// <summary>
    	/// Writes a 16-bit PCM WAV file containing the given interleaved samples.
    	/// </summary>
    	public static string WritePcm16Wav(string directory, short[] interleavedSamples, int channels)
    	{
    		var path = Path.Combine(directory, $"pcm16-{Guid.NewGuid():N}.wav");
    		var bytes = ToBytes(interleavedSamples);
    		using (var writer = new WaveFileWriter(path, new WaveFormat(SampleRate, 16, channels)))
    		{
    			writer.Write(bytes, 0, bytes.Length);
    		}

    		return path;
    	}

    	/// <summary>
    	/// Writes an 8 kHz mono mu-law WAV file containing silence.
    	/// </summary>
    	public static string WriteMuLawSilenceWav(string directory, int sampleCount)
    	{
    		var path = Path.Combine(directory, $"mulaw-{Guid.NewGuid():N}.wav");
    		var bytes = Enumerable.Repeat(MuLawSilence, sampleCount).ToArray();
    		using (var writer = new WaveFileWriter(path, WaveFormat.CreateMuLawFormat(8000, 1)))
    		{
    			writer.Write(bytes, 0, bytes.Length);
    		}

    		return path;
    	}

    	/// <summary>
    	/// Returns the little-endian bytes of the given 16-bit samples.
    	/// </summary>
    	public static byte[] ToBytes(short[] samples)
    	{
    		var bytes = new byte[samples.Length * sizeof(short)];
    		Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
    		return bytes;
    	}

    	/// <summary>
    	/// Asserts that two sample sequences are equal to six decimal places.
    	/// </summary>
    	public static void AssertSamplesEqual(IReadOnlyList<float> expected, IReadOnlyList<float> actual)
    	{
    		Assert.Equal(expected.Count, actual.Count);
    		for (var i = 0; i < expected.Count; i++)
    		{
    			Assert.Equal((double)expected[i], (double)actual[i], 6);
    		}
    	}
    }

Create `src/Vixen.Tests/AudioPlayer/AudioFileReaderTests.cs` (7 tests):

    using Common.AudioPlayer.FileReader;
    using NAudio.Wave;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Pins how the Vixen <see cref="AudioFileReader"/> decodes WAV files to float samples.
    /// </summary>
    public sealed class AudioFileReaderTests : IDisposable
    {
    	private readonly TempAudioDirectory _directory = new();

    	/// <inheritdoc />
    	public void Dispose() => _directory.Dispose();

    	private string WriteStereoWav() =>
    		AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2);

    	/// <summary>
    	/// Verifies the output format is 32-bit IEEE float with the source rate and channel count.
    	/// </summary>
    	[Fact]
    	public void WaveFormat_ForPcm16StereoWav_IsIeeeFloatWithSourceRateAndChannels()
    	{
    		using var reader = new AudioFileReader(WriteStereoWav());

    		Assert.Equal(WaveFormatEncoding.IeeeFloat, reader.WaveFormat.Encoding);
    		Assert.Equal(32, reader.WaveFormat.BitsPerSample);
    		Assert.Equal(2, reader.WaveFormat.Channels);
    		Assert.Equal(AudioTestFiles.SampleRate, reader.WaveFormat.SampleRate);
    	}

    	/// <summary>
    	/// Verifies 16-bit samples are scaled into the -1 to 1 float range.
    	/// </summary>
    	[Fact]
    	public void ReadFloats_ForPcm16StereoWav_ReturnsScaledSamples()
    	{
    		using var reader = new AudioFileReader(WriteStereoWav());
    		var buffer = new float[16];

    		var read = reader.Read(buffer, 0, buffer.Length);

    		Assert.Equal(8, read);
    		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, buffer.Take(read).ToArray());
    	}

    	/// <summary>
    	/// Verifies Length is reported in float output bytes, not source bytes.
    	/// </summary>
    	[Fact]
    	public void Length_ForPcm16StereoWav_IsFloatByteCount()
    	{
    		using var reader = new AudioFileReader(WriteStereoWav());

    		Assert.Equal(32, reader.Length);
    	}

    	/// <summary>
    	/// Verifies setting Position in output bytes seeks to the matching source frame.
    	/// </summary>
    	[Fact]
    	public void Position_SetInFloatBytes_SeeksToMatchingFrame()
    	{
    		using var reader = new AudioFileReader(WriteStereoWav());
    		var buffer = new float[8];

    		reader.Position = 16;
    		var read = reader.Read(buffer, 0, buffer.Length);

    		Assert.Equal(4, read);
    		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat.Skip(4).ToArray(), buffer.Take(read).ToArray());
    		Assert.Equal(32, reader.Position);
    	}

    	/// <summary>
    	/// Verifies the byte Read returns the float samples as raw bytes.
    	/// </summary>
    	[Fact]
    	public void ReadBytes_ForPcm16StereoWav_ReturnsFloatSampleBytes()
    	{
    		using var reader = new AudioFileReader(WriteStereoWav());
    		var bytes = new byte[32];

    		var read = reader.Read(bytes, 0, bytes.Length);

    		Assert.Equal(32, read);
    		var floats = new float[8];
    		Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
    		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, floats);
    	}

    	/// <summary>
    	/// Verifies ReadRaw returns the undecoded source PCM bytes.
    	/// </summary>
    	[Fact]
    	public void ReadRaw_ForPcm16StereoWav_ReturnsSourcePcmBytes()
    	{
    		using var reader = new AudioFileReader(WriteStereoWav());
    		var raw = new byte[16];

    		var read = reader.ReadRaw(raw, 0, raw.Length);

    		Assert.Equal(16, read);
    		Assert.Equal(AudioTestFiles.ToBytes(AudioTestFiles.StereoPcm16Samples), raw);
    	}

    	/// <summary>
    	/// Verifies a non-PCM (mu-law) WAV is converted through the ACM path to float.
    	/// </summary>
    	[Fact]
    	public void Read_ForMuLawWav_ConvertsThroughAcmToFloatSilence()
    	{
    		using var reader = new AudioFileReader(AudioTestFiles.WriteMuLawSilenceWav(_directory.DirectoryPath, 8000));
    		var samples = new List<float>();
    		var buffer = new float[1024];
    		int read;

    		while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
    		{
    			samples.AddRange(buffer.Take(read));
    		}

    		Assert.Equal(WaveFormatEncoding.IeeeFloat, reader.WaveFormat.Encoding);
    		Assert.Equal(1, reader.WaveFormat.Channels);
    		Assert.Equal(8000, reader.WaveFormat.SampleRate);
    		Assert.InRange(samples.Count, 1, 8000);
    		Assert.All(samples, sample => Assert.InRange(sample, -0.001f, 0.001f));
    	}
    }

Create `src/Vixen.Tests/AudioPlayer/CachedSoundSourceTests.cs` (3 tests):

    using Common.AudioPlayer.Source;
    using NAudio.Wave;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Pins the in-memory caching wave stream used for playback.
    /// </summary>
    public sealed class CachedSoundSourceTests : IDisposable
    {
    	private readonly TempAudioDirectory _directory = new();

    	/// <inheritdoc />
    	public void Dispose() => _directory.Dispose();

    	private string WriteStereoWav() =>
    		AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2);

    	/// <summary>
    	/// Verifies the cache copies the source format and every source byte.
    	/// </summary>
    	[Fact]
    	public void Constructor_CopiesSourceFormatAndBytes()
    	{
    		using var source = new WaveFileReader(WriteStereoWav());
    		using var cached = new CachedSoundSource(source);
    		var bytes = new byte[16];

    		var read = cached.Read(bytes, 0, bytes.Length);

    		Assert.Equal(WaveFormatEncoding.Pcm, cached.WaveFormat.Encoding);
    		Assert.Equal(2, cached.WaveFormat.Channels);
    		Assert.Equal(16, cached.Length);
    		Assert.Equal(16, read);
    		Assert.Equal(AudioTestFiles.ToBytes(AudioTestFiles.StereoPcm16Samples), bytes);
    	}

    	/// <summary>
    	/// Verifies a Position inside a frame rounds down to the frame boundary.
    	/// </summary>
    	[Fact]
    	public void Position_SetInsideFrame_RoundsDownToBlockAlign()
    	{
    		using var source = new WaveFileReader(WriteStereoWav());
    		using var cached = new CachedSoundSource(source);

    		cached.Position = 6;

    		Assert.Equal(4, cached.Position);
    	}

    	/// <summary>
    	/// Verifies reading after Dispose throws.
    	/// </summary>
    	[Fact]
    	public void Read_AfterDispose_ThrowsObjectDisposedException()
    	{
    		using var source = new WaveFileReader(WriteStereoWav());
    		var cached = new CachedSoundSource(source);

    		cached.Dispose();

    		Assert.Throws<ObjectDisposedException>(() => cached.Read(new byte[4], 0, 4));
    	}
    }

Create `src/Vixen.Tests/AudioPlayer/CachedSampleProviderTests.cs` (4 tests):

    using Common.AudioPlayer.SampleProvider;
    using NAudio.Wave;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Pins the whole-file sample cache and the sample provider used for waveform rendering.
    /// </summary>
    public sealed class CachedSampleProviderTests : IDisposable
    {
    	private readonly TempAudioDirectory _directory = new();

    	/// <inheritdoc />
    	public void Dispose() => _directory.Dispose();

    	private CachedSampleSource CreateStereoSource() =>
    		new(AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2));

    	/// <summary>
    	/// Verifies the cache holds every sample as float.
    	/// </summary>
    	[Fact]
    	public void CachedSampleSource_LoadsAllSamplesAsFloat()
    	{
    		var source = CreateStereoSource();

    		Assert.Equal(WaveFormatEncoding.IeeeFloat, source.WaveFormat.Encoding);
    		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, source.AudioData);
    	}

    	/// <summary>
    	/// Verifies Read writes at the requested offset and advances the position.
    	/// </summary>
    	[Fact]
    	public void Read_WithOffset_WritesAtOffsetAndAdvances()
    	{
    		var provider = new CachedSoundSampleProvider(CreateStereoSource());
    		var buffer = new float[10];

    		var read = provider.Read(buffer, 2, 8);

    		Assert.Equal(8, read);
    		Assert.Equal(0f, buffer[0]);
    		Assert.Equal(0f, buffer[1]);
    		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, buffer.Skip(2).ToArray());
    		Assert.Equal(8, provider.SamplePosition);
    	}

    	/// <summary>
    	/// Verifies Read near the end returns only the remaining samples, then zero.
    	/// </summary>
    	[Fact]
    	public void Read_NearEnd_ReturnsRemainingSamplesThenZero()
    	{
    		var provider = new CachedSoundSampleProvider(CreateStereoSource()) { SamplePosition = 6 };
    		var buffer = new float[8];

    		var first = provider.Read(buffer, 0, buffer.Length);
    		var second = provider.Read(buffer, 0, buffer.Length);

    		Assert.Equal(2, first);
    		Assert.Equal(0, second);
    	}

    	/// <summary>
    	/// Verifies TimeSpan Position maps to an interleaved sample index and Duration covers all frames.
    	/// </summary>
    	[Fact]
    	public void Position_TimeSpan_MapsToInterleavedSampleIndex()
    	{
    		var provider = new CachedSoundSampleProvider(CreateStereoSource());

    		provider.Position = TimeSpan.FromSeconds(1);

    		Assert.Equal(AudioTestFiles.SampleRate * 2L, provider.SamplePosition);
    		Assert.Equal(TimeSpan.FromSeconds(4 / (double)AudioTestFiles.SampleRate), provider.Duration);
    	}
    }

Create `src/Vixen.Tests/AudioPlayer/AudioExtensionsTests.cs` (6 test cases):

    using Common.AudioPlayer;
    using Common.AudioPlayer.SampleProvider;
    using NAudio.Wave;
    using NAudio.Wave.SampleProviders;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Pins the sample-to-wave conversion chosen by <see cref="Extensions.ToWaveSourceProvider"/>.
    /// </summary>
    public sealed class AudioExtensionsTests : IDisposable
    {
    	private readonly TempAudioDirectory _directory = new();

    	/// <inheritdoc />
    	public void Dispose() => _directory.Dispose();

    	private ISampleProvider CreateFloatProvider() =>
    		new CachedSoundSampleProvider(new CachedSampleSource(
    			AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2)));

    	/// <summary>
    	/// Verifies each supported bit depth selects the matching NAudio converter.
    	/// </summary>
    	[Theory]
    	[InlineData(16, typeof(SampleToWaveProvider16))]
    	[InlineData(24, typeof(SampleToWaveProvider24))]
    	[InlineData(32, typeof(SampleToWaveProvider))]
    	public void ToWaveSourceProvider_SupportedBits_ReturnsMatchingConverter(int bits, Type expectedType)
    	{
    		var result = CreateFloatProvider().ToWaveSourceProvider(bits);

    		Assert.IsType(expectedType, result);
    		Assert.Equal(bits, result.WaveFormat.BitsPerSample);
    	}

    	/// <summary>
    	/// Verifies unsupported bit depths throw.
    	/// </summary>
    	[Theory]
    	[InlineData(8)]
    	[InlineData(0)]
    	public void ToWaveSourceProvider_UnsupportedBits_Throws(int bits)
    	{
    		var provider = CreateFloatProvider();

    		Assert.Throws<ArgumentOutOfRangeException>(() => provider.ToWaveSourceProvider(bits));
    	}

    	/// <summary>
    	/// Verifies a null source throws.
    	/// </summary>
    	[Fact]
    	public void ToWaveSourceProvider_NullSource_Throws()
    	{
    		ISampleProvider source = null!;

    		Assert.Throws<ArgumentNullException>(() => source.ToWaveSourceProvider(16));
    	}
    }

Create `src/Vixen.Tests/AudioPlayer/MonoSampleProviderTests.cs` (3 tests):

    using Common.AudioPlayer.SampleProvider;
    using VixenModules.Media.Audio.SampleProviders;
    using Xunit;

    namespace Vixen.Tests.AudioPlayer;

    /// <summary>
    /// Pins the stereo-to-mono averaging used for audio analysis.
    /// </summary>
    public sealed class MonoSampleProviderTests : IDisposable
    {
    	private static readonly short[] StereoSamples = { 16384, 8192, -16384, -8192, 32767, 32767, 0, 0 };
    	private static readonly float[] ExpectedMono = { 0.375f, -0.375f, 32767f / 32768f, 0f };
    	private readonly TempAudioDirectory _directory = new();

    	/// <inheritdoc />
    	public void Dispose() => _directory.Dispose();

    	private MonoSampleProvider CreateProvider() =>
    		new(new CachedSoundSampleProvider(new CachedSampleSource(
    			AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, StereoSamples, 2))));

    	/// <summary>
    	/// Verifies the output format is mono.
    	/// </summary>
    	[Fact]
    	public void WaveFormat_ForStereoSource_IsMono()
    	{
    		Assert.Equal(1, CreateProvider().WaveFormat.Channels);
    	}

    	/// <summary>
    	/// Verifies each output sample is the average of the left and right samples.
    	/// </summary>
    	[Fact]
    	public void ReadFloats_ForStereoSource_AveragesChannels()
    	{
    		var buffer = new float[4];

    		var read = CreateProvider().Read(buffer, 0, buffer.Length);

    		Assert.Equal(4, read);
    		AudioTestFiles.AssertSamplesEqual(ExpectedMono, buffer);
    	}

    	/// <summary>
    	/// Verifies the double overload returns the same averaged samples.
    	/// </summary>
    	[Fact]
    	public void ReadDoubles_ForStereoSource_AveragesChannels()
    	{
    		var buffer = new double[4];

    		var read = CreateProvider().Read(buffer, 0, buffer.Length);

    		Assert.Equal(4, read);
    		for (var i = 0; i < ExpectedMono.Length; i++)
    		{
    			Assert.Equal(ExpectedMono[i], buffer[i], 6);
    		}
    	}
    }

Concrete steps:

1. Record the baseline test count first. Run the two test commands from Context and Orientation before adding files, and note "Passed: N" (VIX-4068 recorded 1300).
2. Add the files above.
3. Rebuild the tests and run them again.

Expected outcome: the build succeeds and the run reports N + 23 passed, 0 failed. The 23 new test cases are AudioFileReader 7, CachedSoundSource 3, CachedSampleProvider 4, AudioExtensions 6 (3 + 2 + 1) and MonoSampleProvider 3. If a test fails on NAudio 2.3, do not change production code. A failure means the test does not describe current behavior: fix the test's expectation and record the discovery in `Surprises & Discoveries`.

Run Rider inspections (`mcp__rider__get_file_problems`) on the six new files, and resolve any warnings in them. Output a commit message that follows `.agents/skills/commit-msg/SKILL.md` (for example "VIX-4069 Add audio pipeline characterization tests").

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Upgrade the packages and migrate the APIs that break the build

Target Model Tier: Mid-Reasoning

Scope: bump the packages and make the solution compile on NAudio 3.4 with unchanged behavior. `WasapiOut` remains in this milestone. Its `CS0618` obsolete warning in `AudioOutputManager.GetAudioOutput` is expected here and is removed in Milestone 4. Do not touch test files. The Milestone 2 tests must pass unchanged.

Edits:

1. `Directory.Packages.props`: set `NAudio.Core`, `NAudio.Wasapi` and `NAudio.WinMM` to `3.4.0`, and `NAudio.Vorbis` to `1.5.0` → `3.0.0`. Do not use NAudio.Wasapi 22.0.0.

2. `src/Vixen.Common/AudioPlayer/AudioPlayer.csproj`: delete the `<ItemGroup>` that contains only the `<None Remove="C:\Users\jeffu\.nuget\...\naudio.vorbis\1.5.0\...README.md" />` line.

3. `src/Vixen.Common/AudioPlayer/FileReader/AudioFileReader.cs`:
   - Add `using System.Runtime.InteropServices;`.
   - Replace the byte `Read(byte[],int,int)` body, which uses the obsolete `WaveBuffer`, and make the float array overload a forwarder. Add XML docs on the new public members, per `.agents/skills/csharp-docs/SKILL.md`.
   - Keep `ReadRaw` exactly as it is (it calls `_readerStream.Read(byte[],int,int)`, which still exists).

    public override int Read(Span<byte> buffer)
    {
    	var samples = MemoryMarshal.Cast<byte, float>(buffer);
    	return Read(samples) * sizeof(float);
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public int Read(Span<float> buffer)
    {
    	lock (_lockObject)
    	{
    		return _sampleChannel.Read(buffer);
    	}
    }

    public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

4. `src/Vixen.Common/AudioPlayer/Source/CachedSoundSource.cs`: add a zero-copy Span override next to the existing byte-array `Read`. The base `Stream.Read(Span<byte>)` would otherwise rent a buffer and copy. Leave the existing disposal code untouched.

    public override int Read(Span<byte> buffer)
    {
    	CheckForDisposed();
    	return _cache.Read(buffer);
    }

5. `src/Vixen.Common/AudioPlayer/SampleProvider/SoundTouchSource.cs`: change `Read(float[] buffer, int offset, int count)` to `public int Read(Span<float> buffer)`, keeping the algorithm identical.
   - Use `count = buffer.Length`.
   - Write `buffer[samplesRead++] = _soundTouchReadBuffer[n]` without an offset.
   - Read from the source with `_sampleSource.Read(_sourceReadBuffer.AsSpan())`.
   - Change `PassThroughRead` to `public int PassThroughRead(Span<float> buffer) => _sampleSource.Read(buffer);`. It has no other callers.
   - Keep the `[SuppressMessage]` attribute and the `lock (_lockObject)`. This class runs on the audio render thread, so do not allocate per call.

6. `src/Vixen.Common/AudioPlayer/SampleProvider/CachedSoundSampleProvider.cs`: implement `public int Read(Span<float> buffer)` and turn the array overload into a forwarder, with XML docs.

    public int Read(Span<float> buffer)
    {
    	var samplesToCopy = (int)Math.Min(Length - _position, buffer.Length);
    	if (samplesToCopy <= 0)
    	{
    		return 0;
    	}

    	_source.AudioData.AsSpan((int)_position, samplesToCopy).CopyTo(buffer);
    	_position += samplesToCopy;
    	return samplesToCopy;
    }

    public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

7. `src/Vixen.Modules/Media/Audio/SampleProviders/MonoSampleProvider.cs`:
   - Add `public int Read(Span<float> buffer) => _sourceProvider.Read(buffer);`.
   - Change `Read(float[] buffer, int offset, int count)` to `=> Read(buffer.AsSpan(offset, count));`.
   - In `Read(double[]...)`, change `_sourceProvider.Read(temp, 0, count)` to `_sourceProvider.Read(temp.AsSpan())`.

8. Device notifications (required, because `IMMNotificationClient` is now internal):
   - Delete these files from `src/Vixen.Common/AudioPlayer/`: `MMNotificationClient.cs`, `DefaultDeviceChangedEventArgs.cs`, `DeviceNotificationEventArgs.cs`, `DevicePropertyChangedEventArgs.cs`, `DeviceStateChangedEventArgs.cs`.
   - In `AudioOutputManager.cs`:
     - Change the field to `private readonly MMDeviceNotificationClient _mmNotificationClient;`.
     - Create it in the constructor with `_mmNotificationClient = _mmDeviceEnumerator.CreateNotificationClient(useSynchronizationContext: false);`.
     - In `_mmNotificationClient_DeviceStateChanged`, change `e.DeviceState` to `e.NewState`. The event-args type names now resolve to NAudio's `NAudio.CoreAudioApi` types through the existing `using`, and `DeviceId` is unchanged.
     - In `Dispose()`, after the four event unsubscriptions, add `_mmNotificationClient.Dispose();` and `_mmDeviceEnumerator.Dispose();`. Disposing unregisters the Windows callback.

9. Build. Fix any remaining compile errors reported by MSBuild the same way: Span `Read` and `AsSpan` forwarders. Also search for new `CS0618` warnings: the only one allowed is `WasapiOut`, and any other obsolete NAudio API use should be migrated with the replacement its message names. Record each unexpected change in `Surprises & Discoveries`.

Concrete steps and expected results:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m
    -> Build succeeded, 0 errors; the only NAudio warning is CS0618 for WasapiOut in AudioOutputManager.cs.
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"
    -> Passed: N + 23, Failed: 0 (same count as the end of Milestone 2, with no test files changed).

Quick manual smoke test: start the Release build, open a sequence that has audio, and confirm that it plays.

Run Rider inspections on every touched `.cs` and `.csproj` file, and resolve only warnings on lines you changed. Output a commit message per the commit-msg skill (for example "VIX-4069 Upgrade NAudio to 3.4 and NAudio.Vorbis to 3.0").

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — Move playback to WasapiPlayer with a shared-mode fallback

Target Model Tier: Mid-Reasoning

Scope: replace the obsolete `WasapiOut` with `WasapiPlayerBuilder`. When exclusive-mode initialization fails, fall back to shared mode. After this milestone the build has no NAudio obsolete warnings.

Pre-check (read only). Open `https://raw.githubusercontent.com/naudio/NAudio/main/src/NAudio.Wasapi/WasapiPlayer.cs` and confirm the following, and record the findings in `Surprises & Discoveries`:

- `Dispose()` does not deadlock when called from a `PlaybackStopped` handler (look for a current-thread guard before it joins the playback thread).
- Setting `Volume` after `Init` in exclusive mode does not throw.

If either assumption fails, stop and record it before continuing.

Edits in `src/Vixen.Common/AudioPlayer/AudioOutputManager.cs`:

- Change `public IWavePlayer GetAudioOutput()` to `public IWavePlayer GetAudioOutput(bool forceSharedMode = false)`.
  - Pass `forceSharedMode` through the recursive `return GetAudioOutput(forceSharedMode);`.
  - Delete the commented-out CSCore line.
  - Replace the `new WasapiOut(...)` return with the code below.
  - Add XML docs per the csharp-docs skill. The summary says it creates a new, uninitialized output for the configured device or the Windows default. The `forceSharedMode` param says it uses shared mode even when the user chose exclusive mode. The returns doc says null when no active render device exists.

    var builder = new WasapiPlayerBuilder()
    	.WithDevice(device)
    	.WithLatency(_preferences.Latency)
    	.WithEventSync();
    builder = forceSharedMode || _preferences.AudioClientShareMode == AudioClientShareMode.Shared
    	? builder.WithSharedMode()
    	: builder.WithExclusiveMode();
    return builder.Build();

- Update the XML doc of `IsWasapiSupportedOnCurrentPlatform` so its `<see cref="WasapiOut" />` references become `<see cref="WasapiPlayer" />`.

Edits in `src/Vixen.Common/AudioPlayer/CoreAudioPlayer.cs`:

- In `Play()`, replace the `try { _soundOut.Init(_waveSource); _soundOut.Volume = Volume; } catch ... return;` block with `if (!TryInitializeOutput()) return;`.
- Add the private methods below. `PlaybackStopped` ownership logic and `CleanupSoundOut` stay unchanged, so `CoreAudioPlayerOwnershipTests` remain valid.

    private bool TryInitializeOutput()
    {
    	try
    	{
    		InitializeOutput();
    		return true;
    	}
    	catch (Exception e) when (!AudioOutputManager.AudioClientShared)
    	{
    		Logging.Warn(e, "Exclusive mode audio output could not be initialized. Falling back to shared mode for this playback.");
    		CleanupSoundOut();
    		_soundOut = AudioOutputManager.GetAudioOutput(forceSharedMode: true);
    		if (_soundOut == null) return false;
    		_soundOut.PlaybackStopped += PlaybackDeviceOnPlaybackStopped;
    		try
    		{
    			InitializeOutput();
    			return true;
    		}
    		catch (Exception sharedException)
    		{
    			Logging.Error(sharedException, "An exception occured trying to initialize the audio player.");
    			return false;
    		}
    	}
    	catch (Exception e)
    	{
    		Logging.Error(e, "An exception occured trying to initialize the audio player.");
    		return false;
    	}
    }

    private void InitializeOutput()
    {
    	_soundOut!.Init(_waveSource);
    	_soundOut.Volume = Volume;
    }

Concrete steps and expected results:

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m
    -> Build succeeded, 0 errors, no CS0618 warnings that mention NAudio, WasapiOut or WaveBuffer.
    (then the two test commands) -> Passed: N + 23, Failed: 0.

Manual verification:

1. Play a sequence with audio. While it plays, open the Windows volume mixer: Vixen appears as its own app entry, and the device master volume is unchanged.
2. In Options, switch to exclusive mode and play an MP3 (usually 44.1 kHz). Either it plays exclusively, or it plays and the Vixen log contains "Falling back to shared mode". In both cases audio is heard.
3. Switch back to shared mode.

Run Rider inspections on the two touched files. Output a commit message (for example "VIX-4069 Replace obsolete WasapiOut with WasapiPlayer").

STOP HERE for manual review and commit execution before proceeding.

### Milestone 5 — End-to-end validation

Target Model Tier: Mid-Reasoning

Scope: prove the whole change works and record the evidence. No production edits, unless validation finds a defect; in that case fix it, record it, and re-run.

Steps:

1. Run full Debug and Release rebuilds with the commands in Context and Orientation, and record errors and warning counts.
2. Run the full unit test suite and record the pass count.
3. Capture the third-party DLL manifest from the Release output and compare it with the pre-upgrade versions:

    Get-ChildItem Release\Output -Recurse -Include NAudio*.dll,NVorbis.dll,System.Numerics.Tensors.dll |
    	ForEach-Object { "$($_.Name)|$($_.VersionInfo.FileVersion)" } | Sort-Object -Unique

Expected: NAudio.Core, NAudio.Wasapi and NAudio.WinMM at 3.4.0; NAudio.Midi 3.4.0 (new); NAudio.Vorbis 3.0.0; NVorbis 0.10.5; possibly System.Numerics.Tensors (new). No 2.3.0 or 1.5.0 NAudio files remain. If stale files remain, delete them from the gitignored output folder and recapture.

4. The user runs these manual smoke tests, and the results go in `Progress`:
   1. The application starts with no assembly-load errors in the log.
   2. In the Timed Sequence Editor, sequences with MP3, WAV, AIFF and OGG audio each play, pause, resume, seek by clicking the timeline, stop, and end naturally. The waveform renders for each.
   3. Changing the playback speed in the editor is audible, and returning to 1.0 restores normal playback.
   4. In Options, the audio device list shows the devices. Plugging in or removing headphones, or changing the Windows default device, updates the list. If the device in use is removed, playback stops and the next play uses a valid device.
   5. Shared and exclusive mode both produce audio (exclusive may log the fallback warning).
   6. The volume mixer check from Milestone 4.
5. Write `Outcomes & Retrospective`.

Validation and acceptance: builds have 0 errors and no NAudio obsolete warnings, all tests pass, the manifest matches the expected list, and all manual checks pass. Run Rider inspections on any file touched during fixes. If repository files changed (the plan document), output a commit message, for example "VIX-4069 Record NAudio upgrade validation in plan".

STOP HERE for manual review and commit execution before proceeding.

### Milestone 6 — JIRA final sync and validation comment

Target Model Tier: Low-Reasoning / Fast

Scope: align the VIX-4069 description with what was delivered, and post the validation results. No repository files change, so skip `git status` and `commit-msg`. Do not change status or Fix Version.

Concrete steps:

1. Compare the delivered work with the Milestone 1 description. If anything changed (for example the test count or a newly discovered dependency), update the description with `mcp__atlassian__editJiraIssue` (cloudId `vixenlights.atlassian.net`, issue `VIX-4069`).
2. Post a comment with `mcp__atlassian__addOrEditJiraIssueComment` (same cloudId and issue). Fill each bracket from `Progress` and Milestone 5, and remove the four-space indentation:

    ## Validation results

    - Packages: NAudio.Core/Wasapi/WinMM 3.4.0, NAudio.Vorbis 3.0.0 (NVorbis 0.10.5). New transitive DLLs: [list from manifest].
    - Release rebuild: [errors] errors, [warnings] warning lines, no NAudio obsolete warnings. Debug rebuild: [result].
    - Unit tests: [passed] passed, 0 failed (23 new audio pipeline tests in src/Vixen.Tests/AudioPlayer).
    - Code changes: span-based Read in AudioFileReader, CachedSoundSource, SoundTouchSource, CachedSoundSampleProvider, MonoSampleProvider; NAudio MMDeviceNotificationClient replaces the custom notification client (now unregistered on dispose); WasapiPlayer replaces WasapiOut with shared-mode fallback for exclusive-mode failures.
    - Behavior change: Vixen volume now controls Vixen's own session in the Windows volume mixer instead of the device master volume.
    - Manual tests: [pass/fail per item: startup, MP3/WAV/AIFF/OGG playback and waveform, speed change, device plug/unplug and default change, shared and exclusive mode, volume mixer].
    - Follow-ups (not in scope): pre-existing disposal leaks in CoreAudioPlayer, CachedSoundSource Dispose hiding, unguarded GetDefaultAudioEndpoint in UpdateDefaultAudioDevice.

Validation and acceptance: read VIX-4069 back with `mcp__atlassian__getJiraIssue` and `mcp__atlassian__listJiraIssueComments`. Confirm that the comment is present and the status and Fix Version are unchanged. Mark Milestone 6 done in `Progress` (this edits the plan file, so output a small commit message if the user wants it committed).

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Each milestone above lists its exact commands and expected output. Run every command from the repository root in PowerShell. Update this section with any command that turned out different in practice.

## Validation and Acceptance

The change is accepted when all of the following hold:

- The Release and Debug builds have 0 errors and no NAudio obsolete (CS0618) warnings.
- `dotnet test` reports the baseline count plus 23 passing tests and 0 failures.
- The 23 new tests passed on NAudio 2.3 before the upgrade (Milestone 2) and pass unchanged after it (Milestones 3 and 4).
- The Release output contains NAudio 3.4.0 and NAudio.Vorbis 3.0.0 and nothing from the old versions.
- The manual checks in Milestone 5 pass: playback of every format, waveform, speed, device-list updates, shared and exclusive modes, and the volume mixer.

## Idempotence and Recovery

Every edit is a plain source or project-file change, and re-running a build or test is safe. If Milestone 3 cannot compile, `git checkout -- .` restores the Milestone 2 state, and the version bump can be retried. Incremental builds can leave stale DLLs in `Release\Output` or `Debug\Output`; delete them before comparing manifests (these folders are gitignored). User settings in `%AppData%\Vixen\AudioDevice.settings` are not migrated or rewritten, because the `AudioClientShareMode` enum names are unchanged. To roll back fully, revert the milestone commits.

## Artifacts and Notes

NAudio 3 replacements that Vixen relies on, from the 3.4 source:

    IWaveProvider:  int Read(Span<byte> buffer);        ISampleProvider: int Read(Span<float> buffer);
    MMDeviceEnumerator.CreateNotificationClient(bool useSynchronizationContext = true) -> MMDeviceNotificationClient (IDisposable)
      events: DeviceStateChanged(DeviceStateChangedEventArgs: DeviceId, NewState), DeviceAdded/DeviceRemoved(DeviceNotificationEventArgs: DeviceId),
              DefaultDeviceChanged(DefaultDeviceChangedEventArgs: DeviceId, Flow, Role), PropertyValueChanged(DevicePropertyChangedEventArgs: DeviceId, PropertyKey)
    new WasapiPlayerBuilder().WithDevice(MMDevice).WithLatency(int).WithEventSync().WithSharedMode()|WithExclusiveMode().Build() -> WasapiPlayer : IWavePlayer
    [Obsolete] WasapiOut, [Obsolete] WaveBuffer (use MemoryMarshal.Cast<byte, T>)

## Interfaces and Dependencies

These are the packages at the end of the work, in `Directory.Packages.props`. All are MIT licensed, which is compatible with the code-signing licence review (VIX-4059).

    <PackageVersion Include="NAudio.Core" Version="3.4.0" />
    <PackageVersion Include="NAudio.Vorbis" Version="3.0.0" />
    <PackageVersion Include="NAudio.Wasapi" Version="3.4.0" />
    <PackageVersion Include="NAudio.WinMM" Version="3.4.0" />

These are the public signatures in `src/Vixen.Common/AudioPlayer` and `src/Vixen.Modules/Media/Audio/SampleProviders` at the end of the work:

    Common.AudioPlayer.FileReader.AudioFileReader : WaveStream, ISampleProvider
        public override int Read(Span<byte> buffer);
        public override int Read(byte[] buffer, int offset, int count);
        public int Read(Span<float> buffer);
        public int Read(float[] buffer, int offset, int count);
        public int ReadRaw(byte[] buffer, int offset, int count);   // unchanged
    Common.AudioPlayer.Source.CachedSoundSource : WaveStream
        public override int Read(Span<byte> buffer);
    Common.AudioPlayer.SampleProvider.CachedSoundSampleProvider : ISampleProvider
        public int Read(Span<float> buffer);
        public int Read(float[] buffer, int offset, int count);
    VixenModules.Media.Audio.SampleProviders.MonoSampleProvider : ISampleProvider
        public int Read(Span<float> buffer);
        public int Read(float[] buffer, int offset, int count);
        public int Read(double[] buffer, int offset, int count);
    Common.AudioPlayer.AudioOutputManager
        public IWavePlayer GetAudioOutput(bool forceSharedMode = false);

These types are removed: `Common.AudioPlayer.MMNotificationClient`, `DefaultDeviceChangedEventArgs`, `DeviceNotificationEventArgs`, `DevicePropertyChangedEventArgs`, `DeviceStateChangedEventArgs`. They are replaced by NAudio's types of the same names in `NAudio.CoreAudioApi`.
