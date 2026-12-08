using System.Reflection;
using Vixen.Sys;
using Vixen.Sys.Managers;
using VixenModules.Preview.VixenPreview.Shapes;
using Xunit;
using WinPoint = System.Windows.Point;

namespace Vixen.Tests.Preview.VixenPreview;

[Collection(PreviewCustomPropStateImportTestCollection.Name)]
public class PreviewCustomPropMatchPropertiesTests
{
	private const int LightSize = 2;
	private const int Precision = 6;

	public PreviewCustomPropMatchPropertiesTests()
	{
		// Layout clones every light, and cloning reads PreviewPixel.Node, which needs VixenSystem.Nodes.
		typeof(VixenSystem)
			.GetProperty(nameof(VixenSystem.Nodes), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
			.SetValue(null, new NodeManager());
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(0.5)]
	[InlineData(2.0)]
	public void Match_AtAnyZoomLevel_KeepsTargetTopLeftAndCopiesReferenceSize(double zoomLevel)
	{
		var reference = CreateProp(100, 50, 298, 148, zoomLevel);
		var target = CreateProp(400, 300, 498, 348, zoomLevel);
		var targetPixels = target.PropPixels.ToArray();

		target.Match(reference);

		AssertLocation(400, 300, target.PropPixels[0]);
		AssertLocation(596, 396, target.PropPixels[1]);
		Assert.Equal(targetPixels, target.PropPixels);
		Assert.Equal((int)(400 * zoomLevel), target.Left);
		Assert.Equal((int)(300 * zoomLevel), target.Top);
	}

	[Fact]
	public void Match_WhenZoomedAndReferenceRotated_CopiesRotationWithoutMovingTarget()
	{
		var reference = CreateProp(100, 50, 298, 148, 0.5);
		reference.RotationAngle = 90;
		var target = CreateProp(400, 300, 498, 348, 0.5);

		target.Match(reference);

		Assert.Equal(90, target.RotationAngle);
		AssertLocation(400, 300, target.PropPixels[0]);
		AssertLocation(596, 396, target.PropPixels[1]);
	}

	[Fact]
	public void Match_WhenZoomed_DoesNotChangeReference()
	{
		var reference = CreateProp(100, 50, 298, 148, 0.5);
		var target = CreateProp(400, 300, 498, 348, 0.5);

		target.Match(reference);

		AssertLocation(100, 50, reference.PropPixels[0]);
		AssertLocation(298, 148, reference.PropPixels[1]);
		Assert.Equal(0.5, reference.ZoomLevel);
	}

	private static PreviewCustomProp CreateProp(double left, double top, double right, double bottom, double zoomLevel)
	{
		var prop = new PreviewCustomProp(1);
		prop.PropPixels.Add(new PreviewPixel(new WinPoint(left, top), LightSize));
		prop.PropPixels.Add(new PreviewPixel(new WinPoint(right, bottom), LightSize));
		prop.Layout();
		prop.ZoomLevel = zoomLevel;
		return prop;
	}

	private static void AssertLocation(double expectedX, double expectedY, PreviewPixel pixel)
	{
		Assert.Equal(expectedX, pixel.Location.X, Precision);
		Assert.Equal(expectedY, pixel.Location.Y, Precision);
	}
}
