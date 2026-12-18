# Fix FSEQ v2 export block layout for VIX-4057

Maintain this living ExecPlan in accordance with `.agents/PLANS.md`. Keep Progress, Surprises & Discoveries, Decision Log, and Outcomes & Retrospective current.

## Purpose / Big Picture

A Vixen user exporting a long sequence for a large display to Falcon Player 2.6+ should get a file with the normal large-sequence block layout. This keeps the writer from buffering an oversized portion of the sequence when the byte-count estimate wraps. Short sequences of one through nine frames should produce one block with a matching header. Verify long-sequence playback on Falcon Player (FPP) and compare normal exports against an unchanged build.

## Progress

- [x] (2026-12-17 21:41Z) Read VIX-4057 and the writer in Gortex, and evaluated the old and proposed arithmetic for the boundary cases.
- [x] (2026-12-18) Synced the user-facing summary, scope, acceptance criteria, and validation guidance to VIX-4057; the issue was read back with the expected description and unchanged Accepted status. No normal export baseline was captured because Milestone 1 has no code or export work.
- [x] (2026-12-18) Added `FSEQCompressedWriterTests` with short-session block-table coverage and the planned `ComputeBlockLayout` theory. The pre-fix test run could not execute the new tests because the solution/test build was blocked by sandbox access errors in the C++/CLI FileTracker and NuGet vulnerability-service connectivity; the existing writer still contains the expected short-session underflow until Milestone 3.
- [x] (2026-12-18) Corrected the writer; Release x64 test build succeeded, 17 focused tests and 1,283 full-suite tests passed. Compared normal compressed exports and inspected the overflow block table; the user confirmed both candidate files pass fsequtils testing and conversion.
- [x] (2026-12-18) Compared compression-disabled normal exports and inspected compressed nine-frame baseline and candidate block tables.
- [x] (2026-12-18) The user played the candidate fixed-test and nine-frame files on a test FPP instance without observed log errors. No lights or controllers were attached; hardware testing will not be performed.
- [x] (2026-12-18) Rider `get_file_problems` reported no errors for the modified writer. Long overflow playback, seeking and final-frame verification remain unverified; peak memory measurement is deferred by user decision.
- [x] (2026-12-18) Updated the single VIX-4057 validation comment with the Release x64 build and test totals, normal-export comparison hashes, overflow block-table result, and the remaining memory and overflow-playback limitations; read back comment 40697 successfully.

## Surprises & Discoveries

At 150,000 channels, 28,633 frames total 4,294,950,000 bytes, which fits in an unsigned 32-bit integer. The first overflowing frame count is 28,634. At that count the existing arithmetic yields 4 blocks with a 9,544-frame tail block size, and the corrected arithmetic yields 255 with a 113-frame tail block size. At 36,000 frames the wrapped estimate still drives the legacy calculation to its 255-block cap, so the ticket's 30-minute example is a playback case but does not distinguish the arithmetic implementations.

`WriteFileHeader` stores a timestamp-derived identifier in bytes 24–31. Those bytes vary between baseline exports. It also calculates the variable-header index from the actual map size while writing the advertised count saved during `OpenSession`. If layout and rollover disagree, players read inconsistent header fields. `_currentFrameInBlock` is currently `ushort`, which cannot reach some valid computed `uint` block lengths. Also, `CloseSession` currently finalizes even when no frames were written.

The focused test assembly available before rebuilding did not contain `FSEQCompressedWriterTests`, so the filtered run reported zero matching tests. Rebuilding the test project was blocked before reaching the C# test compilation by `MSB4018`/`UnauthorizedAccessException` from the C++/CLI `FileTracker` tasks for `QMLibrary` and `LiquidFunWrapper`; restore also emitted blocked `NU1900` vulnerability-service warnings. The new layout theory therefore remains intentionally unresolved until Milestone 3 adds the helper.

## Decision Log

