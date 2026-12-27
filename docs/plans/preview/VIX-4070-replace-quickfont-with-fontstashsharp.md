# VIX-4070: Replace QuickFont and SharpFont with FontStashSharp for moving-head preview legends

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It must be maintained in accordance with `.agents/PLANS.md` (path from the repository root).

## Architecture Design: VIX-4070

- **Detected IDE Environment:** JetBrains Rider (Air) with Rider MCP hooks (`get_file_problems`, `lint_files`, `build_solution_start`, `test_run_start`) and the Gortex code graph. Every code-modifying milestone ends with Rider file inspections on all touched files.
- **Core Strategy:** Swap the text-rendering library behind a single call site. The legend is drawn in one method, `MovingHeadOpenGL.DrawLegend`. It will call a small in-tree OpenGL renderer, `GLTextRenderer`, which implements FontStashSharp's renderer interface; FontStashSharp lays out and rasterizes the glyphs. Pure math and lookups (font file resolution, the world-space transform, colour conversion) go in a static helper, `LegendTextLayout`, so they can be unit tested without an OpenGL context. Object lifetime follows `dotnet-design-pattern-review`: the font system and renderer are expensive GL-backed objects shared by every moving head. They are held in one reference-counted holder, `LegendTextResources`, so that disposing one moving head does not destroy resources the others are still using. The current QuickFont code has exactly that defect.
- **Testing Strategy: TDD (Test-First) for the pure helper, plus manual UI verification for rendering.** `LegendTextLayout` is a new, pure, well-defined contract with no WinForms or OpenGL dependency, so its tests are written first and fail to compile until the helper exists. GPU drawing (shader, textures, draw calls) cannot be unit tested without a GL context and a WinForms `GLControl`; under the WinForms UI exclusion rule it is verified manually in the running preview against baseline screenshots.
- **Data Model & Property Contracts:** No serialized data changes. `IMovingHead.Legend`, `IMovingHead.LegendColor` and `IMovingHead.IncludeLegend`, and the preview shape property `PreviewMovingHead.ShowLegend`, keep their meaning and types. New types are listed under "Interfaces and Dependencies".
- **Mathematical / Boundary Logic:** FontStashSharp lays text out in a Y-down coordinate space: the origin is the top-left and +Y runs down the page. The preview's world space is Y-up. QuickFont negated Y internally, so text hung downward from the anchor point. Reproduce this with the model matrix `Matrix4.CreateScale(1, -1, 1) * Matrix4.CreateTranslation(anchor)`. OpenTK uses row vectors, so the scale is applied first, then the translation. Font size: QuickFont built Courier New at 32 points at 96 DPI, which is an em size of 32 × 96 / 72 ≈ 42.67 pixels. FontStashSharp is configured with `UseEmToPixelsScale = true` and asked for that em size, so glyph sizes match. Edge cases: an empty or null legend draws nothing; a missing `cour.ttf` falls back to `consola.ttf`, then `arial.ttf`; if none exists, legends are skipped and a warning is logged once, and the preview must not crash.
- **Subsystem Component Matrix:** `src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/MovingHeadOpenGL.cs` changes its constructor, static fields, `DrawLegend` and `Dispose`. New files go under `src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/Text/`. Build files: `Directory.Packages.props`, `src/Vixen.Modules/Editor/FixtureGraphics/FixtureGraphics.csproj`, `src/Vixen.Common/Libraries/Libraries.csproj`. Three binaries are deleted from `src/Vixen.Common/Libraries/`. New tests go in `src/Vixen.Tests/Preview/FixtureGraphics/LegendTextLayoutTests.cs`. The render loop in `src/Vixen.Modules/Preview/VixenPreview/OpenGL/OpenGLPreviewForm.cs` is not modified; it is only relied on.

## Purpose / Big Picture

The OpenGL preview can show a legend under each moving-head fixture, for example `D255, Z128`, listing the active labelled functions and their DMX values. Today that text is drawn by QuickFont, which needs SharpFont and the native `freetype6.dll`. Neither QuickFont nor SharpFont is maintained upstream, so Vixen keeps private forks of both (github.com/VixenLights/QuickFont and github.com/VixenLights/SharpFont) only to move them to each new .NET and OpenTK release. The binaries also have to pass the licence review needed for code signing (VIX-4059).

After this change, legends look and behave exactly as before. They are drawn with FontStashSharp, a maintained, fully managed NuGet library under the Zlib licence. QuickFont, SharpFont and FreeType are gone from the build output and the installer, and the two forks can be archived. To see it working, open a show in the OpenGL preview whose moving-head fixture profile has a "Preview Legend" character on a range or index function, play a sequence that drives that function, and watch the legend text appear under the fixture.

## Progress

- [x] (2026-12-27) Milestone 1: JIRA issue VIX-4070 created with summary, scope and acceptance criteria. The user confirmed it is correct; no update required.
- [x] (2026-12-27) Milestone 2: Unit tests for `LegendTextLayout` written first. Test file added; the build fails with CS0234 for the missing `VixenModules.Editor.FixtureGraphics.OpenGL.Text` namespace, as expected. Committed in bcdccc2c1.
- [x] (2026-12-27) Milestone 3 (code): package added, `Text` types implemented, `MovingHeadOpenGL` switched over; Debug build and all 1301 tests pass (8 new). **Manual preview checks passed (2026-12-27).**
- [x] (2026-12-27) Milestone 4 (code): QuickFont, SharpFont and FreeType removed. Clean Release rebuild, 1301 tests and Deploy build pass; Release/Output and the MSI contain none of the three and all six FontStashSharp-chain DLLs. Manual Release-build check passed: zoom and pan work, legend stays attached and scales, hidden when Show Legend is off, three open/close cycles render, no GL errors. (No camera rotate control is exposed in the preview.)
- [x] (2026-12-27) Milestone 5: VIX-4070 description updated for the deliberate font change (Times New Roman, Arial fallback; zoom and pan only) and validation comment posted (comment 40703). Status unchanged (In Progress), Fix Version empty.
- [ ] After merge (manual, maintainer): archive github.com/VixenLights/QuickFont and github.com/VixenLights/SharpFont.

