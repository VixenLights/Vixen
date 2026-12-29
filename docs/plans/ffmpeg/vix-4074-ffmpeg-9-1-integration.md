# Bundle the Vixen-built FFmpeg 9.1 with its licenses and provenance (VIX-4074)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root, and it was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md`.

## Purpose / Big Picture

Vixen's Video effect turns a video file into frames for the light show. It does this by running `ffmpeg.exe`, a separate program from the FFmpeg project, which Vixen ships next to its own files. The copy in the repository today is a third-party "essentials" build of FFmpeg 7.1 downloaded from gyan.dev. Vixen cannot show where that copy's source code is, which licence terms cover every library inside it, or that the bytes it ships are the bytes that were built. That gap blocks the licence review and code-signing work in VIX-4059.

VIX-4064 (closed) produced a Vixen-owned build: FFmpeg 9.1, published at https://github.com/VixenLights/FFmpeg-Builds/releases/tag/vixen-ffmpeg-9.1, with its full corresponding source, a manifest of SHA-256 hashes, and a verified offline rebuild. ("Corresponding source" is the GPL term for all the source code and build scripts needed to rebuild the program.) This plan brings that build into Vixen.

After this work:

- Vixen installs the 9.1 `ffmpeg.exe` byte for byte as published.
- The full licence texts for FFmpeg and the libraries built into it are installed in `licenses\ffmpeg\` next to `Vixen.exe`.
- `License.txt` names the build, where it came from, its hash, and where to get its source.
- A PowerShell script checks the committed `ffmpeg.exe` and licence files against pinned hashes. The script also checks the copies in the build output. CI runs it, so a missing, altered or mismatched file fails the build.

A user sees the Video effect behave as before: metadata (duration and resolution) is read, and frames render in the raster and in the preview. Known small differences from 7.1 are listed in `Surprises & Discoveries`.

## Progress

- [x] (2026-12-29) Analysis. Read VIX-4074 and the VIX-4064 handoff comment. Downloaded the 9.1 manifest and corresponding-source archive and confirmed their published hashes. Listed the archive's `licenses/` folder and hashed every file. Read `src/Vixen.Common/ffmpeg/`, `License.txt`, the installer harvest, and the CI workflows. Recorded the user's decisions: bundle the licence texts, and add a pinned-hash script to CI.
- [x] (2026-12-29) Milestone 1: JIRA issue specification sync. VIX-4074 description replaced with the Summary, Requirements, Acceptance Criteria and Test Plan; re-read and confirmed. Status (In Progress) and Fix Version (empty) unchanged.
- [x] (2026-12-29) Milestone 2: Provenance record and verification script. The script fails against the current 7.1 binary (exit 1: ffmpeg.exe mismatch plus 11 missing licence files, 12 failures; same under PowerShell 7 and Windows PowerShell 5.1). JSON parses with 12 files entries.
- [x] (2026-12-29) Milestone 3: Adopt the 9.1 `ffmpeg.exe` and the bundled licence texts. The script passes on the repository copy and on the build output.
- [x] (2026-12-29) Milestone 4: Convert `License.txt` to UTF-8 with LF line endings, and make the About dialog show it correctly (decoded text identical, `-ceq` True; About dialog checked by hand against the old-encoding dev build). Two commits: the About fix, then the encoding-only conversion.
- [x] (2026-12-29) Milestone 5: `License.txt` FFmpeg notice (21 added lines, none changed; re-run prints "already present - skip").
- [x] (2026-12-29) Milestone 6: CI gate in `compile_test.yml` and `release_build.yml` (verify steps before and after the build in each; first CI run pending).
- [x] (2026-12-29) Milestone 7: End-to-end validation. Gate negative tests exit 0/1/1/1 as expected; MSI payload passes the script; About dialog and Video effect checked by hand (all codecs in the plan covered); 1333 tests pass, 0 failed.
- [x] (2026-12-29) Milestone 8: JIRA final sync and validation comment. The VIX-4074 description already matched what was delivered, so it was not re-synced. Validation comment 40708 posted; status (In Progress) and Fix Version (empty) unchanged.

## Surprises & Discoveries

- Observation: the committed `ffmpeg.exe` is not the 7.1 release from VIX-4064. It is gyan.dev's "7.1-essentials" build, 87,638,016 bytes.
  Evidence (2026-12-29):

      $ sha256sum src/Vixen.Common/ffmpeg/ffmpeg.exe
      2ce797a0f88d7f067180338fb227f7b1928ea727bd9a4d7a1d022f7c52af71a3
      $ ffmpeg.exe -hide_banner -version
      ffmpeg version 7.1-essentials_build-www.gyan.dev ...
      configuration: --enable-gpl --enable-version3 ... --enable-libx264 --enable-libx265 --enable-libvpx --enable-libaom --enable-libwebp ... --enable-mediafoundation ...

  The VIX-4064 7.1-r2 release hash is `066c7256...`, a different file. VIX-4064 compared its builds' frame output with this shipped binary ("matched the shipped baseline"), not their bytes.

- Observation: the 9.1 build is much smaller (33,146,368 bytes) because it links only zlib and dav1d. dav1d is an AV1 video decoder. Every other format uses FFmpeg's own decoders. These cover H.264, HEVC, VP8, VP9, MPEG-2, MPEG-4 Part 2/Xvid, ProRes, MJPEG, Theora and WebP images. The old build's external libraries were mainly encoders (x264, x265) or alternative decoders (libvpx, libaom). Its hardware-decode back ends (NVDEC, D3D11VA, Media Foundation) were never used, because `Ffmpeg.MakeScaledThumbNails` passes no `-hwaccel` option. The manual matrix in Milestone 7 covers each common container and codec to confirm this.
  Evidence: the manifest `configuration.configure` lists `--enable-gpl --enable-version3 --enable-zlib --enable-libdav1d --disable-autodetect --disable-network --disable-ffprobe --disable-ffplay --disable-avdevice`.

- Observation: VIX-4064 found that 9.1 output differs from shipped 7.1 output in eight of its fourteen BMP/PNG fixture cases, with small pixel differences. For one seeked MTS clip, each frame after the seek point moves 100 ms later at 20 fps. FFmpeg 9.1 fixed a timestamp bug that had produced two duplicate frames. Reverting that fix in a test build brought the old output back. The change is upstream behavior, not a build defect. Users of MTS clips may see a frame offset of up to 100 ms after a seek point.

- Observation: the build is GPL version 3, not LGPL, because it was configured with `--enable-gpl --enable-version3`. To distribute it, Vixen must include the GPLv3 text and tell recipients where to get the corresponding source. Vixen's own licence is unaffected, because `ffmpeg.exe` is a separate program that Vixen starts as a child process; nothing is linked into Vixen. The GPL calls that an "aggregate".

- Observation: `License.txt` at the repository root is UTF-16 little-endian with a byte-order mark (BOM) and CRLF line endings, unlike the rest of the repository. UTF-16 puts a zero byte after every ASCII character, so Git treats the file as binary. Git never applies the repository's `eol=lf` rule to it, and `git diff` shows only "Binary files differ", so licence changes cannot be reviewed. The comparable root file `Release Notes.txt` is UTF-8 with LF endings, which `.gitattributes` (`* text=auto eol=lf`) expects. A read of the file showed only ASCII text: the copyright, the BSD-style conditions, and URLs. UTF-8 without a BOM represents ASCII byte for byte. This was not machine-checked during analysis, so the Milestone 4 conversion script refuses to run if it finds any non-ASCII character.
  Evidence (2026-12-29):

      $ file License.txt "Release Notes.txt"
      License.txt:       Unicode text, UTF-16, little-endian text, with CRLF line terminators
      Release Notes.txt: Unicode text, UTF-8 text
      $ git ls-files --eol License.txt "Release Notes.txt"
      i/-text w/-text attr/text=auto eol=lf   License.txt
      i/lf    w/lf    attr/text=auto eol=lf   Release Notes.txt

- Observation: two things consume `License.txt`. First, `src/Vixen.Core/Vixen.Core.csproj` copies it to the build output with a post-build `copy`; the encoding does not matter for that, and the installer then packs it. Second, `AboutVixen.AboutVixen_Load` in `src/Vixen.Application/AboutVixen.cs` shows it in the About dialog:

      textBoxLicense.Text = File.ReadAllText(Paths.BinaryRootPath + "//License.txt");

  `textBoxLicense` is a `System.Windows.Forms.TextBox` with `Multiline = true` (`AboutVixen.Designer.cs`). A WinForms `TextBox` breaks lines only at CRLF; a bare LF does not start a new line. If the file switched to LF without a code change, the About dialog would show the whole licence run together. `File.ReadAllText` detects UTF-8 with or without a BOM, so the encoding change alone is safe. Milestone 4 handles the line endings.

- Observation: the installer packs everything under the build output folder, so new files in `Release\Output\licenses\ffmpeg\` are installed with no WiX change.
  Evidence: `src/Vixen.Installer/VixenReleasePackage.wxs` has `<Files Include="$(var.PublishFolder)\**">`, and `src/Vixen.Installer/Vixen.Installer.wixproj` defines `PublishFolder=$(SolutionDir)$(Configuration)\Output`.

- Observation: `.gitattributes` sets `* text=auto eol=lf` for every file. Git detects `ffmpeg.exe` as binary, so the attribute does no harm there. The licence texts are text, though, and Git would normalize any CR in them. None of the eleven files has a CR today, but the hash gate needs them to stay byte-identical whatever the attribute does. Milestone 3 marks both locations explicitly (see the Decision Log).

## Decision Log

- Decision: adopt the published 9.1 release `vixen-ffmpeg-9.1` exactly as published: executable SHA-256 `1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb`, 33,146,368 bytes.
  Rationale: VIX-4074 names this release. VIX-4064 verified that its source rebuilds offline to byte-identical output and that the Video effect works with it.
  Date/Author: 2026-12-29, Jeff Uchitjil (issue) / Claude (plan).

- Decision: put a short FFmpeg section in `License.txt`, and also install the full licence texts from the release's source archive as files in `licenses\ffmpeg\`.
  Rationale: the GPL requires recipients to receive the licence text itself, not just a link. Keeping the texts as separate, unmodified files means each one can be checked against the hash in the source archive's `inventory.sha256`. `License.txt` stays readable.
  Date/Author: 2026-12-29, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: install eleven of the archive's fourteen licence files, under their archive file names unchanged. These are FFmpeg's five (`ffmpeg-COPYING.GPLv2`, `ffmpeg-COPYING.GPLv3`, `ffmpeg-COPYING.LGPLv2.1`, `ffmpeg-COPYING.LGPLv3`, `ffmpeg-LICENSE.md`), `dav1d-COPYING`, `zlib-LICENSE`, the two mingw-w64 files and the two GCC files. Three are left out:
  - `crosstool-ng-...-COPYING`: crosstool-NG is a build tool, and none of its code is in `ffmpeg.exe`.
  - `fork-LICENSE.txt`: the MIT licence of the build scripts. The scripts are in the source archive, not the binary.
  - `zlib-zlib.h`: a 104 KB C header that carries the same notice as `zlib-LICENSE`.
  Rationale: install the notices for the code that is actually inside `ffmpeg.exe`. mingw-w64 (runtime and winpthreads) and the GCC runtime are statically linked into Windows executables built with GCC. The GCC runtime library exception (`COPYING.RUNTIME`) refers to GPLv3 (`COPYING3`), so both GCC files ship. Keeping the archive names lets a reader match each file to its line in `inventory.sha256`.
  Date/Author: 2026-12-29, Claude.

- Decision: record the pinned hashes in a JSON file, `src/Vixen.Common/ffmpeg/ffmpeg-provenance.json`. The script reads it; nobody types hashes into the script or the workflows. It is not copied to the output.
  Rationale: a future update (for example to 9.2) then changes only the binary, the licence files and this one record. The record is also readable evidence of where the build came from.
  Date/Author: 2026-12-29, Claude.

- Decision: write the gate as `Build/Verify-FFmpeg.ps1`. It checks size and SHA-256 with no network access. CI runs it on the repository copy before the build, and on `Release\Output` after the build.
  Rationale: the user chose a pinned-hash script over a step that downloads the release in CI. A download step depends on GitHub availability and adds nothing once the bytes are pinned. Checking the output folder also checks the exact bytes the installer will pack. The script follows the style of the existing `Build/Verify-InstallerPrerequisites.ps1` and supports Windows PowerShell 5.1 and PowerShell 7.
  Date/Author: 2026-12-29, user (Jeff Uchitjil) on recommendation from Claude.

- Decision: add two lines to `.gitattributes`: `src/Vixen.Common/ffmpeg/ffmpeg.exe binary` and `src/Vixen.Common/ffmpeg/licenses/** -text`.
  Rationale: the hash gate needs the working-tree bytes to equal the published bytes on every machine, whatever its `core.autocrlf` setting. The global `* text=auto eol=lf` rule would otherwise allow normalization. Scoping the rule to these two paths leaves every other file alone.
  Date/Author: 2026-12-29, Claude.

- Decision: no changes to the FFmpeg C# code, and no unit tests. Testing is the script (with negative cases), manual Video effect checks, and a manual About dialog check.
  Rationale: `src/Vixen.Common/ffmpeg/ffmpeg.cs` runs `ffmpeg.exe` with command-line arguments that 9.1 still accepts, and VIX-4064 confirmed the parsed `Duration:` and `, WxH` output lines are unchanged. A unit test that runs the real executable would really be a slow integration test and would need video files in the test project. The hash gate is a stronger and cheaper check that the right binary is shipped. The one C# change is a single line in WinForms form code-behind (`AboutVixen_Load`). The project's testing rules forbid unit tests that create WinForms controls, and `ReplaceLineEndings` is a framework method, so there is nothing of ours to test apart from the form. It is verified by hand.
  Date/Author: 2026-12-29, Claude.

- Decision: before adding the FFmpeg section, convert `License.txt` from UTF-16 LE with BOM and CRLF to UTF-8 without a BOM and LF line endings. Change no text.
  Rationale: the user asked that `License.txt` be encoded like the other files in the solution before it grows. UTF-8 with LF matches `Release Notes.txt` and the repository-wide `.gitattributes` rule (`* text=auto eol=lf`). Git can then diff the file as text, so this licence change and every later one can be reviewed. No BOM, because the content is ASCII and `Release Notes.txt` has none. The conversion is a separate, encoding-only commit, as AGENTS.md requires for reformatting, so the FFmpeg text in Milestone 5 shows up as a clean text diff.
  Date/Author: 2026-12-29, user (Jeff Uchitjil); details by Claude.

- Decision: change `AboutVixen.AboutVixen_Load` only by appending `.ReplaceLineEndings("\r\n")` to the existing `File.ReadAllText(...)` call. Commit this before the conversion.
  Rationale: the WinForms `TextBox` needs CRLF to break lines. `string.ReplaceLineEndings(string)` (.NET 6 and later) turns any LF, CRLF or CR into CRLF. The dialog therefore works with the old file, the new file, and any later edit. Committing this first means no commit in the history shows a broken About dialog. The odd `"//License.txt"` path concatenation on the same line works today and stays as it is, to keep the diff to the one behavior change.
  Date/Author: 2026-12-29, Claude.

- Decision: `License.txt` states that the corresponding source stays available from the GitHub release for as long as Vixen distributes this build.
  Rationale: GPLv3 section 6(d) lets a distributor point to source on a network server only while it keeps that source available. The user can reword this in Milestone 1 review.
  Date/Author: 2026-12-29, Claude.

## Outcomes & Retrospective

Milestone 7 complete (2026-12-29): the pinned-hash gate catches a changed byte, a missing file and an unlisted file; the installer carries the exact bytes; the Video effect and About dialog behave as in the development build. Milestone 8 complete: the validation comment is on VIX-4074. Left for the pull request: the first CI run of the two verify steps (nothing is pushed).

## Context and Orientation

Vixen is a Windows desktop application (.NET 10, x64 only) for sequencing light shows. Its solution is `Vixen.sln` at the repository root. Every managed project builds into one shared folder, `Release\Output\` (or `Debug\Output\`), because `src/Directory.Build.props` sets `BaseOutputPath` to `$(SolutionDir)$(Configuration)\Output`.

The FFmpeg wrapper project is `src/Vixen.Common/ffmpeg/`:

- `ffmpeg.csproj`: an SDK-style C# project, root namespace `Vixen.Common.ffmpeg`. Today it holds:

      <ItemGroup>
        <None Remove="ffmpeg.exe" />
      </ItemGroup>
      <ItemGroup>
        <Content Include="ffmpeg.exe">
          <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
        </Content>
      </ItemGroup>

  The `Content` item copies `ffmpeg.exe` to the output root, keeping its path relative to the project folder.
- `ffmpeg.cs`: class `Vixen.Common.ffmpeg.Ffmpeg`. It sets `FfmpegPath` to `AppDomain.CurrentDomain.BaseDirectory\ffmpeg.exe` and starts that process in two places:
  - `MakeScaledThumbNails`: `-ss <start> -i <file> -an -t <dur> -vf "scale=...,rotate=..." -r <fps> <dir>\%5d.<bmp|png>`.
  - `GetVideoDurationAndResolution`: `-hide_banner -an -sn -dn -i <file>`, parsing `Duration: hh:mm:ss.cc` and `, WIDTHxHEIGHT` from standard error.
  This plan does not change this file.
- `ffmpeg.exe`: the committed binary that this plan replaces.

The Video effect module `src/Vixen.Modules/Effect/Video/Video.csproj` references `ffmpeg.csproj`.

`License.txt` at the repository root is Vixen's licence plus a list of third-party licences. Before Milestone 4 it is UTF-16 LE with BOM and CRLF, which Git treats as binary. After Milestone 4 it is UTF-8 (no BOM) with LF, like `Release Notes.txt`. `src/Vixen.Core/Vixen.Core.csproj` copies it into the output folder after building. The About dialog (`src/Vixen.Application/AboutVixen.cs`, method `AboutVixen_Load`) reads that copy from the application folder into a multiline WinForms `TextBox` named `textBoxLicense`. Open the dialog from the Vixen main window's About entry.

The installer is WiX: `src/Vixen.Installer/` builds the MSI and `src/Vixen.DeployBundle/` the setup bundle. It packs every file under the output folder, so files added to the output are installed automatically. The `Deploy` solution configuration builds everything as `Release` plus these two installer projects.

CI is GitHub Actions:

- `.github/workflows/compile_test.yml` runs on pushes to non-master branches and on pull requests to `master` and `feature/**`. Its job `compile_test` checks out, sets up .NET and MSBuild, then runs the step `Build Release` (`msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64`).
- `.github/workflows/release_build.yml` has a build job whose step `Build x64` runs MSBuild with `-p:Configuration=Deploy`. That writes managed output to `Release\Output` and the installer to `Release\Setup\...`.

`Build/Verify-InstallerPrerequisites.ps1` is an existing verification script; copy its style (comment-based help, `$PSScriptRoot` defaults set inside the script body for 5.1, exit 1 on failure).

The external release (from VIX-4064; values confirmed on 2026-12-29 from the GitHub release API and a local download):

- Release page: https://github.com/VixenLights/FFmpeg-Builds/releases/tag/vixen-ffmpeg-9.1
- Build run: https://github.com/VixenLights/FFmpeg-Builds/actions/runs/52347707453
- Fork commit `83c5fd22efc9f3ee2a8fd5ba783a60bdd88dfd53`; FFmpeg source revision `74e4393595cf2b5857f0da925c4e0dd74ea306e5`.
- `ffmpeg.exe`: 33,146,368 bytes, SHA-256 `1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb`.
- `ffmpeg-win64-corresponding-source.tar.xz`: 137,385,452 bytes, SHA-256 `768b6ae3ae00fe1da1c1c8cc15c03971e2b79bc1159e43a43ac9c0858cb42bf8`.
- `ffmpeg-win64-manifest.json`: 5,740 bytes, SHA-256 `b51d91742edb6e5921ce3d8bf817ac5e5ba017ccf9fba6937e4a19e13095c677`.

The source archive contains `licenses/` with these files. All are LF-only, ASCII except `dav1d-COPYING`, which is UTF-8 because it contains ©. The hashes match the archive's own `inventory.sha256`.

    bytes   sha256                                                            file
    18092   8177f97513213526df2cf6184d8ff986c675afb514d4e68a404010521b880643  ffmpeg-COPYING.GPLv2
    35147   8ceb4b9ee5adedde47b31e975c1d90c73ad27b6b165a1dcd80c7c545eb65b903  ffmpeg-COPYING.GPLv3
    26517   246041b6ecf9bc32d718a62c57877c78b5eb397b6467e74ed7ae2626ab189c30  ffmpeg-COPYING.LGPLv2.1
     7651   da7eabb7bafdf7d3ae5e9f223aa5bdc1eece45ac569dc21b3b037520b4464768  ffmpeg-COPYING.LGPLv3
     4352   e6dc72d5665a1ebd6dcc841de59278dad4ca77ecc47b03f1064a55c3e9ea8bb8  ffmpeg-LICENSE.md
     1317   dd92c3c2247c5651606fc23a5e2d6a1ebc5ace9a3e49cbde0e12f05ad1cb1ee5  dav1d-COPYING
     1002   e32ff4e00d9d94930537635291da39e7e612703334bf6fde8c7f1686fe8a45a2  zlib-LICENSE
     2326   99a69660981156c21336fdb5661f89341b013c94e4bf9e1c7467b4745718397f  mingw-w64.tar.xz-COPYING
     2883   63263614cdd29f2f93cba85e992f041b31f9fc7b4033692f31269489a8a1b177  mingw-w64.tar.xz-mingw-w64-libraries-winpthreads-COPYING
     3324   9d6b43ce4d8de0c878bf16b54d8e7a10d9bd42b75178153e3af6a815bdc90f74  gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING.RUNTIME
    35147   8ceb4b9ee5adedde47b31e975c1d90c73ad27b6b165a1dcd80c7c545eb65b903  gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING3
    (not installed) crosstool-ng-fbb6372.tar.gz-crosstool-ng-fbb6372-COPYING, fork-LICENSE.txt, zlib-zlib.h

What each licence covers: FFmpeg as configured is GPLv3; `ffmpeg-LICENSE.md` explains how FFmpeg's licences combine. dav1d is BSD 2-Clause. zlib uses the zlib licence. The mingw-w64 runtime is ZPL 2.1, with some parts public domain, BSD or LGPL. winpthreads is MIT-style. The GCC runtime library is GPLv3 with the GCC Runtime Library Exception.

Working directory for every command below is the repository root, for example `C:\Dev\Vixen-wt1`. Use PowerShell 7 (`pwsh`) unless a step says otherwise. Python is not available on this machine; do not use it. Windows 11's built-in `tar.exe` can extract `.tar.xz`.

## Plan of Work

The work runs test-first. Milestone 2 writes the pinned record and the script, then runs the script against today's tree and sees it fail. Milestone 3 swaps in the new binary and licence files, and the same script passes. Milestone 4 changes `License.txt` to UTF-8 with LF line endings without changing its text, and makes the About dialog tolerate LF. Milestone 5 adds the human-readable FFmpeg notice, which is now reviewable as a text diff. Milestone 6 makes CI enforce the script. Milestone 7 proves the whole path end to end: build output, installer payload, the About dialog, and the Video effect in the running app. Milestones 1 and 8 keep the JIRA issue in step.

### Testing Strategy

No unit tests (manual verification plus the scripted gate). The automated check is `Build/Verify-FFmpeg.ps1`. Its failure cases (wrong bytes, a missing file, an extra file) are exercised by hand in Milestone 7 on a scratch copy.

The only C# change is one line in `AboutVixen_Load`, which is WinForms form code-behind. The WinForms rule says never to create, show or fake WinForms controls in unit tests, and the line holds no logic of ours to pull out into a separate class. So the About dialog is checked by hand: Milestone 4 checks it after the conversion, and Milestone 7 checks it again in the installed build. The Video effect is also verified manually in the running app.

### Milestones

**[ ] Milestone 1: JIRA Issue Specification Sync**

- Target Model Tier: Low-Reasoning / Fast
- Context: JIRA issue VIX-4074 on site `vixenlights.atlassian.net`, project VIX. Status is In Progress. Do not change the status. Leave Fix Version empty.
- Plan of Work: replace the VIX-4074 description with the finalized requirements, acceptance criteria and test plan below. Change no repository files.
- Concrete Steps: call the Atlassian MCP tool `editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4074"`, `contentFormat: "markdown"`, and `fields: { "description": <payload> }`, where the payload is the following text with the 4-space indent removed:

      ## Summary

      Replace the bundled FFmpeg in `src/Vixen.Common/ffmpeg` with the Vixen-owned FFmpeg 9.1 release (https://github.com/VixenLights/FFmpeg-Builds/releases/tag/vixen-ffmpeg-9.1), produced in VIX-4064, and ship its licensing and provenance so users can see where the build came from and obtain its source.

      ## Requirements

      * `src/Vixen.Common/ffmpeg/ffmpeg.exe` is the published 9.1 asset, byte for byte (33,146,368 bytes, SHA-256 `1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb`).
      * The licence texts for the code inside `ffmpeg.exe` (FFmpeg GPLv3 and its companion licence files, dav1d, zlib, mingw-w64, winpthreads, GCC runtime exception and GPLv3) are copied unmodified from the release's corresponding-source archive. They are installed to `licenses\ffmpeg\` beside `Vixen.exe`.
      * `License.txt` is converted from UTF-16 LE (BOM, CRLF) to UTF-8 without BOM and LF line endings, matching the repository's other text files, with no text change. The About dialog normalizes line endings so the licence still displays line by line.
      * `License.txt` gains an FFmpeg section with the release, fork commit, executable hash, licence, the list of included components, and the corresponding-source download link and hash.
      * `src/Vixen.Common/ffmpeg/ffmpeg-provenance.json` pins the size and SHA-256 of every shipped FFmpeg file.
      * `Build/Verify-FFmpeg.ps1` checks the files against that record without network access and exits 1 on any missing, altered or unlisted file. It runs in `compile_test.yml` and `release_build.yml` before and after the build.
      * No change to `Ffmpeg` C# code or the Video effect. The only code change is one line in `AboutVixen_Load`.

      ## Acceptance Criteria

      * Given a clean checkout, when `Build/Verify-FFmpeg.ps1` runs, then every pinned file passes and the script exits 0.
      * Given a Release build, when the script runs with `-Root Release\Output`, then `ffmpeg.exe` and all eleven licence files pass.
      * Given an altered, missing or extra file, when the script runs, then it names the file and exits 1, and CI fails.
      * Given the repository, when `git ls-files --eol License.txt` runs, then it reports `i/lf w/lf`, and `git diff` shows `License.txt` changes as text.
      * Given the Deploy installer, when it is installed, then the install folder contains the 9.1 `ffmpeg.exe` (same hash) and `licenses\ffmpeg\`, and `License.txt` shows the FFmpeg section.
      * Given the installed application, when the About dialog opens, then the licence text shows line by line, as before, including the FFmpeg section.
      * Given representative videos (MP4 H.264, MKV HEVC, WebM VP9, MOV, AVI, MTS, AV1), when used in a Video effect with BMP and PNG cache formats, then duration and resolution are read and frames display in the raster and the preview.
      * Known 9.1 differences from 7.1 (small pixel differences; a 100 ms frame shift after seeking in some MTS clips, from an upstream timestamp fix) are documented and accepted.

      ## Test Plan

      * Run `pwsh Build/Verify-FFmpeg.ps1` on the repository and on `Release\Output` after a Release build; expect exit 0.
      * Negative tests on a scratch copy: flip one byte of `ffmpeg.exe`, delete one licence file, add an extra file to `licenses\ffmpeg`; expect a named FAIL line and exit 1 each time.
      * Full Release and Deploy builds succeed; inspect the installer payload.
      * Manual Video effect checks on the formats listed above.
      * Manual About dialog check: the licence shows with correct line breaks after the conversion.

  After the call, call `getJiraIssue` with `view: "evidence"` and confirm that the description matches. Confirm that the summary, status (In Progress) and the empty Fix Version have not changed.
- Validation and Acceptance: the VIX-4074 description shows the Summary, Requirements, Acceptance Criteria and Test Plan sections above. No repository file changed, so skip `git status` and the commit-msg skill.
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 2: Provenance record and verification script (test-first)**

- Target Model Tier: Mid-Reasoning
- Context: two new files, `src/Vixen.Common/ffmpeg/ffmpeg-provenance.json` and `Build/Verify-FFmpeg.ps1`. Leave `ffmpeg.exe` untouched in this milestone; the script is expected to fail against the 7.1 binary that is there now.
- Plan of Work: write the JSON record shown in `Interfaces and Dependencies`. Use those exact values; every `path` is relative to the folder that holds `ffmpeg.exe`, with `/` separators. Write the script shown in `Interfaces and Dependencies`. An SDK-style project includes `*.json` files as `None` items by default, and `None` items are not copied to the output, so the record needs no `.csproj` change. Run `git status` first and keep any unrelated changes.
- Concrete Steps (from the repository root):

      pwsh -NoProfile -File Build/Verify-FFmpeg.ps1
      echo "exit=$LASTEXITCODE"

  Expected transcript (the old 7.1 binary is present and the licence folder does not exist yet):

      FFmpeg 9.1 (vixen-ffmpeg-9.1) - checking C:\Dev\Vixen-wt1\src\Vixen.Common\ffmpeg
      FAIL mismatch ffmpeg.exe (expected 33146368 bytes 1e7e2e94..., found 87638016 bytes 2ce797a0...)
      FAIL missing  licenses\ffmpeg\ffmpeg-COPYING.GPLv2
      ... (11 missing lines in total)
      12 check(s) failed.
      exit=1

  Also run the script under Windows PowerShell 5.1 (`powershell -NoProfile -ExecutionPolicy Bypass -File Build/Verify-FFmpeg.ps1`) and expect the same output and exit code. Run Rider "Run file inspections" (or `get_file_problems`) on the new `.ps1` file if Rider supports it, and fix any problem the new code introduced.
- Validation and Acceptance: the script exits 1, reports the `ffmpeg.exe` mismatch, and lists all eleven missing licence files. The JSON parses (`Get-Content src/Vixen.Common/ffmpeg/ffmpeg-provenance.json -Raw | ConvertFrom-Json` returns an object with 12 `files` entries). No production file changed. Use the commit-msg skill to produce the commit message (for example `VIX-4074 Add FFmpeg provenance record and verification script`); do not commit unless the user asks.
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 3: Adopt the 9.1 binary and licence texts**

- Target Model Tier: Mid-Reasoning
- Context: `src/Vixen.Common/ffmpeg/ffmpeg.exe` (replace), new folder `src/Vixen.Common/ffmpeg/licenses/ffmpeg/` (eleven files), `src/Vixen.Common/ffmpeg/ffmpeg.csproj`, `.gitattributes`.
- Plan of Work: download the release assets to a scratch folder outside the repository and check their hashes before using them. Copy `ffmpeg.exe` over the committed one. Extract only `./licenses` from the source archive and copy the eleven chosen files into `src/Vixen.Common/ffmpeg/licenses/ffmpeg/` with their names unchanged. Do not copy the three left-out files. Add the two `.gitattributes` lines before staging, so Git records the files exactly as they are. Add the licence folder to `ffmpeg.csproj` as `Content` copied to the output.
- Concrete Steps:

      $tmp = Join-Path ([IO.Path]::GetTempPath()) 'vix-4074-ffmpeg'
      New-Item -ItemType Directory -Force $tmp | Out-Null
      gh release download vixen-ffmpeg-9.1 -R VixenLights/FFmpeg-Builds -D $tmp --clobber
      Get-FileHash "$tmp\ffmpeg.exe","$tmp\ffmpeg-win64-corresponding-source.tar.xz","$tmp\ffmpeg-win64-manifest.json" -Algorithm SHA256 | Format-Table Hash,Path
        # expect 1E7E2E94..., 768B6AE3..., B51D9174...  Stop if any differs.
      tar -xJf "$tmp\ffmpeg-win64-corresponding-source.tar.xz" -C $tmp ./licenses
      Copy-Item "$tmp\ffmpeg.exe" src/Vixen.Common/ffmpeg/ffmpeg.exe -Force
      $dest = 'src/Vixen.Common/ffmpeg/licenses/ffmpeg'
      New-Item -ItemType Directory -Force $dest | Out-Null
      'ffmpeg-COPYING.GPLv2','ffmpeg-COPYING.GPLv3','ffmpeg-COPYING.LGPLv2.1','ffmpeg-COPYING.LGPLv3','ffmpeg-LICENSE.md',
      'dav1d-COPYING','zlib-LICENSE','mingw-w64.tar.xz-COPYING','mingw-w64.tar.xz-mingw-w64-libraries-winpthreads-COPYING',
      'gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING.RUNTIME','gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING3' |
        ForEach-Object { Copy-Item "$tmp\licenses\$_" "$dest\$_" -Force }

  If `gh` is not signed in, download the three assets from the release page in a browser instead. The hash check is what matters.

  Append to `.gitattributes` (keep its LF endings):

      # Bundled FFmpeg (VIX-4074): keep bytes identical to the pinned release hashes
      src/Vixen.Common/ffmpeg/ffmpeg.exe binary
      src/Vixen.Common/ffmpeg/licenses/** -text

  Change `src/Vixen.Common/ffmpeg/ffmpeg.csproj` to the following, keeping its existing tab indentation style:

      <ItemGroup>
        <None Remove="ffmpeg.exe" />
        <None Remove="licenses\**" />
      </ItemGroup>

      <ItemGroup>
        <Content Include="ffmpeg.exe">
          <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
        </Content>
        <Content Include="licenses\ffmpeg\*">
          <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
        </Content>
      </ItemGroup>

  Then verify the repository copy, build, and verify the output:

      pwsh -NoProfile -File Build/Verify-FFmpeg.ps1                      # expect 12 OK lines, exit 0
      git add --renormalize --dry-run src/Vixen.Common/ffmpeg            # expect no output (nothing would be normalized)
      msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m
      pwsh -NoProfile -File Build/Verify-FFmpeg.ps1 -Root Release/Output # expect 12 OK lines, exit 0
      Release\Output\ffmpeg.exe -hide_banner -version                    # first line: ffmpeg version 9.1-vixen ...

  The version line includes `vixen` because the build used `--extra-version=vixen`. Write the actual first line into `Artifacts and Notes`.
- Validation and Acceptance: both script runs exit 0. The Release build succeeds with no new warnings from `ffmpeg.csproj`. `Release\Output\licenses\ffmpeg\` contains exactly the eleven files. `git status` shows `ffmpeg.exe` modified, eleven new licence files, and changes to `ffmpeg.csproj` and `.gitattributes`. Run Rider "Run file inspections" on `ffmpeg.csproj` and fix anything the change introduced. Produce the commit message with the commit-msg skill (for example `VIX-4074 Bundle Vixen FFmpeg 9.1 and its licence texts`). Do not commit unless asked.
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 4: Convert License.txt to UTF-8 with LF line endings**

- Target Model Tier: Mid-Reasoning
- Context: `License.txt` at the repository root, currently UTF-16 LE with BOM and CRLF, which Git treats as binary. `src/Vixen.Application/AboutVixen.cs`, method `AboutVixen_Load`, shows the file in a multiline WinForms `TextBox`, which breaks lines only at CRLF. The file's text must not change in this milestone; only its encoding and line endings change.
- Plan of Work: this milestone makes two commits, in this order, so that no commit shows a broken About dialog.
  - Commit A, the About fix. In `AboutVixen_Load`, append `.ReplaceLineEndings("\r\n")` to the existing `File.ReadAllText(...)` call and change nothing else. Per the repository's Gortex rules:
    - Call `read(operation:"editing_context")` on `src/Vixen.Application/AboutVixen.cs` before editing.
    - Before mutating, call `change(operation:"impact")`.
    - Mutate with the Gortex `edit` tool.
    - After mutating, call `change(operation:"detect")`.
  - Commit B, the encoding conversion. Re-encode `License.txt` as UTF-8 without a BOM and replace every CRLF with LF. Do not touch any other character, including trailing spaces. This commit is "encoding only", as AGENTS.md requires for reformatting, so it contains no other change. No `.gitattributes` change is needed: once the file is UTF-8, Git sees it as text and the existing `* text=auto eol=lf` rule keeps it LF.
- Concrete Steps:

  Commit A. The resulting line in `src/Vixen.Application/AboutVixen.cs` is:

      textBoxLicense.Text = File.ReadAllText(Paths.BinaryRootPath + "//License.txt").ReplaceLineEndings("\r\n");

  Build and check by hand while `License.txt` is still UTF-16/CRLF:

      msbuild Vixen.sln -m -t:restore -t:Build -p:Configuration=Release -p:Platform=x64 -v:m
      Release\Output\VixenApplication.exe     # open About; licence shows line by line as before

  Run Rider "Run file inspections" (`get_file_problems`) on `AboutVixen.cs` and fix only problems in the changed line. Produce the commit message with the commit-msg skill (for example `VIX-4074 Normalize licence line endings in the About dialog`).

  Commit B. Keep a copy of the original for the content check, then convert:

      Copy-Item License.txt (Join-Path ([IO.Path]::GetTempPath()) 'License.utf16.txt') -Force
      $path = 'License.txt'
      $bytes = [IO.File]::ReadAllBytes($path)
      if ($bytes.Length -ge 2 -and $bytes[0] -eq 0xFF -and $bytes[1] -eq 0xFE) {
        $text = [Text.Encoding]::Unicode.GetString($bytes, 2, $bytes.Length - 2)
        if ($text -match '[^\x00-\x7F]') { throw 'non-ASCII characters found - stop and review before converting' }
        $lf = $text -replace "`r`n", "`n"
        if ($lf.Contains("`r")) { throw 'stray CR found - stop and review' }
        [IO.File]::WriteAllText($path, $lf, (New-Object Text.UTF8Encoding($false)))
      } else { 'License.txt is not UTF-16 LE - already converted, skip' }

  The non-ASCII guard matters. The analysis found only ASCII characters, so UTF-8 without a BOM is byte-identical to ASCII. If the guard ever trips, stop and record the characters in `Surprises & Discoveries`, rather than guessing.

  Prove that the text did not change:

      $old = [IO.File]::ReadAllText((Join-Path ([IO.Path]::GetTempPath()) 'License.utf16.txt'), [Text.Encoding]::Unicode) -replace "`r`n", "`n"
      $new = [IO.File]::ReadAllText('License.txt', [Text.Encoding]::UTF8)
      $old -ceq $new                       # expect True
      git add License.txt
      git ls-files --eol License.txt       # expect: i/lf  w/lf  attr/text=auto eol=lf  License.txt

  In Git Bash, `file License.txt` should print `ASCII text` (possibly `with very long lines`) and must not mention CRLF or UTF-16. `git diff --cached --stat` reports this commit as a binary-to-text change; that is expected once. Rebuild, then open the About dialog again: the licence must still show line by line, which proves Commit A handles LF. Produce the commit message with the commit-msg skill, clearly marked as encoding-only (for example `VIX-4074 Convert License.txt to UTF-8 with LF line endings (encoding only)`).
- Validation and Acceptance:
  - `$old -ceq $new` is `True`.
  - `git ls-files --eol License.txt` shows `i/lf w/lf`.
  - The About dialog shows the licence with correct line breaks both before and after the conversion.
  - `Release\Output\License.txt` is the UTF-8 copy.
  - Running the conversion again prints `already converted, skip`.
  - Do not commit unless the user asks; when they do, make the two commits in the order above.
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 5: License.txt FFmpeg notice**

- Target Model Tier: Mid-Reasoning
- Context: `License.txt` at the repository root, now UTF-8 without BOM and with LF line endings (Milestone 4). Change nothing else in the file.
- Plan of Work: add the FFmpeg section after the `ZedGraph` line and before the paragraph "Some portions of the Effect editor code...", so it sits with the other third-party entries. Any editor that keeps UTF-8 without a BOM and LF line endings will do. The snippet below does it deterministically and can be re-run safely.
- Concrete Steps:

      $path = 'License.txt'
      $text = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
      $anchor = 'Some portions of the Effect editor code'
      if ($text.Contains('FFmpeg (ffmpeg.exe)')) { 'already present - skip' } else {
        $section = @'
      FFmpeg (ffmpeg.exe)

      The Video effect uses ffmpeg.exe, a separate program from the FFmpeg project (https://ffmpeg.org), to read video files. ffmpeg.exe is not part of Vixen and is not covered by the Vixen license above. It is distributed with Vixen as a separate program under the GNU General Public License version 3 (GPLv3), because it was built with the --enable-gpl and --enable-version3 options.

      Build: FFmpeg 9.1, release vixen-ffmpeg-9.1, built by the Vixen Team from https://github.com/VixenLights/FFmpeg-Builds at commit 83c5fd22efc9f3ee2a8fd5ba783a60bdd88dfd53 (FFmpeg source revision 74e4393595cf2b5857f0da925c4e0dd74ea306e5).
      Release: https://github.com/VixenLights/FFmpeg-Builds/releases/tag/vixen-ffmpeg-9.1
      ffmpeg.exe SHA-256: 1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb (33,146,368 bytes)

      Corresponding source: the complete corresponding source code for ffmpeg.exe, with its build scripts, input inventory and offline rebuild instructions, is available at no charge from
      https://github.com/VixenLights/FFmpeg-Builds/releases/download/vixen-ffmpeg-9.1/ffmpeg-win64-corresponding-source.tar.xz
      SHA-256: 768b6ae3ae00fe1da1c1c8cc15c03971e2b79bc1159e43a43ac9c0858cb42bf8
      It will remain available there for as long as Vixen distributes this build.

      ffmpeg.exe contains the following components. Their full license texts are installed in the licenses\ffmpeg folder next to Vixen.exe:
      FFmpeg - GNU GPL version 3 (ffmpeg-COPYING.GPLv3; see ffmpeg-LICENSE.md and the other ffmpeg-COPYING files)
      dav1d AV1 decoder - BSD 2-Clause License (dav1d-COPYING)
      zlib - zlib License (zlib-LICENSE)
      mingw-w64 runtime - Zope Public License 2.1 (mingw-w64.tar.xz-COPYING)
      winpthreads - MIT-style license (mingw-w64.tar.xz-mingw-w64-libraries-winpthreads-COPYING)
      GCC runtime library - GNU GPL version 3 with the GCC Runtime Library Exception (gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING.RUNTIME, gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING3)

      '@
        $section = ($section -replace "`r`n", "`n")
        $i = $text.IndexOf($anchor); if ($i -lt 0) { throw 'anchor not found' }
        $text = $text.Insert($i, $section)
        [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding($false)))
      }

  When pasted, the here-string lines must start in column 0; the 6-space indent above only marks the block in this plan. `UTF8Encoding($false)` writes UTF-8 without a BOM.
- Validation and Acceptance:

      git ls-files --eol License.txt  # still i/lf w/lf after git add
      git diff License.txt            # a readable text diff with only added lines; no existing line changed

  In Git Bash, `file License.txt` still reports ASCII or UTF-8 text with no CRLF. Running the script again prints `already present - skip` and leaves the file unchanged. After a Release build, `Release\Output\License.txt` contains the new section; the `Vixen.Core` post-build step copies it. The About dialog shows the new section with correct line breaks. The commit-msg skill produces the message (for example `VIX-4074 Document bundled FFmpeg licence and source in License.txt`).
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 6: CI gate**

- Target Model Tier: Mid-Reasoning
- Context: `.github/workflows/compile_test.yml` (job `compile_test`) and `.github/workflows/release_build.yml` (the job with step `Build x64`). Both run on Windows runners, where `pwsh` is available.
- Plan of Work: in `compile_test.yml`, add one step before `Build Release` that checks the repository copy, and one step right after it that checks `Release/Output`. In `release_build.yml`, add the same two steps around `Build x64`. The `Deploy` configuration writes managed output to `Release\Output`, so the post-build check uses that path there too. A gate on the release workflow means no installer can be published with the wrong bytes.
- Concrete Steps: insert, at the same indentation as the neighboring steps:

      - name: Verify bundled FFmpeg
        shell: pwsh
        run: ./Build/Verify-FFmpeg.ps1

  before the build step, and

      - name: Verify FFmpeg in build output
        shell: pwsh
        run: ./Build/Verify-FFmpeg.ps1 -Root Release/Output

  after it. Do not change any other step.
- Validation and Acceptance: both YAML files still parse; for example `gh workflow view "Compile Test"` shows no error once the branch is pushed, or check them with any YAML linter. Push the branch, or open the pull request, only if the user asks. On the first CI run, both `Verify` steps print 12 `OK` lines and succeed. Pull requests ignore changes to files under `.github/` (`paths-ignore: '.*/**'`), but this branch also changes `src/`, so the workflow runs. The commit-msg skill produces the message (for example `VIX-4074 Gate CI on pinned FFmpeg hashes`).
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 7: End-to-end validation**

