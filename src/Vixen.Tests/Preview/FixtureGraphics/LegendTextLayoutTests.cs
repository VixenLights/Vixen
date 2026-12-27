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
		/// Verifies that Times New Roman is chosen when it is installed.
		/// </summary>
		[Fact]
		public void ResolveFontPath_WhenTimesNewRomanExists_ReturnsTimesNewRoman()
		{
			// Arrange
			var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
			{
				Path.Combine(FontsFolder, "times.ttf"),
				Path.Combine(FontsFolder, "arial.ttf")
			};

			// Act
			var result = LegendTextLayout.ResolveFontPath(FontsFolder, existing.Contains);

			// Assert
			Assert.Equal(Path.Combine(FontsFolder, "times.ttf"), result);
		}

		/// <summary>
		/// Verifies that Arial is used when Times New Roman is missing.
		/// </summary>
		[Fact]
		public void ResolveFontPath_WhenTimesNewRomanMissing_ReturnsArial()
		{
			// Arrange
			var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(FontsFolder, "arial.ttf") };

			// Act
			var result = LegendTextLayout.ResolveFontPath(FontsFolder, existing.Contains);

			// Assert
			Assert.Equal(Path.Combine(FontsFolder, "arial.ttf"), result);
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
