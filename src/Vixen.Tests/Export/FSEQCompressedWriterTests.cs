using System.Buffers.Binary;
using Vixen.Export;
using Xunit;

namespace Vixen.Tests.Export;

public class FSEQCompressedWriterTests
{
	[Theory]
	[InlineData(150000u, 3600u, 241u, 15u)]
	[InlineData(2400u, 1200u, 46u, 27u)]
	[InlineData(150000u, 28633u, 255u, 113u)]
	[InlineData(150000u, 28634u, 255u, 113u)]
	[InlineData(150000u, 36000u, 255u, 142u)]
	[InlineData(65536u, 65536u, 255u, 258u)]
	[InlineData(150000u, 20000000u, 255u, 78741u)]
	[InlineData(150000u, 0u, 0u, 0u)]
	[InlineData(150000u, 1u, 1u, 10u)]
	[InlineData(150000u, 9u, 1u, 10u)]
	[InlineData(150000u, 10u, 1u, 10u)]
	[InlineData(150000u, 11u, 2u, 10u)]
	public void ComputeBlockLayoutReturnsExpectedBlockCountAndSize(
		uint channels, uint frames, uint expectedBlocks, uint expectedFramesPerBlock)
	{
		uint blocks = FSEQCompressedWriter.ComputeBlockLayout(channels, frames, out uint framesPerBlock);

		Assert.Equal(expectedBlocks, blocks);
		Assert.Equal(expectedFramesPerBlock, framesPerBlock);
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(1, 1)]
	[InlineData(9, 1)]
	[InlineData(10, 1)]
	[InlineData(11, 2)]
	public void ShortSessionBlockTableMatchesWrittenFrames(int frames, int blocks)
	{
		string path = Path.GetTempFileName();
		try
		{
			var writer = new FSEQCompressedWriter { EnableCompression = false };
			writer.OpenSession(new SequenceSessionData
			{
				OutFileName = path,
				NumPeriods = frames,
				ChannelNames = ["Channel 1"]
			});
			try
			{
				for (int frame = 0; frame < frames; frame++)
				{
					writer.WriteNextPeriodData([(byte)(frame + 1)]);
				}
			}
			finally
			{
				writer.CloseSession();
			}

			byte[] file = File.ReadAllBytes(path);
			int dataOffset = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4));
			Assert.Equal((uint)frames, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(14)));
			Assert.Equal((byte)blocks, file[21]);
			Assert.Equal(32 + 8 * blocks, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(8)));
			Assert.Equal(frames, file.Length - dataOffset);
			for (int block = 0; block < blocks; block++)
			{
				int entry = 32 + 8 * block;
				int start = 10 * block;
				Assert.Equal((uint)start, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(entry)));
				Assert.Equal((uint)Math.Min(10, frames - start), BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(entry + 4)));
			}
			Assert.Equal(Enumerable.Range(1, frames).Select(value => (byte)value).ToArray(), file[dataOffset..]);
		}
		finally
		{
			File.Delete(path);
		}
	}
}
