using System.Reflection;
using Common.AudioPlayer;
using Xunit;

namespace Vixen.Tests.AudioPlayer;

/// <summary>
/// Verifies how the default flag is applied to the output device list.
/// </summary>
public sealed class AudioOutputManagerDefaultDeviceTests
{
	/// <summary>
	/// Verifies that only the device matching the default id is flagged.
	/// </summary>
	[Fact]
	public void MarkDefaultDevice_MatchingId_FlagsOnlyThatDevice()
	{
		var devices = CreateDevices();

		InvokeMarkDefaultDevice(devices, "b");

		Assert.Equal(new[] { false, false, true }, devices.Select(x => x.IsDefault));
	}

	/// <summary>
	/// Verifies that an unknown default id clears every flag.
	/// </summary>
	[Fact]
	public void MarkDefaultDevice_UnknownId_ClearsAllFlags()
	{
		var devices = CreateDevices();

		InvokeMarkDefaultDevice(devices, "missing");

		Assert.All(devices, x => Assert.False(x.IsDefault));
	}

	/// <summary>
	/// Verifies that no default device clears every flag.
	/// </summary>
	[Fact]
	public void MarkDefaultDevice_NoDefault_ClearsAllFlags()
	{
		var devices = CreateDevices();

		InvokeMarkDefaultDevice(devices, null);

		Assert.All(devices, x => Assert.False(x.IsDefault));
	}

	private static List<AudioDevice> CreateDevices() =>
	[
		new AudioDevice("Windows Default", AudioOutputManager.DefaultDevicePlaceholder),
		new AudioDevice("Speakers", "a", isDefault: true),
		new AudioDevice("Headphones", "b")
	];

	private static void InvokeMarkDefaultDevice(IEnumerable<AudioDevice> devices, string? defaultDeviceId)
	{
		var method = typeof(AudioOutputManager).GetMethod("MarkDefaultDevice", BindingFlags.Static | BindingFlags.NonPublic);
		Assert.True(method != null, "AudioOutputManager.MarkDefaultDevice(IEnumerable<AudioDevice>, string) does not exist yet.");
		method!.Invoke(null, [devices, defaultDeviceId]);
	}
}