## Surprises & Discoveries

- Observation: QuickFont is used in exactly one place, and SharpFont is never referenced by Vixen code.
  Evidence: the only `using QuickFont` is in `src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/MovingHeadOpenGL.cs`. Only `FixtureGraphics.csproj` has a `<Reference Include="QuickFont">`. SharpFont and `freetype6.dll` are copied only as runtime content by `src/Vixen.Common/Libraries/Libraries.csproj`.
- Observation: legend text only appears while a sequence drives a function whose fixture profile has a "Preview Legend" label. Enabling "Show Legend" alone shows nothing.
  Evidence: `MovingHeadIntentHandler.Reset()` clears `MovingHead.Legend` every frame (`src/Vixen.Modules/Preview/VixenPreview/Shapes/MovingHeadIntentHandler.cs` around line 282). `UpdateLegend(string label, string value)` skips empty labels. The label comes from the "Preview Legend" column in the fixture property editor (`src/Vixen.Modules/Editor/FixturePropertyEditor/Views/FunctionTypeView.xaml`), which is saved as `FixtureFunction.Label`. The user confirmed a working test case after setting a label.
- Observation: the QuickFont resources are static and shared, but any one moving head's `Dispose()` destroys them for all.
  Evidence: `MovingHeadOpenGL.Dispose()` disposes the static `_qFont` and `_qFontDrawing` and calls `QFontDrawing.DisposeStaticState()`. Today this is harmless only because `OpenGlPreviewForm.Dispose` disposes every moving head together.
- Observation: QuickFont's draw call turns on alpha blending with `SrcAlpha, OneMinusSrcAlpha`, leaves depth testing as it found it, and finishes by unbinding its VAO, buffer and program.
  Evidence: `QFontDrawing.Draw()` in the VixenLights/QuickFont fork. The preview form sets the same blend function and enables depth testing at startup (`OpenGLPreviewForm.cs` around lines 397–405).
- Observation: QuickFont rasterized at 96 DPI, so "32" meant 32 points, about 42.67 px per em.
  Evidence: `FreeTypeFont.cs` in the fork: `private const uint DPI = 96;` and `SetCharSize(0, Size, 0, DPI)`.
- Observation: FontStashSharp's dependency chain is all permissively licensed and adds no native binaries on .NET 10.
  Evidence: nuspecs for FontStashSharp.PlatformAgnostic 1.6.2 (Zlib), FontStashSharp.Base 1.2.9 (Zlib), FontStashSharp.Rasterizers.StbTrueTypeSharp 1.2.9 (Zlib), StbTrueTypeSharp 1.26.13 (Unlicense OR MIT), StbImageSharp 2.30.16 (Unlicense OR MIT), Cyotek.Drawing.BitmapFont 2.0.4 (MIT; on .NET Standard 2.0 and later it pulls in no further packages), System.Numerics.Vectors 4.5.0 (MIT).

## Decision Log

- Decision: replace QuickFont with FontStashSharp.PlatformAgnostic rather than drawing the text into a GDI+ bitmap uploaded as a texture.
  Rationale: the user chose it. It is actively maintained (1.6.2, October 2026), Zlib licensed, fully managed with no native DLL, and its repository has an OpenTK sample to adapt. Glyph-atlas text stays crisp under camera zoom.
  Date/Author: 2026-12-27 / user + Claude
- Decision: use non-premultiplied glyph output (`FontSystemSettings.PremultiplyAlpha = false`) and do not change the blend function.
  Rationale: the preview already uses `BlendFunc(SrcAlpha, OneMinusSrcAlpha)`, which expects non-premultiplied colour. The FontStashSharp sample uses premultiplied output with `BlendFunc(One, OneMinusSrcAlpha)`. Matching the app avoids changing GL state that the volume shaders rely on.
  Date/Author: 2026-12-27 / Claude
- Decision: leave depth-test state untouched while drawing legends; enable blending (idempotent) and unbind program, VAO and buffers afterwards, as QuickFont did.
  Rationale: this keeps the visual result identical to today. If Milestone 3 shows legends hidden behind fixture geometry where they were visible before, record that under Surprises and revisit.
  Date/Author: 2026-12-27 / Claude
- Decision: `UseEmToPixelsScale = true` with an em size of 32 × 96 / 72 pixels.
  Rationale: this reproduces QuickFont's glyph size exactly instead of guessing. The value is one constant, `LegendTextLayout.FontEmPixelSize`, in case the visual comparison calls for adjustment.
  Date/Author: 2026-12-27 / Claude
- Decision: share GL resources through a reference-counted `LegendTextResources` holder.
  Rationale: it fixes the latent dispose-one-breaks-all defect. Creation still happens lazily on the GL thread when the first moving head is constructed, the same timing as today.
  Date/Author: 2026-12-27 / Claude
