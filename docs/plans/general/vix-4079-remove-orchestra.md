# Remove the Orchestra and Windows API Code Pack dependencies (VIX-4079)

This ExecPlan is a living document. The sections `Progress`, `Surprises & Discoveries`, `Decision Log`, and `Outcomes & Retrospective` must be kept up to date as work proceeds. It is maintained in accordance with `.agents/PLANS.md` at the repository root, and was authored with the project skill `.agents/skills/analyze-and-plan-issue/SKILL.md`.

## Purpose / Big Picture

Vixen ships two Microsoft libraries, Windows API Code Pack Core and Shell, whose redistribution terms are a problem for Vixen's licensing review. Vixen never uses them. They arrive only because Vixen references a library named Orchestra, and Vixen makes just one call into Orchestra.

After this change, Orchestra and both Code Pack libraries are gone from the build and the installer. Users keep the same dark-themed application and the same Fixture Wizard. The one intended visible change is that a few confirmation and error prompts use a new shared Vixen dialog in place of Orchestra's. That dialog is built so other WPF screens can adopt it later. To see it working, install the new build, complete and cancel the Fixture Wizard, and confirm that the installed files contain no `Orchestra*` or `*WindowsAPICodePack*` file.

## Progress

- [x] (2026-12-30) Read VIX-4079, traced every Orchestra use, read the Orchestra 7.3.0, Orc.Theming 5.4.0, Orc.Wizard 5.2.0 and Catel 6.2.0 sources, and measured the effect of removal in a throwaway program outside the repository.
- [x] (2026-12-30) Revised the plan: the prompts use a shared WPF dialog instead of the existing WinForms form. Built and tested that dialog outside the repository.
- [x] (2026-12-30) Milestone 1: Sync the JIRA description. Description set and read back; status (Accepted) and Fix Version (empty) unchanged.
- [x] (2026-12-30) Milestone 2: Add the unit tests for the shared message dialog. Test build fails only with CS0234 and CS0246 for `Common.WPFCommon.Dialogs` and `MessageDialogViewModel`, as expected.
- [ ] Milestone 3: Add the shared message dialog and register its service. Automated checks done: Release solution and test project build with no errors; 1383 tests pass (0 failed), including the new dialog tests. Manual check in the running app (Intelligent Fixture wizard, Cancel prompt) is still to do.
- [x] (2026-12-30) Milestone 4: Capture the baseline, then remove Orchestra. Release rebuild succeeds; 26 files removed (Orchestra.Core, the two Code Pack DLLs, Orc.Controls, Orc.FileSystem, Orc.SystemInfo, with translations), nothing else changed; leftover searches empty; 1 fewer build warning and no new ones. Fixture Wizard screenshots for the baseline were not taken; Milestone 5 covers the manual checks.
- [x] (2026-12-30) Milestone 5: Validate the build, the installer and the running application. Check 1's log review and check 2's Finish were not confirmed; see Outcomes & Retrospective.
- [x] (2026-12-30) Milestone 6: Final JIRA update. VIX-4079 description corrected to add the System.Drawing.Common and System.IO.Ports pins; result comment posted, with startup and wizard Finish marked as not confirmed. VIX-4071 title and description updated to remove Orchestra, with a note that VIX-4079 removed it. Status and Fix Version unchanged on both.

## Surprises & Discoveries

- Observation: the release build from commit `f9645f284` crashes when Display Setup opens. The log reports `System.IO.FileLoadException`: `System.Drawing.Common, Version=11.0.0.0` in `C:\Dev\Vixen-wt1\Release\Output` does not match the assembly reference. The crash happens in `ApplicationServices.GetAllElementTemplates()`, which calls `GetTypes()` on every loaded assembly.
  Evidence: the file in `Release\Output` is byte-identical to the one in the installed Development build (same SHA-256). Seventy-five assemblies in the output reference `System.Drawing.Common`. The version pin `System.Drawing.Common` 11.0.1 in `Directory.Packages.props` was added by commit `307ef9c7a` (VIX-4067), before this branch started, and this branch does not change it. So the cause is probably a runtime load-order conflict with the .NET 10 shared framework, not a file change.
  Open question: whether the crash also happens on the installed Development build (commit `451d626df`) or only on builds from this branch. Milestone 5's Display Setup checks cannot pass until this is settled.

- Observation: the first Release `Rebuild` after the removal failed with `CS2001` errors for generated `.g.cs` files in `FixturePropertyEditor`. The same command succeeded on the next run with no source change.
  Evidence: the failing log is in the scratchpad as `m4_after_build.log`, and the passing run as `m4_after_build2.log`. It looks like a race in the parallel WPF temp-project build, not a problem from the removal.

- Observation: `ApplyTheme()` has no visible effect at startup. It looks for a theme file inside the assembly that defines the WPF `Application` object. Vixen uses the stock WPF class, so the file is not found and the method returns without adding anything.
  Evidence: a test program that loads the same two resource dictionaries as Vixen resolved 303 resources both with and without Orchestra, and a text comparison of the two lists was identical.

- Observation: Orchestra's styles do load later, the first time the Fixture Wizard sets its dark colors, because `ApplyTheme()` left an Orchestra listener attached to the color change event. They are then added after Vixen's theme, so they override some Vixen styles across the whole application until it is closed.
  Evidence: after the wizard's color setup, eight shared resources resolve differently with Orchestra: `DataWindow`, `ContextMenu`, `DataGrid`, `GridViewColumnHeader`, `ScrollBar`, `TreeViewItem`, `GridViewColumnHeaderGripper` and `MenuItemSeparatorStyle`. Without Orchestra, the Vixen style wins for each.

