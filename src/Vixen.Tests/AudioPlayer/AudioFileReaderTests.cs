using Common.AudioPlayer.FileReader;
using NAudio.Wave;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Pins how the Vixen <see cref="AudioFileReader"/> decodes WAV files to float samples.
/// </summary>
public sealed class AudioFileReaderTests : IDisposable
{
	private readonly TempAudioDirectory _directory = new();

	/// <inheritdoc />
	public void Dispose() => _directory.Dispose();

	private string WriteStereoWav() =>
		AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2);

	/// <summary>
	/// Verifies the output format is 32-bit IEEE float with the source rate and channel count.
	/// </summary>
	[Fact]
	public void WaveFormat_ForPcm16StereoWav_IsIeeeFloatWithSourceRateAndChannels()
	{
		using var reader = new AudioFileReader(WriteStereoWav());

		Assert.Equal(WaveFormatEncoding.IeeeFloat, reader.WaveFormat.Encoding);
		Assert.Equal(32, reader.WaveFormat.BitsPerSample);
		Assert.Equal(2, reader.WaveFormat.Channels);
		Assert.Equal(AudioTestFiles.SampleRate, reader.WaveFormat.SampleRate);
	}

	/// <summary>
	/// Verifies 16-bit samples are scaled into the -1 to 1 float range.
	/// </summary>
	[Fact]
	public void ReadFloats_ForPcm16StereoWav_ReturnsScaledSamples()
	{
		using var reader = new AudioFileReader(WriteStereoWav());
		var buffer = new float[16];

		var read = reader.Read(buffer, 0, buffer.Length);

		Assert.Equal(8, read);
		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, buffer.Take(read).ToArray());
	}

	/// <summary>
	/// Verifies Length is reported in float output bytes, not source bytes.
	/// </summary>
	[Fact]
	public void Length_ForPcm16StereoWav_IsFloatByteCount()
	{
		using var reader = new AudioFileReader(WriteStereoWav());

		Assert.Equal(32, reader.Length);
	}

	/// <summary>
	/// Verifies setting Position in output bytes seeks to the matching source frame.
	/// </summary>
	[Fact]
	public void Position_SetInFloatBytes_SeeksToMatchingFrame()
	{
		using var reader = new AudioFileReader(WriteStereoWav());
		var buffer = new float[8];

		reader.Position = 16;
		var read = reader.Read(buffer, 0, buffer.Length);

		Assert.Equal(4, read);
		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat.Skip(4).ToArray(), buffer.Take(read).ToArray());
		Assert.Equal(32, reader.Position);
	}

	/// <summary>
	/// Verifies the byte Read returns the float samples as raw bytes.
	/// </summary>
	[Fact]
	public void ReadBytes_ForPcm16StereoWav_ReturnsFloatSampleBytes()
	{
		using var reader = new AudioFileReader(WriteStereoWav());
		var bytes = new byte[32];

		var read = reader.Read(bytes, 0, bytes.Length);

		Assert.Equal(32, read);
		var floats = new float[8];
		Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
		AudioTestFiles.AssertSamplesEqual(AudioTestFiles.StereoPcm16AsFloat, floats);
	}

	/// <summary>
	/// Verifies ReadRaw returns the undecoded source PCM bytes.
	/// </summary>
	[Fact]
	public void ReadRaw_ForPcm16StereoWav_ReturnsSourcePcmBytes()
	{
		using var reader = new AudioFileReader(WriteStereoWav());
		var raw = new byte[16];

		var read = reader.ReadRaw(raw, 0, raw.Length);

		Assert.Equal(16, read);
		Assert.Equal(AudioTestFiles.ToBytes(AudioTestFiles.StereoPcm16Samples), raw);
	}

	/// <summary>
	/// Verifies a non-PCM (mu-law) WAV is converted through the ACM path to float.
	/// </summary>
	[Fact]
	public void Read_ForMuLawWav_ConvertsThroughAcmToFloatSilence()
	{
		using var reader = new AudioFileReader(AudioTestFiles.WriteMuLawSilenceWav(_directory.DirectoryPath, 8000));
		var samples = new List<float>();
		var buffer = new float[1024];
		int read;

		while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
		{
			samples.AddRange(buffer.Take(read));
		}

		Assert.Equal(WaveFormatEncoding.IeeeFloat, reader.WaveFormat.Encoding);
		Assert.Equal(1, reader.WaveFormat.Channels);
		Assert.Equal(8000, reader.WaveFormat.SampleRate);
		Assert.InRange(samples.Count, 1, 8000);
		Assert.All(samples, sample => Assert.InRange(sample, -0.001f, 0.001f));
	}
}