- Decision: put pure logic in a public static `LegendTextLayout` class and test it from `src/Vixen.Tests`.
  Rationale: `Vixen.Tests` already references `VixenPreview`, which references `FixtureGraphics`, so the types are reachable with no new project reference. Public members get XML docs per the `csharp-docs` skill.
  Date/Author: 2026-12-27 / Claude
- Decision: tighten letter spacing with `LegendTextLayout.CharacterSpacing = -5f` (passed as `characterSpacing` to `DrawText`); keep `FontEmPixelSize` at 32 pt / 96 DPI.
  Rationale: the visual comparison against the baseline showed FontStashSharp spacing noticeably wider than QuickFont. The user judged -5 px good. The remaining wider gap after the comma and space (QuickFont appeared to narrow them; Courier cells are fixed width here) was accepted as is; word-by-word drawing was considered and declined.
  Date/Author: 2026-12-27 / user + Claude
- Decision: use Times New Roman (`times.ttf`), falling back to Arial (`arial.ttf`), instead of Courier New, and set `CharacterSpacing` to -3f.
  Rationale: a proportional font gives the comma and space their natural narrow widths, which the user preferred over the monospaced look; both fonts ship with every Windows install. This supersedes the Courier New / Consolas / Arial list and the -5f spacing in earlier entries and in the plan's font-resolution tests.
  Date/Author: 2026-12-27 / user + Claude
- Decision: the JIRA specification milestone (M1) is complete without changes.
  Rationale: the user reviewed VIX-4070 and stated the description is correct.
  Date/Author: 2026-12-27 / user

## Outcomes & Retrospective

All milestones complete; remaining step is the maintainer archiving the forks after merge. Milestone 3 code complete. Deviations: `FontSystem.GetFont` returns `SpriteFontBase` (not `DynamicSpriteFont`), so `LegendTextResources.Font` is `SpriteFontBase?`; `FontSystemSettings.PremultiplyAlpha` is obsolete in 1.6.2, so `GlyphRenderResult = NonPremultiplied` is used instead; FixtureGraphics has neither nullable nor implicit usings enabled, so the new files use `#nullable enable` and an explicit `using System.IO;`; NLog resolved transitively. Visual comparison not yet done.

## Context and Orientation

Vixen is a Windows desktop application (.NET 10, WPF and WinForms) for sequencing light shows. The "preview" shows a simulated light display. Its OpenGL variant is the WinForms form `src/Vixen.Modules/Preview/VixenPreview/OpenGL/OpenGLPreviewForm.cs`, which hosts an `OpenTK.GLControl.GLControl`. OpenTK is the .NET binding to OpenGL; version 4.9.4 is pinned in `Directory.Packages.props`. Within FixtureGraphics, OpenGL calls go through `OpenTK.Graphics.OpenGL` (`GL.*`), and math types come from `OpenTK.Mathematics` (`Matrix4`, `Vector3`).

A "moving head" is a motorised DMX fixture whose beam pans and tilts. In the preview, each one is a shape, `src/Vixen.Modules/Preview/VixenPreview/Shapes/PreviewMovingHead.cs`, which owns a `MovingHeadOpenGL` (`src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/MovingHeadOpenGL.cs`) that builds and draws the fixture's 3-D geometry. Each frame, `OpenGlPreviewForm.RenderStaticPreviewShapes` renders the volumes of all moving heads, then calls `DrawOpenGL(...)` on each shape. `PreviewMovingHead.DrawOpenGL` calls `MovingHeadOpenGL.DrawLegend(translateX, translateY, projectionMatrix, viewMatrix)` when the shape's `ShowLegend` property is true. `DrawLegend` itself draws only if `MovingHead.IncludeLegend` is true. It computes a world-space anchor:

    new Vector3(
        (float)(translateX + _geometry.GetBaseLegendXPosition()),
        (float)(translateY - 1.0 * _geometry.GetBottomOfViewport()),
        (float)-_geometry.GetBaseDepth())

and prints `MovingHead.Legend` in `MovingHead.LegendColor` (a `System.Drawing.Color`, red by default) with QuickFont, using `viewMatrix * projectionMatrix` as the transform. The legend string itself is built by `MovingHeadIntentHandler.UpdateLegend` from fixture functions that have a "Preview Legend" label; see Surprises & Discoveries.

Existing shaders in this module (`src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/Shaders/VolumeShader.cs`) use `#version 330`, uniforms named `modelMatrix`, `viewMatrix` and `projectionMatrix`, and compute `gl_Position = projectionMatrix * viewMatrix * modelMatrix * vec4(vPosition, 1.0)`, uploading OpenTK matrices with `GL.UniformMatrix4(location, false, ref matrix)`. The new text shader follows the same convention so the same matrices can be passed straight through.

FontStashSharp terms used below. A "font system" (`FontStashSharp.FontSystem`) holds loaded font files and a glyph atlas: one or more textures into which rendered glyph bitmaps are packed. `fontSystem.GetFont(size)` returns a `DynamicSpriteFont`, whose `DrawText(IFontStashRenderer2 renderer, string text, System.Numerics.Vector2 position, FSColor color)` lays out the string and calls `renderer.DrawQuad(texture, ref topLeft, ref topRight, ref bottomLeft, ref bottomRight)` once per glyph. Each vertex is a `FontStashSharp.Interfaces.VertexPositionColorTexture`, laid out sequentially with no padding: `System.Numerics.Vector3 Position` (12 bytes), `FSColor Color` (4 bytes: R, G, B, A), `System.Numerics.Vector2 TextureCoordinate` (8 bytes), 24 bytes in all. The renderer exposes `ITexture2DManager TextureManager`, which FontStashSharp uses to create atlas textures (`object CreateTexture(int width, int height)`), query them (`System.Drawing.Point GetTextureSize(object texture)`) and upload glyph pixels (`void SetTextureData(object texture, System.Drawing.Rectangle bounds, byte[] data)`, RGBA, 4 bytes per pixel). When a `FontSystem` is disposed, it disposes any atlas texture object that implements `IDisposable`. FontStashSharp uses `System.Numerics` vector types, which clash by name with `OpenTK.Mathematics`; use `using` aliases in the new files.

