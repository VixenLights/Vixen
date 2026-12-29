using Xunit;
using VideoEffect = VixenModules.Effect.Video.Video;

namespace Vixen.Tests.Effect.Video;

public sealed class VideoFileNameConversionTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), $"VIX-4075-{Guid.NewGuid():N}");
	private readonly string _moduleDataPath;
	private readonly string _sourcePath;

	public VideoFileNameConversionTests()
	{
		_moduleDataPath = Directory.CreateDirectory(Path.Combine(_root, "ModuleData")).FullName;
		_sourcePath = Directory.CreateDirectory(Path.Combine(_root, "Source")).FullName;
	}

	[Fact]
	public void ConvertPath_WhenBareFileName_ReturnsNameWithoutCopying()
	{
		// Act
		var result = VideoEffect.ConvertPath("clip.mp4", _moduleDataPath);

		// Assert
		Assert.Equal("clip.mp4", result);
		Assert.Empty(Directory.GetFiles(_moduleDataPath));
	}

	[Fact]
	public void ConvertPath_WhenRootedPathOutsideModuleFolder_CopiesFileAndReturnsName()
	{
		// Arrange
		var source = WriteFile(_sourcePath, "clip.mp4", "source");

		// Act
		var result = VideoEffect.ConvertPath(source, _moduleDataPath);

		// Assert
		Assert.Equal("clip.mp4", result);
		Assert.Equal("source", File.ReadAllText(Path.Combine(_moduleDataPath, "clip.mp4")));
	}

	[Fact]
	public void ConvertPath_WhenRootedPathInsideModuleFolder_ReturnsNameWithoutCopying()
	{
		// Arrange
		var existing = WriteFile(_moduleDataPath, "clip.mp4", "existing");

		// Act
		var result = VideoEffect.ConvertPath(existing, _moduleDataPath);

		// Assert
		Assert.Equal("clip.mp4", result);
		Assert.Single(Directory.GetFiles(_moduleDataPath));
		Assert.Equal("existing", File.ReadAllText(existing));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void ConvertPath_WhenNullOrEmpty_ReturnsEmpty(string? path)
	{
		// Act
		var result = VideoEffect.ConvertPath(path, _moduleDataPath);

		// Assert
		Assert.Equal(string.Empty, result);
		Assert.Empty(Directory.GetFiles(_moduleDataPath));
	}

	[Fact]
	public void ConvertPath_UndoAndRedoOfFileChange_RestoreStoredNamesAfterOriginalsAreDeleted()
	{
		// Arrange: choose a first video, then a second one, then delete the originals.
		var first = WriteFile(_sourcePath, "first.mp4", "first");
		var second = WriteFile(_sourcePath, "second.mp4", "second");
		var original = VideoEffect.ConvertPath(first, _moduleDataPath);
		var changed = VideoEffect.ConvertPath(second, _moduleDataPath);
		File.Delete(first);
		File.Delete(second);

		// Act: Undo and Redo assign the stored names back.
		var undone = VideoEffect.ConvertPath(original, _moduleDataPath);
		var redone = VideoEffect.ConvertPath(changed, _moduleDataPath);

		// Assert
		Assert.Equal("first.mp4", undone);
		Assert.Equal("second.mp4", redone);
		Assert.Equal("first", File.ReadAllText(Path.Combine(_moduleDataPath, "first.mp4")));
		Assert.Equal("second", File.ReadAllText(Path.Combine(_moduleDataPath, "second.mp4")));
	}

	public void Dispose()
	{
		if (Directory.Exists(_root))
		{
			Directory.Delete(_root, true);
		}
	}

	private static string WriteFile(string directory, string name, string content)
	{
		var path = Path.Combine(directory, name);
		File.WriteAllText(path, content);
		return path;
	}
}
