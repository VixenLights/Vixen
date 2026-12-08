# VIX-4053 Fix synchronized flashes in Twinkle

This ExecPlan is a living document maintained under `.agents/PLANS.md`. Keep `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` current as work proceeds.

## Purpose / Big Picture

A long Twinkle effect on a large prop should sparkle at its usual density throughout playback. With the default 400 ms pulse time and Coverage set to 1–5, many pixels currently start a pulse together at a repeatable time. After the correction, the 16-string, 50-pixel-per-string Mega Tree in the local test profile should show naturally varying sparkle without a flash tied to the Coverage setting. The expected long-run pulse-start rate and the longest possible wait stay at their current values.

## Progress

- [x] (2026-12-08 19:04Z) Read [VIX-4053](https://vixenlights.atlassian.net/browse/VIX-4053) and traced Twinkle scheduling and defaults in the active worktree.
- [x] (2026-12-08) Recreated the old timing mathematically and checked the replacement with 800 evenly spaced probability samples per Coverage value.
- [x] (2026-12-08) Synced VIX-4053's Jira description with the acceptance criteria and validation block; the original reproduction remains present.
- [x] (2026-12-08) User confirmed the baseline reproduction matches the issue in the local test profile; implemented the bounded wait sampler.
- [x] (2026-12-08) Built the final Twinkle module and solution in Release x64 with the MSBuild commands in Concrete Steps; both succeeded with NU1900 vulnerability-feed warnings and existing solution warnings.
- [x] (2026-12-08) User tested the patched local profile: Coverage 1–5 no longer flashes, shared twinkles work with Individual Elements off, all depth levels render correctly, and Coverage 50 looks very similar to production.
- [x] (2026-12-08) User confirmed the 120-second Coverage 1 playback, repeated fresh renders, and saved-copy scenario all passed.
- [x] (2026-12-08) Added the deterministic Twinkle timing regression; the filtered run passed all 9 cases. A subsequent terminal rerun of the full suite passed all 1,254 tests; the earlier 3 MegatreePatchingOrderTests failures were transient.
- [x] (2026-12-08) Added the verified profile and test results to VIX-4053 as Jira comment 40657; unresolved manual scenarios remain explicitly noted.

## Surprises & Discoveries

`TwinkleData` defaults to `IndividualChannels = true`, `DepthOfEffect = 0`, `AveragePulseTime = 400` ms, `PulseTimeVariation = 30`, `MinimumLevel = 0`, `MaximumLevel = 1`, and a white gradient. With the default depth and Individual Elements enabled, `Twinkle._PreRender` passes no shared schedule and `RenderElement` calls `GenerateTwinkleData` separately for each leaf pixel. Each schedule starts with an elapsed time of zero. With Individual Elements disabled, `_PreRender` generates one schedule and shares it across the targets, so intentional synchronized pulses remain part of that mode.

For an effective coverage fraction `c`, `Twinkle.GenerateTwinkleData` draws an exponential wait with scale `M / 2` and clips it to `M = AveragePulseTime / c`. `RandomGenerator.GetExponential(double)` computes the exponential draw from `GetUniform()`. About `exp(-2)`, or 13.53%, of all draws reach the cap, so about 108 of 800 first waits end at the same time. `RenderPulseSegment` samples those pulses into frames from the shared start time. With a 400 ms average pulse, first starts cluster at 40, 20, 13.333, 10, and 8 seconds for Coverage 1 through 5. The pulse peaks can appear slightly later. Two consecutive capped waits have probability `exp(-4)`, so the first cluster produces the strongest visible flash. This explains the issue's timing and why later flashes are harder to see. The Preview renders the scheduled pulses.

With 800 evenly spaced probability samples, the old clamp yields 108 starts at the cap in each case. The proposed sampler yields 1, 1, 2, 3, and 3 starts in the final 50 ms below the corresponding cap. A 10,000-sample midpoint grid gives a normalized mean of `0.4323323580` against the old analytic mean `0.4323323584`. These are numerical design checks. The reporter's reproduction is the baseline for the application check.

## Decision Log

- **2026-12-08, Codex.** Use a continuous exponential distribution limited to the existing wait cap. Choose its scale so its mean equals the mean of the old clipped waits. Clipping concentrates the tail at one point. Simply discarding that tail at the old scale would shorten the mean wait from `0.43233 M` to `0.34348 M` and raise the expected pulse-start rate by about 26%.
- **2026-12-08, Codex.** Make the probability-to-wait conversion internal and deterministic. Use post-implementation xUnit tests because the current conversion is embedded in the render scheduler and uses mutable static random state. Switch only the wait calculation and reuse one uniform draw per wait. The test profile verifies the connection to rendered output and the visible result.
- **2026-12-08, Codex.** Preserve settings, data serialization, target/depth selection, shared schedules, duration and level variation, and effect-end handling. Apply the continuous wait to both scheduling modes and every render through Twinkle. A rerender can generate a different random pattern as it does today.

## Outcomes & Retrospective

The bounded sampler is integrated, and the user reports that the patched local profile no longer flashes at Coverage 1–5. Shared twinkles with Individual Elements off and rendering at all depth levels work; Coverage 50 appears very similar to production. The Release x64 module and solution MSBuild commands in Concrete Steps succeeded, with NU1900 vulnerability-feed warnings and existing solution warnings. Milestone 3 added the direct Twinkle project reference and deterministic regression tests; the filtered test run passed all 9 cases. The full suite initially reported 3 existing MegatreePatchingOrderTests failures with NullReferenceException in PropertyManager.get_PropertyData(), but the user reran the same terminal command successfully with all 1,254 tests passing. The earlier failures are treated as transient runner/environment failures. Milestone 4 added Jira comment 40657 with the confirmed profile observations and automated results. The user subsequently confirmed the 120-second playback, repeated fresh renders, and saved-copy scenario also passed. Gortex classified the scheduler change as behavioral with a high-risk contract warning and identified no existing tests; no guard rules were configured.

## Context and Orientation

The environment is JetBrains Rider Air with Rider inspection tools and an exact Gortex worktree view. `src/Vixen.Modules/Effect/Twinkle/Twinkle.cs` contains `_PreRender`, `GetNodesToRenderOn`, `RenderElement`, `GenerateTwinkleData`, and both `RenderPulseSegment` overloads. `src/Vixen.Modules/Effect/Twinkle/TwinkleData.cs` contains the saved settings and defaults. `src/Vixen.Modules/Effect/Twinkle/RandomGenerator.cs` supplies the random draws. The sampler belongs to Twinkle and requires no change to the Preview, timeline editor, or prop configuration. The xUnit v3 test project is `src/Vixen.Tests/Vixen.Tests.csproj`. Add a direct project reference alongside its current effect references to test Twinkle's internal sampler.

## Plan of Work

### Milestone 1 — Synchronize the Jira specification

Target Model Tier: Low-Reasoning / Fast

In a future execution pass with authorization to edit Jira, call `mcp__atlassian__getJiraIssue` with `cloudId = "vixenlights.atlassian.net"`, `issueIdOrKey = "VIX-4053"`, `view = "full"`, `fields = ["description"]`, and `responseContentFormat = "html"`. Preserve the current description body and append the block below once. Call `mcp__atlassian__editJiraIssue` with the same `cloudId` and `issueIdOrKey`, `contentFormat = "html"`, and `fields = { "description": <existing HTML plus block> }`. If the block already exists, review it in place before sending any changes. Read back the description and verify the original reproduction and the acceptance criteria remain present.

    <h2>Acceptance criteria</h2>
    <ul>
      <li>Given a one-minute Twinkle with default settings on a 16-string, 50-pixel-per-string Mega Tree, when Coverage is set to 1, 2, 3, 4, or 5, the effect preview plays through the reported time without a repeatable burst of extra twinkles.</li>
      <li>Given a longer Twinkle, when playback continues past that time, sparkle density continues to vary naturally through the effect.</li>
      <li>Given the same effect settings, when the effect is rendered again, it retains its usual average rate of twinkles and respects the Individual Elements setting.</li>
    </ul>
    <h2>Validation</h2>
    <p>Compare preview playback before and after the fix using the local Mega Tree test profile. Repeat with a longer effect, default Coverage, and Individual Elements turned off. Run the automated timing regression.</p>

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2 — Remove the synchronized pulse starts

Target Model Tier: Mid-Reasoning

Run the baseline in Validation and Acceptance before changing production code and record the observations. Use a copy of the sequence in the existing test profile. If the baseline differs from the ticket, record the actual target count, settings, application build, and observed timestamp before comparing the patched build. Stop and reassess the diagnosis if the profile's flash follows a different timing rule.

Add `internal static double GetBoundedTwinkleWaitMilliseconds(double maximumMilliseconds, double unitSample)` to `VixenModules.Effect.Twinkle.RandomGenerator` in `src/Vixen.Modules/Effect/Twinkle/RandomGenerator.cs`. `maximumMilliseconds` is positive and finite for valid scheduler inputs. `unitSample` is in the open interval `(0, 1)` as guaranteed by `GetUniform()`. Throw `ArgumentOutOfRangeException` for a nonpositive maximum so a malformed pulse time fails as it did with `GetExponential(double)`. The open-interval precondition for the sampler is satisfied by every production call. Keep the sampler independent of random state. Use the following conversion and include a short comment explaining how the scale preserves the mean.

    private const double BoundedTwinkleScale = 1.21788989030505;
    private static readonly double BoundedTwinkleProbability =
        1.0 - Math.Exp(-1.0 / BoundedTwinkleScale);

    internal static double GetBoundedTwinkleWaitMilliseconds(double maximumMilliseconds, double unitSample)
    {
        if (maximumMilliseconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumMilliseconds));
        }

        return maximumMilliseconds * (-BoundedTwinkleScale * Math.Log(1.0 - unitSample * BoundedTwinkleProbability));
    }

