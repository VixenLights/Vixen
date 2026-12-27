using OpenTK.Graphics.OpenGL;
using System.Drawing;

namespace VixenModules.Editor.FixtureGraphics.OpenGL.Text
{
	/// <summary>
	/// A single RGBA8 OpenGL texture used as a glyph atlas page.
	/// </summary>
	public sealed class GLTexture : IDisposable
	{
		private bool _disposed;

		/// <summary>
		/// Creates an empty texture. The OpenGL context must be current.
		/// </summary>
		/// <param name="width">Width in pixels.</param>
		/// <param name="height">Height in pixels.</param>
		public GLTexture(int width, int height)
		{
			Width = width;
			Height = height;
			Handle = GL.GenTexture();

			GL.ActiveTexture(TextureUnit.Texture0);
			GL.BindTexture(TextureTarget.Texture2D, Handle);
			GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
		}

		/// <summary>
		/// Gets the texture width in pixels.
		/// </summary>
		public int Width { get; }

		/// <summary>
		/// Gets the texture height in pixels.
		/// </summary>
		public int Height { get; }

		/// <summary>
		/// Gets the OpenGL texture name.
		/// </summary>
		public int Handle { get; }

		/// <summary>
		/// Binds the texture to texture unit 0.
		/// </summary>
		public void Bind()
		{
			GL.ActiveTexture(TextureUnit.Texture0);
			GL.BindTexture(TextureTarget.Texture2D, Handle);
		}

		/// <summary>
		/// Uploads RGBA pixel data (4 bytes per pixel) into a region of the texture.
		/// </summary>
		/// <param name="bounds">Region of the texture to replace.</param>
		/// <param name="data">Pixel data for the region.</param>
		public void SetData(Rectangle bounds, byte[] data)
		{
			Bind();
			GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
			GL.TexSubImage2D(TextureTarget.Texture2D, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height, PixelFormat.Rgba, PixelType.UnsignedByte, data);
		}

		/// <summary>
		/// Deletes the OpenGL texture. Safe to call more than once.
		/// </summary>
		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
			GL.DeleteTexture(Handle);
		}
	}
}