Build layout: every project builds into the shared `Debug/Output` or `Release/Output` folder (`src/Directory.Build.props` sets `CopyLocalLockFileAssemblies=true`), so NuGet DLLs land there automatically. The installer (`src/Vixen.Installer/VixenReleasePackage.wxs`) harvests everything under `$(Configuration)\Output\**`. A stale DLL left in a non-clean output folder would therefore still be packaged; always validate with a Rebuild. Package versions are pinned centrally in `Directory.Packages.props` at the repository root; projects use `<PackageReference Include="..."/>` without versions.

Branching: this work starts from an up-to-date `master` on a new branch named `VIX-4070`. Do not commit unless the user asks; each milestone outputs a commit message following `.agents/skills/commit-msg/SKILL.md`.

## Plan of Work

Milestone 1 is complete. The JIRA issue is already correct.

Milestone 2 writes the unit tests for `LegendTextLayout` before the class exists. Milestone 3 captures baseline screenshots on the unchanged build, then adds the package, the `Text` folder types and the `MovingHeadOpenGL` changes, and compares against the baseline. Milestone 4 deletes the old binaries and their project entries, and proves they are gone from a clean build and installer. Milestone 5 posts the JIRA validation comment. Each milestone stops for manual review and commit.

## Concrete Steps

All commands run from the repository root (for example `C:\Dev\Vixen`) in Git Bash or PowerShell.

- [x] **Milestone 1: JIRA Issue Specification Sync**
  - Target Model Tier: Low-Reasoning / Fast
  - Context: VIX-4070 (https://vixenlights.atlassian.net/browse/VIX-4070), cloudId `cc8261dc-f522-4dfa-96f0-3effdc1f0a1f`.
  - Plan of Work: make sure the issue's description carries the final requirements and acceptance criteria.
  - Concrete Steps: none. The issue was created on 2026-12-27 with Summary, Scope and Acceptance Criteria sections that match this plan, and the user confirmed it is correct.
  - Validation and Acceptance: the user confirmed VIX-4070 is correct as written.
  - STOP BOUNDARY: complete. Nothing in the repository changed, so no commit.

- [x] **Milestone 2: Unit tests for LegendTextLayout (TDD, test-first)**
  - Target Model Tier: Low-Reasoning / Fast
  - Context: test project `src/Vixen.Tests/Vixen.Tests.csproj` (xUnit v3, Arrange/Act/Assert comments, XML doc summary on each test, tabs). It already references `VixenPreview`, which references `FixtureGraphics`, so no project reference is added. Do NOT modify any production file in this milestone.
  - Plan of Work: create `src/Vixen.Tests/Preview/FixtureGraphics/LegendTextLayoutTests.cs` with the content below. It will not compile until Milestone 3 adds `LegendTextLayout`. That is expected.
  - Concrete Steps: create the file with exactly this content (tabs for indentation):

        using System.Drawing;
        using OpenTK.Mathematics;
        using VixenModules.Editor.FixtureGraphics.OpenGL.Text;
        using Xunit;

        namespace Vixen.Tests.Preview.FixtureGraphics
        {
        	/// <summary>
        	/// Verifies the pure layout helpers used to draw moving-head legends in the OpenGL preview.
        	/// </summary>
        	public sealed class LegendTextLayoutTests
        	{
        		private const string FontsFolder = @"C:\Windows\Fonts";

        		/// <summary>
        		/// Verifies that Courier New is chosen when it is installed.
        		/// </summary>
        		[Fact]
        		public void ResolveFontPath_WhenCourierNewExists_ReturnsCourierNew()
        		{
        			// Arrange
        			var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        			{
        				Path.Combine(FontsFolder, "cour.ttf"),
        				Path.Combine(FontsFolder, "consola.ttf"),
        				Path.Combine(FontsFolder, "arial.ttf"),
        			};

        			// Act
        			var result = LegendTextLayout.ResolveFontPath(FontsFolder, existing.Contains);

        			// Assert
        			Assert.Equal(Path.Combine(FontsFolder, "cour.ttf"), result);
        		}

        		/// <summary>
        		/// Verifies the fallback order when Courier New is missing.
        		/// </summary>
        		[Theory]
        		[InlineData("consola.ttf", "consola.ttf")]
        		[InlineData("arial.ttf", "arial.ttf")]
        		public void ResolveFontPath_WhenCourierNewMissing_ReturnsFirstAvailableFallback(string available, string expected)
        		{
        			// Arrange
        			var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(FontsFolder, available) };

        			// Act
        			var result = LegendTextLayout.ResolveFontPath(FontsFolder, existing.Contains);

        			// Assert
        			Assert.Equal(Path.Combine(FontsFolder, expected), result);
        		}

        		/// <summary>
        		/// Verifies that no path is returned when none of the preferred fonts exist.
        		/// </summary>
        		[Fact]
        		public void ResolveFontPath_WhenNoPreferredFontExists_ReturnsNull()
        		{
        			// Act
        			var result = LegendTextLayout.ResolveFontPath(FontsFolder, _ => false);

        			// Assert
        			Assert.Null(result);
        		}

        		/// <summary>
        		/// Verifies that the text origin maps onto the legend anchor point.
        		/// </summary>
        		[Fact]
        		public void CreateModelMatrix_TransformsTextOriginToAnchor()
        		{
        			// Arrange
        			var anchor = new Vector3(100f, 200f, -30f);
        			var model = LegendTextLayout.CreateModelMatrix(anchor);

        			// Act
        			var result = Vector3.TransformPosition(Vector3.Zero, model);

        			// Assert
        			Assert.Equal(anchor, result);
        		}

        		/// <summary>
        		/// Verifies that text laid out downward (positive Y in text space) hangs below the anchor in the Y-up world.
        		/// </summary>
        		[Fact]
        		public void CreateModelMatrix_FlipsTextSpaceYSoTextHangsBelowAnchor()
        		{
        			// Arrange
        			var anchor = new Vector3(100f, 200f, -30f);
        			var model = LegendTextLayout.CreateModelMatrix(anchor);

        			// Act
        			var result = Vector3.TransformPosition(new Vector3(10f, 5f, 0f), model);

        			// Assert
        			Assert.Equal(new Vector3(110f, 195f, -30f), result);
        		}

        		/// <summary>
        		/// Verifies that colour conversion preserves every channel including alpha.
        		/// </summary>
        		[Fact]
        		public void ToFSColor_PreservesArgbChannels()
        		{
        			// Arrange
        			var color = Color.FromArgb(128, 255, 64, 32);

        			// Act
        			var result = LegendTextLayout.ToFSColor(color);

        			// Assert
        			Assert.Equal((byte)255, result.R);
        			Assert.Equal((byte)64, result.G);
        			Assert.Equal((byte)32, result.B);
        			Assert.Equal((byte)128, result.A);
        		}

        		/// <summary>
        		/// Verifies that the em size reproduces QuickFont's 32 point font at 96 DPI.
        		/// </summary>
        		[Fact]
        		public void FontEmPixelSize_Matches32PointsAt96Dpi()
        		{
        			// Assert
        			Assert.Equal(32f * 96f / 72f, LegendTextLayout.FontEmPixelSize, 3);
        		}
        	}
        }

  - Run the Rider inspection (`get_file_problems`) on the new file. The only expected problems are unresolved references to `LegendTextLayout` and `FSColor`.
  - Validation and Acceptance: build the test target as in the Validation section. The expected outcome is a compile failure: error CS0234/CS0246 saying the type or namespace `LegendTextLayout` (namespace `VixenModules.Editor.FixtureGraphics.OpenGL.Text`) could not be found. No production file has changed (`git status` shows only the new test file).
  - STOP HERE for manual review and commit execution before proceeding.

