using Xunit;
using SystemConfigModel = Vixen.Sys.SystemConfig;

namespace Vixen.Tests.Sys;

public sealed class SystemConfigVideoEffectCacheFileTypeTests
{
	[Fact]
	public void NewSystemConfig_DefaultsToBmp()
	{
		// Act
		var config = new SystemConfigModel();

		// Assert
		Assert.Equal("bmp", config.VideoEffect_CacheFileType);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("tiff")]
	public void SettingBlankOrUnsupportedValue_StoresBmp(string? value)
	{
		// Arrange
		var config = new SystemConfigModel { VideoEffect_CacheFileType = "png" };

		// Act
		config.VideoEffect_CacheFileType = value;

		// Assert
		Assert.Equal("bmp", config.VideoEffect_CacheFileType);
	}

	[Fact]
	public void SettingSupportedValue_StoresNormalizedValue()
	{
		// Arrange
		var config = new SystemConfigModel();

		// Act
		config.VideoEffect_CacheFileType = "PNG";

		// Assert
		Assert.Equal("png", config.VideoEffect_CacheFileType);
	}
}