- **2026-12-17, Codex.** Preserve the existing block-size heuristic for every unaffected layout. Widen the byte-count product and express the increment loop as its exact integer lower bound. Preserve the dedicated first block of up to ten frames.
- **2026-12-17, Codex.** Write zero block entries and no channel payload for a zero-frame session. Its verification is structural and has no playback expectation. Write one block for 1–10 frames. Widen the per-block frame counter to support the same range as the layout calculation.
- **2026-12-17, Codex.** Interpret byte compatibility as equality after masking the generated identifier for previously correct exports. Inputs whose layouts were wrong are expected to change. The 255-block limit is a cap, and the exact count comes from the chosen frame size and the number of frames actually needed.
- **2026-12-17, Codex.** Keep the existing compression setting and FSEQ minor version. The compression-disabled path also uses the shared layout and currently writes block records while flagging data as uncompressed. A wider format cleanup would change normal export bytes and is outside this fix.
- **2026-12-18, user.** Defer peak memory testing; file correctness takes priority. The test FPP instance has no lights or controllers attached, and its playback checks are the extent of real testing.

## Outcomes & Retrospective

The writer fix builds and automated tests pass. Normal compressed exports match after masking the generated identifier; the corrected overflow export has the expected block table, and the user reports that fsequtils tests and converts both candidate files successfully. The user also reports playback of the normal and nine-frame candidate files on a test FPP instance without observed log errors; no lights or controllers were attached. Overflow playback and seeking are unverified, and peak memory testing is deferred by user decision. Rider `get_file_problems` reported no errors for the modified writer. Milestone 3 implementation and available validation are complete, subject to the recorded playback and memory limitations. Milestone 1 updated VIX-4057; its status remained Accepted.

## Context and Orientation

JetBrains Rider Air is the implementation environment, with Gortex MCP for source and impact analysis and Rider `get_file_problems` for file inspections. Follow `.agents/skills/dotnet-best-practices/SKILL.md` and `.agents/skills/csharp-docs/SKILL.md` during implementation. Use the test-first strategy. The arithmetic accepts scalar inputs so tests above the overflow boundary need no large buffers. A small writer test covers header serialization independently of native compression. FPP playback is the compressed-stream validation.

`src/Vixen.Core/Export/Export.cs` exposes `SequenceSessionData` and the `Export.DoExport` path used by both the sequence editor and bulk export wizard. One frame is the channel values at one sampling interval. A compression block holds consecutive frames with one index entry identifying its starting frame and stored byte length. The target is `Vixen.Export.FSEQCompressedWriter` in `src/Vixen.Core/Export/FSEQCompressedWriter.cs`. `OpenSession` reserves `32 + 8 × block count + variable header bytes` before writing payload. `WriteNextPeriodData` rolls the first block at ten frames and later blocks at `_framesPerBlock`. `ChangeBlock` records the start frame and length, and `CloseSession` rewrites the header. The header's channel-data offset is a little-endian 16-bit value at bytes 4–5, the variable-header index is at 8–9, the frame count is at 14–17, and the block count is at byte 21. Each 8-byte index entry starts with a little-endian 32-bit frame index followed by a 32-bit stored length. See the [FSEQ specification](https://github.com/FalconChristmas/fpp/blob/master/docs/FSEQ_Sequence_File_Format.txt).

## Plan of Work

### Milestone 1 — Sync the Jira requirements

Target Model Tier: Low-Reasoning / Fast

When authorized to execute this milestone, call `mcp__atlassian__editJiraIssue` with `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4057"`, `contentFormat: "markdown"`, and `fields: [{id: "description", value: <markdown below>}]`. Read it back with `getJiraIssue` and confirm that the acceptance criteria match this plan. This milestone has no code changes.

    ## Summary

    Exporting a long sequence for a large display in the Falcon Player 2.6+ format can create oversized blocks and increase memory use. Exports shorter than ten frames can also contain an incorrect block count.

    ## Scope

    Correct how Falcon Player 2.6+ exports divide sequences into blocks. Preserve existing export options and normal export output.

    ## Acceptance Criteria

    - Given a 150,000-channel sequence with 28,634 frames at 50 ms, when it is exported with compression, then the file contains 255 blocks and the export buffers one block at a time.
    - Given a sequence with one through nine frames, when it is exported with compression, then the file has one block containing all its frames.
    - Given the same normal sequence exported from both builds with identical settings, then the files match after excluding the automatically generated identifier.
    - Given a corrected long export, when it is loaded on Falcon Player, then playback works across a block boundary and through the final frame.

    ## Validation

    Check representative normal, short, and large layouts in automated tests. Compare normal exports from both builds and check memory use and playback for a long compressed export.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Pin block layout and header regressions

Target Model Tier: Low-Reasoning / Fast