- [ ] **Milestone 3: FontStashSharp renderer and MovingHeadOpenGL switch-over**
  - Target Model Tier: Mid-Reasoning
  - Context: the files and contracts are in "Interfaces and Dependencies". Read `MovingHeadOpenGL.cs` in full and `Shaders/VolumeShader.cs` first. Follow `.agents/skills/csharp-docs/SKILL.md` for XML docs on every new public member and on the changed members of `MovingHeadOpenGL`.
  - Plan of Work:
    1. **Baseline first (manual, before any code change).** Build Debug on the unchanged branch, open a profile whose moving-head fixture has a "Preview Legend" character on a range or index function (the maintainer has a working test case), open the OpenGL preview, play a sequence that drives the function, and save screenshots to the scratch area (not the repository). Take them at default zoom, zoomed in, and with the camera rotated. Also try a different "Legend Color" if the shape exposes it.
    2. Add `<PackageVersion Include="FontStashSharp.PlatformAgnostic" Version="1.6.2" />` to `Directory.Packages.props`, alphabetically with the existing entries. Check nuget.org for a newer 1.x release and use it if one exists, recording the version in the Decision Log.
    3. In `src/Vixen.Modules/Editor/FixtureGraphics/FixtureGraphics.csproj`, add `<PackageReference Include="FontStashSharp.PlatformAgnostic" />` next to the OpenTK reference. Keep the QuickFont `<Reference>` for now; Milestone 4 removes it.
    4. Create `OpenGL/Text/LegendTextLayout.cs`, `OpenGL/Text/GLTexture.cs`, `OpenGL/Text/GLTexture2DManager.cs`, `OpenGL/Text/GLTextRenderer.cs` and `OpenGL/Text/LegendTextResources.cs` under `src/Vixen.Modules/Editor/FixtureGraphics/`, as specified in Interfaces and Dependencies.
    5. Edit `MovingHeadOpenGL.cs`:
       - Remove `using QuickFont;`, `using QuickFont.Configuration;` and the static fields `_qFont` and `_qFontDrawing`.
       - Add an instance field `private bool _holdsLegendResources;`. In the constructor, replace the QuickFont block with `LegendTextResources.Acquire(); _holdsLegendResources = true;`.
       - In `DrawLegend`, keep the `IncludeLegend` check and the anchor calculation. Add an early return when `string.IsNullOrEmpty(MovingHead.Legend)` or `LegendTextResources.Font == null`. Replace the QuickFont calls with:

             GLTextRenderer renderer = LegendTextResources.Renderer;
             renderer.Begin(LegendTextLayout.CreateModelMatrix(positionOfText), viewMatrix, projectionMatrix);
             LegendTextResources.Font.DrawText(renderer, MovingHead.Legend, System.Numerics.Vector2.Zero, LegendTextLayout.ToFSColor(MovingHead.LegendColor));
             renderer.End();

       - In `Dispose()`, replace the QuickFont disposal with `if (_holdsLegendResources) { LegendTextResources.Release(); _holdsLegendResources = false; }`, which makes it safe to call twice.
       - Update the XML docs on the constructor, `DrawLegend` and `Dispose` to say legends are drawn with FontStashSharp and that the resources are shared and reference counted.
    6. Build, run the preview, and compare with the baseline. If the glyph size visibly differs, adjust `LegendTextLayout.FontEmPixelSize`, record the reason in Surprises & Discoveries and the Decision Log, and update the `FontEmPixelSize_Matches32PointsAt96Dpi` test to the new intent. If the vertical offset differs (FontStashSharp may place the first line's top slightly differently from QuickFont), correct it with a constant Y offset applied in `CreateModelMatrix`'s caller. Record it the same way, and keep the `CreateModelMatrix` tests passing.
    7. Run the Rider inspection (`get_file_problems`) on every new and edited file. Fix every warning in changed lines, including `.editorconfig` violations (tabs, LF), nullable warnings and unused usings. Leave untouched lines alone.
  - Validation and Acceptance:
    - The Debug build succeeds.
    - The Milestone 2 tests now compile and pass. Run the test commands in the Validation section; the expected result is that all `LegendTextLayoutTests` pass (8 test cases, counting each `InlineData` row) and the full suite passes with no new failures.
    - Manual comparison against the baseline: same text, colour, size and placement; readable, not mirrored or upside down; it follows the fixture as the camera zooms and rotates; no legend when "Show Legend" is false or no labelled function is active; closing and reopening the preview three times renders legends each time. With the Debug build the form enables `DebugOutput`, so the debugger output window should show no new OpenGL errors.
  - STOP HERE for manual review and commit execution before proceeding.

- [ ] **Milestone 4: Remove QuickFont, SharpFont and FreeType**
  - Target Model Tier: Mid-Reasoning
  - Plan of Work:
    1. In `FixtureGraphics.csproj`, delete the whole `<ItemGroup>` that contains `<Reference Include="QuickFont">`.
    2. In `src/Vixen.Common/Libraries/Libraries.csproj`, delete the `None Remove` and `Content Include` entries for `QuickFont.dll`, `SharpFont.dll` and `freetype6.dll`. Keep the `SoundTouch_x64.dll` entries.
    3. Delete the files with `git rm src/Vixen.Common/Libraries/QuickFont.dll src/Vixen.Common/Libraries/SharpFont.dll src/Vixen.Common/Libraries/freetype6.dll`.
    4. Search the whole repository (code, `.csproj`, `.wxs`, `.github/workflows`, `docs/`, `README.md`, licence or third-party notice files) for `QuickFont`, `SharpFont`, `freetype` and `QFont`, case-insensitive, excluding `bin/`, `obj/`, `Debug/` and `Release/`. Remove or update every hit except this plan. If the repository keeps a third-party licence list, remove the three libraries and add FontStashSharp and its dependencies with the licences recorded in Surprises & Discoveries.
    5. Run the Rider inspection on the edited project files.
  - Validation and Acceptance:
    - A clean Release Rebuild (command below) succeeds.
    - `Release/Output` contains no `QuickFont.dll`, `SharpFont.dll` or `freetype6.dll`, and does contain `FontStashSharp.PlatformAgnostic.dll`, `FontStashSharp.Base.dll`, `FontStashSharp.Rasterizers.StbTrueTypeSharp.dll`, `StbTrueTypeSharp.dll`, `StbImageSharp.dll` and `Cyotek.Drawing.BitmapFont.dll`.
    - A Deploy build produces an installer whose staging files have no copy of the three removed binaries.
    - Re-run the Milestone 3 manual check once on the Release build.
    - The full test suite passes.
  - STOP HERE for manual review and commit execution before proceeding.

- [ ] **Milestone 5: JIRA validation comment**
  - Target Model Tier: Low-Reasoning / Fast
  - Context: VIX-4070, cloudId `cc8261dc-f522-4dfa-96f0-3effdc1f0a1f`. Do not change the issue's status (the maintainer's PR/merge process handles transitions). Do not set a Fix Version.
  - Plan of Work: if any requirement changed during implementation (for example a deliberate visual difference), first update the description with `editJiraIssue`, keeping the Summary / Scope / Acceptance Criteria format and plain user-facing language. Then add the comment.
  - Concrete Steps: call `addOrEditJiraIssueComment` with issue `VIX-4070` and this body, adjusting the bracketed parts to the actual results:

        Moving-head legends in the OpenGL preview are now drawn with a maintained, fully managed text library (FontStashSharp, Zlib licence). The unmaintained QuickFont and SharpFont libraries and the native FreeType binary have been removed from the build and the installer.

        Validation: legends were compared against screenshots from the previous build and show the same text, colour, size and placement, follow the fixture while the camera zooms and rotates, stay hidden when Show Legend is off, and render correctly after reopening the preview. A clean x64 build, the full unit test suite [N passed] and a deploy build all succeed, and the installer staging files contain no QuickFont, SharpFont or FreeType binaries. All new dependencies are under Zlib, MIT or Unlicense licences.

        The VixenLights QuickFont and SharpFont forks on GitHub can be archived once this is released.

  - Validation and Acceptance: `getJiraIssue VIX-4070` shows the new comment, the status is unchanged and Fix Version is empty.
  - STOP HERE for manual review and commit execution before proceeding. (JIRA-only: if no repository file changed, skip git status and the commit message.)