- Observation: a sample Orc wizard rendered with and without Orchestra is almost the same. Title, description, page markers, accent color, buttons and text are equally readable. Without Orchestra, the scroll bar and tree arrow use Vixen's style, and the window content shifts by about six pixels.

- Observation: the comment beside `ApplyTheme()` says it makes the validation message bar readable. The bar did not appear in the sample wizard, so this was not confirmed by picture. The bar's style and all its colors resolved to the same values in both cases. Milestone 5 checks it in Vixen itself.

- Observation: loading Orchestra also replaces shared services for the whole application: message boxes (`IMessageService`), the busy indicator (`IBusyIndicatorService`) and folder selection (`ISelectDirectoryService`). The folder service is what needs the Code Pack, and Vixen does not use it. Catel's own busy indicator does the same thing as Orchestra's (it shows the wait cursor). Catel's own message box is the plain Windows one, which ignores the dark theme.

- Observation: closing an Orchestra Yes/No prompt with the window's X returns `None`. The wizard's cancel prompt continues with the cancel for any answer except `No`, so closing the prompt discards the user's work.

- Observation: Orchestra also installs translation files named `Orchestra.Core.resources.dll` in language subfolders, so checks and cleanup must include subfolders.
  Evidence: an existing test installer lists `Orchestra.Core.dll`, five `Orchestra.Core.resources.dll` files, `Microsoft.WindowsAPICodePack.dll` and `Microsoft.WindowsAPICodePack.Shell.dll`.

- Observation: Vixen's message prompts are spread over several mechanisms. `new MessageBoxForm(...)` appears 263 times in 81 files, WPF view models use `IMessageBoxService` (which wraps the same WinForms form), and a few places call the plain Windows `MessageBox`.

- Observation: a WPF dialog that looks up its colors by name follows the application's theme. In the test program, changing the application's `BackColorBrush` recolored the dialog without any change to it. The button style in `Theme.xaml` still has fixed colors of its own.

## Decision Log

- Decision: Delete the `ApplyTheme()` call without replacing it.
  Rationale: It changes nothing at startup, and its later effect overrides Vixen's own styles. Copying it with Orc.Theming's `StyleHelper.CreateStyleForwardersForDefaultStyles` would be wrong: in the test program that added 30 application-wide styles that Vixen does not have today.
  Date/Author: 2026-12-30, Claude.

- Decision: Keep Orc.Wizard 5.2.0 and its dependencies Orc.Theming, Orc.Automation and ControlzEx.
  Rationale: None of them depends on Orchestra or the Code Pack, and all declare the MIT license. Replacing the wizard framework would be a much larger change with no licensing benefit.
  Date/Author: 2026-12-30, Claude.

- Decision: Add a small Vixen message service so that Orchestra's prompts do not become plain Windows message boxes.
  Rationale: The wizard's cancel prompt, the State delete prompts and the xModel import errors would otherwise lose the dark theme.
  Date/Author: 2026-12-30, Claude.

- Decision: Show those prompts in a new shared WPF dialog in the WPFCommon project. This replaces the first version of this plan, which wrapped the WinForms `MessageBoxForm`.
  Rationale: The user wants something other WPF areas can reuse, and a path toward one central WPF dialog and one central WinForms dialog. A WPF dialog behind Catel's `IMessageService`, which view models can already receive, gives WPF code one entry point and adds no new use of the form that is due for cleanup.
  Date/Author: 2026-12-30, requested by the user (Jeff Uchitjil), design by Claude.

- Decision: Do not migrate existing prompts in this issue.
  Rationale: The user asked for a path, not a full cleanup. See "Path for later migration" under Interfaces and Dependencies.
  Date/Author: 2026-12-30, user (Jeff Uchitjil).

- Decision: Closing a Yes/No prompt without choosing returns `No`.
  Rationale: `No` is the safe answer for every current caller, and it stops the wizard from discarding work by accident.
  Date/Author: 2026-12-30, Claude.

- Decision: Support only the existing dark theme, and do nothing that blocks other themes later.
  Rationale: The user confirmed that Vixen has only a dark theme now and may offer others later. The new dialog therefore looks up its colors and button style by name with `DynamicResource`, and does not load its own copy of the theme as some older dialogs do. No theme switching is added. Checking both Windows app modes only confirms that Vixen stays dark in each.
  Date/Author: 2026-12-30, user (Jeff Uchitjil) and Claude.

- Decision: Do not replace Orchestra's extra exception logging.
  Rationale: Orchestra logs the last few exceptions before a crash. Vixen already has its own unhandled exception handler in `src/Vixen.Application/Program.cs`.
  Date/Author: 2026-12-30, Claude.

