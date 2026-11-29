using VixenModules.App.Shows;
using Xunit;

namespace Vixen.Tests.Scheduler;

public class LaunchActionTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task FailedStart_CompletesOnce_AndRepeatedStopIsSafe(bool waitForExit)
	{
		var showItem = new ShowItem(ShowItemType.Startup, "missing launch", Guid.NewGuid())
		{
			Launch_ProgramName = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.exe"),
			Launch_WaitForExit = waitForExit
		};
		var action = new LaunchAction(showItem);
		int completions = 0;
		using var completed = new ManualResetEventSlim();
		action.ActionComplete += (_, _) =>
		{
			Interlocked.Increment(ref completions);
			completed.Set();
		};

		action.Execute();

		Assert.True(completed.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
		Assert.False(string.IsNullOrWhiteSpace(action.ResultString));
		action.Stop();
		action.Stop();
		Assert.Equal(1, Volatile.Read(ref completions));
	}

	[Fact]
	public async Task WaitForExit_CapturesOutput_AndCompletes()
	{
		var showItem = new ShowItem(ShowItemType.Startup, "output launch", Guid.NewGuid())
		{
			Launch_ProgramName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
			Launch_CommandLine = "/d /c echo vix4039-ok",
			Launch_WaitForExit = true
		};
		var action = new LaunchAction(showItem);
		using var completed = new ManualResetEventSlim();
		action.ActionComplete += (_, _) => completed.Set();

		action.Execute();

		Assert.True(completed.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
		Assert.Contains("vix4039-ok", action.ResultString, StringComparison.OrdinalIgnoreCase);
	}
}