## Validation and Acceptance

Build (Debug, for development):

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Debug -p:Platform=x64 -v:m

Build (Release, clean, for Milestone 4):

    msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

Unit tests. `dotnet test` alone cannot build the C++/CLI dependencies of the test project, so build the test target with full MSBuild first, then run the tests without building:

    msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m
    dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$(pwd)/"

To run only the new tests, add `--filter "FullyQualifiedName~LegendTextLayoutTests"`. Before Milestone 3 the MSBuild step fails with CS0246 for `LegendTextLayout`. After it, expect all 8 test cases to pass and the full suite to show no new failures.

Output check (Git Bash, after the Release Rebuild):

    ls Release/Output | grep -iE "quickfont|sharpfont|freetype"     # expect no output
    ls Release/Output | grep -iE "fontstash|stb|cyotek"             # expect the six DLLs listed in Milestone 4

End-to-end acceptance, matching the VIX-4070 acceptance criteria:
- With a labelled function driven by a sequence, each legend appears under its fixture with the same text, colour and placement as the baseline screenshots; it is readable and not mirrored.
- Legends stay attached while zooming, panning and rotating.
- No legend shows when Show Legend is off.
- Reopening the preview repeatedly renders legends each time without errors.
- The clean build and installer contain none of the three removed binaries, and all new dependencies have permissive licences.
- The full unit test suite passes.

