using Common.AudioPlayer.SampleProvider;
using NAudio.Wave;

namespace VixenModules.Media.Audio.SampleProviders
{
	/// <summary>
	/// A sample provider that averages all channels of a cached sound into a single mono channel.
	/// </summary>
	public class MonoSampleProvider : ISampleProvider
	{
		private readonly ISampleProvider _sourceProvider;

		/// <summary>
		/// Initializes a new instance of the <see cref="MonoSampleProvider"/> class.
		/// </summary>
		/// <param name="sourceProvider">The multichannel sample provider to convert to mono.</param>
		public MonoSampleProvider(CachedSoundSampleProvider sourceProvider)
		{
			_sourceProvider = sourceProvider.ToMono();
			WaveFormat = _sourceProvider.WaveFormat;
		}

		/// <summary>
		/// Gets the output wave format, which is mono.
		/// </summary>
		public WaveFormat WaveFormat { get; }

		/// <summary>
		/// Reads mono samples by averaging all channels of the source into a single channel.
		/// </summary>
		/// <param name="buffer">The array to fill with mono samples.</param>
		/// <param name="offset">The offset into <paramref name="buffer"/> at which to start writing.</param>
		/// <param name="count">The maximum number of samples to read.</param>
		/// <returns>The number of samples read.</returns>
		public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

		/// <summary>
		/// Reads mono samples by averaging all channels of the source into a single channel.
		/// </summary>
		/// <param name="buffer">The span to fill with mono samples.</param>
		/// <returns>The number of samples read.</returns>
		public int Read(Span<float> buffer) => _sourceProvider.Read(buffer);

		/// <summary>
		/// Reads mono samples as doubles by averaging all channels of the source into a single channel.
		/// </summary>
		/// <param name="buffer">The array to fill with mono samples.</param>
		/// <param name="offset">The offset into <paramref name="buffer"/> at which to start writing.</param>
		/// <param name="count">The number of samples to read.</param>
		/// <returns>
		/// <paramref name="count"/>, even when the source has fewer samples remaining; the unread
		/// samples are zero.
		/// </returns>
		/// <exception cref="ArgumentOutOfRangeException">
		/// <paramref name="offset"/> plus <paramref name="count"/> exceeds the length of <paramref name="buffer"/>.
		/// </exception>
		public int Read(double[] buffer, int offset, int count)
		{
			if (offset + count > buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
			var temp = new float[count];
			_sourceProvider.Read(temp.AsSpan());
			for (int i = 0; i < temp.Length; i++)
			{
				buffer[offset++] = temp[i];
			}

			return count;
		}
	}
}
