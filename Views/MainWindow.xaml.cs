using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using Widi.Services;

using Windows.Graphics;

namespace Widi.Views;

/// <summary>
/// Main window with a navigation view that hosts the Dictionary and Settings pages. Closing hides it.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const int WidthDip = 900;
    private const int HeightDip = 700;
    private const int VirtualKeyOemComma = 0xBC;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var width = Math.Min((int)(WidthDip * scale), area.Width);
        var height = Math.Min((int)(HeightDip * scale), area.Height);

        AppWindow.Resize(new SizeInt32(width, height));
        AppWindow.Move(new PointInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2));

        AppWindow.Closing += (sender, args) =>
        {
            if (App.IsQuitting)
            {
                return;
            }

            args.Cancel = true;
            sender.Hide();
        };

        // Ctrl+, opens Settings. The comma key has no named VirtualKey member.
        var settingsKey = new KeyboardAccelerator
        {
            Key = (Windows.System.VirtualKey)VirtualKeyOemComma,
            Modifiers = Windows.System.VirtualKeyModifiers.Control,
        };
        settingsKey.Invoked += OpenSettings_Invoked;
        Root.KeyboardAccelerators.Add(settingsKey);

        Nav.SelectedItem = DictionaryItem;
    }

    /// <summary>
    /// Shows and focuses the window, restoring it when it is minimized or hidden.
    /// </summary>
    public void Bring()
    {
        AppWindow.Show();

        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    /// <summary>
    /// Shows the Dictionary page and runs a lookup when text is given.
    /// </summary>
    /// <param name="text">The text to look up. When it is empty the search box is focused instead.</param>
    /// <param name="full">True for the full entry, false for the translation only.</param>
    /// <returns>A task that completes when the lookup has finished.</returns>
    public async Task Present(string text, bool full)
    {
        Bring();
        Nav.SelectedItem = DictionaryItem;

        if (string.IsNullOrWhiteSpace(text))
        {
            if (ContentFrame.Content is DictionaryPage page)
            {
                page.FocusQuery();
            }

            return;
        }

        await App.Dictionary.Run(text, full);
    }

    private static DependencyObject? GetFocusedElement(Window window)
    {
        return FocusManager.GetFocusedElement(window.Content.XamlRoot) as DependencyObject;
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var target = args.IsSettingsSelected ? typeof(SettingsPage)
            : ReferenceEquals(args.SelectedItem, TranslateItem) ? typeof(TranslatePage)
            : typeof(DictionaryPage);

        if (ContentFrame.CurrentSourcePageType != target)
        {
            ContentFrame.Navigate(target);
        }
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args)
    {
        Nav.IsPaneOpen = !Nav.IsPaneOpen;
    }

    private void OpenSettings_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        Nav.SelectedItem = Nav.SettingsItem;
        args.Handled = true;
    }

    private void LookUpSelection_Click(object sender, RoutedEventArgs e)
    {
        App.Trigger(true);
    }

    private void TranslateSelection_Click(object sender, RoutedEventArgs e)
    {
        App.Trigger(false);
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e)
    {
        AppWindow.Hide();
    }

    private void Quit_Click(object sender, RoutedEventArgs e)
    {
        App.Quit();
    }

    private void Cut_Click(object sender, RoutedEventArgs e)
    {
        if (GetFocusedElement(this) is TextBox box)
        {
            box.CutSelectionToClipboard();
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var focused = GetFocusedElement(this);

        if (focused is TextBox box)
        {
            box.CopySelectionToClipboard();
        }
        else if (focused is TextBlock block)
        {
            block.CopySelectionToClipboard();
        }
    }

    private void Paste_Click(object sender, RoutedEventArgs e)
    {
        if (GetFocusedElement(this) is TextBox box)
        {
            box.PasteFromClipboard();
        }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        var focused = GetFocusedElement(this);

        if (focused is TextBox box)
        {
            box.SelectAll();
        }
        else if (focused is TextBlock block)
        {
            block.SelectAll();
        }
    }

    private void Find_Click(object sender, RoutedEventArgs e)
    {
        _ = Present("", true);
    }

    private void FullEntry_Click(object sender, RoutedEventArgs e)
    {
        App.Dictionary.IsFullEntry = true;
    }

    private void TranslationOnly_Click(object sender, RoutedEventArgs e)
    {
        App.Dictionary.IsFullEntry = false;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        Nav.SelectedItem = DictionaryItem;
        App.Dictionary.GoBackCommand.Execute(null);
    }

    private void Forward_Click(object sender, RoutedEventArgs e)
    {
        Nav.SelectedItem = DictionaryItem;
        App.Dictionary.GoForwardCommand.Execute(null);
    }

    private void GoDictionary_Click(object sender, RoutedEventArgs e)
    {
        Nav.SelectedItem = DictionaryItem;
    }

    private void GoTranslate_Click(object sender, RoutedEventArgs e)
    {
        Nav.SelectedItem = TranslateItem;
    }

    private void GoSettings_Click(object sender, RoutedEventArgs e)
    {
        Nav.SelectedItem = Nav.SettingsItem;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        (AppWindow.Presenter as OverlappedPresenter)?.Minimize();
    }

    private void Zoom_Click(object sender, RoutedEventArgs e)
    {
        if (AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            return;
        }

        if (presenter.State == OverlappedPresenterState.Maximized)
        {
            presenter.Restore();
        }
        else
        {
            presenter.Maximize();
        }
    }

    private async void Shortcuts_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "Keyboard Shortcuts",
            CloseButtonText = "Close",
            XamlRoot = Content.XamlRoot,
            Content = new TextBlock
            {
                IsTextSelectionEnabled = true,
                TextWrapping = TextWrapping.Wrap,
                Text = "Ctrl+Alt+D\tLook up selection (anywhere)\nCtrl+Alt+T\tTranslate selection (anywhere)\n" +
                    "Enter\tLook up\nCtrl+Enter\tTranslate\nCtrl+L / Ctrl+F\tFocus search\n" +
                    "Alt+Left / Alt+Right\tBack / Forward\nCtrl+,\tSettings\nCtrl+W\tClose window\nCtrl+Q\tQuit",
            },
        };
        await dialog.ShowAsync();
    }
}
