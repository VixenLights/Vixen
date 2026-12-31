namespace Common.WPFCommon.Dialogs
{
	/// <summary>
	/// Shared WPF message dialog. Its colors come from the theme loaded by the application.
	/// </summary>
	public partial class MessageDialogView
	{
		/// <summary>
		/// Initializes a new instance of the <see cref="MessageDialogView"/> class.
		/// </summary>
		/// <param name="viewModel">The content and answer of the dialog.</param>
		public MessageDialogView(MessageDialogViewModel viewModel)
		{
			InitializeComponent();
			DataContext = viewModel;
		}
	}
}