Add `src/Vixen.Tests/Export/FSEQCompressedWriterTests.cs` under namespace `Vixen.Tests.Export`. Use xUnit and the existing `Vixen.Tests` access to internal `Vixen.Core` members. Use the following test blueprint, with repository tab indentation. `BinaryPrimitives` reads numeric fields in the on-disk byte order. The test disables native compression so it can deterministically check the bytes and lengths written by the shared block path.

    using System.Buffers.Binary;
    using System.IO;
    using Vixen.Export;
    using Xunit;

    namespace Vixen.Tests.Export;

    public class FSEQCompressedWriterTests
    {
        [Theory]
        [InlineData(150000u, 3600u, 241u, 15u)]
        [InlineData(2400u, 1200u, 46u, 27u)]
        [InlineData(150000u, 28633u, 255u, 113u)]
        [InlineData(150000u, 28634u, 255u, 113u)]
        [InlineData(150000u, 36000u, 255u, 142u)]
        [InlineData(65536u, 65536u, 255u, 258u)]
        [InlineData(150000u, 20000000u, 255u, 78741u)]
        [InlineData(150000u, 0u, 0u, 0u)]
        [InlineData(150000u, 1u, 1u, 10u)]
        [InlineData(150000u, 9u, 1u, 10u)]
        [InlineData(150000u, 10u, 1u, 10u)]
        [InlineData(150000u, 11u, 2u, 10u)]
        public void ComputeBlockLayoutReturnsExpectedBlockCountAndSize(
            uint channels, uint frames, uint expectedBlocks, uint expectedFramesPerBlock)
        {
            uint blocks = FSEQCompressedWriter.ComputeBlockLayout(channels, frames, out uint framesPerBlock);

            Assert.Equal(expectedBlocks, blocks);
            Assert.Equal(expectedFramesPerBlock, framesPerBlock);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(9, 1)]
        [InlineData(10, 1)]
        [InlineData(11, 2)]
        public void ShortSessionBlockTableMatchesWrittenFrames(int frames, int blocks)
        {
            string path = Path.GetTempFileName();
            try
            {
                var writer = new FSEQCompressedWriter { EnableCompression = false };
                writer.OpenSession(new SequenceSessionData
                {
                    OutFileName = path,
                    NumPeriods = frames,
                    ChannelNames = ["Channel 1"]
                });
                try
                {
                    for (int frame = 0; frame < frames; frame++)
                    {
                        writer.WriteNextPeriodData([(byte)(frame + 1)]);
                    }
                }
                finally
                {
                    writer.CloseSession();
                }

                byte[] file = File.ReadAllBytes(path);
                int dataOffset = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4));
                Assert.Equal((uint)frames, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(14)));
                Assert.Equal((byte)blocks, file[21]);
                Assert.Equal(32 + 8 * blocks, (int)BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(8)));
                Assert.Equal(frames, file.Length - dataOffset);
                for (int block = 0; block < blocks; block++)
                {
                    int entry = 32 + 8 * block;
                    int start = 10 * block;
                    Assert.Equal((uint)start, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(entry)));
                    Assert.Equal((uint)Math.Min(10, frames - start), BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(entry + 4)));
                }
                Assert.Equal(Enumerable.Range(1, frames).Select(value => (byte)value).ToArray(), file[dataOffset..]);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }

Run Rider file inspections on the test file. An unresolved `ComputeBlockLayout` and compiler error CS0117 are expected until Milestone 3. To prove the existing writer regression before introducing that diagnostic, run the file tests alone first, then add the arithmetic theory. The cases with 0, 1, and 9 frames fail at the header block count with actual 255. Cases with 10 and 11 frames pass. Record both observations and fix incidental diagnostics in added lines. Keep production code out of this milestone.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Correct the layout and validate the writer

Target Model Tier: Mid-Reasoning

Before editing, inspect `git status`, read the full affected writer members in Gortex, and run `change(operation:"impact")` on `FSEQCompressedWriter`. Query `change(operation:"verify")` with the proposed helper signature if the edit changes a signature. Use Gortex guarded edits. Capture the normal export baseline from the unmodified writer before rebuilding with the fix.

