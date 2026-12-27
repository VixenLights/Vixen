#nullable enable

using FontStashSharp.Interfaces;
using NLog;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using System.Runtime.InteropServices;

namespace VixenModules.Editor.FixtureGraphics.OpenGL.Text
{
	/// <summary>
	/// Batches FontStashSharp glyph quads and draws them with a single OpenGL shader program.
	/// </summary>
	public sealed class GLTextRenderer : IFontStashRenderer2, IDisposable
	{
		private const int MaxQuads = 512;
		private const int VerticesPerQuad = 4;
		private const int IndicesPerQuad = 6;
		private const int VertexStride = 24;

		private const string VertexShaderSource = @"#version 330
in vec3 a_position;
in vec4 a_color;
in vec2 a_texCoords;
uniform mat4 modelMatrix;
uniform mat4 viewMatrix;
uniform mat4 projectionMatrix;
out vec4 v_color;
out vec2 v_texCoords;
void main()
{
	v_color = a_color;
	v_texCoords = a_texCoords;
	gl_Position = projectionMatrix * viewMatrix * modelMatrix * vec4(a_position, 1.0);
}
";

		private const string FragmentShaderSource = @"#version 330
in vec4 v_color;
in vec2 v_texCoords;
uniform sampler2D textureSampler;
out vec4 fragColor;
void main()
{
	fragColor = v_color * texture(textureSampler, v_texCoords);
}
";

		private static readonly Logger Logging = LogManager.GetCurrentClassLogger();

		private readonly GLTexture2DManager _textureManager = new();
		private readonly VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[MaxQuads * VerticesPerQuad];

		private int _program;
		private int _vao;
		private int _vbo;
		private int _ebo;
		private int _modelLocation;
		private int _viewLocation;
		private int _projectionLocation;
		private int _samplerLocation;
		private int _vertexCount;
		private GLTexture? _lastTexture;
		private bool _usable;
		private bool _disposed;

		/// <summary>
		/// Creates the shader program and buffers. The preview's OpenGL context must be current.
		/// </summary>
		public GLTextRenderer()
		{
			try
			{
				_usable = CreateProgram() && CreateBuffers();
			}
			catch (Exception ex)
			{
				Logging.Error(ex, "Unable to initialize the legend text renderer.");
				_usable = false;
			}
		}

		/// <inheritdoc />
		public ITexture2DManager TextureManager => _textureManager;

		/// <summary>
		/// Starts a batch of text drawing.
		/// </summary>
		/// <param name="model">Places text space into the world.</param>
		/// <param name="view">The camera view matrix.</param>
		/// <param name="projection">The camera projection matrix.</param>
		public void Begin(Matrix4 model, Matrix4 view, Matrix4 projection)
		{
			if (!_usable)
			{
				return;
			}

			_vertexCount = 0;
			_lastTexture = null;

			GL.UseProgram(_program);
			GL.UniformMatrix4(_modelLocation, false, ref model);
			GL.UniformMatrix4(_viewLocation, false, ref view);
			GL.UniformMatrix4(_projectionLocation, false, ref projection);
			GL.Uniform1(_samplerLocation, 0);

			GL.Enable(EnableCap.Blend);
			GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

			GL.BindVertexArray(_vao);
			GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
		}

		/// <inheritdoc />
		public void DrawQuad(object texture, ref VertexPositionColorTexture topLeft, ref VertexPositionColorTexture topRight, ref VertexPositionColorTexture bottomLeft, ref VertexPositionColorTexture bottomRight)
		{
			if (!_usable)
			{
				return;
			}

			var glTexture = (GLTexture)texture;
			if (!ReferenceEquals(glTexture, _lastTexture))
			{
				Flush();
				_lastTexture = glTexture;
			}

			if (_vertexCount + VerticesPerQuad > _vertices.Length)
			{
				Flush();
			}

			_vertices[_vertexCount++] = topLeft;
			_vertices[_vertexCount++] = topRight;
			_vertices[_vertexCount++] = bottomLeft;
			_vertices[_vertexCount++] = bottomRight;
		}

		/// <summary>
		/// Draws any pending glyphs and restores the OpenGL bindings this renderer changed.
		/// </summary>
		public void End()
		{
			if (!_usable)
			{
				return;
			}

			Flush();

			GL.BindVertexArray(0);
			GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
			GL.UseProgram(0);
		}

		/// <summary>
		/// Deletes the OpenGL objects. Safe to call more than once.
		/// </summary>
		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
			_usable = false;

