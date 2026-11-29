using VixenModules.App.SuperScheduler;
using Xunit;

namespace Vixen.Tests.Scheduler;

public class ScheduleItemNextStartTests
{
	[Fact]
	public void SingleDayLaterToday()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 17, 30, 0));

		Assert.Equal(new DateTime(2026, 11, 30, 17, 30, 0), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 9, 0, 0)));
	}

	[Fact]
	public void LaterTodayOnFinalDay()
	{
		var item = CreateItem(new DateTime(2026, 11, 28), new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 17, 30, 0));

		Assert.Equal(new DateTime(2026, 11, 30, 17, 30, 0), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 9, 0, 0)));
	}

	[Fact]
	public void FutureFirstDay()
	{
		var item = CreateItem(new DateTime(2026, 12, 2), new DateTime(2026, 12, 4), new DateTime(2026, 12, 2, 9, 0, 0));

		Assert.Equal(new DateTime(2026, 12, 2, 9, 0, 0), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 21, 0, 0)));
	}

	[Fact]
	public void TodayPassedAndTomorrowIsAllowed()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 12, 2), new DateTime(2026, 11, 30, 17, 0, 0));

		Assert.Equal(new DateTime(2026, 12, 1, 17, 0, 0), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 18, 0, 0)));
	}

	[Fact]
	public void NextAllowedWeekday()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 12, 4), new DateTime(2026, 11, 30, 9, 0, 0));
		SetAllowedDays(item, DayOfWeek.Thursday);

		Assert.Equal(new DateTime(2026, 12, 3, 9, 0, 0), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 21, 0, 0)));
	}

	[Fact]
	public void SameWeekdayAfterSevenDays()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 12, 7), new DateTime(2026, 11, 30, 17, 0, 0));
		SetAllowedDays(item, DayOfWeek.Monday);

		Assert.Equal(new DateTime(2026, 12, 7, 17, 0, 0), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 17, 0, 0)));
	}

	[Fact]
	public void ExactStartOnLastDay()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 17, 0, 0));

		Assert.Null(item.GetNextStartDateTime(new DateTime(2026, 11, 30, 17, 0, 0)));
	}

	[Fact]
	public void NoWeekdaysEnabled()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 12, 7), new DateTime(2026, 11, 30, 17, 0, 0));
		SetAllowedDays(item);

		Assert.Null(item.GetNextStartDateTime(new DateTime(2026, 11, 30, 9, 0, 0)));
	}

	[Fact]
	public void NextAllowedWeekdayIsOutsideRange()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 12, 2), new DateTime(2026, 11, 30, 17, 0, 0));
		SetAllowedDays(item, DayOfWeek.Thursday);

		Assert.Null(item.GetNextStartDateTime(new DateTime(2026, 11, 30, 9, 0, 0)));
	}

	[Fact]
	public void ExpiredSchedule()
	{
		var item = CreateItem(new DateTime(2026, 11, 29), new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 17, 0, 0));

		Assert.Null(item.GetNextStartDateTime(new DateTime(2026, 12, 1, 9, 0, 0)));
	}

	[Fact]
	public void MillisecondsAreIgnoredLikePlayback()
	{
		var item = CreateItem(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 17, 30, 15, 500));

		Assert.Equal(new DateTime(2026, 11, 30, 17, 30, 15), item.GetNextStartDateTime(new DateTime(2026, 11, 30, 9, 0, 0)));
	}

	private static ScheduleItem CreateItem(DateTime startDate, DateTime endDate, DateTime startTime)
	{
		return new ScheduleItem
		{
			StartDate = startDate,
			EndDate = endDate,
			StartTime = startTime
		};
	}

	private static void SetAllowedDays(ScheduleItem item, params DayOfWeek[] allowedDays)
	{
		item.Monday = allowedDays.Contains(DayOfWeek.Monday);
		item.Tuesday = allowedDays.Contains(DayOfWeek.Tuesday);
		item.Wednesday = allowedDays.Contains(DayOfWeek.Wednesday);
		item.Thursday = allowedDays.Contains(DayOfWeek.Thursday);
		item.Friday = allowedDays.Contains(DayOfWeek.Friday);
		item.Saturday = allowedDays.Contains(DayOfWeek.Saturday);
		item.Sunday = allowedDays.Contains(DayOfWeek.Sunday);
	}
}
