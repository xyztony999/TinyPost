using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared;
using TinyPost.App.Shared.ViewModels;
using TinyPost.Avalonia.Services;

namespace TinyPost.Avalonia;

public sealed partial class MainWindow : Window
{
    private bool _syncingTimeout;
    private long? _dragActiveId;
    private long? _dragOverId;

    public MainWindow()
    {
        ViewModel = TinyPostApp.CreateDefaultViewModel(new FileDialogService(this), new ClipboardService(this));
        InitializeComponent();
        DataContext = ViewModel;

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.ExitRequested += (_, _) => Close();
        Opened += OnOpened;
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    public MainViewModel ViewModel { get; }

    private void OnOpened(object? sender, EventArgs e)
    {
        SyncTimeoutBoxFromViewModel();
        _ = ViewModel.InitializeAsync();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.TimeoutSeconds))
        {
            SyncTimeoutBoxFromViewModel();
        }
        else if (e.PropertyName == nameof(MainViewModel.Modal))
        {
            FocusActiveModal();
        }
    }

    private void SyncTimeoutBoxFromViewModel()
    {
        var target = (decimal)ViewModel.TimeoutSeconds;
        if (TimeoutBox.Value == target) return;
        _syncingTimeout = true;
        try
        {
            TimeoutBox.Value = target;
        }
        finally
        {
            _syncingTimeout = false;
        }
    }

    private void OnTimeoutValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_syncingTimeout || !ViewModel.IsInitialized) return;
        if (e.NewValue is not decimal value) return;
        var seconds = (int)Math.Round(value);
        if (seconds < 1) seconds = 1;
        if (seconds > 300) seconds = 300;
        if (TimeoutBox.Value != seconds)
        {
            _syncingTimeout = true;
            try
            {
                TimeoutBox.Value = seconds;
            }
            finally
            {
                _syncingTimeout = false;
            }
        }
        if (seconds != ViewModel.TimeoutSeconds)
        {
            ViewModel.UpdateTimeoutSecondsFromUi(seconds);
        }
    }

    private void FocusActiveModal()
    {
        Control? panel = ViewModel.Modal switch
        {
            ActiveModal.EnvEditor => EnvPanel,
            ActiveModal.CurlImport => CurlPanel,
            ActiveModal.Extract => ExtractPanel,
            ActiveModal.Confirm => ConfirmPanel,
            ActiveModal.Prompt => PromptPanel,
            _ => null,
        };
        if (panel is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                var first = panel.GetVisualDescendants()
                    .OfType<TextBox>()
                    .FirstOrDefault(t => t.IsEffectivelyVisible && t.IsEnabled);
                first?.Focus();
            }
            catch
            {
                // 焦点管理失败不影响功能
            }
        });
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (ctrl && e.Key == Key.Enter)
        {
            e.Handled = true;
            if (ViewModel.HandleCtrlEnterCommand.CanExecute(null)) ViewModel.HandleCtrlEnterCommand.Execute(null);
            return;
        }
        if (ctrl && e.Key == Key.S)
        {
            e.Handled = true;
            if (ViewModel.HandleCtrlSCommand.CanExecute(null)) ViewModel.HandleCtrlSCommand.Execute(null);
            return;
        }
        if (e.Key == Key.Escape && ViewModel.IsAnyModalOpen)
        {
            e.Handled = true;
            if (ViewModel.HandleEscapeCommand.CanExecute(null)) ViewModel.HandleEscapeCommand.Execute(null);
        }
    }

    private void OnResponseSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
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

    private void OnDragHandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Button button) return;
        if (button.DataContext is not RequestNodeViewModel node || node.DragDisabled) return;
        if (!node.IsEnabled) return;
        _dragActiveId = node.Id;
        _dragOverId = null;
        e.Pointer.Capture(button);
        e.Handled = true;
    }

    private void OnDragHandlePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragActiveId is null) return;
        var point = e.GetPosition(RootGrid);
        long? over = null;
        var hit = RootGrid.InputHitTest(point) as Visual;
        while (hit is not null)
        {
            if (hit is Control control && control.DataContext is RequestNodeViewModel node)
            {
                over = node.Id;
                break;
            }
            hit = hit.GetVisualParent();
        }
        _dragOverId = over;
    }

    private void OnDragHandlePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragActiveId is null) return;
        e.Pointer.Capture(null);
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

    private void OnDragHandlePointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _dragActiveId = null;
        _dragOverId = null;
    }
}