			if (_program != 0) GL.DeleteProgram(_program);
			if (_vao != 0) GL.DeleteVertexArray(_vao);
			if (_vbo != 0) GL.DeleteBuffer(_vbo);
			if (_ebo != 0) GL.DeleteBuffer(_ebo);
			_program = _vao = _vbo = _ebo = 0;
		}

		private void Flush()
		{
			if (_vertexCount == 0 || _lastTexture == null)
			{
				_vertexCount = 0;
				return;
			}

			GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
			GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, _vertexCount * VertexStride, _vertices);

			_lastTexture.Bind();
			GL.DrawElements(PrimitiveType.Triangles, _vertexCount / VerticesPerQuad * IndicesPerQuad, DrawElementsType.UnsignedShort, IntPtr.Zero);

			_vertexCount = 0;
		}

		private bool CreateProgram()
		{
			int vertexShader = CompileShader(ShaderType.VertexShader, VertexShaderSource);
			int fragmentShader = CompileShader(ShaderType.FragmentShader, FragmentShaderSource);
			if (vertexShader == 0 || fragmentShader == 0)
			{
				if (vertexShader != 0) GL.DeleteShader(vertexShader);
				if (fragmentShader != 0) GL.DeleteShader(fragmentShader);
				return false;
			}

			_program = GL.CreateProgram();
			GL.AttachShader(_program, vertexShader);
			GL.AttachShader(_program, fragmentShader);
			GL.BindAttribLocation(_program, 0, "a_position");
			GL.BindAttribLocation(_program, 1, "a_color");
			GL.BindAttribLocation(_program, 2, "a_texCoords");
			GL.LinkProgram(_program);

			GL.DetachShader(_program, vertexShader);
			GL.DetachShader(_program, fragmentShader);
			GL.DeleteShader(vertexShader);
			GL.DeleteShader(fragmentShader);

			GL.GetProgram(_program, GetProgramParameterName.LinkStatus, out int linked);
			if (linked == 0)
			{
				Logging.Error("Legend text shader failed to link: {0}", GL.GetProgramInfoLog(_program));
				GL.DeleteProgram(_program);
				_program = 0;
				return false;
			}

			_modelLocation = GL.GetUniformLocation(_program, "modelMatrix");
			_viewLocation = GL.GetUniformLocation(_program, "viewMatrix");
			_projectionLocation = GL.GetUniformLocation(_program, "projectionMatrix");
			_samplerLocation = GL.GetUniformLocation(_program, "textureSampler");
			return true;
		}

		private static int CompileShader(ShaderType type, string source)
		{
			int shader = GL.CreateShader(type);
			GL.ShaderSource(shader, source);
			GL.CompileShader(shader);
			GL.GetShader(shader, ShaderParameter.CompileStatus, out int compiled);
			if (compiled == 0)
			{
				Logging.Error("Legend text {0} failed to compile: {1}", type, GL.GetShaderInfoLog(shader));
				GL.DeleteShader(shader);
				return 0;
			}

			return shader;
		}

		private bool CreateBuffers()
		{
			// Index pattern for every quad: two triangles sharing the diagonal.
			var indices = new ushort[MaxQuads * IndicesPerQuad];
			for (int i = 0, j = 0; i < indices.Length; i += IndicesPerQuad, j += VerticesPerQuad)
			{
				indices[i] = (ushort)j;
				indices[i + 1] = (ushort)(j + 1);
				indices[i + 2] = (ushort)(j + 2);
				indices[i + 3] = (ushort)(j + 3);
				indices[i + 4] = (ushort)(j + 2);
				indices[i + 5] = (ushort)(j + 1);
			}

			_vao = GL.GenVertexArray();
			_vbo = GL.GenBuffer();
			_ebo = GL.GenBuffer();

			GL.BindVertexArray(_vao);

			GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
			GL.BufferData(BufferTarget.ArrayBuffer, _vertices.Length * VertexStride, IntPtr.Zero, BufferUsageHint.DynamicDraw);

			GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
			GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(ushort), indices, BufferUsageHint.StaticDraw);

			GL.EnableVertexAttribArray(0);
			GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, VertexStride, 0);
			GL.EnableVertexAttribArray(1);
			GL.VertexAttribPointer(1, 4, VertexAttribPointerType.UnsignedByte, true, VertexStride, 12);
			GL.EnableVertexAttribArray(2);
			GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, VertexStride, 16);

			GL.BindVertexArray(0);
			GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
			return true;
		}
	}
}