- Target Model Tier: Mid-Reasoning
- Context: no planned code changes. If a step finds a defect, fix it in the milestone that owns the file and log it in `Surprises & Discoveries`.
- Plan of Work: prove the gate catches each kind of fault, prove the installer carries the exact bytes, and prove the Video effect works.
- Concrete Steps:

  1. Negative gate tests on a scratch copy; never edit the real output:

         $s = Join-Path ([IO.Path]::GetTempPath()) 'vix-4074-gate'
         Remove-Item $s -Recurse -Force -ErrorAction SilentlyContinue
         New-Item -ItemType Directory $s\licenses\ffmpeg -Force | Out-Null
         Copy-Item Release\Output\ffmpeg.exe $s; Copy-Item Release\Output\licenses\ffmpeg\* $s\licenses\ffmpeg
         pwsh -NoProfile -File Build/Verify-FFmpeg.ps1 -Root $s; "exit=$LASTEXITCODE"        # exit=0
         $b = [IO.File]::ReadAllBytes("$s\ffmpeg.exe"); $b[1000] = $b[1000] -bxor 1; [IO.File]::WriteAllBytes("$s\ffmpeg.exe", $b)
         pwsh -NoProfile -File Build/Verify-FFmpeg.ps1 -Root $s; "exit=$LASTEXITCODE"        # FAIL mismatch ffmpeg.exe, exit=1
         Copy-Item Release\Output\ffmpeg.exe $s -Force; Remove-Item $s\licenses\ffmpeg\zlib-LICENSE
         pwsh -NoProfile -File Build/Verify-FFmpeg.ps1 -Root $s; "exit=$LASTEXITCODE"        # FAIL missing licenses\ffmpeg\zlib-LICENSE, exit=1
         Copy-Item Release\Output\licenses\ffmpeg\zlib-LICENSE $s\licenses\ffmpeg; 'x' | Set-Content $s\licenses\ffmpeg\extra.txt
         pwsh -NoProfile -File Build/Verify-FFmpeg.ps1 -Root $s; "exit=$LASTEXITCODE"        # FAIL unlisted licenses\ffmpeg\extra.txt, exit=1

  2. Installer payload. Build Deploy:

         msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -v:m

     Extract the MSI found under `Release\Setup\` with an administrative install, which unpacks files without installing anything:

         msiexec /a <msi> /qn TARGETDIR=<scratch>

     Then run `Build/Verify-FFmpeg.ps1 -Root <the extracted folder that contains ffmpeg.exe>` and expect exit 0. Confirm the extracted `License.txt` is UTF-8 with LF line endings (in Git Bash, `file` reports no UTF-16 and no CRLF) and shows the FFmpeg section. If administrative extraction is unavailable, install in Windows Sandbox and verify the install folder instead (the VIX-4061 plan `docs/plans/installer/vix-4061-wix-v7-installer-upgrade.md` describes the sandbox setup).

  3. Manual Video effect tests in a dedicated test profile, using the Release build (`Release\Output\VixenApplication.exe`):
     - For each available sample (MP4 H.264, MKV HEVC, WebM VP9, MOV, AVI MPEG-4, MTS AVCHD, and an AV1 file in MP4 or WebM), add a Video effect, select the file, and confirm the duration and resolution appear without error.
     - Render with cache file type BMP, then with PNG. Confirm frames display in the effect raster and in a preview while playing.
     - Exercise start position, rotate, crop and maintain-aspect once each.
     - In the MTS case, a seek may move frames by up to 100 ms; this is the known, accepted difference.
     - A new profile may show a blank cache type. That is VIX-4072 and is out of scope; select BMP explicitly.

     Record each file, result and any observed difference in `Artifacts and Notes`.

  4. About dialog: in the same build (or the Sandbox install from step 2), open About. The licence must show line by line, as before the change: the Vixen copyright, the conditions, the third-party list, and the new FFmpeg section with each line on its own line. It must not run together on one line or show box characters where line breaks belong.

  5. Full test suite, to confirm no regression in shared code:

         msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
         dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

     Expect the same pass count as on `master`, with 0 failed.
- Validation and Acceptance: every expected exit code in step 1 is observed. The extracted installer payload passes the script. The About dialog displays the licence correctly. Every manual case either passes or has a documented, accepted difference. The test suite has 0 failures. Update `Progress`, `Artifacts and Notes` and `Outcomes & Retrospective`. If only this plan file changed, the commit-msg skill produces the message (for example `VIX-4074 Record validation in plan`).
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

**[ ] Milestone 8: JIRA final sync and validation comment**

- Target Model Tier: Low-Reasoning / Fast
- Context: JIRA issue VIX-4074. Do not change its status. Leave Fix Version empty.
- Plan of Work: if Milestones 2 to 7 changed any requirement, acceptance criterion or test from Milestone 1, re-run the Milestone 1 `editJiraIssue` call with the corrected text. Then post a validation comment.
- Concrete Steps: call `addOrEditJiraIssueComment` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4074"`, `contentFormat: "markdown"`. Build the body from the template below, filling each `<...>` from `Artifacts and Notes`, and remove the 4-space indent:

      ## Validation

      * Bundled `ffmpeg.exe` is release `vixen-ffmpeg-9.1` (SHA-256 `1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb`); `ffmpeg -version` reports `<version line>`.
      * `Build/Verify-FFmpeg.ps1`: repository copy and `Release\Output` pass (12/12). Negative tests on a scratch copy: altered exe, missing licence file and unlisted file each fail with exit 1.
      * CI: `compile_test.yml` and `release_build.yml` run the script before and after the build. First run: <link or "not yet run">.
      * `License.txt` converted to UTF-8 (no BOM) with LF line endings in an encoding-only commit; decoded text identical to the original (`-ceq` True); `git ls-files --eol` reports `i/lf w/lf`.
      * Installer: Deploy MSI payload passes the script; `License.txt` shows the FFmpeg section; `licenses\ffmpeg\` holds 11 files.
      * About dialog: licence displays line by line, including the FFmpeg section: <result>.
      * Video effect manual tests: <per-format results>. Known 9.1 differences: <observations>.
      * Unit tests: <N> passed, 0 failed.
      * Commits: <short hashes and subjects>.

  Then call `getJiraIssue` with `view: "evidence"` and confirm that the comment appears and that the status and Fix Version are unchanged.
- Validation and Acceptance: the comment is visible on VIX-4074 and the description matches what was delivered. No repository file changed, so skip `git status` and commit-msg, unless this plan was updated, in which case commit the plan update.
- STOP BOUNDARY: STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

The exact commands for each milestone are in that milestone's `Concrete Steps` above. Run everything from the repository root. Each milestone records its results in `Artifacts and Notes` as it completes.

## Validation and Acceptance

The work is accepted when all of the following hold:

1. `pwsh -NoProfile -File Build/Verify-FFmpeg.ps1` prints 12 `OK` lines and `All FFmpeg checks passed.`, and exits 0, both in a clean clone and with `-Root Release/Output` after a Release build.
2. The same script exits 1 and names the file when `ffmpeg.exe` is altered, a licence file is missing, or an extra file is in `licenses\ffmpeg`.
3. Both CI workflows run the script before and after their build steps.
4. The Deploy installer's payload carries the exact pinned bytes, and its `License.txt` has the FFmpeg section.
5. `License.txt` is UTF-8 without a BOM and with LF line endings (`git ls-files --eol` shows `i/lf w/lf`). Its original text is unchanged apart from the added FFmpeg section, and `git diff` shows changes to it as text.
6. The About dialog shows the licence line by line, including the FFmpeg section.
7. In the running app, the Video effect reads metadata and displays frames for each tested format, in both the BMP and PNG cache formats.
8. The unit test suite has 0 failures.

Before Milestone 3, check 1 fails (Milestone 2 transcript); after it, check 1 passes. That before-and-after result shows the gate checks the real bytes.

## Idempotence and Recovery

Every step can be re-run safely. Downloads go to a temporary folder and are hash-checked before use. Copying `ffmpeg.exe` and the licence files overwrites them with identical bytes. The `License.txt` conversion skips a file that is no longer UTF-16, and it refuses to run if it finds non-ASCII characters or stray CRs. The notice step does nothing if the section is already there. The CI steps only read files.

To back out, run `git checkout -- src/Vixen.Common/ffmpeg src/Vixen.Application/AboutVixen.cs .gitattributes License.txt .github/workflows`, then delete the untracked `src/Vixen.Common/ffmpeg/licenses/`, `src/Vixen.Common/ffmpeg/ffmpeg-provenance.json` and `Build/Verify-FFmpeg.ps1`. Then run a Rebuild, so `Release\Output` gets the old binary again; `PreserveNewest` alone may not replace a newer file. Delete `Release\Output\licenses\ffmpeg\` by hand, because a rebuild does not remove output files that are no longer produced.

If `License.txt` ever shows up as binary garbage in a diff, it was saved in the wrong encoding. Restore it with `git checkout -- License.txt` and repeat Milestone 4 (and Milestone 5 if the notice was already added).

## Artifacts and Notes

Analysis evidence (2026-12-29):

    gh release view vixen-ffmpeg-9.1 -R VixenLights/FFmpeg-Builds --json assets
      ffmpeg.exe                                 33146368   sha256:1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb
      ffmpeg-win64-corresponding-source.tar.xz  137385452   sha256:768b6ae3ae00fe1da1c1c8cc15c03971e2b79bc1159e43a43ac9c0858cb42bf8
      ffmpeg-win64-manifest.json                     5740   sha256:b51d91742edb6e5921ce3d8bf817ac5e5ba017ccf9fba6937e4a19e13095c677

    manifest: version 9.1, variant gpl, forkRevision 83c5fd22..., ffmpegRevision 74e43935...,
      inputs: ffmpeg, dav1d (6c7bee68...), zlib (99623ef7...); toolchain GCC 16.2.0, mingw-w64 41eb0423...

Milestone 3 (2026-12-29): release asset hashes matched; `Verify-FFmpeg.ps1` passed (12 OK, exit 0) on the repository copy and on `Release/Output` after a Release build (exit 0, no errors); `Release\Output\licenses\ffmpeg\` holds 11 files; `ffmpeg.exe -version` first line: `ffmpeg version 9.1-vixen Copyright (c) 2000-2026 the FFmpeg developers`.

Milestone 7 (2026-12-29):
- Negative gate tests on a scratch copy: clean copy exit=0; one flipped byte in ffmpeg.exe FAIL mismatch ffmpeg.exe, exit=1; zlib-LICENSE removed FAIL missing licenses\ffmpeg\zlib-LICENSE, exit=1; extra.txt added FAIL unlisted licenses\ffmpeg\extra.txt, exit=1.
- Deploy build exit 0, no errors. MSI: Release\Setup\Test\en-US\Vixen-Test-0.0.0-Setup-64bit.msi. Administrative extract (msiexec /a, exit 0) put ffmpeg.exe in PFiles64\Vixen Lights\Vixen Test\; Verify-FFmpeg.ps1 -Root on that folder passed, exit 0. Extracted License.txt: no BOM, 0 CR bytes, FFmpeg section present.
- Unit tests: 1333 total, 1333 passed, 0 failed, 0 skipped. Not compared with a master run.
- About dialog (by hand): the FFmpeg section shows line by line, no box characters.
- Manual Video effect test (by hand, Release build, folder Downloads\sample-video). All of these worked, and all also worked in the latest development build: sample_640x360.avi, sample_960x400_ocean_with_audio.avi, .mov, .mts and .wmv, video.mp4 and video-flac.mp4. The file dialog filter offers only .avi, .mts, .mp4 and .mov; the .wmv file worked when its path was typed in. Also tested by hand, in both the new and the development build, with clips generated from the ocean sample using a separate FFmpeg 9.1 full build (the bundled one has no HEVC, AV1 or VP9 encoders): sample_960x400_hevc.mp4, sample_960x400_hevc.mkv, sample_960x400_vp9.webm, sample_960x400_av1.mp4 and sample_960x400_av1.webm. All worked as expected through duration and resolution, BMP and PNG rendering, start position, rotate, crop and maintain-aspect. The .mkv and .webm files are not offered by the file dialog filter (`VideoPathEditor`), so their paths were typed in.
- Defect found, not caused by this change (it also occurs in the development build): undoing a file change in the Video effect throws System.IO.FileNotFoundException for 'Release\Output\sample_960x400_ocean_with_audio.mts' (a path under the application folder, not the folder the file came from) from ReflectPropertyDescriptor.SetValue in EffectsPropertyModifiedUndoAction.Undo (EffectsPropertyModifiedUndoAction.cs:line 24). Filed as VIX-4075., the Milestone 3 passing transcripts and `-version` line, the Milestone 4 content check and About results, the Milestone 7 negative-test exits, the installer check, and the manual test table.

## Interfaces and Dependencies

No new NuGet packages or project references. Tools: PowerShell 7 (and 5.1 compatibility for the script), `gh` (optional, for downloading), Windows `tar.exe`, MSBuild.

`src/Vixen.Common/ffmpeg/ffmpeg-provenance.json` (UTF-8, LF, 2-space indent):

    {
      "schemaVersion": 1,
      "version": "9.1",
      "releaseTag": "vixen-ffmpeg-9.1",
      "releaseUrl": "https://github.com/VixenLights/FFmpeg-Builds/releases/tag/vixen-ffmpeg-9.1",
      "buildRunUrl": "https://github.com/VixenLights/FFmpeg-Builds/actions/runs/52347707453",
      "forkRevision": "83c5fd22efc9f3ee2a8fd5ba783a60bdd88dfd53",
      "ffmpegRevision": "74e4393595cf2b5857f0da925c4e0dd74ea306e5",
      "license": "GPL-3.0-or-later",
      "manifest": {
        "url": "https://github.com/VixenLights/FFmpeg-Builds/releases/download/vixen-ffmpeg-9.1/ffmpeg-win64-manifest.json",
        "bytes": 5740,
        "sha256": "b51d91742edb6e5921ce3d8bf817ac5e5ba017ccf9fba6937e4a19e13095c677"
      },
      "correspondingSource": {
        "url": "https://github.com/VixenLights/FFmpeg-Builds/releases/download/vixen-ffmpeg-9.1/ffmpeg-win64-corresponding-source.tar.xz",
        "bytes": 137385452,
        "sha256": "768b6ae3ae00fe1da1c1c8cc15c03971e2b79bc1159e43a43ac9c0858cb42bf8"
      },
      "files": [
        { "path": "ffmpeg.exe", "bytes": 33146368, "sha256": "1e7e2e948977083fae520edce1c712923e421e92c7934cf98b2465cd044e54eb" },
        { "path": "licenses/ffmpeg/ffmpeg-COPYING.GPLv2", "bytes": 18092, "sha256": "8177f97513213526df2cf6184d8ff986c675afb514d4e68a404010521b880643" },
        { "path": "licenses/ffmpeg/ffmpeg-COPYING.GPLv3", "bytes": 35147, "sha256": "8ceb4b9ee5adedde47b31e975c1d90c73ad27b6b165a1dcd80c7c545eb65b903" },
        { "path": "licenses/ffmpeg/ffmpeg-COPYING.LGPLv2.1", "bytes": 26517, "sha256": "246041b6ecf9bc32d718a62c57877c78b5eb397b6467e74ed7ae2626ab189c30" },
        { "path": "licenses/ffmpeg/ffmpeg-COPYING.LGPLv3", "bytes": 7651, "sha256": "da7eabb7bafdf7d3ae5e9f223aa5bdc1eece45ac569dc21b3b037520b4464768" },
        { "path": "licenses/ffmpeg/ffmpeg-LICENSE.md", "bytes": 4352, "sha256": "e6dc72d5665a1ebd6dcc841de59278dad4ca77ecc47b03f1064a55c3e9ea8bb8" },
        { "path": "licenses/ffmpeg/dav1d-COPYING", "bytes": 1317, "sha256": "dd92c3c2247c5651606fc23a5e2d6a1ebc5ace9a3e49cbde0e12f05ad1cb1ee5" },
        { "path": "licenses/ffmpeg/zlib-LICENSE", "bytes": 1002, "sha256": "e32ff4e00d9d94930537635291da39e7e612703334bf6fde8c7f1686fe8a45a2" },
        { "path": "licenses/ffmpeg/mingw-w64.tar.xz-COPYING", "bytes": 2326, "sha256": "99a69660981156c21336fdb5661f89341b013c94e4bf9e1c7467b4745718397f" },
        { "path": "licenses/ffmpeg/mingw-w64.tar.xz-mingw-w64-libraries-winpthreads-COPYING", "bytes": 2883, "sha256": "63263614cdd29f2f93cba85e992f041b31f9fc7b4033692f31269489a8a1b177" },
        { "path": "licenses/ffmpeg/gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING.RUNTIME", "bytes": 3324, "sha256": "9d6b43ce4d8de0c878bf16b54d8e7a10d9bd42b75178153e3af6a815bdc90f74" },
        { "path": "licenses/ffmpeg/gcc-16.2.0.tar.xz-gcc-16.2.0-COPYING3", "bytes": 35147, "sha256": "8ceb4b9ee5adedde47b31e975c1d90c73ad27b6b165a1dcd80c7c545eb65b903" }
      ]
    }

`Build/Verify-FFmpeg.ps1` (CRLF, as `.gitattributes` requires for `*.ps1`). Parameters: `-ProvenancePath` (default `..\src\Vixen.Common\ffmpeg\ffmpeg-provenance.json`, relative to the script) and `-Root` (default: the folder holding the record). It exits 0 when every check passes and 1 otherwise.

    <#
    .SYNOPSIS
        Verifies the bundled FFmpeg executable and its license files against the pinned provenance record.
    .DESCRIPTION
        Reads src/Vixen.Common/ffmpeg/ffmpeg-provenance.json. For each entry in its files list, checks
        that the file exists under -Root and that its size and SHA-256 match the record. Also fails if
        -Root\licenses\ffmpeg contains a file the record does not list. Run with the default -Root to
        check the repository copy, or with -Root set to a build output folder (for example
        Release\Output) to check the copy the installer harvests. Makes no network calls.
        Exits 0 when every check passes and 1 otherwise. Compatible with Windows PowerShell 5.1 and
        PowerShell 7. (VIX-4074)
    #>
    [CmdletBinding()]
    param(
        [string]$ProvenancePath,
        [string]$Root
    )
    # Defaults are computed here because Windows PowerShell 5.1 does not populate $PSScriptRoot inside parameter defaults.
    if (-not $ProvenancePath) { $ProvenancePath = Join-Path $PSScriptRoot '..\src\Vixen.Common\ffmpeg\ffmpeg-provenance.json' }
    $ErrorActionPreference = 'Stop'
    $ProvenancePath = (Resolve-Path -LiteralPath $ProvenancePath).Path
    if (-not $Root) { $Root = Split-Path -Parent $ProvenancePath }
    $Root = (Resolve-Path -LiteralPath $Root).Path
    $record = Get-Content -LiteralPath $ProvenancePath -Raw | ConvertFrom-Json
    Write-Host "FFmpeg $($record.version) ($($record.releaseTag)) - checking $Root"

    $failures = 0
    $listed = @{}
    foreach ($entry in $record.files) {
        $relative = $entry.path -replace '/', '\'
        $listed[$relative.ToLowerInvariant()] = $true
        $full = Join-Path $Root $relative
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
            Write-Host "FAIL missing  $relative"
            $failures++
            continue
        }
        $bytes = (Get-Item -LiteralPath $full).Length
        $hash = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($bytes -ne [long]$entry.bytes -or $hash -ne $entry.sha256.ToLowerInvariant()) {
            Write-Host "FAIL mismatch $relative (expected $($entry.bytes) bytes $($entry.sha256), found $bytes bytes $hash)"
            $failures++
        }
        else {
            Write-Host "OK            $relative"
        }
    }

    $licenseDir = Join-Path $Root 'licenses\ffmpeg'
    if (Test-Path -LiteralPath $licenseDir) {
        foreach ($file in Get-ChildItem -LiteralPath $licenseDir -File) {
            $relative = 'licenses\ffmpeg\' + $file.Name
            if (-not $listed.ContainsKey($relative.ToLowerInvariant())) {
                Write-Host "FAIL unlisted $relative"
                $failures++
            }
        }
    }

    if ($failures -gt 0) {
        Write-Host "$failures check(s) failed."
        exit 1
    }
    Write-Host 'All FFmpeg checks passed.'
    exit 0

`src/Vixen.Common/ffmpeg/ffmpeg.cs` (`Vixen.Common.ffmpeg.Ffmpeg`) keeps its public API unchanged: `MakeScaledThumbNails(string, string, double, double, int, int, bool, int, string, double fps = 20, string cacheFileType = "bmp")`, `GetVideoDurationAndResolution(string, out TimeSpan, out int, out int)`, and the obsolete `GetVideoInfo` and `GetVideoSize`. No XML doc changes are needed.

`src/Vixen.Application/AboutVixen.cs`: the `private void AboutVixen_Load(object sender, EventArgs e)` event handler changes only its one statement, to:

    textBoxLicense.Text = File.ReadAllText(Paths.BinaryRootPath + "//License.txt").ReplaceLineEndings("\r\n");

`string.ReplaceLineEndings(string replacementText)` is part of .NET 6 and later. It replaces CR, LF, CRLF and the other Unicode newline characters with the given text. The method is private, so it needs no XML documentation.

`License.txt` contract after Milestone 4: UTF-8 without a BOM, LF line endings, and ASCII content. Later edits must keep this format. Any non-ASCII character added later must be valid UTF-8.

Out of scope: VIX-4072 (blank cache file type in a new profile); any change to how the Video effect calls FFmpeg; code signing of `ffmpeg.exe`; removing the 7.1-r2 release; and re-encoding other licence files (`src/Vixen.Common/WpfPropertyGrid/License.txt` and `src/Vixen.Modules/Editor/EffectEditor/License.txt` are already UTF-8, with a BOM).

## Revision Notes

- 2026-12-29: the user asked that `License.txt` be re-encoded to match the other files in the solution before significant additions are made to it. Changes:
  - Added a new Milestone 4, which converts it from UTF-16 LE (BOM, CRLF) to UTF-8 (no BOM) with LF line endings as an encoding-only commit. It is preceded by a one-line About dialog fix (`ReplaceLineEndings("\r\n")`), because a WinForms `TextBox` needs CRLF to break lines.
  - Renumbered the old Milestones 4 to 7 as 5 to 8. The FFmpeg notice (Milestone 5) now writes UTF-8 with LF.
  - Added About dialog checks to the testing strategy, the JIRA payloads, Milestone 7 and the overall acceptance list.
  - Recorded the evidence in `Surprises & Discoveries` and the reasoning in the `Decision Log`.
