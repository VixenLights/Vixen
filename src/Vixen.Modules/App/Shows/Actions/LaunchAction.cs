using System.Diagnostics;
using NLog;

namespace VixenModules.App.Shows
{
	public class LaunchAction: Action
	{
		private static readonly Logger Logging = LogManager.GetCurrentClassLogger();
		private readonly object _lifecycleLock = new();
		private Process process;
		private bool _completed;
		private bool _starting;

		public LaunchAction(ShowItem showItem)
			: base(showItem)
		{
		}

		/// <summary>
		/// Starts the configured launch command and completes according to its wait setting.
		/// </summary>
		public override void Execute()
		{
			base.Execute();
			lock (_lifecycleLock)
			{
				_completed = false;
				_starting = true;
				process = null;
			}

			Process launchedProcess = new Process();
			launchedProcess.StartInfo.UseShellExecute = false;
			launchedProcess.StartInfo.RedirectStandardOutput = true;
			launchedProcess.StartInfo.RedirectStandardError = true;
			launchedProcess.StartInfo.FileName = ShowItem.Launch_ProgramName;
			launchedProcess.StartInfo.Arguments = ShowItem.Launch_CommandLine;
			launchedProcess.StartInfo.CreateNoWindow = !ShowItem.Launch_ShowCommandWindow;
			launchedProcess.EnableRaisingEvents = true;
			ResultString = string.Empty;

			try
			{
				if (!launchedProcess.Start())
				{
					throw new InvalidOperationException("The launch process did not start.");
				}

				lock (_lifecycleLock)
				{
					process = launchedProcess;
					_starting = false;
					Monitor.PulseAll(_lifecycleLock);
				}

				_ = MonitorProcessAsync(launchedProcess, ShowItem.Launch_WaitForExit);
				if (!ShowItem.Launch_WaitForExit)
				{
					CompleteOnce(launchedProcess);
				}
			}
			catch (Exception e)
			{
				launchedProcess.Dispose();
				lock (_lifecycleLock)
				{
					process = null;
					_starting = false;
					Monitor.PulseAll(_lifecycleLock);
				}
				Logging.Error(e, "An error occurred during launch event.");
				ResultString = e.Message;
				CompleteOnce(null);
			}
		}

		private async Task MonitorProcessAsync(Process launchedProcess, bool waitForExit)
		{
			try
			{
				Task<string> stdoutTask = launchedProcess.StandardOutput.ReadToEndAsync();
				Task<string> stderrTask = launchedProcess.StandardError.ReadToEndAsync();
				await launchedProcess.WaitForExitAsync().ConfigureAwait(false);
				string stdout = await stdoutTask.ConfigureAwait(false);
				string stderr = await stderrTask.ConfigureAwait(false);
				lock (_lifecycleLock)
				{
					if (ReferenceEquals(process, launchedProcess))
					{
						ResultString = string.IsNullOrEmpty(stdout) ? stderr : stdout;
						process = null;
					}
				}
				if (waitForExit)
				{
					CompleteOnce(launchedProcess);
				}
			}
			catch (Exception e)
			{
				Logging.Error(e, "An error occurred while monitoring launch process.");
				if (waitForExit)
				{
					CompleteOnce(launchedProcess);
				}
			}
			finally
			{
				lock (_lifecycleLock)
				{
					if (ReferenceEquals(process, launchedProcess))
					{
						process = null;
					}
				}
				launchedProcess.Dispose();
			}
		}

		private void CompleteOnce(Process expectedProcess)
		{
			lock (_lifecycleLock)
			{
				if (_completed || (expectedProcess != null && process != null && !ReferenceEquals(process, expectedProcess)))
				{
					return;
				}
				_completed = true;
			}
			base.Complete();
		}

		/// <summary>
		/// Stops the active launch process, if one started successfully.
		/// </summary>
		public override void Stop()
		{
			Process activeProcess;
			lock (_lifecycleLock)
			{
				while (_starting)
				{
					Monitor.Wait(_lifecycleLock);
				}
				activeProcess = process;
			}

			if (activeProcess == null)
			{
				return;
			}

			try
			{
				if (!activeProcess.HasExited)
				{
					activeProcess.Kill();
					CompleteOnce(activeProcess);
				}
			}
			catch (InvalidOperationException)
			{
				CompleteOnce(activeProcess);
			}
			catch (Exception e)
			{
				Logging.Error(e, "An error occurred while stopping launch process.");
			}
		}
	}
}