## Idempotence and Recovery

Every step is a source edit or a build, so all can be repeated. If Milestone 3's visual comparison fails and cannot be fixed, revert the Milestone 3 changes with `git checkout -- <files>` (or reset to the Milestone 2 commit); QuickFont is still referenced until Milestone 4, so the old behaviour returns unchanged. Milestone 4 is a pure deletion and can be undone with `git checkout HEAD~1 -- src/Vixen.Common/Libraries` if needed. Always Rebuild (not Build) before checking the output folder, because the installer packages whatever is in `Release/Output`, including stale files.

## Artifacts and Notes

QuickFont's existing draw behaviour that the new renderer reproduces (from `QFontDrawing.Draw()` in the VixenLights/QuickFont fork):

    GL.UseProgram(program);
    GL.Enable(EnableCap.Blend);
    GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
    ... upload projection/modelview, bind atlas texture on the default unit, DrawArrays ...
    GL.BindVertexArray(0);
    GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
    GL.UseProgram(0);

QuickFont's glyph placement negated Y (`y = -y` in `QFontDrawingPrimitive.RenderGlyph`), which is why the new model matrix flips Y.

## Interfaces and Dependencies

NuGet: `FontStashSharp.PlatformAgnostic` 1.6.2 (Zlib). It brings FontStashSharp.Base, FontStashSharp.Rasterizers.StbTrueTypeSharp, StbTrueTypeSharp, StbImageSharp, Cyotek.Drawing.BitmapFont and System.Numerics.Vectors, all Zlib, MIT or Unlicense. All new types live in namespace `VixenModules.Editor.FixtureGraphics.OpenGL.Text`, folder `src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/Text/`. Use aliases such as `using NVector2 = System.Numerics.Vector2;` and `using NVector3 = System.Numerics.Vector3;` where both vector families are needed.

`LegendTextLayout.cs`: pure, no OpenGL calls.

    public static class LegendTextLayout
    {
        /// Em size in pixels that reproduces QuickFont's 32 point font at 96 DPI.
        public const float FontEmPixelSize = 32f * 96f / 72f;

        /// Font files tried in order inside the Windows fonts folder.
        public static IReadOnlyList<string> PreferredFontFileNames { get; } = new[] { "cour.ttf", "consola.ttf", "arial.ttf" };

        /// Returns Path.Combine(fontsFolder, name) for the first name where fileExists returns true; otherwise null.
        public static string? ResolveFontPath(string fontsFolder, Func<string, bool> fileExists);

        /// Matrix4.CreateScale(1f, -1f, 1f) * Matrix4.CreateTranslation(anchor): text-space origin maps to anchor, text-space +Y maps to world -Y.
        public static Matrix4 CreateModelMatrix(OpenTK.Mathematics.Vector3 anchor);

        /// new FSColor(color.R, color.G, color.B, color.A) using the byte overload.
        public static FSColor ToFSColor(System.Drawing.Color color);
    }

`GLTexture.cs`: one RGBA8 OpenGL texture.

    public sealed class GLTexture : IDisposable
    {
        public GLTexture(int width, int height);     // GL.GenTexture; TexImage2D Rgba8 with null data; Linear min/mag filters; ClampToEdge on S and T; no mipmaps
        public int Width { get; }
        public int Height { get; }
        public int Handle { get; }
        public void Bind();                           // GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(Texture2D, Handle)
        public void SetData(System.Drawing.Rectangle bounds, byte[] data); // Bind; GL.PixelStore(UnpackAlignment, 1); GL.TexSubImage2D(..., PixelFormat.Rgba, PixelType.UnsignedByte, data) using the byte[] overload (no unsafe code)
        public void Dispose();                        // GL.DeleteTexture once; idempotent
    }