In `src/Vixen.Core/Export/FSEQCompressedWriter.cs`, keep `private uint ComputeMaxBlockCount()` as the session adapter. Delegate to `internal static uint ComputeBlockLayout(uint channelsPerFrame, uint numberFrames, out uint framesPerBlock)` and assign `_framesPerBlock` via the out argument. Document the helper's result, out parameter, first-block rule, and zero-frame behavior. Use this arithmetic:

    if (numberFrames == 0)
    {
        framesPerBlock = 0;
        return 0;
    }
    if (numberFrames <= 10)
    {
        framesPerBlock = 10;
        return 1;
    }

    ulong size = (ulong)channelsPerFrame * numberFrames;
    ulong estimatedBlocks = Math.Clamp((size + 65_535UL) / 65_536UL, 1UL, 255UL);
    ulong remaining = numberFrames - 10u;
    ulong initialFramesPerBlock = Math.Max(10UL, numberFrames / estimatedBlocks);
    framesPerBlock = (uint)Math.Max(initialFramesPerBlock, (remaining + 253UL) / 254UL);
    return 1u + (uint)((remaining + framesPerBlock - 1UL) / framesPerBlock);

Make the existing 64 KiB constant an integer and use it in place of the two literals in the block estimate. The rounded-up division adds divisor minus one before dividing. The product of two `uint` values leaves room for the rounding addition in `ulong`. The old loop stopped when `ceil(remaining / framesPerBlock) <= 254`, which is equivalent to requiring `framesPerBlock >= ceil(remaining / 254)`. Taking the maximum with the old starting size therefore preserves every correct layout. The first block adds one to the tail block count, making 255 the maximum. Widen `_currentFrameInBlock` to `uint` so it can reach the computed threshold.

In the private `OpenSession` overload, allocate streams via `InitStream` only for nonzero `_numberFrames`; still reserve the full header and variable headers for an empty session. In public `CloseSession`, skip `ChangeBlock` for an empty session, since no block stream was opened. For nonempty sessions call `ChangeBlock(last: true)` to avoid allocating a replacement stream after writing the final block. Continue writing the header and closing the file for both cases. Retain existing compression and payload serialization. Keep the existing public signatures and document the updated `CloseSession` behavior with inherited docs and an empty-session remark.

Run `change(operation:"detect")`, then Gortex `tests`, `guards`, and `contract` using the changed symbol IDs. Run Rider file inspections on the modified writer and resolve diagnostics introduced by the change. Run the commands in Concrete Steps, verify the cases below, and record actual observations. If available, export and play the long fixture on FPP as part of this milestone.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — Record validation in Jira

Target Model Tier: Low-Reasoning / Fast

When authorized, fetch VIX-4057 with `getJiraIssue`. If the verified behavior requires a description change, use the Milestone 1 edit call with the corrected description. Post a single validation comment with `mcp__atlassian__addOrEditJiraIssueComment`, `cloudId: "vixenlights.atlassian.net"`, `issueIdOrKey: "VIX-4057"`, and `commentBody` using the following wording after filling in the observed results. State any skipped manual check with its reason. Read back with `listJiraIssueComments`.

    Corrected the block layout for large and short Falcon Player 2.6+ exports.

    - Automated regression checks — [actual test results]
    - Normal export comparison — [actual comparison result]
    - Long export memory and Falcon Player playback — [observed result or reason pending]

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

From `C:\Dev\Vixen-wt2`, using full Visual Studio MSBuild with the x64 C++/CLI toolset installed, run:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/" --filter FullyQualifiedName~FSEQCompressedWriterTests
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$($PWD.Path)/"

For manual checks, build the Release application using the repository's solution build and run from `Release/Output`. Preserve the same profile, sequence, mapping, sampling period, media filename, and compression setting for both builds. Use separate output directories or filenames outside the tracked tree. In the completion handoff, record build and test commands and results, plus the commit message prepared with the `commit-msg` skill for each completed repository-changing implementation milestone. Commit only when explicitly requested.

## Validation and Acceptance

The focused command should report 17 passed and zero failures after implementation. The full suite should pass. Before and after the fix, export a normal deterministic sequence using Falcon Player Sequence 2.6+. Mask bytes 24–31 in both files, then compare the full contents. For example, in PowerShell from the repository root:

    $baselineFseqBytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath '<baseline fseq>'))
    $fixedFseqBytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath '<fixed fseq>'))
    [Array]::Clear($baselineFseqBytes, 24, 8)
    [Array]::Clear($fixedFseqBytes, 24, 8)
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($baselineFseqBytes))
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($fixedFseqBytes))

The two hashes must match. Repeat with compression disabled to confirm the existing normal path. Export a 450 ms sequence at 50 ms with nine frames using compression. Confirm one indexed block starting at frame zero and check short playback on FPP if available.

