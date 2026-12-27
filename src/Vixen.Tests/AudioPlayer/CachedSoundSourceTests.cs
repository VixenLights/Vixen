using Common.AudioPlayer.Source;
using NAudio.Wave;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Pins the in-memory caching wave stream used for playback.
/// </summary>
public sealed class CachedSoundSourceTests : IDisposable
{
	private readonly TempAudioDirectory _directory = new();

	/// <inheritdoc />
	public void Dispose() => _directory.Dispose();

	private string WriteStereoWav() =>
		AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2);

	/// <summary>
	/// Verifies the cache copies the source format and every source byte.
	/// </summary>
	[Fact]
	public void Constructor_CopiesSourceFormatAndBytes()
	{
		using var source = new WaveFileReader(WriteStereoWav());
		using var cached = new CachedSoundSource(source);
		var bytes = new byte[16];

		var read = cached.Read(bytes, 0, bytes.Length);

		Assert.Equal(WaveFormatEncoding.Pcm, cached.WaveFormat.Encoding);
		Assert.Equal(2, cached.WaveFormat.Channels);
		Assert.Equal(16, cached.Length);
		Assert.Equal(16, read);
		Assert.Equal(AudioTestFiles.ToBytes(AudioTestFiles.StereoPcm16Samples), bytes);
	}

	/// <summary>
	/// Verifies a Position inside a frame rounds down to the frame boundary.
	/// </summary>
	[Fact]
	public void Position_SetInsideFrame_RoundsDownToBlockAlign()
	{
		using var source = new WaveFileReader(WriteStereoWav());
		using var cached = new CachedSoundSource(source);

		cached.Position = 6;

		Assert.Equal(4, cached.Position);
	}

	/// <summary>
	/// Verifies reading after Dispose throws.
	/// </summary>
	[Fact]
	public void Read_AfterDispose_ThrowsObjectDisposedException()
	{
		using var source = new WaveFileReader(WriteStereoWav());
		var cached = new CachedSoundSource(source);

		cached.Dispose();

		Assert.Throws<ObjectDisposedException>(() => cached.Read(new byte[4], 0, 4));
	}
}