`GLTexture2DManager.cs`: an adapter between FontStashSharp and `GLTexture`.

    public sealed class GLTexture2DManager : ITexture2DManager
    {
        public object CreateTexture(int width, int height) => new GLTexture(width, height);
        public System.Drawing.Point GetTextureSize(object texture);     // casts to GLTexture
        public void SetTextureData(object texture, System.Drawing.Rectangle bounds, byte[] data);
    }

`GLTextRenderer.cs`: batches glyph quads and draws them with one shader.

    public sealed class GLTextRenderer : IFontStashRenderer2, IDisposable
    {
        public GLTextRenderer();   // must be called with the preview's GL context current
        public ITexture2DManager TextureManager { get; }
        public void Begin(Matrix4 model, Matrix4 view, Matrix4 projection);
        public void DrawQuad(object texture, ref VertexPositionColorTexture topLeft, ref VertexPositionColorTexture topRight, ref VertexPositionColorTexture bottomLeft, ref VertexPositionColorTexture bottomRight);
        public void End();
        public void Dispose();
    }

Implementation requirements for `GLTextRenderer`:
- Capacity is 512 quads per batch: 2048 vertices and 3072 `ushort` indices. Generate the index pattern once for every quad *i* with base *j* = 4*i*: `j, j+1, j+2, j+3, j+2, j+1`.
- One VAO, a dynamic VBO (`BufferUsageHint.DynamicDraw`) sized for the capacity, and a static EBO.
- Attributes, stride 24 bytes: location of `a_position` gets 3 floats at offset 0; `a_color` gets 4 normalized unsigned bytes at offset 12; `a_texCoords` gets 2 floats at offset 16.
- Shader source is embedded as C# string constants, `#version 330`:

        vertex:
            in vec3 a_position; in vec4 a_color; in vec2 a_texCoords;
            uniform mat4 modelMatrix; uniform mat4 viewMatrix; uniform mat4 projectionMatrix;
            out vec4 v_color; out vec2 v_texCoords;
            void main() { v_color = a_color; v_texCoords = a_texCoords;
                          gl_Position = projectionMatrix * viewMatrix * modelMatrix * vec4(a_position, 1.0); }
        fragment:
            in vec4 v_color; in vec2 v_texCoords; uniform sampler2D textureSampler; out vec4 fragColor;
            void main() { fragColor = v_color * texture(textureSampler, v_texCoords); }

- Check the compile and link logs. On failure, log through NLog (`NLog.LogManager.GetCurrentClassLogger()`, which is how Vixen modules log; FixtureGraphics has no logging yet and receives NLog's compile assets transitively from its `Vixen.Core` project reference. If the compiler cannot resolve `NLog`, add `<PackageReference Include="NLog" />` to `FixtureGraphics.csproj`, as `VixenPreview.csproj` does) and mark the renderer unusable so `Begin`/`End` become no-ops, rather than throwing on the render thread.
- `Begin`: `GL.UseProgram`; upload the three matrices with `GL.UniformMatrix4(location, false, ref m)`; set `textureSampler` to 0; `GL.Enable(EnableCap.Blend)`; `GL.BlendFunc(SrcAlpha, OneMinusSrcAlpha)`; bind the VAO and EBO. Do not touch the depth test.
- `DrawQuad`: if `texture` differs from the last texture, flush first. Append the four vertices. If the batch is full, flush.
- Flush: if there are vertices, `GL.BufferSubData` the used part of the vertex array, bind the last `GLTexture`, and `GL.DrawElements(PrimitiveType.Triangles, quadCount * 6, DrawElementsType.UnsignedShort, IntPtr.Zero)`.
- `End`: flush, then `GL.BindVertexArray(0)`, `GL.BindBuffer(ArrayBuffer, 0)`, `GL.UseProgram(0)`.
- `Dispose`: delete the program, VAO, VBO and EBO once; idempotent.

`LegendTextResources.cs`: the shared, reference-counted resources.

    public static class LegendTextResources
    {
        /// Increments the reference count; on 0 -> 1 creates the renderer and a FontSystem
        /// (settings: UseEmToPixelsScale = true, PremultiplyAlpha = false) loaded with the file from
        /// LegendTextLayout.ResolveFontPath(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), File.Exists).
        /// If no font resolves, logs one warning and leaves Font null (legends are skipped).
        public static void Acquire();

        /// Decrements the reference count; on 1 -> 0 disposes the FontSystem (which disposes its GLTexture atlases) and the renderer,
        /// and clears the properties. Calls beyond zero are ignored.
        public static void Release();

        public static GLTextRenderer? Renderer { get; }
        public static DynamicSpriteFont? Font { get; }   // FontSystem.GetFont(LegendTextLayout.FontEmPixelSize)
    }

`Acquire` and `Release` are called from `MovingHeadOpenGL`'s constructor and `Dispose`. Both already run on the preview's GL thread with the context current, the same assumption the QuickFont code made. Guard the counter with a private lock object, because the preview updates moving heads with `Parallel.ForEach` (only for volume updates, not construction or disposal, but the lock is cheap insurance).

`MovingHeadOpenGL` (existing, `src/Vixen.Modules/Editor/FixtureGraphics/OpenGL/MovingHeadOpenGL.cs`): the public surface is unchanged (`IRenderMovingHeadOpenGL.DrawLegend(int translateX, int translateY, Matrix4 projectionMatrix, Matrix4 viewMatrix)` and `IDisposable.Dispose()`). Only its internals and XML docs change, as described in Milestone 3.

---

Revision note (2026-12-27): initial plan written from the analyze-and-plan-issue skill. Milestone 1 is marked complete because the user confirmed the VIX-4070 description is already correct.
