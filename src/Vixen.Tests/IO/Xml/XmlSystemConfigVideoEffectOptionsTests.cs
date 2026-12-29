using System.Xml.Linq;
using Vixen.IO.Xml.SystemConfig;
using Xunit;
using SystemConfigModel = Vixen.Sys.SystemConfig;

namespace Vixen.Tests.IO.Xml;

public sealed class XmlSystemConfigVideoEffectOptionsTests
{
	private const string ElementName = "VideoEffectCacheFileType";

	[Theory]
	[InlineData(null, "bmp")]
	[InlineData("", "bmp")]
	[InlineData("png", "png")]
	[InlineData("PNG", "png")]
	[InlineData("jpg", "bmp")]
	public void ReadVideoEffectOptions_StoresSupportedTypeOrBmp(string? storedValue, string expected)
	{
		// Arrange
		var content = new XElement("SystemConfig");
		if (storedValue != null)
		{
			content.Add(new XElement(ElementName, storedValue));
		}
		var config = new SystemConfigModel { VideoEffect_CacheFileType = "png" };
		var policy = new TestablePolicy(config, content);

		// Act
		policy.ReadVideoOptions();

		// Assert
		Assert.Equal(expected, config.VideoEffect_CacheFileType);
	}

	[Fact]
	public void WriteVideoEffectOptions_AfterBlankValue_WritesBmp()
	{
		// Arrange
		var content = new XElement("SystemConfig");
		var config = new SystemConfigModel { VideoEffect_CacheFileType = "" };
		var policy = new TestablePolicy(config, content);

		// Act
		policy.WriteVideoOptions();

		// Assert
		Assert.Equal("bmp", content.Element(ElementName)?.Value);
	}

	private sealed class TestablePolicy(SystemConfigModel config, XElement content)
		: XmlSystemConfigFilePolicy(config, content)
	{
		public void ReadVideoOptions() => ReadVideoEffectOptions();

		public void WriteVideoOptions() => WriteVideoEffectOptions();
	}
}
