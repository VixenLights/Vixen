#nullable enable

using FontStashSharp;
using System.IO;
using OpenTK.Mathematics;
using Color = System.Drawing.Color;

namespace VixenModules.Editor.FixtureGraphics.OpenGL.Text
{
	/// <summary>
	/// Pure layout helpers used to draw moving-head legends. Contains no OpenGL calls so it can be unit tested without a GL context.
	/// </summary>
	public static class LegendTextLayout
	{
		/// <summary>
		/// Em size in pixels that reproduces the 32 point font at 96 DPI used by the previous legend renderer.
		/// </summary>
		public const float FontEmPixelSize = 32f * 96f / 72f;

		/// <summary>
		/// Extra horizontal space in pixels added between characters. Negative values tighten the text.
		/// </summary>
		/// <remarks>
		/// FontStashSharp's default spacing looked wider than the previous renderer's, so the legend is tightened slightly.
		/// </remarks>
		public const float CharacterSpacing = -5f;

		/// <summary>
		/// Font file names tried in order inside the Windows fonts folder.
		/// </summary>
		public static IReadOnlyList<string> PreferredFontFileNames { get; } = new[] { "cour.ttf", "consola.ttf", "arial.ttf" };

		/// <summary>
		/// Finds the first preferred font file that exists.
		/// </summary>
		/// <param name="fontsFolder">Folder that contains the font files.</param>
		/// <param name="fileExists">Predicate that reports whether a full file path exists.</param>
		/// <returns>The full path of the first preferred font that exists; otherwise <c>null</c>.</returns>
		public static string? ResolveFontPath(string fontsFolder, Func<string, bool> fileExists)
		{
			foreach (string name in PreferredFontFileNames)
			{
				string path = Path.Combine(fontsFolder, name);
				if (fileExists(path))
				{
					return path;
				}
			}

			return null;
		}

		/// <summary>
		/// Creates the model matrix that places Y-down text space into the Y-up preview world.
		/// </summary>
		/// <param name="anchor">World position of the legend's text-space origin.</param>
		/// <returns>A matrix that maps the text origin to <paramref name="anchor"/> and flips text-space +Y to world -Y.</returns>
		public static Matrix4 CreateModelMatrix(Vector3 anchor)
		{
			return Matrix4.CreateScale(1f, -1f, 1f) * Matrix4.CreateTranslation(anchor);
		}

		/// <summary>
		/// Converts a GDI+ color to a FontStashSharp color.
		/// </summary>
		/// <param name="color">The color to convert.</param>
		/// <returns>The equivalent color with all four channels preserved.</returns>
		public static FSColor ToFSColor(Color color)
		{
			return new FSColor(color.R, color.G, color.B, color.A);
		}
	}
}
