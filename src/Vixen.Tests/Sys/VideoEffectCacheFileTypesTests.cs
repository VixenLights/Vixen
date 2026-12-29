using Vixen.Sys;
using Xunit;

namespace Vixen.Tests.Sys;

public sealed class VideoEffectCacheFileTypesTests
{
	[Theory]
	[InlineData(null, "bmp")]
	[InlineData("", "bmp")]
	[InlineData("   ", "bmp")]
	[InlineData("bmp", "bmp")]
	[InlineData("BMP", "bmp")]
	[InlineData(" png ", "png")]
	[InlineData(".png", "png")]
	[InlineData("gif", "bmp")]
	public void Normalize_ReturnsSupportedLowerCaseTypeOrDefault(string? value, string expected)
	{
		// Act
		var result = VideoEffectCacheFileTypes.Normalize(value);

		// Assert
		Assert.Equal(expected, result);
	}

	[Theory]
	[InlineData("bmp", true)]
	[InlineData("PNG", true)]
	[InlineData(null, false)]
	[InlineData("", false)]
	[InlineData("jpg", false)]
	public void IsSupported_RecognizesOnlySupportedTypes(string? value, bool expected)
	{
		// Act
		var result = VideoEffectCacheFileTypes.IsSupported(value);

		// Assert
		Assert.Equal(expected, result);
	}

	[Fact]
	public void Supported_ListsBmpThenPng_AndDefaultIsBmp()
	{
		// Assert
		Assert.Equal(new[] { "bmp", "png" }, VideoEffectCacheFileTypes.Supported);
		Assert.Equal("bmp", VideoEffectCacheFileTypes.Default);
	}
}
