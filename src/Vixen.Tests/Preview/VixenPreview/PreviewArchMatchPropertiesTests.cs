using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using VixenModules.Preview.VixenPreview.Shapes;
using Xunit;

namespace Vixen.Tests.Preview.VixenPreview;

public class PreviewArchMatchPropertiesTests
{
	[Fact]
	public void Match_WhenTargetWasDeserialized_CopiesDimensionsWithoutSelectingHandles()
	{
		var reference = CreateArch();
		reference.TopLeft = new Point(10, 20);
		reference.BottomRight = new Point(90, 50);
		reference.PixelSize = 5;
		var target = DeserializeTarget();
		var pixels = target.Pixels.ToArray();
		var nodeIds = pixels.Select(pixel => pixel.NodeId).ToArray();

		target.Match(reference);

		Assert.Equal(80, target.Width);
		Assert.Equal(30, target.Height);
		Assert.Equal(5, target.PixelSize);
		Assert.Equal(new Point(120, 90), target.TopLeft);
		Assert.Equal(new Point(200, 120), target.BottomRight);
		Assert.Equal(new Point(10, 20), reference.TopLeft);
		Assert.Equal(new Point(90, 50), reference.BottomRight);
		Assert.Equal(5, reference.PixelSize);
		Assert.Equal(7, target.Pixels.Count);
		Assert.Equal(pixels, target.Pixels);
		Assert.Equal(nodeIds, target.Pixels.Select(pixel => pixel.NodeId));
		var topRight = target.TopRight;
		var bottomLeft = target.BottomLeft;
		Assert.Equal((200, 90, PreviewPoint.PointTypes.SizeTopRight), (topRight.X, topRight.Y, topRight.PointType));
		Assert.Equal((120, 120, PreviewPoint.PointTypes.SizeBottomLeft), (bottomLeft.X, bottomLeft.Y, bottomLeft.PointType));
		target.Width = 90;
		target.Height = 40;
		Assert.Equal((210, 80), (topRight.X, topRight.Y));
		Assert.Same(topRight, target.TopRight);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	public void FirstEdit_WhenDeserialized_SynchronizesCorners(int operation)
	{
		var target = DeserializeTarget();
		switch (operation)
		{
			case 0: target.Height = 30; break;
			case 1: target.TopLeft = new Point(110, 90); break;
			case 2: target.BottomRight = new Point(170, 130); break;
		}
		var expectedTopLeft = operation == 0 ? new Point(120, 90) : operation == 1 ? new Point(110, 90) : new Point(120, 100);
		var expectedBottomRight = operation == 2 ? new Point(170, 130) : new Point(160, 120);
		Assert.Equal(expectedTopLeft, target.TopLeft);
		Assert.Equal(expectedBottomRight, target.BottomRight);
		Assert.Equal((expectedBottomRight.X, expectedTopLeft.Y, PreviewPoint.PointTypes.SizeTopRight), (target.TopRight.X, target.TopRight.Y, target.TopRight.PointType));
		Assert.Equal((expectedTopLeft.X, expectedBottomRight.Y, PreviewPoint.PointTypes.SizeBottomLeft), (target.BottomLeft.X, target.BottomLeft.Y, target.BottomLeft.PointType));
	}

	private static PreviewArch CreateArch() => new(new PreviewPoint(0, 0), null, 1);

	private static PreviewArch DeserializeTarget()
	{
		var target = CreateArch();
		target.TopLeft = new Point(120, 100);
		target.BottomRight = new Point(160, 120);
		target.PixelSize = 3;
		target.PixelCount = 7;
		var serializer = new DataContractSerializer(typeof(PreviewArch));
		using var stream = new MemoryStream();
		serializer.WriteObject(stream, target);
		stream.Position = 0;
		return Assert.IsType<PreviewArch>(serializer.ReadObject(stream));
	}
}
