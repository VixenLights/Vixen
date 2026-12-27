using FontStashSharp.Interfaces;
using System.Drawing;

namespace VixenModules.Editor.FixtureGraphics.OpenGL.Text
{
	/// <summary>
	/// Adapts <see cref="GLTexture"/> to the texture manager interface FontStashSharp uses for its glyph atlases.
	/// </summary>
	public sealed class GLTexture2DManager : ITexture2DManager
	{
		/// <inheritdoc />
		public object CreateTexture(int width, int height) => new GLTexture(width, height);

		/// <inheritdoc />
		public Point GetTextureSize(object texture)
		{
			var glTexture = (GLTexture)texture;
			return new Point(glTexture.Width, glTexture.Height);
		}

		/// <inheritdoc />
		public void SetTextureData(object texture, Rectangle bounds, byte[] data)
		{
			((GLTexture)texture).SetData(bounds, data);
		}
	}
}
