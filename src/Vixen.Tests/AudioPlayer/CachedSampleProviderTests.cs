using Common.AudioPlayer.SampleProvider;
using NAudio.Wave;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Pins the whole-file sample cache and the sample provider used for waveform rendering.
/// </summary>
public sealed class CachedSampleProviderTests : IDisposable
{
	private readonly TempAudioDirectory _directory = new();

	/// <inheritdoc />
	public void Dispose() => _directory.Dispose();

	private CachedSampleSource CreateStereoSource() =>
		new(AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2));

	/// <summary>
	/// Verifies the cache holds every sample as float.
	/// </summary>
	[Fact]
	public void CachedSampleSource_LoadsAllSamplesAsFloat()
	{
		var source = CreateStereoSource();

		Assert.Equal(WaveFormatEncoding.IeeeFloat, source.WaveFormat.Encoding);
		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, source.AudioData);
	}

	/// <summary>
	/// Verifies Read writes at the requested offset and advances the position.
	/// </summary>
	[Fact]
	public void Read_WithOffset_WritesAtOffsetAndAdvances()
	{
		var provider = new CachedSoundSampleProvider(CreateStereoSource());
		var buffer = new float[10];

		var read = provider.Read(buffer, 2, 8);

		Assert.Equal(8, read);
		Assert.Equal(0f, buffer[0]);
		Assert.Equal(0f, buffer[1]);
		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, buffer.Skip(2).ToArray());
		Assert.Equal(8, provider.SamplePosition);
	}

	/// <summary>
	/// Verifies Read near the end returns only the remaining samples, then zero.
	/// </summary>
	[Fact]
	public void Read_NearEnd_ReturnsRemainingSamplesThenZero()
	{
		var provider = new CachedSoundSampleProvider(CreateStereoSource()) { SamplePosition = 6 };
		var buffer = new float[8];

		var first = provider.Read(buffer, 0, buffer.Length);
		var second = provider.Read(buffer, 0, buffer.Length);

		Assert.Equal(2, first);
		Assert.Equal(0, second);
	}

	/// <summary>
	/// Verifies TimeSpan Position maps to an interleaved sample index and Duration covers all frames.
	/// </summary>
	[Fact]
	public void Position_TimeSpan_MapsToInterleavedSampleIndex()
	{
		var provider = new CachedSoundSampleProvider(CreateStereoSource()) { Position = TimeSpan.FromSeconds(1) };

		Assert.Equal(AudioTestFiles.SampleRate * 2L, provider.SamplePosition);
		Assert.Equal(TimeSpan.FromSeconds(4 / (double)AudioTestFiles.SampleRate), provider.Duration);
	}
}
