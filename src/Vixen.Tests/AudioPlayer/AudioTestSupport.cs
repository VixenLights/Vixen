using NAudio.Wave;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Creates and deletes a private temporary directory for generated audio files.
/// </summary>
internal sealed class TempAudioDirectory : IDisposable
{
	/// <summary>
	/// Creates a new empty temporary directory.
	/// </summary>
	public TempAudioDirectory()
	{
		DirectoryPath = Directory.CreateTempSubdirectory("vixen-audio-tests-").FullName;
	}

	/// <summary>
	/// Gets the full path of the temporary directory.
	/// </summary>
	public string DirectoryPath { get; }

	/// <inheritdoc />
	public void Dispose()
	{
		try
		{
			Directory.Delete(DirectoryPath, true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}

/// <summary>
/// Writes small WAV files with known content and compares decoded samples.
/// </summary>
internal static class AudioTestFiles
{
	/// <summary>
	/// Sample rate used for generated PCM files.
	/// </summary>
	public const int SampleRate = 44100;

	/// <summary>
	/// Four interleaved stereo 16-bit frames (left, right, left, right, ...).
	/// </summary>
	public static readonly short[] StereoPcm16Samples = [16384, -16384, 8192, -8192, 0, 0, 32767, -32768];

	/// <summary>
	/// <see cref="StereoPcm16Samples"/> scaled to float by dividing by 32768.
	/// </summary>
	public static readonly float[] StereoPcm16AsFloat = [0.5f, -0.5f, 0.25f, -0.25f, 0f, 0f, 32767f / 32768f, -1f];

	/// <summary>
	/// The mu-law byte that decodes to a linear value of zero.
	/// </summary>
	public const byte MuLawSilence = 0xFF;

	/// <summary>
	/// Writes a 16-bit PCM WAV file containing the given interleaved samples.
	/// </summary>
	public static string WritePcm16Wav(string directory, short[] interleavedSamples, int channels)
	{
		var path = Path.Combine(directory, $"pcm16-{Guid.NewGuid():N}.wav");
		var bytes = ToBytes(interleavedSamples);
		using var writer = new WaveFileWriter(path, new WaveFormat(SampleRate, 16, channels));
		writer.Write(bytes, 0, bytes.Length);

		return path;
	}

	/// <summary>
	/// Writes an 8 kHz mono mu-law WAV file containing silence.
	/// </summary>
	public static string WriteMuLawSilenceWav(string directory, int sampleCount)
	{
		var path = Path.Combine(directory, $"mulaw-{Guid.NewGuid():N}.wav");
		var bytes = Enumerable.Repeat(MuLawSilence, sampleCount).ToArray();
		using var writer = new WaveFileWriter(path, WaveFormat.CreateMuLawFormat(8000, 1));
		writer.Write(bytes, 0, bytes.Length);

		return path;
	}

	/// <summary>
	/// Returns the little-endian bytes of the given 16-bit samples.
	/// </summary>
	public static byte[] ToBytes(short[] samples)
	{
		var bytes = new byte[samples.Length * sizeof(short)];
		Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
		return bytes;
	}

	/// <summary>
	/// Asserts that two sample sequences are equal to six decimal places.
	/// </summary>
	public static void AssertSamplesEqual(IReadOnlyList<float> expected, IReadOnlyList<float> actual)
	{
		Assert.Equal(expected.Count, actual.Count);
		for (var i = 0; i < expected.Count; i++)
		{
			Assert.Equal(expected[i], actual[i], 6);
		}
	}
}
