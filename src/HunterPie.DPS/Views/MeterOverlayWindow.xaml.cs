using HunterPie.DPS.Config;
using HunterPie.DPS.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace HunterPie.DPS.Views;

public partial class MeterOverlayWindow : Window
{
    private readonly DpsOverlayConfig _config;
    private readonly MeterViewModel _viewModel;
    private readonly DispatcherTimer _topmostTimer;
    private nint _hwnd;

    public MeterOverlayWindow(DpsOverlayConfig config, MeterViewModel viewModel)
    {
        _config = config;
        _viewModel = viewModel;
        DataContext = _viewModel;

        InitializeComponent();

        Left = _config.Left;
        Top = _config.Top;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        // Lightweight 1.5s topmost check instead of per-frame CompositionTarget.Rendering.
        _topmostTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };
        _topmostTimer.Tick += (_, _) => EnsureTopMost();
    }

    public HwndSource EnsureHwndSource()
    {
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        return HwndSource.FromHwnd(_hwnd)!;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        ApplyWindowFlags();
        _topmostTimer.Start();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _topmostTimer.Stop();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnClosing(e);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_viewModel.IsDesignMode)
            return;

        double step = 0.05 * (e.Delta > 0 ? 1 : -1);
        if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
            _viewModel.Opacity += step;
        else
            _viewModel.Scale += step;
    }

    private void DragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_viewModel.IsDesignMode || e.LeftButton != MouseButtonState.Pressed)
            return;

        DragMove();
        _config.Left = Left;
        _config.Top = Top;
        _config.Save();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MeterViewModel.IsDesignMode))
            ApplyWindowFlags();
    }

    private void ApplyWindowFlags()
    {
        if (_hwnd == nint.Zero)
            return;

        uint current = NativeWindowApi.GetWindowLong(_hwnd, NativeWindowApi.GWL_EXSTYLE);
        uint updated = _viewModel.IsDesignMode
            ? (current | NativeWindowApi.WINDOW_FLAGS) & ~NativeWindowApi.WS_EX_TRANSPARENT
            : current | NativeWindowApi.CLICK_THROUGH_FLAGS;

        NativeWindowApi.SetWindowLong(_hwnd, NativeWindowApi.GWL_EXSTYLE, updated);
    }

    private void EnsureTopMost()
    {
        if (_hwnd == nint.Zero || !_viewModel.ShouldShowMeter || _viewModel.IsDesignMode)
            return;

        NativeWindowApi.SetWindowPos(_hwnd, -1, 0, 0, 0, 0, NativeWindowApi.DEFAULT_FLAGS);
    }
}

file static class NativeWindowApi
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern uint GetWindowLong(nint hwnd, int index);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern uint SetWindowLong(nint hwnd, int index, uint style);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern bool SetWindowPos(nint hWnd, int hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    public const int GWL_EXSTYLE = -20;
    public const uint WS_EX_TOPMOST = 0x8;
    public const uint WS_EX_TRANSPARENT = 0x20;
    public const uint WS_EX_TOOLWINDOW = 0x80;
    public const uint WS_EX_NOACTIVATE = 0x08000000;

    public const uint WINDOW_FLAGS = WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
    public const uint CLICK_THROUGH_FLAGS = WINDOW_FLAGS | WS_EX_TRANSPARENT;

    public const uint DEFAULT_FLAGS = 0x0040 | 0x0002 | 0x0001 | 0x0010;
}
