using Common.AudioPlayer.SampleProvider;
using VixenModules.Media.Audio.SampleProviders;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Pins the stereo-to-mono averaging used for audio analysis.
/// </summary>
public sealed class MonoSampleProviderTests : IDisposable
{
	private static readonly short[] StereoSamples = [16384, 8192, -16384, -8192, 32767, 32767, 0, 0];
	private static readonly float[] ExpectedMono = [0.375f, -0.375f, 32767f / 32768f, 0f];
	private readonly TempAudioDirectory _directory = new();

	/// <inheritdoc />
	public void Dispose() => _directory.Dispose();

	private MonoSampleProvider CreateProvider() =>
		new(new CachedSoundSampleProvider(new CachedSampleSource(
			AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, StereoSamples, 2))));

	/// <summary>
	/// Verifies the output format is mono.
	/// </summary>
	[Fact]
	public void WaveFormat_ForStereoSource_IsMono()
	{
		Assert.Equal(1, CreateProvider().WaveFormat.Channels);
	}

	/// <summary>
	/// Verifies each output sample is the average of the left and right samples.
	/// </summary>
	[Fact]
	public void ReadFloats_ForStereoSource_AveragesChannels()
	{
		var buffer = new float[4];

		var read = CreateProvider().Read(buffer, 0, buffer.Length);

		Assert.Equal(4, read);
		AudioTestFiles.AssertSamplesEqual(ExpectedMono, buffer);
	}

	/// <summary>
	/// Verifies the double overload returns the same averaged samples.
	/// </summary>
	[Fact]
	public void ReadDoubles_ForStereoSource_AveragesChannels()
	{
		var buffer = new double[4];

		var read = CreateProvider().Read(buffer, 0, buffer.Length);

		Assert.Equal(4, read);
		for (var i = 0; i < ExpectedMono.Length; i++)
		{
			Assert.Equal(ExpectedMono[i], buffer[i], 6);
		}
	}
}
