using Vixen.Cache.Sequence;
using Vixen.Commands;
using Vixen.Export;
using CoreExport = Vixen.Export.Export;
using Vixen.Sys.Output;
using Xunit;

namespace Vixen.Tests.Export;

public class ExportFrameParityTests
{
	[Fact]
	public void FillPeriodData_PreservesSlotOrderAndNullBytes()
	{
		var firstControllerOutput = CreateOutput(103);
		var secondControllerOutput = CreateOutput(201);
		var unpatchedOutput = CreateOutput(null);
		CommandOutput?[] outputs = [secondControllerOutput, unpatchedOutput, firstControllerOutput, null, CreateOutput(255)];
		var destination = new List<byte>();

		CoreExport.FillPeriodData(outputs, new ExportCommandHandler(), destination);

		Assert.Equal(new byte[] { 201, 0, 103, 0, 255 }, destination.ToArray());
	}

	[Fact]
	public void FillPeriodData_ReadsUpdatedCommandsAndReusesBufferAcrossFrames()
	{
		var output = CreateOutput(128);
		CommandOutput?[] outputs = [null, output];
		var handler = new ExportCommandHandler();
		var destination = new List<byte> { 99, 99, 99 };

		CoreExport.FillPeriodData(outputs, handler, destination);
		Assert.Equal(new byte[] { 0, 128 }, destination.ToArray());

		SetCommand(output, 17);
		CoreExport.FillPeriodData(outputs, handler, destination);
		Assert.Equal(new byte[] { 0, 17 }, destination.ToArray());
	}

	[Fact]
	public void FillPeriodData_EmptyFrameClearsExistingBytes()
	{
		var destination = new List<byte> { 42 };

		CoreExport.FillPeriodData(Array.Empty<CommandOutput?>(), new ExportCommandHandler(), destination);

		Assert.Empty(destination);
	}

	[Fact]
	public void ResolveOutputSlots_PreservesLastGeneratedValueAndMissingSlots()
	{
		var sharedId = Guid.NewGuid();
		var missingId = Guid.NewGuid();
		var generatedOutputs = new[]
		{
			CreateOutput(23, sharedId),
			CreateOutput(91, sharedId)
		};
		var selectedOutputs = new[]
		{
			CreateOutput(17, sharedId),
			CreateOutput(44, missingId)
		};

		CommandOutput?[] resolvedOutputs = CoreExport.ResolveOutputSlots(generatedOutputs, selectedOutputs);
		var destination = new List<byte>();

		CoreExport.FillPeriodData(resolvedOutputs, new ExportCommandHandler(), destination);

		Assert.Equal(new byte[] { 91, 0 }, destination.ToArray());
	}

	[Theory]
	[InlineData(49, 0)]
	[InlineData(50, 1)]
	[InlineData(75, 1)]
	public void FixedIntervalTiming_AdvancesOnlyCompleteIntervals(int durationMilliseconds, int expectedFrameCount)
	{
		var timing = new FixedIntervalManualTiming { Interval = 50 };
		timing.Start();
		var duration = TimeSpan.FromMilliseconds(durationMilliseconds);
		var frameCount = 0;

		while (timing.Position + TimeSpan.FromMilliseconds(timing.Interval) <= duration)
		{
			frameCount++;
			timing.Increment();
		}

		Assert.Equal(expectedFrameCount, frameCount);
		Assert.Equal(TimeSpan.FromMilliseconds(expectedFrameCount * timing.Interval), timing.Position);
	}

	private static CommandOutput CreateOutput(byte? value, Guid? id = null)
	{
		var output = new CommandOutput(id ?? Guid.NewGuid(), "Test output", 0);
		if (value.HasValue)
		{
			SetCommand(output, value.Value);
		}

		return output;
	}

	private static void SetCommand(CommandOutput output, byte value)
	{
		output.Command = new _8BitCommand(value);
	}
}
