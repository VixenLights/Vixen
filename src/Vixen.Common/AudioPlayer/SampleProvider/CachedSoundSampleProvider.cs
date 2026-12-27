using NAudio.Wave;

namespace Common.AudioPlayer.SampleProvider
{
	public class CachedSoundSampleProvider : ISampleProvider
	{
		private readonly CachedSampleSource _source;
		private long _position;
		
		public CachedSoundSampleProvider(CachedSampleSource source)
		{
			_source = source;
		}

		private int TimeSpanToSamples(TimeSpan time)
		{
			var samples = (int)(time.TotalSeconds * WaveFormat.SampleRate) * WaveFormat.Channels;
			return samples;
		}

		private TimeSpan SamplesToTimeSpan(long samples)
		{
			// ReSharper disable once PossibleLossOfFraction
			return TimeSpan.FromSeconds(samples / WaveFormat.Channels / (double)WaveFormat.SampleRate);
		}

		public TimeSpan Duration => SamplesToTimeSpan(Length);

		public long SamplePosition
		{
			get => _position;
			set => _position = value;
		}

		public TimeSpan Position
		{
			get => SamplesToTimeSpan(_position);
			set => _position = TimeSpanToSamples(value);
		}

		public long Length => _source.AudioData.Length;

		/// <summary>
		/// Copies cached samples into the buffer starting at the current position.
		/// </summary>
		/// <param name="buffer">Array to fill</param>
		/// <param name="offset">Offset into <paramref name="buffer"/> at which to start writing</param>
		/// <param name="count">Maximum number of samples to read</param>
		/// <returns>Number of samples read</returns>
		public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

		/// <summary>
		/// Copies cached samples into the buffer starting at the current position.
		/// </summary>
		/// <param name="buffer">Span to fill</param>
		/// <returns>Number of samples read</returns>
		public int Read(Span<float> buffer)
		{
			var samplesToCopy = (int)Math.Min(Length - _position, buffer.Length);
			if (samplesToCopy <= 0)
			{
				return 0;
			}

			_source.AudioData.AsSpan((int)_position, samplesToCopy).CopyTo(buffer);
			_position += samplesToCopy;
			return samplesToCopy;
		}

		public WaveFormat WaveFormat => _source.WaveFormat;
	}
}