For a normalized cap of 1, the old clipped distribution has expected value `(1 - exp(-2)) / 2`. An exponential distribution limited to `[0, 1]` with scale `s` has mean `s - 1 / (exp(1 / s) - 1)`. Solving for the same mean gives `s = 1.21788989030505`. The conversion maps each percentile to a distinct positive wait below the maximum before frame quantization. The bounded result remains useful for short effects where an unlimited wait would make blank runs more likely. Use tabs in C# source, and preserve the repository's existing file formatting outside the changed lines.

In `Twinkle.GenerateTwinkleData()` in `src/Vixen.Modules/Effect/Twinkle/Twinkle.cs`, keep `averageCoverage` and its nonpositive Coverage fallback to 1%. Keep `maxMillisecondsBetweenTwinkles = AveragePulseTime / averageCoverage`. Remove `meanMillisecondsBetweenTwinkles`, the exponential draw and clamp, and the old explanatory comments about that draw. At the same point inside the loop, use `double nextTime = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(maxMillisecondsBetweenTwinkles, RandomGenerator.GetUniform());`. Keep the conversion to `TimeSpan`, the loop exit after the effect end, the duration sampling, the end truncation and minimum-duration check, and the pulse curve logic. Leave both existing `GetExponential` overloads and the RNG itself intact.

