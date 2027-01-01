using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Conversion;
using Xunit;

namespace MerrillConverter.App.Tests;

/// <summary>TC-U-122 to TC-U-133, as far as the windows decide it: symbols, hints, keys, taskbar, message window, screen readers, large preview and the place of the window.</summary>
public sealed partial class MainWindowTests
{
    // Every state has a symbol of its own, so that it does not depend on the colour.
    [Fact]
    public void TC_U_122_EveryState_HasItsOwnSymbol()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680);
            var list = (ListView)window.FindName("FileListView");
            ListViewItem row = Rows(list).First();
            var file = (FileItemViewModel)row.DataContext;
            TextBlock symbol = Descendants<TextBlock>(row).Single(text => text.FontFamily.Source.Contains("Icons", StringComparison.Ordinal));
            var symbols = new Dictionary<FileState, string>();
            void Look()
            {
                Arrange(root);
                symbols.Add(file.State, symbol.Text);
            }

            Look();
            file.Wait();
            Look();
            file.Begin();
            Look();
            foreach (ConversionResult result in new[]
                     {
                         ConversionResult.Converted(), ConversionResult.Skipped(@"C:\a.dng"), ConversionResult.Cancelled(),
                         ConversionResult.Failed(CauseCode.NotAnX3fFile),
                     })
            {
                file.Result = result;
                Look();
            }

            Assert.Equal("", symbols[FileState.None]);
            Assert.Equal(Enum.GetValues<FileState>().Length, symbols.Values.Distinct().Count());
        });
    }

    // The empty list says what to do; without a selection the area below it
    // says what it will show (SRS-UI-046).
    [Fact]
    public void TC_U_123_Hints_AreShownWhenThereIsNothingElse()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(760, 620);
            var empty = (FrameworkElement)window.FindName("EmptyListHint");
            var noFile = (FrameworkElement)window.FindName("NoFileHint");
            Assert.Equal((Visibility.Collapsed, Visibility.Collapsed), (empty.Visibility, noFile.Visibility));

            viewModel.SetSelectedFiles([]);
            Arrange(root);
            Assert.Equal((Visibility.Collapsed, Visibility.Visible), (empty.Visibility, noFile.Visibility));

            viewModel.ClearListCommand.Execute(null);
            Arrange(root);
            Assert.Equal((Visibility.Visible, Visibility.Visible), (empty.Visibility, noFile.Visibility));
            Assert.True(Bounds((FrameworkElement)window.FindName("FileListView"), root).Contains(Bounds(empty, root)));
            Assert.True(Bounds((FrameworkElement)window.FindName("SelectedFileCard"), root).Contains(Bounds(noFile, root)));
        });
    }

    // Each option is explained by its tooltip, which a screen reader reads as
    // well (SRS-UI-047), and stands in a group (SRS-UI-053).
    [Theory]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.English)]
    public void TC_U_124_EveryOption_IsExplained(UiLanguage language)
    {
        Texts.Language = language;
        _application.Run(() =>
        {
            var (window, _, _) = CreateWindow(1040, 680);
            var options = (ScrollViewer)window.FindName("OptionsView");
            FrameworkElement[] controls = [.. Descendants<CheckBox>(options), (ComboBox)window.FindName("ExistingFileChoice")];
            Assert.Equal(9, controls.Length);
            Assert.All(controls, control =>
            {
                string text = Assert.IsType<string>(control.ToolTip);
                Assert.True(text.Length > 30);
                Assert.Equal(text, AutomationProperties.GetHelpText(control));
                Assert.True(ToolTipService.GetShowOnDisabled(control));
            });
            Assert.Equal(9, controls.Select(control => control.ToolTip).Distinct().Count());
            string[] groups = [.. Descendants<AccessText>(options).Where(text => text.FontWeight == FontWeights.SemiBold).Select(text => text.Text.Replace("_", "", StringComparison.Ordinal))];
            Assert.Equal(language == UiLanguage.German ? ["Ziel", "Rauschen", "Farbe", "Rand"] : ["Target", "Noise", "Colour", "Border"], groups);
        });
    }

    // The columns fill the list in every window; a width that the user has
    // chosen stays (SRS-UI-048).
    [Fact]
    public void TC_U_125_Columns_ShareTheWidthOfTheList()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, root, _) = CreateWindow(1040, 680);
            var list = (ListView)window.FindName("FileListView");
            GridViewColumnCollection columns = ((GridView)list.View).Columns;
            double wideDirectory = columns[1].Width;
            double wideResult = columns[2].Width;
            void Check() => Assert.InRange(columns.Sum(column => column.Width), list.ActualWidth - SystemParameters.VerticalScrollBarWidth - 12, list.ActualWidth - SystemParameters.VerticalScrollBarWidth);
            Check();

            root.Width += 400;
            Arrange(root);
            Check();
            Assert.True(columns[1].Width > wideDirectory && columns[2].Width > wideResult);

            root.Width = 760 - FrameWidth - root.Margin.Left - root.Margin.Right;
            Arrange(root);
            Check();

            columns[0].Width = 100;
            double directory = columns[1].Width;
            root.Width += 300;
            Arrange(root);
            Check();
            Assert.Equal((100, directory), (columns[0].Width, columns[1].Width));

            // The result takes the rest at once when the user changes another column.
            double result = columns[2].Width;
            columns[0].Width = 140;
            Arrange(root);
            Assert.Equal(result - 40, columns[2].Width, 0.01);
            Check();

            // A double-click on the edge of a column header fits it to its content, which is NaN.
            columns[1].Width = double.NaN;
            Arrange(root);
            root.Width -= 50;
            Arrange(root);
            Assert.True(columns[2].Width >= 130);
            Assert.InRange(columns.Sum(column => column.ActualWidth), list.ActualWidth - SystemParameters.VerticalScrollBarWidth - 12, list.ActualWidth);
        });
    }

    // The letters for Alt occur in their texts and only once in the window.
    [Theory]
    [InlineData(1040, 680, UiLanguage.German)]
    [InlineData(1040, 680, UiLanguage.English)]
    [InlineData(760, 620, UiLanguage.German)]
    [InlineData(760, 620, UiLanguage.English)]
    public void TC_U_126_AccessKeys_AreUnique(double width, double height, UiLanguage language)
    {
        Texts.Language = language;
        _application.Run(() =>
        {
            var (_, root, _) = CreateWindow(width, height);
            AccessText[] texts = [.. Descendants<AccessText>(root)];
            string[] keys = [.. texts.Where(text => text.Text.Contains('_', StringComparison.Ordinal)).Select(text => text.AccessKey.ToString().ToUpperInvariant())];
            Assert.Equal(21, keys.Length);
            Assert.Equal(keys.Length, keys.Distinct().Count());
        });
    }

    // The keys of the window and of the list, and the tooltips that name them (SRS-UI-049).
    [Theory]
    [InlineData(UiLanguage.German, "Auswahl entfernen (Entf)", "Hilfe (F1)", "Abbrechen (Esc)")]
    [InlineData(UiLanguage.English, "Remove selected (Del)", "Help (F1)", "Cancel (Esc)")]
    public void TC_U_126_Keys_CallTheCommands(UiLanguage language, string remove, string help, string cancel)
    {
        Texts.Language = language;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680);
            var list = (ListView)window.FindName("FileListView");
            (Key Key, ModifierKeys Modifiers, ICommand Command)[] keys =
                [.. window.InputBindings.Cast<KeyBinding>().Concat(list.InputBindings.Cast<KeyBinding>()).Select(binding => (binding.Key, binding.Modifiers, binding.Command))];
            Assert.Equal(
                [
                    (Key.O, ModifierKeys.Control, viewModel.AddFilesCommand),
                    (Key.O, ModifierKeys.Control | ModifierKeys.Shift, viewModel.AddFolderCommand),
                    (Key.Escape, ModifierKeys.None, viewModel.CancelCommand),
                    (Key.F1, ModifierKeys.None, viewModel.HelpCommand),
                    (Key.Delete, ModifierKeys.None, viewModel.RemoveSelectedCommand),
                ],
                keys);

            string TipOf(ICommand command) => (string)Descendants<Button>(root).Single(button => button.Command == command).ToolTip;
            Assert.Equal((remove, help, cancel), (TipOf(viewModel.RemoveSelectedCommand), TipOf(viewModel.HelpCommand), TipOf(viewModel.CancelCommand)));
        });
    }

    // Alt and a letter reach the control: a check box, a button with a symbol
    // and the list of choices behind its label. In a narrow window too, in
    // which some of them show only their symbol.
    [Theory]
    [InlineData(1040, 680)]
    [InlineData(760, 620)]
    public void TC_U_126_AccessKeys_ReachTheControls(double width, double height)
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(width, height);
            (window.Width, window.Height) = (width, height);
            Size content = new(root.Width, root.Height);
            Show(window);
            // The screen can be smaller than the window, which then is made smaller
            // (SRS-UI-024); the content keeps the size that is tested.
            (root.Width, root.Height) = (content.Width, content.Height);
            Settle();
            Assert.Equal(width < 1000, window.IsNarrow);
            bool value = viewModel.HighlightDesaturation;
            PresentationSource source = PresentationSource.FromVisual(window);
            Assert.True(AccessKeyManager.IsKeyRegistered(source, "I"));
            AccessKeyManager.ProcessKey(source, "I", false);
            Assert.Equal(!value, viewModel.HighlightDesaturation);

            AccessKeyManager.ProcessKey(source, "W", false);
            Assert.Same(window.FindName("ExistingFileChoice"), FocusManager.GetFocusedElement(window));

            AccessKeyManager.ProcessKey(source, "L", false);
            Settle();
            Assert.Empty(viewModel.Files);
            window.Close();
        });
    }

    // A letter without Alt calls nothing (SRS-UI-049): WPF takes it for an
    // access key when no control has handled it, for example behind a check box.
    [Fact]
    public void TC_U_126_LetterWithoutAlt_DoesNothing()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680);
            Show(window);
            CheckBox box = Descendants<CheckBox>(root).First(element => element.IsEnabled);
            int files = viewModel.Files.Count;
            bool value = viewModel.HighlightDesaturation;

            Type(box, "l");
            Type(box, "i");
            Settle();
            Assert.Equal((files, value), (viewModel.Files.Count, viewModel.HighlightDesaturation));

            Type(box, "i", withAlt: true);
            Assert.Equal(!value, viewModel.HighlightDesaturation);
            Type(box, "l", withAlt: true);
            Settle();
            Assert.Empty(viewModel.Files);
            window.Close();
        });
    }

    // Esc that is still held down, for example since it closed the large
    // preview, does not cancel the run; a press of its own does (SRS-UI-049).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TC_U_126_EscHeldDown_DoesNotCancel(bool isRepeat)
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, _, viewModel) = CreateWindow(1040, 680);
            Show(window);
            _converter!.Hold();
            Task run = viewModel.StartAsync();
            Assert.True(SpinWait.SpinUntil(() => { _dispatcher!.RunPending(); return viewModel.Progress > 0; }, TimeSpan.FromSeconds(10)));

            var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            if (isRepeat)
            {
                typeof(KeyEventArgs).GetMethod("SetRepeat", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(press, [true]);
                Assert.True(press.IsRepeat);
            }

            window.RaiseEvent(press);
            Assert.Equal(isRepeat, press.Handled);

            _converter.Release();
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)));
            _dispatcher!.RunPending();
            window.Close();
        });
    }

    // The button in the taskbar shows the progress during a run only (SRS-UI-050).
    [Fact]
    public void TC_U_127_Taskbar_ShowsTheProgressDuringARun()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680);
            TaskbarItemInfo taskbar = window.TaskbarItemInfo;
            Assert.Equal(TaskbarItemProgressState.None, taskbar.ProgressState);

            _converter!.Hold();
            Task run = viewModel.StartAsync();
            Assert.True(SpinWait.SpinUntil(() => { _dispatcher!.RunPending(); return viewModel.Progress > 0; }, TimeSpan.FromSeconds(10)));
            Arrange(root);
            Assert.Equal(TaskbarItemProgressState.Normal, taskbar.ProgressState);
            Assert.Equal(viewModel.Progress, taskbar.ProgressValue);

            _converter.Release();
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)));
            _dispatcher!.RunPending();
            Assert.Equal(TaskbarItemProgressState.None, taskbar.ProgressState);
        });
    }

    // A question has two answers: the one that leaves everything as it is has
    // the focus and counts for Enter and Esc. A message has one button (SRS-UI-052).
    [Fact]
    public void TC_U_129_MessageWindow_AsksAndTells()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (owner, _, _) = CreateWindow(1040, 680);
            foreach (string? answer in new[] { "AcceptButton", "DeclineButton", null })
            {
                var question = new MessageWindow("Titel?", "Text", "Ja, abbrechen", "Nein") { ShowActivated = false };
                var accept = (Button)question.FindName("AcceptButton");
                var decline = (Button)question.FindName("DeclineButton");
                question.Loaded += (_, _) => question.Dispatcher.BeginInvoke(() =>
                {
                    Assert.Equal((Visibility.Visible, "Ja, abbrechen", "Nein"), (accept.Visibility, accept.Content, decline.Content));
                    Assert.True(decline.IsDefault && decline.IsCancel && !accept.IsDefault && !accept.IsCancel);
                    Assert.Same(decline, FocusManager.GetFocusedElement(question));
                    Assert.Equal(accept.ActualWidth, decline.ActualWidth, 0.5);
                    Assert.Equal(DngName, question.Title);
                    Assert.NotNull(question.Icon);
                    if (answer is null)
                    {
                        question.Close();
                    }
                    else
                    {
                        ((Button)question.FindName(answer)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                        if (answer == "DeclineButton") question.DialogResult = false;   // what IsCancel does for a real click
                    }
                }, DispatcherPriority.ApplicationIdle);
                Assert.Equal(answer == "AcceptButton", question.ShowOver(owner));
            }

            var message = new MessageWindow(null, "Text", null, "OK");
            Assert.Equal(Visibility.Collapsed, ((Button)message.FindName("AcceptButton")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((TextBlock)message.FindName("Heading")).Visibility);
            message.Close();
        });
    }

    // Nothing moves when a run begins or ends (SRS-UI-054).
    [Theory]
    [InlineData(1040, 680)]
    [InlineData(760, 620)]
    public void TC_U_130_RunBeginsAndEnds_NothingMoves(double width, double height)
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(width, height);
            string[] names = ["FileListView", "SelectedFileCard", "OptionsView", "StartSelectedButton", "RunArea", "VersionLine", "LanguageButton"];
            Rect[] Places() => [.. names.Select(name => Bounds((FrameworkElement)window.FindName(name), root))];
            Rect[] before = Places();

            _converter!.Hold();
            Task run = viewModel.StartAsync();
            Arrange(root);
            Assert.True(((FrameworkElement)window.FindName("RunProgress")).ActualHeight > 0);
            Assert.Equal(before, Places());

            _converter.Release();
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)));
            _dispatcher!.RunPending();
            Arrange(root);
            Assert.True(viewModel.HasCounts);
            Assert.Equal(before, Places());
        });
    }

    // The longest texts about the progress have room in the smallest window.
    [Theory]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.English)]
    public void TC_U_130_Progress_HasRoomInTheSmallestWindow(UiLanguage language)
    {
        Texts.Language = language;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(760, 620);
            _converter!.Hold();
            Task run = viewModel.StartAsync();
            Arrange(root);
            var line = (TextBlock)window.FindName("ProgressLine");
            double Width(string text)
            {
                var block = new TextBlock { Text = text, FontSize = line.FontSize, FontFamily = line.FontFamily };
                block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return block.DesiredSize.Width;
            }

            double needed = Width(string.Format(Texts.CultureOf(language), Texts.Get("Format_RunProgress"), 188, 200)) + 12
                + Width(string.Format(Texts.CultureOf(language), Texts.Get("Format_RemainingHours"), 1, 25));
            double available = ((FrameworkElement)window.FindName("RunProgress")).ActualWidth;
            _converter.Release();
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)));
            _dispatcher!.RunPending();
            Assert.True(needed <= available, $"The texts need {needed}, they have {available}.");
        });
    }

    // A screen reader finds every control with a name that is no symbol and no class name (SRS-UI-055).
    [Theory]
    [InlineData(1040, 680)]
    [InlineData(760, 620)]
    public void TC_U_131_EveryControl_HasAName(double width, double height)
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(width, height, withResults: true);
            FrameworkElement[] controls = [.. Descendants<FrameworkElement>(root).Where(element =>
                element is Button or CheckBox or ComboBox or ListView or ListViewItem or ProgressBar && element.TemplatedParent is null)];
            Assert.True(controls.Length > 25);
            Assert.All(controls, control =>
            {
                string name = UIElementAutomationPeer.CreatePeerForElement(control)!.GetName();
                Assert.True(name.Length > 1 && name.All(letter => letter is < '\uE000' or > '\uF8FF') && !name.StartsWith("MerrillConverter.", StringComparison.Ordinal), $"{control} has the name '{name}'.");
            });

            Assert.Equal("SDIM0000.X3F: Konvertiert", UIElementAutomationPeer.CreatePeerForElement(Rows((ListView)window.FindName("FileListView")).First())!.GetName());
            Assert.Equal("Überspringen", viewModel.ExistingTargetFileChoices[0].ToString());
        });
    }

    // A command that is not available is grey, also one with a symbol, whose
    // content does not get the grey of the theme by itself (SRS-UI-055).
    [Fact]
    public void TC_U_131_LockedCommands_AreGrey()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680);
            Color grey = ((SolidColorBrush)window.FindResource("ButtonForegroundDisabled")).Color;
            Color[] Colors() => [.. new ICommand[] { viewModel.AddFilesCommand, viewModel.RemoveSelectedCommand, viewModel.ClearListCommand }
                .Select(command => Descendants<Button>(root).Single(button => button.Command == command))
                .SelectMany(button => Descendants<AccessText>(button).Select(text => text.Foreground).Concat(Descendants<TextBlock>(button).Select(text => text.Foreground)))
                .Select(brush => ((SolidColorBrush)brush).Color)];
            Assert.DoesNotContain(grey, Colors());

            _converter!.Hold();
            Task run = viewModel.StartAsync();
            Arrange(root);
            Color[] locked = Colors();
            _converter.Release();
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)));
            _dispatcher!.RunPending();
            Assert.True(locked.Length >= 6);
            Assert.All(locked, color => Assert.Equal(grey, color));
        });
    }

    // The secondary text has a contrast of at least 4.5 : 1 in both modes.
    [Theory]
    [InlineData(0x1A, 0xF3)]
    [InlineData(0xFF, 0x20)]
    public void TC_U_131_SecondaryText_HasEnoughContrast(byte primary, byte background)
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, root, _) = CreateWindow(1040, 680);
            window.Resources["TextFillColorPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(primary, primary, primary));
            Arrange(root);
            var brush = (SolidColorBrush)((TextBlock)window.FindName("VersionLine")).Foreground;
            Assert.Equal(255, brush.Color.A);
            static double Luminance(byte value)
            {
                double share = value / 255.0;
                return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
            }

            double[] both = [Luminance(brush.Color.G), Luminance(background)];
            Assert.True((both.Max() + 0.05) / (both.Min() + 0.05) >= 4.5);
        });
    }

    // The large preview: arrows, place in the list and the actual size (SRS-UI-056).
    [Fact]
    public void TC_U_132_LargePreview_ArrowsPositionAndActualSize()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (_, _, viewModel) = CreateWindow(1040, 680, large: (4704, 3136));
            LargePreviewViewModel large = viewModel.CreateLargePreview();
            var window = new PreviewWindow(large);
            WaitForLargePreview(large);
            var root = (FrameworkElement)window.Content;
            (root.Width, root.Height) = (1000, 700);
            Arrange(root);
            var image = (Image)window.FindName("LargeImage");
            var view = (ScrollViewer)window.FindName("ImageView");
            Assert.Equal("2 von 20", ((TextBlock)window.FindName("Position")).Text);
            Assert.Equal("SDIM0001.X3F \u2013 Vorschau", window.Title);
            Assert.True(image.ActualWidth <= view.ActualWidth);

            ((RadioButton)window.FindName("ActualSizeButton")).IsChecked = true;
            Arrange(root);
            double scaling = VisualTreeHelper.GetDpi(window).DpiScaleX;
            Assert.Equal((4704 / scaling, 3136 / scaling), (image.ActualWidth, image.ActualHeight));
            Assert.True(view.ScrollableWidth > 0 && view.ScrollableHeight > 0);
            Assert.Equal(view.ScrollableWidth / 2, view.HorizontalOffset, 1.0);
            Assert.Equal(view.ScrollableHeight / 2, view.VerticalOffset, 1.0);

            ((RadioButton)window.FindName("FitButton")).IsChecked = true;
            Arrange(root);
            Assert.True(image.ActualWidth <= view.ActualWidth && view.ScrollableWidth == 0);

            // A long explanation is wrapped here as in the main window.
            var tip = (Style)window.FindResource(typeof(ToolTip));
            Assert.Contains(tip.Setters.OfType<Setter>(), setter => setter.Property == FrameworkElement.MaxWidthProperty && setter.Value is 360.0);

            // At both ends of the list the arrow that leads out of it is not available.
            var previous = (Button)window.FindName("PreviousButton");
            var next = (Button)window.FindName("NextButton");
            Assert.True(previous.IsEnabled && next.IsEnabled);
            previous.Command.Execute(null);
            Arrange(root);
            Assert.Equal((false, true, "1 von 20"), (previous.IsEnabled, next.IsEnabled, large.PositionText));
            viewModel.SetSelectedFiles([viewModel.Files[19]]);
            Arrange(root);
            Assert.Equal((true, false, "20 von 20"), (previous.IsEnabled, next.IsEnabled, large.PositionText));
            window.Close();
        });
    }

    // The actual size chosen before the image has been read: its middle is
    // shown as soon as it is there (SRS-UI-056).
    [Fact]
    public void TC_U_132_ActualSizeBeforeTheImageIsRead_ShowsItsMiddle()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (_, _, viewModel) = CreateWindow(1040, 680, large: (4704, 3136));
            LargePreviewViewModel large = viewModel.CreateLargePreview();
            var window = new PreviewWindow(large);
            var root = (FrameworkElement)window.Content;
            (root.Width, root.Height) = (1000, 700);
            Arrange(root);
            Assert.Null(large.LargeImage);
            ((RadioButton)window.FindName("ActualSizeButton")).IsChecked = true;
            Arrange(root);

            WaitForLargePreview(large);
            Arrange(root);
            var view = (ScrollViewer)window.FindName("ImageView");
            Assert.True(view.ScrollableWidth > 0 && view.ScrollableHeight > 0);
            Assert.Equal(view.ScrollableWidth / 2, view.HorizontalOffset, 1.0);
            Assert.Equal(view.ScrollableHeight / 2, view.VerticalOffset, 1.0);
            window.Close();
        });
    }

    // Size and place are those of the last time; without the monitor of then
    // the window appears on the screen all the same (SRS-SET-008).
    [Fact]
    public void TC_U_133_Window_ReturnsToItsPlace()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            Rect area = SystemParameters.WorkArea;
            var (first, _, _) = CreateWindow(1040, 680);
            double scaling = 0;
            first.SourceInitialized += (_, _) => scaling = VisualTreeHelper.GetDpi(first).DpiScaleX;
            Show(first);
            (first.Width, first.Height) = (800, 640);
            (first.Left, first.Top) = (area.Left + 30, area.Top + 20);
            Settle();
            WindowPlacement placement = WindowPlacer.Read(first)!;
            Assert.Equal((800, 640, false), (placement.Width, placement.Height, placement.IsMaximized));
            first.Close();
            Assert.Equal(placement, ((MainViewModel)first.DataContext).WindowPlacement);

            var (second, _, viewModel) = CreateWindow(1040, 680);
            viewModel.StoreWindowPlacement(placement);
            Show(second);
            Assert.Equal((800, 640), (second.ActualWidth, second.ActualHeight));
            Assert.Equal(first.Left, second.Left, 1.0);
            Assert.Equal(first.Top, second.Top, 1.0);
            Assert.Equal(placement, WindowPlacer.Read(second));
            second.Close();

            var (third, _, thirdViewModel) = CreateWindow(1040, 680);
            thirdViewModel.StoreWindowPlacement(placement with { Left = -30000, Top = -30000 });
            Show(third);
            Assert.Equal(800, third.ActualWidth);
            Assert.True(third.Left > -10000 && third.Top > -10000);
            third.Close();
        });
    }

    private static string DngName => MerrillConverter.Core.Dng.DngWriter.ApplicationName;

    /// <summary>Really shows the window, without the focus of the keyboard.</summary>
    private static void Show(MainWindow window)
    {
        var root = (FrameworkElement)window.Content;
        (root.Width, root.Height) = (double.NaN, double.NaN);
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Show();
        Settle();
    }

    /// <summary>Types a character as the keyboard does, alone or together with Alt.</summary>
    private static void Type(UIElement target, string text, bool withAlt = false) =>
        TextCompositionManager.StartComposition(withAlt
            ? new AltComposition(target, text)
            : new TextComposition(InputManager.Current, target, text));

    /// <summary>A character typed together with Alt, which WPF passes on as <see cref="TextComposition.SystemText"/>.</summary>
    private sealed class AltComposition : TextComposition
    {
        public AltComposition(IInputElement target, string text)
            : base(InputManager.Current, target, "")
        {
            SystemText = text;
        }
    }

    private static void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}
