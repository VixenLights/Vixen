#nullable enable

using FontStashSharp;
using System.IO;
using NLog;

namespace VixenModules.Editor.FixtureGraphics.OpenGL.Text
{
	/// <summary>
	/// Reference-counted font and renderer shared by every moving head, so disposing one moving head
	/// does not destroy resources the others still use.
	/// </summary>
	public static class LegendTextResources
	{
		private static readonly Logger Logging = LogManager.GetCurrentClassLogger();
		private static readonly object Sync = new();

		private static int _referenceCount;
		private static FontSystem? _fontSystem;

		/// <summary>
		/// Gets the shared renderer, or <c>null</c> when no references are held.
		/// </summary>
		public static GLTextRenderer? Renderer { get; private set; }

		/// <summary>
		/// Gets the shared legend font, or <c>null</c> when no references are held or no usable font file was found.
		/// </summary>
		public static SpriteFontBase? Font { get; private set; }

		/// <summary>
		/// Adds a reference. On the first reference, creates the renderer and loads the font.
		/// The preview's OpenGL context must be current.
		/// </summary>
		public static void Acquire()
		{
			lock (Sync)
			{
				if (_referenceCount++ > 0)
				{
					return;
				}

				Renderer = new GLTextRenderer();

				string? fontPath = LegendTextLayout.ResolveFontPath(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), File.Exists);
				if (fontPath == null)
				{
					Logging.Warn("No legend font (cour.ttf, consola.ttf or arial.ttf) was found; moving head legends will not be drawn.");
					return;
				}

				try
				{
					var settings = new FontSystemSettings
					{
						UseEmToPixelsScale = true,
						GlyphRenderResult = GlyphRenderResult.NonPremultiplied
					};
					var fontSystem = new FontSystem(settings);
					fontSystem.AddFont(File.ReadAllBytes(fontPath));
					_fontSystem = fontSystem;
					Font = fontSystem.GetFont(LegendTextLayout.FontEmPixelSize);
				}
				catch (Exception ex)
				{
					Logging.Warn(ex, "Unable to load legend font {0}; moving head legends will not be drawn.", fontPath);
				}
			}
		}

		/// <summary>
		/// Removes a reference. On the last reference, disposes the font system (and its atlas textures) and the renderer.
		/// Calls beyond zero are ignored.
		/// </summary>
		public static void Release()
		{
			lock (Sync)
			{
				if (_referenceCount == 0)
				{
					return;
				}

				if (--_referenceCount > 0)
				{
					return;
				}

				Font = null;
				_fontSystem?.Dispose();
				_fontSystem = null;
				Renderer?.Dispose();
				Renderer = null;
			}
		}
	}
}