In `src/Vixen.Modules/Effect/Twinkle/Twinkle.csproj`, add `<InternalsVisibleTo Include="Vixen.Tests" />` to an item group so the next milestone can call the internal sampler. Build the module, run the patched profile scenarios, and record results. Run the Rider inspection and Gortex post-edit steps in Concrete Steps on the three changed files. Review `git status --short` and use the project `commit-msg` skill to draft the milestone commit message for manual review.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3 — Add a deterministic timing regression

Target Model Tier: Low-Reasoning / Fast

In `src/Vixen.Tests/Vixen.Tests.csproj`, add `<ProjectReference Include="..\Vixen.Modules\Effect\Twinkle\Twinkle.csproj" />` beside the effect project references. Create `src/Vixen.Tests/Effects/TwinkleWaitDistributionTests.cs` with the following tests. The tests use xUnit v3 and use no UI or RNG state. The five Coverage cases demonstrate the reported boundary using a fixed set of 800 probability samples. The other cases pin ordering near the endpoints, the old mean, and handling of a nonpositive cap.

    using System;
    using VixenModules.Effect.Twinkle;
    using Xunit;

    namespace Vixen.Tests.Effects;

    public class TwinkleWaitDistributionTests
    {
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void BoundedWait_SpreadsLegacyCapStarts(int coverage)
        {
            const int pixelCount = 800;
            const double pulseMilliseconds = 400.0;
            const double comparisonWindowMilliseconds = 50.0;
            double cap = pulseMilliseconds / (coverage / 100.0);
            int oldAtCap = 0;
            int updatedNearCap = 0;

            for (int pixel = 0; pixel < pixelCount; pixel++)
            {
                double unitSample = (pixel + 0.5) / pixelCount;
                double legacyWait = Math.Min(-cap / 2.0 * Math.Log(1.0 - unitSample), cap);
                double updatedWait = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, unitSample);

                if (legacyWait == cap)
                {
                    oldAtCap++;
                }

                Assert.True(updatedWait > 0.0 && updatedWait < cap);
                if (updatedWait >= cap - comparisonWindowMilliseconds)
                {
                    updatedNearCap++;
                }
            }

            Assert.Equal(108, oldAtCap);
            Assert.InRange(updatedNearCap, 0, 4);
        }

        [Fact]
        public void BoundedWait_PreservesLegacyExpectedInterval()
        {
            const int sampleCount = 10_000;
            const double cap = 1.0;
            double sum = 0.0;
            for (int index = 0; index < sampleCount; index++)
            {
                double unitSample = (index + 0.5) / sampleCount;
                sum += RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, unitSample);
            }

            double oldMean = cap * (1.0 - Math.Exp(-2.0)) / 2.0;
            Assert.InRange(Math.Abs(sum / sampleCount - oldMean), 0.0, 1e-8);
        }

        [Fact]
        public void BoundedWait_OrdersSamplesNearBothEndpoints()
        {
            const double cap = 800.0;
            double early = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 1e-9);
            double middle = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 0.5);
            double late = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 1.0 - 1e-9);

            Assert.True(0.0 < early && early < middle && middle < late && late < cap);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-1.0)]
        public void BoundedWait_RejectsNonpositiveCap(double cap)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 0.5));
        }
    }

