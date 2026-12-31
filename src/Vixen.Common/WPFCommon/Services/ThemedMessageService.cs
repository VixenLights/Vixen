using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Catel.Services;
using Common.WPFCommon.Dialogs;
using WinForm = System.Windows.Forms.Form;
using WpfApplication = System.Windows.Application;

namespace Common.WPFCommon.Services
{
	/// <summary>
	/// Shows Catel messages in the shared <see cref="MessageDialogView"/>.
	/// </summary>
	public class ThemedMessageService : MessageService
	{
		private const string DefaultCaption = "Vixen";

		private readonly IDispatcherService _dispatcherService;

		/// <summary>
		/// Initializes a new instance of the <see cref="ThemedMessageService"/> class.
		/// </summary>
		/// <param name="dispatcherService">The service used to show the message on the UI thread.</param>
		/// <param name="languageService">The service that supplies localized text.</param>
		public ThemedMessageService(IDispatcherService dispatcherService, ILanguageService languageService)
			: base(dispatcherService, languageService)
		{
			_dispatcherService = dispatcherService;
		}

		/// <summary>
		/// Shows a message and returns the user's answer.
		/// </summary>
		/// <param name="message">The message to show.</param>
		/// <param name="caption">The window title. The application name is used when this is empty.</param>
		/// <param name="button">The buttons to offer.</param>
		/// <param name="icon">The icon to show.</param>
		/// <returns>
		/// The user's answer. Closing a Yes/No message without choosing returns <see cref="MessageResult.No"/>.
		/// </returns>
		/// <exception cref="ArgumentException"><paramref name="message"/> is null or whitespace.</exception>
		public override Task<MessageResult> ShowAsync(string message, string caption = "",
			MessageButton button = MessageButton.OK, MessageImage icon = MessageImage.None)
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(message);

			var completion = new TaskCompletionSource<MessageResult>();
			_dispatcherService.BeginInvoke(() =>
			{
				try
				{
					completion.SetResult(ShowDialog(message, caption, button, icon));
				}
				catch (Exception ex)
				{
					completion.SetException(ex);
				}
			});

			return completion.Task;
		}

		/// <summary>
		/// Shows the dialog and waits for the answer. Must be called on the UI thread.
		/// </summary>
		internal static MessageResult ShowDialog(string message, string caption, MessageButton button, MessageImage icon)
		{
			var viewModel = new MessageDialogViewModel(message,
				string.IsNullOrEmpty(caption) ? DefaultCaption : caption, button, icon);
			var dialog = new MessageDialogView(viewModel);
			SetOwner(dialog);

			// A busy indicator may be showing the wait cursor, which would also cover the message.
			var previousCursor = Mouse.OverrideCursor;
			Mouse.OverrideCursor = null;
			try
			{
				dialog.ShowDialog();
				return viewModel.Result;
			}
			finally
			{
				Mouse.OverrideCursor = previousCursor;
			}
		}

		private static void SetOwner(Window dialog)
		{
			var window = WpfApplication.Current?.Windows.OfType<Window>()
				.FirstOrDefault(x => x.IsActive && !ReferenceEquals(x, dialog));
			if (window != null)
			{
				dialog.Owner = window;
			}
			else if (WinForm.ActiveForm is { } form)
			{
				new WindowInteropHelper(dialog).Owner = form.Handle;
			}
			else
			{
				dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
			}
		}
	}
}
