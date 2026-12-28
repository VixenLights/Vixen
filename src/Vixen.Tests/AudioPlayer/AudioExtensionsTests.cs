using Common.AudioPlayer;
using Common.AudioPlayer.SampleProvider;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Pins the sample-to-wave conversion chosen by <see cref="Extensions.ToWaveSourceProvider"/>.
/// </summary>
public sealed class AudioExtensionsTests : IDisposable
{
	private readonly TempAudioDirectory _directory = new();

	/// <inheritdoc />
	public void Dispose() => _directory.Dispose();

	private ISampleProvider CreateFloatProvider() =>
		new CachedSoundSampleProvider(new CachedSampleSource(
			AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2)));

	/// <summary>
	/// Verifies each supported bit depth selects the matching NAudio converter.
	/// </summary>
	[Theory]
	[InlineData(16, typeof(SampleToWaveProvider16))]
	[InlineData(24, typeof(SampleToWaveProvider24))]
	[InlineData(32, typeof(SampleToWaveProvider))]
	public void ToWaveSourceProvider_SupportedBits_ReturnsMatchingConverter(int bits, Type expectedType)
	{
		var result = CreateFloatProvider().ToWaveSourceProvider(bits);

		Assert.IsType(expectedType, result);
		Assert.Equal(bits, result.WaveFormat.BitsPerSample);
	}

	/// <summary>
	/// Verifies unsupported bit depths throw.
	/// </summary>
	[Theory]
	[InlineData(8)]
	[InlineData(0)]
	public void ToWaveSourceProvider_UnsupportedBits_Throws(int bits)
	{
		var provider = CreateFloatProvider();

		Assert.Throws<ArgumentOutOfRangeException>(() => provider.ToWaveSourceProvider(bits));
	}

	/// <summary>
	/// Verifies a null source throws.
	/// </summary>
	[Fact]
	public void ToWaveSourceProvider_NullSource_Throws()
	{
		ISampleProvider source = null!;

		Assert.Throws<ArgumentNullException>(() => source.ToWaveSourceProvider(16));
	}
}
