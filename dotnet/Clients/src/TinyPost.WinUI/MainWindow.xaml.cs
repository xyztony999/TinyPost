using System.ComponentModel;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TinyPost.App.Shared;
using TinyPost.App.Shared.ViewModels;
using TinyPost.WinUI.Services;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;

namespace TinyPost.WinUI;

public sealed partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private readonly UISettings _uiSettings = new();
    private ContentDialog? _openDialog;
    private long? _dragActiveId;
    private long? _dragOverId;

    public MainWindow()
    {
        ViewModel = TinyPostApp.CreateDefaultViewModel(new FileDialogService(this), new ClipboardService());
        InitializeComponent();

        try
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
        }
        catch
        {
            // 自定义标题栏在部分宿主环境不可用：退回系统标题栏
        }

        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "tinypost.ico");
            if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // 图标加载失败不影响启动
        }

        RootGrid.DataContext = ViewModel;
        RootGrid.Loaded += OnRootLoaded;
        InitializeMotion();
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.Response.PropertyChanged += OnResponsePropertyChanged;
        ViewModel.Editor.PropertyChanged += OnEditorPropertyChanged;
        ViewModel.RunPanel.PropertyChanged += OnRunPanelPropertyChanged;
        ViewModel.ExitRequested += (_, _) => Close();
        Activated += OnWindowActivatedForMotion;

        AddAccelerator(RootGrid, VirtualKey.Enter, VirtualKeyModifiers.Control, (_, args) =>
        {
            args.Handled = true;
            if (ViewModel.HandleCtrlEnterCommand.CanExecute(null)) ViewModel.HandleCtrlEnterCommand.Execute(null);
        });
        AddAccelerator(RootGrid, VirtualKey.S, VirtualKeyModifiers.Control, (_, args) =>
        {
            args.Handled = true;
            if (ViewModel.HandleCtrlSCommand.CanExecute(null)) ViewModel.HandleCtrlSCommand.Execute(null);
        });
        AddAccelerator(RootGrid, VirtualKey.Escape, VirtualKeyModifiers.None, (_, args) =>
        {
            if (!ViewModel.IsAnyModalOpen && ViewModel.IsWorkspacePage) return;
            args.Handled = true;
            if (ViewModel.HandleEscapeCommand.CanExecute(null)) ViewModel.HandleEscapeCommand.Execute(null);
        });
        foreach (var dialog in new[] { EnvEditorDialog, CurlImportDialog, ExtractDialog, ConfirmDialog, PromptDialog })
        {
            dialog.DataContext = ViewModel;
            AddAccelerator(dialog, VirtualKey.S, VirtualKeyModifiers.Control, (_, args) =>
            {
                args.Handled = true;
                if (ViewModel.HandleCtrlSCommand.CanExecute(null)) ViewModel.HandleCtrlSCommand.Execute(null);
            });
            AddAccelerator(dialog, VirtualKey.Escape, VirtualKeyModifiers.None, (_, args) =>
            {
                if (!ViewModel.IsAnyModalOpen) return;
                args.Handled = true;
                if (ViewModel.HandleEscapeCommand.CanExecute(null)) ViewModel.HandleEscapeCommand.Execute(null);
            });
        }

        try
        {
            var scale = GetDpiScale();
            AppWindow.Resize(new SizeInt32((int)Math.Round(1320 * scale), (int)Math.Round(880 * scale)));
            AppWindow.Changed += OnAppWindowChanged;
        }
        catch
        {
            // 窗口尺寸调整在部分宿主环境不可用：保持系统默认尺寸
        }

        _uiSettings.ColorValuesChanged += (_, _) => DispatcherQueue.TryEnqueue(UpdateSystemTheme);
    }

    public MainViewModel ViewModel { get; }

    /// <summary>AppWindow.Resize 使用物理像素；按窗口 DPI 缩放，避免 150% 缩放下窗口只有 853 DIP 宽（布局挤压/遮挡）。</summary>
    private double GetDpiScale()
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var dpi = GetDpiForWindow(hwnd);
            if (dpi > 0) return dpi / 96.0;
        }
        catch
        {
            // 读取 DPI 失败时按 96 DPI 处理
        }
        return 1.0;
    }

    private static void AddAccelerator(UIElement element, VirtualKey key, VirtualKeyModifiers modifiers, TypedEventHandler<KeyboardAccelerator, KeyboardAcceleratorInvokedEventArgs> handler)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += handler;
        element.KeyboardAccelerators.Add(accelerator);
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        UpdateSystemTheme();
        _ = ViewModel.InitializeAsync();
    }

    private void UpdateSystemTheme()
    {
        try
        {
            var background = _uiSettings.GetColorValue(UIColorType.Background);
            var dark = background.R < 128;
            ThemeState.IsDark = dark;
            RootGrid.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
            foreach (var dialog in new[] { EnvEditorDialog, CurlImportDialog, ExtractDialog, ConfirmDialog, PromptDialog })
            {
                dialog.RequestedTheme = RootGrid.RequestedTheme;
            }
            ApplyTitleBarTheme(dark);
        }
        catch
        {
            // 读取系统主题失败时保持默认主题
        }
    }

    private void ApplyTitleBarTheme(bool dark)
    {
        try
        {
            if (!AppWindowTitleBar.IsCustomizationSupported()) return;
            var titleBar = AppWindow.TitleBar;
            var foreground = dark ? Color.FromArgb(255, 0xe8, 0xf0, 0xea) : Color.FromArgb(255, 0x1f, 0x2a, 0x24);
            var muted = dark ? Color.FromArgb(255, 0x9a, 0xab, 0xa1) : Color.FromArgb(255, 0x5f, 0x6b, 0x63);
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = foreground;
            titleBar.ButtonHoverForegroundColor = foreground;
            titleBar.ButtonPressedForegroundColor = foreground;
            titleBar.ButtonInactiveForegroundColor = muted;
            titleBar.ButtonHoverBackgroundColor = dark ? Color.FromArgb(36, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0);
            titleBar.ButtonPressedBackgroundColor = dark ? Color.FromArgb(51, 255, 255, 255) : Color.FromArgb(34, 0, 0, 0);
        }
        catch
        {
            // 标题栏颜色自定义失败时保持系统默认
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidSizeChange) return;
        var size = sender.Size;
        var scale = GetDpiScale();
        var width = Math.Max(size.Width, (int)Math.Round(960 * scale));
        var height = Math.Max(size.Height, (int)Math.Round(640 * scale));
        if (width != size.Width || height != size.Height)
        {
            sender.Resize(new SizeInt32(width, height));
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Modal))
        {
            SyncDialogToModal();
        }
        else if (e.PropertyName == nameof(MainViewModel.CurrentPage))
        {
            OnCurrentPageChanged();
        }
        else if (e.PropertyName == nameof(MainViewModel.IsToastVisible))
        {
            OnToastVisibilityChanged();
        }
        else if (e.PropertyName == nameof(MainViewModel.IsInitialized))
        {
            OnInitializedChanged();
        }
        else if (e.PropertyName == nameof(MainViewModel.IsInsecureWarningVisible))
        {
            OnInsecureWarningChanged();
        }
    }

    private void OnSettingsTimeoutLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box) ViewModel.ApplyTimeoutText(box.Text);
    }

    private void OnSettingsTimeoutKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        if (sender is TextBox box) ViewModel.ApplyTimeoutText(box.Text);
        e.Handled = true;
    }

    private static void ExecuteCommand(IRelayCommand command)
    {
        if (command.CanExecute(null)) command.Execute(null);
    }

    // ---------- 模态对话框与 ViewModel.Modal 同步 ----------

    private void SyncDialogToModal()
    {
        var target = ViewModel.Modal switch
        {
            ActiveModal.EnvEditor => EnvEditorDialog,
            ActiveModal.CurlImport => CurlImportDialog,
            ActiveModal.Extract => ExtractDialog,
            ActiveModal.Confirm => ConfirmDialog,
            ActiveModal.Prompt => PromptDialog,
            _ => null,
        };
        if (ReferenceEquals(target, _openDialog)) return;
        var old = _openDialog;
        _openDialog = target;
        var expectedModal = ViewModel.Modal;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (old is not null)
            {
                try
                {
                    old.Hide();
                }
                catch
                {
                    // 已关闭则忽略
                }
            }
            if (target is null) return;
            if (!ReferenceEquals(_openDialog, target)) return;
            if (ViewModel.Modal != expectedModal || expectedModal == ActiveModal.None) return;
            target.DataContext = ViewModel;
            target.RequestedTheme = RootGrid.RequestedTheme;
            target.XamlRoot = RootGrid.XamlRoot;
            if (target == ConfirmDialog)
            {
                target.PrimaryButtonStyle = ViewModel.Confirm.IsDanger
                    ? Application.Current.Resources["DangerButtonStyle"] as Style
                    : Application.Current.Resources["AppPrimaryButtonStyle"] as Style;
            }
            try
            {
                _ = target.ShowAsync().AsTask();
            }
            catch
            {
                // 对话框未就绪时忽略
            }
        });
    }

    private bool ModalMatches(ContentDialog dialog)
    {
        return dialog == EnvEditorDialog && ViewModel.Modal == ActiveModal.EnvEditor
            || dialog == CurlImportDialog && ViewModel.Modal == ActiveModal.CurlImport
            || dialog == ExtractDialog && ViewModel.Modal == ActiveModal.Extract
            || dialog == ConfirmDialog && ViewModel.Modal == ActiveModal.Confirm
            || dialog == PromptDialog && ViewModel.Modal == ActiveModal.Prompt;
    }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        var wasCurrent = ReferenceEquals(_openDialog, sender);
        if (!wasCurrent) return;
        _openDialog = null;
        if (ModalMatches(sender))
        {
            if (ViewModel.HandleEscapeCommand.CanExecute(null)) ViewModel.HandleEscapeCommand.Execute(null);
        }
    }

    private void OnEnvEditorSaveClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ExecuteCommand(ViewModel.EnvEditor.SaveCommand);
    }

    private void OnEnvEditorCloseClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.EnvEditor.CloseCommand.Execute(null);
    }

    private void OnCurlImportPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ExecuteCommand(ViewModel.CurlImport.SubmitCommand);
    }

    private void OnCurlImportCloseClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.CurlImport.CancelCommand.Execute(null);
    }

    private void OnExtractPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ExecuteCommand(ViewModel.ExtractDialog.SubmitCommand);
    }

    private void OnExtractCloseClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.ExtractDialog.CancelCommand.Execute(null);
    }

    private void OnConfirmPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.Confirm.ConfirmCommand.Execute(null);
    }

    private void OnConfirmCloseClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.Confirm.CancelCommand.Execute(null);
    }

    private void OnPromptPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.Prompt.ConfirmCommand.Execute(null);
    }

    private void OnPromptCloseClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.Prompt.CancelCommand.Execute(null);
    }

    // ---------- 响应搜索快捷键（Enter 下一个 / Shift+Enter 上一个） ----------

    private void OnResponseSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        var shiftState = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
        var shiftDown = (shiftState & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;
        if (shiftDown)
        {
            if (ViewModel.SearchPreviousCommand.CanExecute(null)) ViewModel.SearchPreviousCommand.Execute(null);
        }
        else
        {
            if (ViewModel.SearchNextCommand.CanExecute(null)) ViewModel.SearchNextCommand.Execute(null);
        }
        e.Handled = true;
    }

    // ---------- 请求项拖拽排序（A-15） ----------

    private void OnDragHandlePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not Button button) return;
        if (button.DataContext is not RequestNodeViewModel node || node.DragDisabled) return;
        if (!node.IsEnabled) return;
        _dragActiveId = node.Id;
        _dragOverId = null;
        button.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnDragHandlePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragActiveId is null) return;
        var point = e.GetCurrentPoint(RootGrid).Position;
        long? over = null;
        foreach (var element in VisualTreeHelper.FindElementsInHostCoordinates(point, RootGrid))
        {
            if (element is FrameworkElement fe && fe.DataContext is RequestNodeViewModel node)
            {
                over = node.Id;
                break;
            }
        }
        _dragOverId = over;
    }

    private void OnDragHandlePointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_dragActiveId is null) return;
        if (sender is UIElement element) element.ReleasePointerCapture(e.Pointer);
        var active = _dragActiveId.Value;
        var over = _dragOverId;
        _dragActiveId = null;
        _dragOverId = null;
        if (over.HasValue && over.Value != active)
        {
            _ = ViewModel.MoveRequestAsync(active, over.Value);
        }
        e.Handled = true;
    }

    private void OnDragHandlePointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _dragActiveId = null;
        _dragOverId = null;
    }
}
