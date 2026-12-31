using System.Drawing;
using System.Windows.Media;
using Catel.MVVM;
using Catel.Services;
using WPFCommon.Extensions;

namespace Common.WPFCommon.Dialogs
{
	/// <summary>
	/// Holds the content, the offered buttons and the answer of a <see cref="MessageDialogView"/>.
	/// </summary>
	public class MessageDialogViewModel : ViewModelBase
	{
		/// <summary>
		/// Initializes a new instance of the <see cref="MessageDialogViewModel"/> class.
		/// </summary>
		/// <param name="message">The message to show.</param>
		/// <param name="title">The window title.</param>
		/// <param name="button">The buttons to offer.</param>
		/// <param name="image">The icon to show.</param>
		/// <exception cref="ArgumentOutOfRangeException"><paramref name="button"/> is not a single supported value.</exception>
		public MessageDialogViewModel(string message, string title, MessageButton button, MessageImage image)
		{
			Message = message;
			Title = title;
			Image = image;
			Result = GetDismissResult(button);
			ShowOk = button is MessageButton.OK or MessageButton.OKCancel;
			ShowYesNo = button is MessageButton.YesNo or MessageButton.YesNoCancel;
			ShowCancel = button is MessageButton.OKCancel or MessageButton.YesNoCancel;
			IsNoDismiss = button == MessageButton.YesNo;
			AnswerCommand = new TaskCommand<MessageResult>(AnswerAsync);
		}

		/// <summary>
		/// Gets the message to show.
		/// </summary>
		public string Message { get; }

		/// <summary>
		/// Gets the kind of icon to show.
		/// </summary>
		public MessageImage Image { get; }

		/// <summary>
		/// Gets the icon picture, or <c>null</c> when no icon was requested.
		/// </summary>
		public ImageSource ImageSource => GetIcon(Image)?.ToImageSource();

		/// <summary>
		/// Gets a value indicating whether the OK button is offered.
		/// </summary>
		public bool ShowOk { get; }

		/// <summary>
		/// Gets a value indicating whether the Yes and No buttons are offered.
		/// </summary>
		public bool ShowYesNo { get; }

		/// <summary>
		/// Gets a value indicating whether the Cancel button is offered.
		/// </summary>
		public bool ShowCancel { get; }

		/// <summary>
		/// Gets a value indicating whether the Escape key answers No.
		/// </summary>
		public bool IsNoDismiss { get; }

		/// <summary>
		/// Gets the answer. Until the user chooses, this is the answer that closing the window gives.
		/// </summary>
		public MessageResult Result { get; private set; }

		/// <summary>
		/// Gets the command that records an answer and closes the window.
		/// </summary>
		public TaskCommand<MessageResult> AnswerCommand { get; }

		private async Task AnswerAsync(MessageResult result)
		{
			Result = result;
			await CloseViewModelAsync(true);
		}

		private static MessageResult GetDismissResult(MessageButton button)
		{
			return button switch
			{
				MessageButton.OK => MessageResult.OK,
				MessageButton.OKCancel or MessageButton.YesNoCancel => MessageResult.Cancel,
				MessageButton.YesNo => MessageResult.No,
				_ => throw new ArgumentOutOfRangeException(nameof(button), button, null)
			};
		}

		private static Icon GetIcon(MessageImage image)
		{
			return image switch
			{
				MessageImage.Information => SystemIcons.Information,
				MessageImage.Question => SystemIcons.Question,
				MessageImage.Exclamation or MessageImage.Warning => SystemIcons.Warning,
				MessageImage.Error or MessageImage.Stop => SystemIcons.Error,
				_ => null
			};
		}
	}
}