Use an above-threshold fixture of 150,000 exported channels, 28,634 frames at 50 ms (23:51.700), with compression enabled. Use frame changes at the first ten-frame boundary, a later block boundary, and the end so playback can distinguish them. Verify 255 entries with start frames 0, 10, 123, and subsequent starts spaced 113 frames apart. Sum the compressed lengths and confirm they cover the payload from the channel-data offset to end of file. Monitor Vixen process memory during export and record peak and fixture details. The corrected tail block is at most 16,950,000 uncompressed channel bytes for this fixture before compressor overhead and stream copies; the old arithmetic allotted up to 1,431,600,000. The whole-process peak also includes rendering and compression state. The cap constrains the number of blocks, so block memory still grows with extremely large inputs. Record actual measurements without claiming a universal process-memory limit. Load the fixed file on FPP and verify playback and seeking across block boundaries, including the final frame. If the fixture or player is unavailable, record the specific unverified checks separately from the automated results.

## Idempotence and Recovery

The tests use fresh temporary files and clean them up. Repeat exports with fresh output paths to preserve baseline evidence. Rerun focused tests first after a failure. If a header check fails, inspect declared count, entries, and offsets before changing serialization. Before retrying a Jira update, read the current description or comment list, and reuse the existing comment ID if a prior submission succeeded.

## Artifacts and Notes

Issue and proposed acceptance criteria are tracked in [VIX-4057](https://vixenlights.atlassian.net/browse/VIX-4057).

On 2026-12-18 the Release x64 `Vixen_Tests` MSBuild command in Concrete Steps succeeded; the focused test command passed 17/17 and the full suite passed 1,283/1,283. Rider `get_file_problems` was invoked through the IDE dynamic tool executor with `errorsOnly false`. The writer has no errors, one warning on the existing untouched `_sparseRangeBlocks` collection, and weak warnings including style hints in the new helper. The test file initially had two warnings: an unused import and a redundant cast; both were removed. Its reinspection reports no errors or warnings, with weak style, naming, and allocation hints remaining. After these test edits, the Release x64 test-project build succeeded and all 17 focused tests passed.

The user supplied master-based baseline and fixed-build candidate exports under `C:\Dev\VIX-4056-Baseline\Baseline\sequences` and `C:\Dev\VIX-4056-Baseline\Candidate\sequences`. The compressed normal exports each contain 97,409 bytes and, after clearing identifier bytes 24–31, both have SHA-256 `7E64D16C2B50506F28043EDBB4B01160F7A9A10921BB17079792F1BF31B976F4`.

The compressed overflow fixture has 150,000 channels and 28,634 frames at 25 ms (11:55.850). The baseline has four block starts: 0, 10, 9,554, and 19,098. The candidate has 255 blocks, starting 0, 10, 123, and 236, with subsequent starts spaced 113 frames apart; its last block starts at 28,599 and holds 35 frames. All indexed lengths are nonzero and sum to the 1,280,055-byte payload. The user reports that FPP fsequtils tested and converted both candidate exports as readable; its version was not recorded. FPP playback and seeking, including the final frame, and peak export memory remain unverified.

The compression-disabled normal exports each contain 180,001,004 bytes and, after clearing bytes 24–31, both have SHA-256 `C2A1367D6AF7C32A611757F1B2954280F31443430734CA1C3F62B8E167948DAA`. Both report 150,000 channels, 1,200 frames at 50 ms, and compression flag zero.

The compressed nine-frame candidate reports 150,000 channels, nine frames at 50 ms, and one block starting at frame zero; its 129-byte indexed length matches the complete payload. The baseline advertises 255 blocks even though its variable-header index indicates one actual block entry, demonstrating the short-session header regression. The user played the candidate nine-frame file and the normal fixed-test file on a test FPP instance with no observed log errors. No lights or controllers were attached. Playback or seeking of the overflow fixture, including its final frame, has not been reported. Peak memory measurement is deferred at the user's direction.

## Interfaces and Dependencies

The sole new production API is `Vixen.Export.FSEQCompressedWriter.ComputeBlockLayout(uint channelsPerFrame, uint numberFrames, out uint framesPerBlock)` returning `uint`, with internal static visibility. It is independent of files, compressor state, and clock time. The writer keeps the existing `SequenceSessionData`, `Zstandard.Net`, and FSEQ v2.0 header structure. The automated writer tests use only small temporary files and standard .NET binary parsing.
