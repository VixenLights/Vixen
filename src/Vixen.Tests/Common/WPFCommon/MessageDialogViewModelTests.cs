using Catel.Services;
using Common.WPFCommon.Dialogs;
using Xunit;

namespace Vixen.Tests.Common.WPFCommon;

public sealed class MessageDialogViewModelTests
{
	[Theory]
	[InlineData(MessageButton.OK, true, false, false)]
	[InlineData(MessageButton.OKCancel, true, false, true)]
	[InlineData(MessageButton.YesNo, false, true, false)]
	[InlineData(MessageButton.YesNoCancel, false, true, true)]
	public void Constructor_OffersOnlyRequestedButtons(MessageButton button, bool ok, bool yesNo, bool cancel)
	{
		var viewModel = Create(button);

		Assert.Equal(ok, viewModel.ShowOk);
		Assert.Equal(yesNo, viewModel.ShowYesNo);
		Assert.Equal(cancel, viewModel.ShowCancel);
	}

	[Theory]
	[InlineData(MessageButton.OK, MessageResult.OK)]
	[InlineData(MessageButton.OKCancel, MessageResult.Cancel)]
	[InlineData(MessageButton.YesNo, MessageResult.No)]
	[InlineData(MessageButton.YesNoCancel, MessageResult.Cancel)]
	public void Result_WhenDismissedWithoutChoosing_IsTheSafeAnswer(MessageButton button, MessageResult expected)
	{
		Assert.Equal(expected, Create(button).Result);
	}

	[Theory]
	[InlineData(MessageButton.OK, false)]
	[InlineData(MessageButton.OKCancel, false)]
	[InlineData(MessageButton.YesNo, true)]
	[InlineData(MessageButton.YesNoCancel, false)]
	public void IsNoDismiss_IsTrueOnlyWhenThereIsNoCancelButton(MessageButton button, bool expected)
	{
		Assert.Equal(expected, Create(button).IsNoDismiss);
	}

	[Theory]
	[InlineData(MessageButton.OKCancel, MessageResult.OK)]
	[InlineData(MessageButton.YesNo, MessageResult.Yes)]
	[InlineData(MessageButton.YesNoCancel, MessageResult.No)]
	public void AnswerCommand_RecordsTheChosenAnswer(MessageButton button, MessageResult answer)
	{
		var viewModel = Create(button);

		viewModel.AnswerCommand.Execute(answer);

		Assert.Equal(answer, viewModel.Result);
	}

	[Fact]
	public void Constructor_WhenButtonIsUndefined_Throws()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => Create(0));
	}

	private static MessageDialogViewModel Create(MessageButton button)
	{
		return new MessageDialogViewModel("Message", "Title", button, MessageImage.None);
	}
}
