using System.Timers;
using Vixen.Sys;

namespace VixenModules.App.SuperScheduler
{
	public class ScheduleExecutor
	{
		private System.Timers.Timer _scheduleCheckTimer = null;
		private SynchronizationContext _synchronizationContext;
		static private StatusForm statusForm = null;
		//private static NLog.Logger Logging = NLog.LogManager.GetCurrentClassLogger();
		public static NLog.Logger Logging = NLog.LogManager.GetLogger("Scheduler");
		//private static NLog.Logger ScheduleLogging = NLog.LogManager.GetLogger("Scheduler");

		public ScheduleExecutor(SuperSchedulerData data)
		{
			Data = data;
			_synchronizationContext = VixenSystem.UIContext;
			if (Enabled)
			{
				Timer.Enabled = true;
			}
		}

		private SuperSchedulerData Data { get; set; }

		static List<string> log = new List<string>();
		static public void AddSchedulerLogEntry(string showName, string logEntry) 
		{
			if (log == null)
				log = new List<string>();
			string logString = string.Format("{0} ( {1} ) {2}", DateTime.Now.ToString("G"), showName, logEntry);
			Logging.Info("(" + showName + ") " + logEntry);
			//Logging.Log(NLog.LogLevel.FromString("Scheduler"), logEntry);
			statusForm.AddLogEntry(logString);
		}

		private List<Shows.Show> ShowList
		{
			get { return Shows.ShowsData.ShowList; }
		}

		private bool _enabled = false;
		public bool Enabled 
		{
			get
			{
				return _enabled;
			}
			set
			{
				_enabled = value;
				_synchronizationContext.Send(o => ShowStatusForm(_enabled), null);
				
				if (Enabled)
				{
					Timer.Enabled = true;
				}
				else
				{
					Timer.Enabled = false;

				}
				Logging.Info(_enabled  ? "Schedule Enabled" : "Schedule Disabled");

			}
		}

		public bool ManuallyDisabled { get; set; }

		private System.Timers.Timer Timer
		{
			get
			{
				if (_scheduleCheckTimer == null)
				{
					_scheduleCheckTimer = new System.Timers.Timer();
					_SetSchedulerCheckIntervalInSeconds(Data.CheckIntervalInSeconds);
					_scheduleCheckTimer.Elapsed += _scheduleCheckTimer_Elapsed;
				}
				return _scheduleCheckTimer;
			}
		}

		private void _SetSchedulerCheckIntervalInSeconds(int value)
		{
			Timer.Interval = value * 1000;
		}

		private void _scheduleCheckTimer_Elapsed(object sender, ElapsedEventArgs e)
		{
			// We're currently in a worker thread and need to delegate back to the UI thread.
			// At least that's what the "other" scheduler said
			_synchronizationContext.Post(o => ProcessTimerInUIThread(), null);
		}

		private void ProcessTimerInUIThread()
		{
			if (Enabled)
			{
				CheckScheduleInUIThread();
			}
		}

		private void RefreshStatus()
		{

			string stateStr = String.Empty;
			foreach (ScheduleItem item in Data.Items)
			{
				if (item.State != StateType.Waiting)
				{
					switch (item.State)
					{
						case StateType.Startup:
							stateStr = "Starting: " + item.Show.Name;
							break;
						case StateType.Running:
							stateStr = "Running: " + item.Show.Name;
							break;
						case StateType.Shutdown:
							stateStr = "Shutdown: " + item.Show.Name;
							break;
						case StateType.Paused:
							stateStr = "Paused: " + item.Show.Name;
							break;
					}
					break;
				}
			}

			if (statusForm != null)
			{
				if (ManuallyDisabled)
				{
					statusForm.Status = "All Show Disabled";
				}
				else
				{
					if (stateStr == String.Empty)
					{
						var next = UpNext(DateTime.Now);
						if (next.Item is { } item && next.Start is { } start)
						{
							if (item.Show != null)
							{
								stateStr = string.Format("Up Next: {0} on {1}", item.Show.Name, start);
							}
							else
							{
								stateStr = $"Up Next: Show not selected on {start}";
							}
						}
						else
						{
							stateStr = "Nothing scheduled.... ";
						}
						//Determine next show
					}
					statusForm.Status = stateStr;
				}
			}
		}

		private (ScheduleItem? Item, DateTime? Start) UpNext(DateTime now)
		{
			return Data.Items
				.Where(item => item.State == StateType.Waiting && item.Enabled)
				.Select(item => (Item: item, Start: item.GetNextStartDateTime(now)))
				.Where(candidate => candidate.Start.HasValue)
				.OrderBy(candidate => candidate.Start)
				.FirstOrDefault();
		}

		private void ShowStatusForm(bool show)
		{
			if (statusForm == null)
			{
				statusForm = new StatusForm(Data, this);
				foreach (string logEntry in log)
				{
					statusForm.AddLogEntry(logEntry);
				}
			}
			statusForm.Visible = show;
		}

		internal void CheckSchedule()
		{
			if (Data.IsEnabled || Enabled)
			{
				_synchronizationContext.Send(_ => CheckScheduleInUIThread(), null);
			}
		}

		private void CheckScheduleInUIThread()
		{
			if (Data.IsEnabled && !Enabled)
			{
				ManuallyDisabled = false;
				foreach (ScheduleItem item in Data.Items)
				{
					item.State = StateType.Waiting;
				}

				Enabled = true;
			}
			else if (!Data.IsEnabled && Enabled)
			{
				StopScheduledShows(false);
				Enabled = false;
			}

			if (Enabled && !ManuallyDisabled)
			{
				foreach (ScheduleItem item in Data.Items)
				{
					item.ProcessSchedule();
				}
			}

			if (Enabled)
			{
				RefreshStatus();
			}
		}

		/// <summary>
		/// Stops scheduled shows and suppresses automatic scheduling until it is explicitly resumed.
		/// </summary>
		/// <param name="gracefully"><see langword="true" /> to stop each show at its normal boundary; otherwise, stop it immediately.</param>
		public void Stop(bool gracefully)
		{
			ManuallyDisabled = true;
			StopScheduledShows(gracefully);
		}

		private void StopScheduledShows(bool gracefully)
		{
			foreach (ScheduleItem item in Data.Items)
			{
				if (item.State != StateType.Waiting)
				{
					item.Stop(gracefully);
				}
			}
		}

		public void Start()
		{
			
			ManuallyDisabled = false;
		}
	}
}
