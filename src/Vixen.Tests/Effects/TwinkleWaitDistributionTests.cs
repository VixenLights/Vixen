using VixenModules.Effect.Twinkle;
using Xunit;

namespace Vixen.Tests.Effects;

public class TwinkleWaitDistributionTests
{
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	[InlineData(4)]
	[InlineData(5)]
	public void BoundedWait_SpreadsLegacyCapStarts(int coverage)
	{
		const int pixelCount = 800;
		const double pulseMilliseconds = 400.0;
		const double comparisonWindowMilliseconds = 50.0;
		var cap = pulseMilliseconds / (coverage / 100.0);
		var oldAtCap = 0;
		var updatedNearCap = 0;

		for (var pixel = 0; pixel < pixelCount; pixel++)
		{
			var unitSample = (pixel + 0.5) / pixelCount;
			var legacyWait = Math.Min(-cap / 2.0 * Math.Log(1.0 - unitSample), cap);
			var updatedWait = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, unitSample);

			if (legacyWait >= cap)
			{
				oldAtCap++;
			}

			Assert.True(updatedWait > 0.0 && updatedWait < cap);
			if (updatedWait >= cap - comparisonWindowMilliseconds)
			{
				updatedNearCap++;
			}
		}

		Assert.Equal(108, oldAtCap);
		Assert.InRange(updatedNearCap, 0, 4);
	}

	[Fact]
	public void BoundedWait_PreservesLegacyExpectedInterval()
	{
		const int sampleCount = 10_000;
		const double cap = 1.0;
		var sum = 0.0;
		for (var index = 0; index < sampleCount; index++)
		{
			var unitSample = (index + 0.5) / sampleCount;
			sum += RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, unitSample);
		}

		var oldMean = cap * (1.0 - Math.Exp(-2.0)) / 2.0;
		Assert.InRange(Math.Abs(sum / sampleCount - oldMean), 0.0, 1e-8);
	}

	[Fact]
	public void BoundedWait_OrdersSamplesNearBothEndpoints()
	{
		const double cap = 800.0;
		var early = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 1e-9);
		var middle = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 0.5);
		var late = RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 1.0 - 1e-9);

		Assert.True(0.0 < early && early < middle && middle < late && late < cap);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(-1.0)]
	public void BoundedWait_RejectsNonpositiveCap(double cap)
	{
		var threw = false;
		try
		{
			RandomGenerator.GetBoundedTwinkleWaitMilliseconds(cap, 0.5);
		}
		catch (ArgumentOutOfRangeException)
		{
			threw = true;
		}

		Assert.True(threw);
	}
}
