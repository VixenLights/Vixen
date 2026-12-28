using System.Reflection;
using System.Runtime.CompilerServices;
using Common.AudioPlayer;
using Common.AudioPlayer.Source;
using NAudio.Wave;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Verifies that the audio player releases its per-file resources.
/// </summary>
public sealed class CoreAudioPlayerDisposalTests : IDisposable
{
	private readonly TempAudioDirectory _directory = new();

	/// <inheritdoc/>
	public void Dispose() => _directory.Dispose();

	private string WriteStereoWav() =>
		AudioTestFiles.WritePcm16Wav(_directory.DirectoryPath, AudioTestFiles.StereoPcm16Samples, 2);

	/// <summary>
	/// Verifies that building the cache releases the source file.
	/// </summary>
	[Fact]
	public void CreateCache_ReleasesSourceFile()
	{
		var path = WriteStereoWav();
		var method = typeof(CoreAudioPlayer).GetMethod("CreateCache", BindingFlags.Static | BindingFlags.NonPublic);
		Assert.True(method != null, "CoreAudioPlayer.CreateCache(string) does not exist yet.");

		using var cache = (CachedSoundSource) method!.Invoke(null, [path])!;
		File.Delete(path);

		Assert.False(File.Exists(path));
		// AudioFileReader converts to 32-bit float: 4 stereo frames * 2 channels * 4 bytes.
		Assert.Equal(32, cache.Length);
	}

	/// <summary>
	/// Verifies that disposing the player releases the cache and resets the duration.
	/// </summary>
	[Fact]
	public void Dispose_ReleasesCachedSoundSource()
	{
		var player = CreateUninitializedPlayer();
		using var source = new WaveFileReader(WriteStereoWav());
		var cache = new CachedSoundSource(source);
		SetField(player, "_cachedSoundSource", cache);

		player.Dispose();

		Assert.Null(GetField(player, "_cachedSoundSource"));
		Assert.Equal(TimeSpan.Zero, player.Duration);
		Assert.Throws<ObjectDisposedException>(() => cache.Read(new byte[4], 0, 4));
	}

	/// <summary>
	/// Verifies that the audio output is disposed while the cache is still readable.
	/// </summary>
	[Fact]
	public void Dispose_DisposesOutputBeforeReleasingCache()
	{
		var player = CreateUninitializedPlayer();
		using var source = new WaveFileReader(WriteStereoWav());
		var cache = new CachedSoundSource(source);
		var cacheReadableWhenOutputDisposed = false;
		var output = new CallbackWavePlayer(() =>
		{
			cache.Position = 0;
			cacheReadableWhenOutputDisposed = cache.Read(new byte[4], 0, 4) == 4;
		});
		SetField(player, "_cachedSoundSource", cache);
		SetField(player, "_soundOut", output);

		player.Dispose();

		Assert.Equal(1, output.DisposeCount);
		Assert.True(cacheReadableWhenOutputDisposed);
	}

	private static CoreAudioPlayer CreateUninitializedPlayer()
	{
		var player = (CoreAudioPlayer) RuntimeHelpers.GetUninitializedObject(typeof(CoreAudioPlayer));
		SetField(player, "_soundOutLock", Activator.CreateInstance(typeof(Lock)));
		return player;
	}

	private static object? GetField(object target, string fieldName)
	{
		var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!;
		return field.GetValue(target);
	}

	private static void SetField(object target, string fieldName, object? value)
	{
		var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!;
		field.SetValue(target, value);
	}

	private sealed class CallbackWavePlayer(Action onDispose) : IWavePlayer
	{
		public int DisposeCount { get; private set; }
		public float Volume { get; set; }
		public WaveFormat OutputWaveFormat => WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
		public PlaybackState PlaybackState => PlaybackState.Stopped;
		public event EventHandler<StoppedEventArgs>? PlaybackStopped { add { } remove { } }

		public void Dispose()
		{
			DisposeCount++;
			onDispose();
		}

		public void Init(IWaveProvider waveProvider)
		{
		}

		public void Pause()
		{
		}

		public void Play()
		{
		}

		public void Stop()
		{
		}
	}
}