- Decision: Use the installed Development build (`C:\Program Files\Vixen Lights\Vixen Development`, commit `451d626df`) as the visual baseline, not a build of commit `2f8ecb600`.
  Rationale: Commits `451d626df` and `1564bb857` (the branch's starting point) differ only in `AGENTS.md` and `.agents/plans.md`, so the installed build has the same code as the branch at start. Commit `2f8ecb600` already uses the new dialog for the prompts, so it would not show the Orchestra prompts that the baseline has to capture.
  Date/Author: 2026-12-30, Claude, after confirming with the user.

- Decision: Pin `System.Drawing.Common` to 10.0.10 in `Directory.Packages.props`, instead of 11.0.1.
  Rationale: The release build crashed in Display Setup with a `FileLoadException` for `System.Drawing.Common` 11.0.0.0. Orchestra.Core, Orc.Controls and Orc.Theming were compiled against 10.0.0.0, and FastPixel against 11.0.0.0. Removing Orchestra changed which copy the runtime loaded, and the 11.0.1 copy then failed to load. Removing the package reference from FastPixel does not compile, because the Windows targeting pack does not supply `System.Drawing`. A 10.0.x pin matches the .NET 10 runtime, and the release build with the pin ran Display Setup without the crash.
  Date/Author: 2026-12-30, Claude, after the user confirmed the 11.0.1 bump in VIX-4067 had no specific reason.

## Outcomes & Retrospective

Milestones 1 to 5 are complete. Milestone 6 (the final JIRA update) is not started.

What was delivered: Orchestra.Core, Microsoft.WindowsAPICodePack.Core and Shell, and the Orc.Controls, Orc.FileSystem and Orc.SystemInfo libraries are gone from the build and the installer. The Fixture Wizard still uses Orc.Wizard and Orc.Theming. Its cancel prompt, the State delete prompts and the xModel import errors now use a shared dark WPF dialog, `MessageDialogView`, behind Catel's `IMessageService`. Closing a Yes/No prompt without choosing returns No.

Evidence:

- Unit tests: 1383 passed, 0 failed, in the Release build, after the final pin change.
- Installer (Deploy build): 647 files, none matching the removed libraries. The earlier build had 673 files, a drop of 26, which matches the removed DLLs.
- Manual checks by the user, on the Deploy build: check 3 (cancel, answer Yes, no elements added), check 5 (prompts centered over their windows), checks 6 and 7 (editors readable after the wizard, wait cursor clears after marks import and export).
- Screenshots compared with the baseline: the prompts and wizard pages match, apart from the layout and size items below. The user accepted the caption "Vixen" (the baseline's "Vixen.Application" was a bug), the xModel error icon, the red validation border, and the rotating page 2 preview.

Not checked by the user: check 1 (startup log with no assembly load errors), and whether check 2's Finish creates the expected fixture. The screenshots show the wizard pages and the Summary page, but nothing confirms that Finish adds the element.

What went wrong and was fixed:

- Removing Orchestra changed which `System.Drawing.Common` copy loaded. Display Setup crashed on the release build. The cause was the 11.0.1 pin, which came from a general update in VIX-4067. It is now 10.0.10, the copy the .NET 10 runtime provides. `System.IO.Ports` was also pinned to 10.0.16 to match the runtime. Removing the reference does not compile, because `FastPixel` needs the `System.Drawing` types.
- The dialog was initially smaller than the originals. Its minimum width is now 400, its minimum height 160, and the button row margin was adjusted to match.

Lessons:

- Two parallel `Rebuild` runs failed with missing generated files, once with `CS2001` and once with `BG1002`. Both passed on an immediate retry. Future runs should retry once before investigating.
- Orchestra's loading had been hiding the runtime conflict. Future changes to package references should be tested on the Display Setup path, which reflects over every assembly's types.

Open items: the prompts are not yet centered over the Fixture Wizard itself, which predates this change. Milestone 6 still needs the final JIRA update, which will also suggest updating VIX-4071's description.

## Context and Orientation

- **Detected IDE environment:** JetBrains Rider Air with the Rider MCP tools, plus the Gortex code graph. Edit the workspace files directly.
- **Core strategy:** Remove the dependency, and supply the one service whose loss users would notice with a small shared WPF dialog that follows the `catel-mvvm` skill.
- **Testing strategy:** TDD (Test-First) for the dialog's view model, which decides the buttons and answers and needs no window. No test may create or show a window, or create or mock a WinForms control. Theme, wizard and dialog display are checked by hand in Milestone 5.

Vixen is a .NET 10 Windows desktop application with a WinForms main window that also hosts WPF screens. Commands in this plan are PowerShell and run from the repository root. Python is not installed. Work happens on branch `VIX-4079`. Run `git status` before editing and leave unrelated changes alone.

These terms are used below. *Catel* is the library Vixen's WPF screens are built on; it includes a *service locator*, a registry that returns the implementation registered for an interface. *Orc.Wizard* provides the wizard window used by the Fixture Wizard, and *Orc.Theming* provides its colors. *Orchestra* is an application shell library from the same authors. A *transitive* dependency is a package that arrives because another package needs it. Package versions are declared once, in `Directory.Packages.props`.

These files matter:

- `Directory.Packages.props` declares `Orchestra.Core` 7.3.0.
- `src/Vixen.Application/Vixen.Application.csproj` and `src/Vixen.Modules/Editor/FixtureWizard/FixtureWizard.csproj` reference `Orchestra.Core`. They are the only two projects that do.
- `src/Vixen.Application/VixenApplication.cs` has `using Orchestra;`, the `ApplyTheme()` call in the constructor, and `RegisterIOC()`, where application services are registered.
- `src/Vixen.Application/Setup/ElementTemplates/IntelligentFixtureTemplate.cs` opens the Fixture Wizard and sets its dark colors. It uses Orc.Theming and Orc.Wizard, not Orchestra, and needs no change.
- `src/Vixen.Common/WPFCommon/` is the shared WPF project. The dialog goes in a new `Dialogs` folder and the service in `Services`. The project already references Catel, and already lets `Vixen.Tests` see its internal types.
- `src/Vixen.Common/WPFCommon/Theme/` holds the dark theme. `VixenApplication` loads it for the whole application, so the dialog can use `BackColorBrush`, `ForeColorBrush` and `VixenButtonStyle` by name.

The prompts affected by the new service are the wizard's cancel prompt (from Orc.Wizard), the delete prompts in `src/Vixen.Modules/Property/State/Setup/Services/StateDefinitionDialogService.cs`, and the import errors in `src/Vixen.Modules/App/CustomPropEditor/Import/XLights/XModelImport.cs`. None of these files needs a change.

The installer (`src/Vixen.Installer/VixenReleasePackage.wxs`) packages every file in the build output folder. A leftover DLL from an earlier build would therefore be shipped, which is why Milestone 4 deletes stale files.

Load the project skills `dotnet-best-practices`, `catel-mvvm` and `csharp-docs` for Milestone 3, and `commit-msg` at the end of each milestone that changes repository files.

## Plan of Work

### Milestone 1: JIRA issue specification sync

Target Model Tier: Low-Reasoning / Fast

This milestone brings the VIX-4079 description in line with this plan. The issue is already well structured, so the changes are small: that Vixen has only a dark theme, the shared message dialog, and a test plan. No repository files change, so skip `git status` and `commit-msg`. Do not change the status or Fix Version.

Call `mcp__atlassian__editJiraIssue` with `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4079` and markdown content. Set only the description, using this text without the four-space indentation:

    ## Summary

    Vixen currently ships Windows API Code Pack Core and Shell through Orchestra. The code pack and shell have strict redistribution rules. Remove the need for Orchestra and its implied Code Pack dependencies to address their distribution terms while preserving the Fixture Wizard and Vixen's dark theme.

    ## Scope

    * Preserve startup and the dark appearance of WPF screens, whether Windows is set to light or dark app mode, including readable wizard message headers and page markers.
    * Preserve Fixture Wizard navigation, fixture creation, and cancellation.
    * Show confirmation and error prompts that came from Orchestra in a shared Vixen dialog that other WPF screens can adopt later. Closing a Yes/No prompt without choosing counts as No.
    * Out of scope: adding other themes, and moving Vixen's other message boxes to the new dialog. The new dialog must not prevent either.
    * Verify that a clean release build and installer no longer depend on or ship Orchestra or either Windows API Code Pack DLL. No new third-party dependency is added.

    ## Acceptance Criteria

    * Given a clean installation, when Vixen starts with Windows in light or dark app mode, then it opens normally and the wizard's message headers and page markers remain readable.
    * Given the Fixture Wizard is opened, when a user navigates through its pages and finishes or cancels, then finishing creates the expected fixture and cancelling leaves the setup unchanged.
    * Given the wizard's cancel prompt is showing, when the user closes it without choosing, then the wizard stays open.
    * Given a State item delete prompt or an xModel import error, when it is shown, then it uses the shared dark dialog.
    * Given a clean release build and installer, when the resolved dependency list and installed files are inspected, then Orchestra.Core and Windows API Code Pack Core and Shell are absent.

    ## Test Plan

    * Automated: unit tests for the buttons and answers of the shared dialog, and the full existing test suite.
    * Build: compare the shipped libraries before and after the change, and list the files inside the installer.
    * Manual: start Vixen in both Windows app modes; complete and cancel the Fixture Wizard; trigger a wizard validation message; delete a State item; import an unsupported xModel; open other WPF editors after using the wizard.

    Related work: [VIX-4071](https://vixenlights.atlassian.net/browse/VIX-4071) tracks the Catel and Orc upgrade and currently includes upgrading Orchestra.

Validation and acceptance: read the issue back with `mcp__atlassian__getJiraIssue` and confirm that the four sections match, the link to VIX-4059 is still present, and the status and Fix Version are unchanged.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 2: Unit tests for the shared message dialog

Target Model Tier: Low-Reasoning / Fast

This milestone writes the tests first. They describe which buttons the dialog offers and which answer it returns. Do not modify production files in this milestone.

Create `src/Vixen.Tests/Common/WPFCommon/MessageDialogViewModelTests.cs` with this content. Use tabs for indentation in the file. The project uses xUnit v3 with plain `Assert` calls, and no mocks or windows are needed.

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
    		Assert.Throws<ArgumentOutOfRangeException>(() => Create((MessageButton)0));
    	}

    	private static MessageDialogViewModel Create(MessageButton button)
    	{
    		return new MessageDialogViewModel("Message", "Title", button, MessageImage.None);
    	}
    }

Validation and acceptance: build the test project (command 1). The build is expected to fail because the `Common.WPFCommon.Dialogs` namespace and the `MessageDialogViewModel` type do not exist yet (errors `CS0234` and `CS0246`). Any other error is a mistake in the test file; fix it. Run Rider's `get_file_problems` on the new file; the only allowed problems are the missing namespace and type. Then produce a commit message with the `commit-msg` skill. This commit does not compile by itself, so the user may prefer to commit it together with Milestone 3.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 3: Shared message dialog and service

Target Model Tier: Mid-Reasoning

This milestone adds a reusable WPF message dialog, puts it behind Catel's `IMessageService`, and registers it. Afterwards the prompts listed in Context and Orientation use the new dialog, while Orchestra is still installed. Do not change the tests, and do not move any other prompt to the new dialog.

First, create `src/Vixen.Common/WPFCommon/Dialogs/MessageDialogViewModel.cs`. The answer starts as the one that closing the window should give, so the window's X needs no special handling:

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
    		public ImageSource? ImageSource => GetIcon(Image)?.ToImageSource();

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

    		private static Icon? GetIcon(MessageImage image)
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

Second, create `src/Vixen.Common/WPFCommon/Dialogs/MessageDialogView.xaml`. Keep the `DynamicResource` lookups and do not merge `Theme.xaml` into the window; that is what lets the dialog follow a future theme:

    <catel:Window x:Class="Common.WPFCommon.Dialogs.MessageDialogView"
    		xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    		xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    		xmlns:catel="http://schemas.catelproject.com"
    		xmlns:services="clr-namespace:Catel.Services;assembly=Catel.MVVM"
    		Title="{Binding Title}"
    		WindowStartupLocation="CenterOwner"
    		SizeToContent="WidthAndHeight"
    		MinWidth="320"
    		MaxWidth="640"
    		ResizeMode="NoResize"
    		ShowInTaskbar="False"
    		Background="{DynamicResource BackColorBrush}">

    	<Window.Resources>
    		<BooleanToVisibilityConverter x:Key="BoolToVisibility"/>
    	</Window.Resources>

    	<DockPanel Background="{DynamicResource BackColorBrush}">
    		<StackPanel DockPanel.Dock="Bottom" Orientation="Horizontal" HorizontalAlignment="Right">
    			<Button Content="OK" IsDefault="{Binding ShowOk}"
    					Command="{Binding AnswerCommand}" CommandParameter="{x:Static services:MessageResult.OK}"
    					Visibility="{Binding ShowOk, Converter={StaticResource BoolToVisibility}}"
    					Style="{DynamicResource VixenButtonStyle}"/>
    			<Button Content="Yes" IsDefault="{Binding ShowYesNo}"
    					Command="{Binding AnswerCommand}" CommandParameter="{x:Static services:MessageResult.Yes}"
    					Visibility="{Binding ShowYesNo, Converter={StaticResource BoolToVisibility}}"
    					Style="{DynamicResource VixenButtonStyle}"/>
    			<Button Content="No" IsCancel="{Binding IsNoDismiss}"
    					Command="{Binding AnswerCommand}" CommandParameter="{x:Static services:MessageResult.No}"
    					Visibility="{Binding ShowYesNo, Converter={StaticResource BoolToVisibility}}"
    					Style="{DynamicResource VixenButtonStyle}"/>
    			<Button Content="Cancel" IsCancel="{Binding ShowCancel}"
    					Command="{Binding AnswerCommand}" CommandParameter="{x:Static services:MessageResult.Cancel}"
    					Visibility="{Binding ShowCancel, Converter={StaticResource BoolToVisibility}}"
    					Style="{DynamicResource VixenButtonStyle}"/>
    		</StackPanel>

    		<Image DockPanel.Dock="Left" Source="{Binding ImageSource}" Stretch="None"
    			   Margin="16,16,0,8" VerticalAlignment="Top"/>

    		<ScrollViewer MaxHeight="400" Margin="16,16,16,8" VerticalScrollBarVisibility="Auto">
    			<TextBlock Text="{Binding Message}" TextWrapping="Wrap" VerticalAlignment="Center"
    					   Foreground="{DynamicResource ForeColorBrush}"/>
    		</ScrollViewer>
    	</DockPanel>
    </catel:Window>

Third, create `src/Vixen.Common/WPFCommon/Dialogs/MessageDialogView.xaml.cs`:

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

Fourth, create `src/Vixen.Common/WPFCommon/Services/ThemedMessageService.cs`. Catel's base class sends its error, warning and information methods through `ShowAsync`, so one override covers them all. The dialog can be owned by a WPF window or a WinForms form, because Vixen mixes both:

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

Fifth, in `src/Vixen.Application/VixenApplication.cs`, add one line at the end of `RegisterIOC()`:

    serviceLocator.RegisterType<IMessageService, ThemedMessageService>();

Add `using Catel.Services;` at the top of the file. `Common.WPFCommon.Services` is already imported. If the new import makes another type name ambiguous, remove it and write `Catel.Services.IMessageService` in full. `RegisterIOC()` runs after the constructor, so this registration replaces the one Orchestra makes.

Validation and acceptance: build and run the tests (commands 1 and 2). All 16 new test cases and all existing tests pass. Run Rider's `get_file_problems` on the touched files and resolve any problem in the added lines. Start Vixen, open Display Setup, start the Intelligent Fixture wizard and press Cancel. The prompt appears in the new dark dialog, centered over the wizard. Pressing No, Escape or the window's X keeps the wizard open, and pressing Yes closes it. Then produce a commit message with the `commit-msg` skill.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 4: Remove Orchestra

Target Model Tier: Mid-Reasoning

This milestone records what ships today, then removes Orchestra. Afterwards nothing in the source refers to it, and the build output has neither Orchestra nor the Code Pack.

First, before any edit, build Release and save the baseline file list (commands 3 and 4). Start that build and take screenshots for comparison in Milestone 5: each Fixture Wizard page, and a wizard page showing a validation message.

Second, in `src/Vixen.Application/VixenApplication.cs`, delete `using Orchestra;` and these lines from the constructor:

    // Applies Orc Theme; This call makes the InfoBarMessageControl header bar readable in a dark theme
    WPFApplication.Current.ApplyTheme();

Keep both resource dictionaries and the order in which they are added.

Third, in `src/Vixen.Application/Vixen.Application.csproj`, replace `<PackageReference Include="Orchestra.Core" />` with `<PackageReference Include="Orc.Wizard" />`. The application uses Orc.Wizard and Orc.Theming directly, and Orc.Wizard brings in Orc.Theming.

Fourth, in `src/Vixen.Modules/Editor/FixtureWizard/FixtureWizard.csproj`, delete `<PackageReference Include="Orchestra.Core" />`.

Fifth, in `Directory.Packages.props`, delete `<PackageVersion Include="Orchestra.Core" Version="7.3.0" />`.

Sixth, delete the stale output files (command 5), rebuild Release, save the new file list, and compare (commands 3, 4 and 6).

Validation and acceptance: the build has no errors and no new warnings. The comparison shows only removals (`<=`), and only of these files, including their translation files in language folders: `Orchestra.Core`, `Microsoft.WindowsAPICodePack`, `Microsoft.WindowsAPICodePack.Shell`, `Orc.Controls`, `Orc.FileSystem` and `Orc.SystemInfo`. The last three came only from Orchestra, and no Vixen code uses them. A removed `System.Diagnostics.PerformanceCounter.dll` is also acceptable, because the .NET Desktop runtime includes it. `Orc.Wizard`, `Orc.Theming`, `Orc.Automation`, `ControlzEx` and all Catel files must be unchanged. The leftover check (command 7) prints nothing. If any other file is missing, record it in Surprises & Discoveries and find out who uses it before continuing.

Run Rider's `get_file_problems` on the edited files. Rider cannot analyze `Directory.Packages.props`; that is expected. Then produce a commit message with the `commit-msg` skill, and list VIX-4059 and VIX-4071 as related issues.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 5: Validate the build, installer and application

Target Model Tier: Mid-Reasoning

This milestone proves the result and changes no source files unless a check fails. Build Debug as well as Release, run the full test suite, build the installer, and list its contents (commands 1, 2, 3, 8 and 9). Then a person completes these checks in a build installed from that installer:

1. Start Vixen with Windows in dark app mode, then again in light app mode. It opens normally, looks the same in both, and the log has no assembly load errors.
2. Complete the Fixture Wizard. Page titles, descriptions, blue page markers and buttons are readable on every page and match the baseline screenshots, apart from small scroll bar and tree arrow differences. The expected fixture appears in the element tree.
3. Cancel the wizard and answer YES. No elements are added.
4. Cause a validation message in the wizard, for example by clearing a required name while editing a profile. The message bar is as readable as in the baseline.
5. Delete a State item, and import an xModel of an unsupported type in the Custom Prop Editor. Both prompts use the new dark dialog, centered over their window.
6. After using the wizard, open the Custom Prop Editor, the Layer Editor and the sequence editor's marks panel. Menus, grids, trees and scroll bars are readable. This matters because Orchestra's styles used to take over at this point.
7. Import or export marks. The wait cursor appears and then clears.

If check 4 fails, do not restore Orchestra. Add a style for Catel's `InfoBarMessageControl` to `src/Vixen.Common/WPFCommon/Theme/Theme.xaml`, based on Orc.Theming's `Orc.Styles.InfoBarMessageControl`, which uses black text on yellow. Record the change in the Decision Log and repeat checks 2, 4 and 6.

Validation and acceptance: every command and check passes. Record the results under Artifacts and Notes, and complete Outcomes & Retrospective. If files changed, run Rider's `get_file_problems` on them and produce a commit message with the `commit-msg` skill.

STOP HERE for manual review and commit execution before proceeding.

### Milestone 6: Final JIRA update

Target Model Tier: Low-Reasoning / Fast

This milestone records the outcome in JIRA and changes no repository files. If the delivered work differs from the description set in Milestone 1, correct the description with `mcp__atlassian__editJiraIssue`. Then call `mcp__atlassian__addOrEditJiraIssueComment` with `cloudId` `vixenlights.atlassian.net`, `issueIdOrKey` `VIX-4079` and the text below, replacing each bracketed value with the real result. Do not post a check that was not run as passed.

    Orchestra and both Windows API Code Pack libraries have been removed from Vixen. No new third-party dependency was added; the remaining Orc and ControlzEx libraries declare the MIT license.

    **Validation**

    * Debug and Release builds: [result]
    * Unit tests: [passed] passed, [failed] failed
    * Installer contents: [number] files, [none / list] matching Orchestra or Windows API Code Pack
    * Startup in Windows light and dark app modes: [result]
    * Fixture Wizard finish, cancel and validation message: [result]
    * State delete prompt and xModel import error: [result]
    * Other WPF editors after using the wizard: [result]

    **Behavior change:** these prompts now use a shared Vixen dialog, and closing a Yes/No prompt without choosing counts as No.

    VIX-4071 no longer needs to include upgrading Orchestra.

Leave the status and Fix Version unchanged; the pull request process handles them. Suggest to the user that VIX-4071's description be updated, but do not edit it without their agreement.

Validation and acceptance: read the issue and its comments back and confirm that the comment is present with no bracketed values left.

STOP HERE for manual review and commit execution before proceeding.

## Concrete Steps

Run all commands in PowerShell from the repository root.

1. Build the tests. They need full MSBuild because some dependencies are C++ projects:

        msbuild Vixen.sln -m -restore -t:Vixen_Tests -p:Configuration=Release -p:Platform=x64 -p:PlatformTarget=x64 -v:m

2. Run the tests and expect no failures:

        dotnet test src/Vixen.Tests/Vixen.Tests.csproj -c Release --no-build --no-restore -p:Platform=x64 -p:SolutionDir="$((Get-Location).Path)\"

3. Rebuild the solution. Use `Debug` in place of `Release` for the Debug build:

        msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Release -p:Platform=x64 -v:m

4. Save the list of shipped libraries. Use `before.txt` for the baseline and `after.txt` for the result:

        $out = (Resolve-Path 'Release\Output').Path
        New-Item -ItemType Directory -Force "$env:TEMP\vix4079" | Out-Null
        Get-ChildItem $out -Recurse -File -Filter *.dll |
            ForEach-Object { '{0}|{1}' -f $_.FullName.Substring($out.Length + 1), $_.VersionInfo.FileVersion } |
            Sort-Object | Set-Content "$env:TEMP\vix4079\before.txt"

5. List the stale files, check that the list contains only the libraries named in Milestone 4, and then delete them:

        $stale = Get-ChildItem Release\Output, Debug\Output -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object Name -Match '^(Orchestra\.Core|Microsoft\.WindowsAPICodePack|Orc\.(Controls|FileSystem|SystemInfo))\b.*\.dll$'
        $stale.FullName
        $stale | Remove-Item

6. Compare the lists. Only `<=` lines for the libraries named in Milestone 4 are expected:

        Compare-Object (Get-Content "$env:TEMP\vix4079\before.txt") (Get-Content "$env:TEMP\vix4079\after.txt")

7. Check for leftovers in the source and the resolved dependencies. Expect no output:

        git grep -n -i -E "Orchestra\.Core|using Orchestra|WindowsAPICodePack" -- "*.cs" "*.xaml" "*.csproj" "*.props"
        Get-ChildItem Release\Output -Filter *.deps.json | Select-String -Pattern 'Orchestra|WindowsAPICodePack'

8. Build the installer:

        msbuild Vixen.sln -m -t:restore -t:Rebuild -p:Configuration=Deploy -p:Platform=x64 -v:m

9. List any unwanted files in the installer. Expect a count of several hundred files and no file names after it:

        $msi = Get-ChildItem Release\Setup, Deploy\Setup -Recurse -Filter *.msi -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime | Select-Object -Last 1
        $msi.FullName
        $installer = New-Object -ComObject WindowsInstaller.Installer
        $db = $installer.OpenDatabase($msi.FullName, 0)
        $view = $db.OpenView('SELECT `FileName` FROM `File`')
        $view.Execute()
        $names = while ($record = $view.Fetch()) { $record.StringData(1).Split('|')[-1] }
        "files: $($names.Count)"
        $names | Where-Object { $_ -match 'Orchestra|WindowsAPICodePack' }

    Check that the printed path and its time belong to the build just made. On an installer built before this change, the command printed `files: 673` followed by eight unwanted names.

## Validation and Acceptance

The change is accepted when all of the following are true:

- Debug, Release and Deploy builds succeed with no new warnings, and all tests pass, including the 16 new cases.
- The resolved dependencies, build output and installer contain no Orchestra or Windows API Code Pack file.
- Vixen starts and looks the same in both Windows app modes.
- The Fixture Wizard is readable, creates the expected fixture when finished, and changes nothing when cancelled.
- The affected prompts use the shared dark dialog, and closing a Yes/No prompt counts as No.

## Idempotence and Recovery

Every build, listing and comparison can be repeated. The file deletion in command 5 only touches build output, which a build recreates. The baseline must come from a build made before Milestone 4's edits. If it is lost, check out the commit before Milestone 4 in a temporary worktree, build Release there, and capture the list from it. Do not use a bare `git stash`, because the stash is shared with other worktrees.

To roll back Milestone 4, restore the four edited files from the previous commit and rebuild. Milestone 3 works with or without Orchestra, so it can stay.

## Artifacts and Notes

The analysis on 2026-12-30 compiled the dialog, view model and service in a throwaway project and ran them with Vixen's current theme. In these results, "x" means the window was closed without choosing:

    yesno-x -> No
    yesno-yes -> Yes
    yesnocancel-no -> No
    okcancel-x -> Cancel

Pictures of the dialog showed readable light text on the dark background, wrapped long text, and only the requested buttons. The unit tests in Milestone 2 were also run there: 16 passed, 0 failed. Neither has been run inside Vixen yet. Ownership by a WPF window or WinForms form, and the Escape key, were not exercised.

Baseline screenshots (taken from the installed Development build, see the Decision Log entry): `C:\Users\jeffu\Documents\Vixen4079\baseline\` holds 12 images: `wizard-page-1.png` to `wizard-page-8.png`, `wizard-validation-message.png`, `cancel-prompt.png`, `state-delete-prompt.png` and `xmodel-import-error.png`. Vixen has no light appearance, so there is no light-mode baseline image. The dark captures above are the reference for both Windows app-mode checks in Milestone 5, which confirm that the dark look does not change.

Baseline DLL list, from the pre-removal build: `%TEMP%\vix4079\before.txt` (270 entries). Post-removal list: `%TEMP%\vix4079\after.txt` (244 entries). The installed Development build lists 266 DLLs; the four missing from it are `ModuleInit.dll`, `Obsolete.dll`, `System.Windows.Controls.WpfPropertyGrid.dll` and `System.Windows.Controls.WpfPropertyGrid.Themes.dll`.

Milestone 5 automated results (2026-12-30, commit `f9645f284`):

- Test project build (Release x64): exit 0, no errors.
- Unit tests (Release x64): 1383 total, 1383 passed, 0 failed, 0 skipped.
- Debug x64 `Rebuild`: exit 0, no errors.
- Deploy x64 `Rebuild`: exit 0, no errors. The installer is written to `Release\Setup\Test\en-US\Vixen-Test-0.0.0-Setup-64bit.msi`, not to `Deploy\Setup` as command 9 assumes. The timestamp matches this build.
- Installer contents: 647 files, none matching `Orchestra` or `WindowsAPICodePack` or `Orc.Controls`, `Orc.FileSystem` or `Orc.SystemInfo`. The earlier count was 673 with eight unwanted names, so the drop of 26 matches the 26 DLLs removed in Milestone 4.

Manual checks in the running app (plan's Milestone 5, items 1 to 7): screenshots compared, others not yet run.

Candidate screenshots (`C:\Users\jeffu\Documents\Vixen4079\candidate\`, 12 images, same names as the baseline) compared with the baseline, by eye:

- Cancel prompt: the new dark dialog appears. The caption is "Vixen" in the candidate, and "Vixen.Application" in the baseline. The buttons are Yes and No, as before.
- State delete prompt: the new dark dialog appears, with the same buttons and question icon as the baseline. The caption is "Vixen" in the candidate, and "Delete State Item" in both.
- xModel import error: the candidate shows a red error icon. The baseline shows none. The caption is "Model import error" in both.
- Wizard validation message: the message bar is readable in both. The candidate also shows a red error border on the Profile Name field, and the baseline does not.
- Wizard pages 1, 2 and 8: the layout matches apart from about six pixels of shift, which the plan expects. On page 2, the 3D preview graphic in the "Pan Details" panel looks different (a cyan cone in the baseline, a grey circle with a cyan arc in the candidate). A single frame cannot show whether this is a rendering difference or an animation frame.

The user reviewed these differences and accepted them:

- Caption "Vixen" is correct. The baseline's "Vixen.Application" came from the assembly name, which the old prompts reflected, and was a bug.
- The xModel error icon is correct.
- The red validation border on Profile Name is expected. It appears in both builds. The by-eye reading above recorded it as missing from the baseline, and the user's view is taken as the reference.
- The page 2 preview rotates, as in the baseline.

Manual results from the user: check 3 passes (cancel and answer Yes adds no elements). Check 5 passes: the prompts are centered over their windows. The Fixture Wizard itself is not centered, which predates this change. Checks 6 and 7 pass.

Open item: the new prompts were smaller than the originals. Measured screenshots: the baseline cancel prompt is 401 x 161 pixels, and the candidate is 311 x 116. The state delete prompt is 399 x 163 in the baseline and 309 x 131 in the candidate. The fix in `MessageDialogView.xaml` sets `MinWidth` from 320 to 400, and adds a 16-pixel bottom margin to the button row. The user then reported that the width was close, but the prompts were still shorter than the originals, and the originals had the buttons further to the bottom right. The window also gets `MinHeight="160"`, which matches the baseline's 161-pixel total height, including the title bar. The user then adjusted the button row margin to `0,0,2,2`. With that, the user reports the prompts are now close to the originals in size and button position. This closes the size item.

Record build summaries, file comparisons, test counts and manual results here as work proceeds.

## Interfaces and Dependencies

At the end of this plan the following exist in `src/Vixen.Common/WPFCommon/`:

    namespace Common.WPFCommon.Dialogs
    {
        public class MessageDialogViewModel : ViewModelBase
        {
            public MessageDialogViewModel(string message, string title, MessageButton button, MessageImage image);
            public MessageResult Result { get; }
            public TaskCommand<MessageResult> AnswerCommand { get; }
        }

        public partial class MessageDialogView : Catel.Windows.Window
        {
            public MessageDialogView(MessageDialogViewModel viewModel);
        }
    }

    namespace Common.WPFCommon.Services
    {
        public class ThemedMessageService : Catel.Services.MessageService
        {
            public ThemedMessageService(IDispatcherService dispatcherService, ILanguageService languageService);
            public override Task<MessageResult> ShowAsync(string message, string caption, MessageButton button, MessageImage icon);
            internal static MessageResult ShowDialog(string message, string caption, MessageButton button, MessageImage icon);
        }
    }

### Path for later migration

None of this is part of VIX-4079. It records how the new dialog can be adopted, and each step can be its own issue.

1. New WPF code takes `IMessageService` in its constructor and awaits `ShowAsync`. It needs nothing else to get the shared dialog.
2. `GetUserConfirmation` and `ShowError` in `MessageBoxService` can call `ThemedMessageService.ShowDialog`, which waits for the answer as they do. That moves every WPF caller at once. Before doing this, check each caller's expected result: today Yes comes back as `OK`, and some callers compare against that.
3. The text and number prompts in `IMessageBoxService` ask for input, so they need their own WPF dialogs beside this one.
4. WinForms screens keep `MessageBoxForm` until a central WinForms dialog is designed.

These packages leave the build: Orchestra.Core 7.3.0, Microsoft-WindowsAPICodePack-Core 1.1.5, Microsoft-WindowsAPICodePack-Shell 1.1.5, Orc.Controls 5.4.1, Orc.FileSystem 5.1.0 and Orc.SystemInfo 5.1.0.

These stay at their current versions: Catel.Core 6.2.0, Catel.MVVM 6.2.0, Orc.Wizard 5.2.0, Orc.Theming 5.4.0, Orc.Automation 5.1.0 and ControlzEx 7.0.2. Their package metadata declares the MIT license.

Revision note (2026-12-30): Initial plan, created from the VIX-4079 analysis.

Revision note (2026-12-30): After user review, replaced the wrapper around the WinForms `MessageBoxForm` with a shared WPF dialog, recorded that Vixen supports only a dark theme for now without blocking others, and added a path for later migration. The reason is to give WPF areas one reusable dialog without widening this issue.