Run the full-MSBuild test target and the filtered test command in Concrete Steps. Expect nine new passing cases. Then run the unfiltered suite and expect all tests to pass. Run Rider inspections and Gortex post-edit checks on both touched files. Update the evidence and use `git status --short` and the project `commit-msg` skill for the milestone commit message.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4 — Record the validated result in Jira

Target Model Tier: Low-Reasoning / Fast

In a future execution pass with authorization to update Jira, use the Milestone 1 read and edit parameters if the verified requirements or test plan changed. Keep the original report and its comment. Once the automated and manual checks have passed, check the current comments for the same result and call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId = "vixenlights.atlassian.net"`, `issueIdOrKey = "VIX-4053"`, `contentFormat = "markdown"`, and `commentBody` equal to the text below. Use actual recorded results if they differ from the planned wording, and keep unresolved checks visible.

    Verified in the local Mega Tree profile. One-minute Twinkle effects at Coverage 1 through 5 played through the reported times without the repeatable flash. Also checked the longer effect, default Coverage, and shared twinkle behavior with Individual Elements disabled. All nine timing regression cases and the full test suite passed.

Verify the returned comment and record the result in `Outcomes & Retrospective`.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Run these commands from the repository root in PowerShell. Use the Visual Studio Developer PowerShell or the full Visual Studio MSBuild executable so the test build has the C++/CLI toolchain. Build Twinkle first for narrow compile feedback. Build the full Release x64 solution for local preview playback and the `Vixen_Tests` target for automated tests.

    msbuild src/Vixen.Modules/Effect/Twinkle/Twinkle.csproj -m -restore -t:Build -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 "-p:SolutionDir=$((Get-Location).Path)/" -v:m
    msbuild Vixen.sln -m -restore -t:Build -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 "-p:SolutionDir=$((Get-Location).Path)/" --filter FullyQualifiedName~TwinkleWaitDistributionTests
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 "-p:SolutionDir=$((Get-Location).Path)/"

Expect the module and test builds to succeed and the filtered test to report 9 passed, 0 failed. Before modifying production or test files, query Gortex `change(operation:"impact")` on affected existing symbols or files. Use Gortex for edits. After editing, use `change(operation:"detect")` and use returned IDs with `tests`, `guards`, and `contract`. The design pass obtained exact source for the scheduler but the impact contract was still pending. Retry on the execution worktree and record any unavailable graph check. Every code milestone must run Rider's Run file inspections check for each modified or added file. Use `mcp__jetbrains_air_ide__post_edit_quality_check` with the relative `file`, `run_inspections = true`, `reformat = false`, and `min_severity = "warning"`. If the IDE hook is disabled, run the Rider file-problem check directly. Resolve any introduced problems and `.editorconfig` violations within edited lines before the stop boundary.

## Validation and Acceptance

Launch the baseline build, select the reproduction profile, and open its test sequence. In a duplicate sequence, place an isolated 60-second Twinkle on the 16×50 Mega Tree. Confirm Individual Elements is on, depth is 0, average pulse is 400 ms, and the target is the top-level Mega Tree with all 800 leaves. Play from the effect start in the effect preview and record what happens near 40 s at Coverage 1, 20 s at 2, 13.33–13.5 s at 3, 10 s at 4, and 8 s at 5. Include several seconds on either side of each point. Keep effects and layers from overlapping the tested prop.

Launch the patched Release build and repeat those five cases. Trigger fresh renders and replay from the effect start at least twice per case. A successful run shows sparse twinkles throughout without the brief collective flash at the reported times. Normal fluctuations in a random sparkle are expected. Add a 120-second Coverage 1 run to inspect the first cap and later playback through 80 seconds. Also run a short default Coverage 50 effect and a saved copy of the affected effect to confirm normal sparkle and saved settings. With Individual Elements off, confirm the targets still pulse together. With Individual Elements on and a supported nonzero depth on the Mega Tree, confirm the selected groups still pulse as units. Record the build, settings, observations, and any screenshots or clips available from the test profile. All nine regression cases and the full suite must pass before reporting full validation.

## Idempotence and Recovery

Use a duplicate sequence for the comparison and preserve the existing test profile as the baseline. Preview replays and validation builds can be repeated. If a rebuild appears to load old behavior, confirm the launched executable is from the patched Release output and that a settings edit or reload triggered a fresh render. If the test build cannot resolve `VCTargetsPath`, switch to full Visual Studio MSBuild with the C++/CLI components, then rerun the test target before using `dotnet test --no-build`. For Jira milestones, read the current description or comments before writing so retries preserve reporter evidence and avoid duplicate content.

## Artifacts and Notes

The design's deterministic comparison used midpoint probabilities `(i + 0.5) / 800`, for `i` from 0 to 799, and a 50 ms comparison window. The sample count near the old cap is a reproducible distribution check. Add the actual Build/Test summaries and a concise profile baseline versus patched result here as execution proceeds.

    Coverage                       1      2      3      4      5
    Old starts at the cap        108    108    108    108    108
    Proposed starts in last 50ms   1      1      2      3      3

    Milestone 3 validation: Vixen_Tests target succeeded; filtered TwinkleWaitDistributionTests 9 passed, 0 failed; the user's subsequent terminal rerun of the unfiltered suite passed all 1,254 tests, 0 failed, 0 skipped. The user also confirmed the 120-second playback, repeated fresh renders, and saved-copy scenario passed.

## Interfaces and Dependencies

The only new C# method is `internal static double VixenModules.Effect.Twinkle.RandomGenerator.GetBoundedTwinkleWaitMilliseconds(double maximumMilliseconds, double unitSample)`. Twinkle uses the existing uniform generator and `System.Math`. `Vixen.Tests` uses its existing xUnit v3 package, a project reference to `Twinkle.csproj`, and that project's internal visibility declaration. The update requires no package, persistence migration, or change to public effect properties.

Revision 2026-12-08: Recorded the user's patched-profile results and remaining validation so the next milestone starts from verified evidence.
