using HunterPie.Core.Client;
using HunterPie.DPS.Config;
using HunterPie.DPS.Services;
using HunterPie.DPS.ViewModels;
using HunterPie.DPS.Views;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows;
using WinForms = System.Windows.Forms;

namespace HunterPie.DPS;

public partial class App : System.Windows.Application
{
    private DpsOverlayConfig? _config;
    private MeterViewModel? _meter;
    private MeterOverlayWindow? _overlayWindow;
    private LiteHotkeyService? _hotkeyService;
    private DpsEngine? _engine;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem? _dragItem;
    private WinForms.ToolStripMenuItem? _visibilityItem;
    private WinForms.ToolStripMenuItem? _previewItem;
    private WinForms.ToolStripMenuItem? _onlySelfItem;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        EnsureSingleInstance();

        _config = DpsOverlayConfig.Load();
        _meter = new MeterViewModel(_config);
        _overlayWindow = new MeterOverlayWindow(_config, _meter);
        _hotkeyService = new LiteHotkeyService();

        var hwndSource = _overlayWindow.EnsureHwndSource();
        _hotkeyService.Setup(hwndSource);
        _hotkeyService.Register(_config.ToggleDragModeHotkey, ToggleDesignMode);
        _hotkeyService.Register(_config.ToggleVisibilityHotkey, ToggleOverlayVisibility);

        _overlayWindow.Show();

        SetupTrayIcon();

        if (e.Args.Contains("--preview", StringComparer.OrdinalIgnoreCase))
            TogglePreview();

        _engine = new DpsEngine(Dispatcher, _config, _meter, _hotkeyService);
        _engine.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _hotkeyService?.Dispose();
        _engine?.Dispose();
        base.OnExit(e);
    }

    private void EnsureSingleInstance()
    {
        Process current = Process.GetCurrentProcess();
        foreach (Process proc in Process.GetProcessesByName(current.ProcessName))
        {
            if (proc.Id != current.Id)
            {
                try { proc.Kill(); } catch { }
            }
        }
    }

    private void SetupTrayIcon()
    {
        string iconPath = ClientInfo.GetPathFor("Icon.ico");
        Icon? icon = File.Exists(iconPath)
            ? new Icon(iconPath)
            : SystemIcons.Application;

        var menu = new WinForms.ContextMenuStrip();

        _dragItem = new WinForms.ToolStripMenuItem($"解锁拖动位置 ({_config!.ToggleDragModeHotkey})", null, (_, _) => ToggleDesignMode());
        _visibilityItem = new WinForms.ToolStripMenuItem($"隐藏/显示悬浮窗 ({_config.ToggleVisibilityHotkey})", null, (_, _) => ToggleOverlayVisibility());
        _previewItem = new WinForms.ToolStripMenuItem("预览模拟数据", null, (_, _) => TogglePreview());
        _onlySelfItem = new WinForms.ToolStripMenuItem("仅显示自己", null, (_, _) => ToggleOnlySelf())
        {
            Checked = _config.ShowOnlySelf
        };

        var widthMenu = new WinForms.ToolStripMenuItem("窗口宽度");
        foreach (int w in new[] { 210, 236, 260, 300 })
        {
            int widthValue = w;
            var item = new WinForms.ToolStripMenuItem($"{widthValue} px", null, (_, _) => SetWidth(widthValue))
            {
                Checked = Math.Abs(_config.Width - widthValue) < 1
            };
            widthMenu.DropDownItems.Add(item);
        }

        var openDirItem = new WinForms.ToolStripMenuItem("打开所在目录", null, (_, _) =>
        {
            Process.Start(new ProcessStartInfo("explorer.exe", ClientInfo.ClientPath) { UseShellExecute = true });
        });

        var exitItem = new WinForms.ToolStripMenuItem("退出", null, (_, _) => Shutdown());

        menu.Items.Add(_dragItem);
        menu.Items.Add(_visibilityItem);
        menu.Items.Add(_previewItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(widthMenu);
        menu.Items.Add(_onlySelfItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(openDirItem);
        menu.Items.Add(exitItem);

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = icon,
            Text = "HunterPie DPS (精简伤害统计)",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => ToggleDesignMode();
    }

    private void ToggleDesignMode()
    {
        if (_meter is null || _config is null)
            return;

        _meter.IsDesignMode = !_meter.IsDesignMode;
        if (_dragItem is not null)
            _dragItem.Checked = _meter.IsDesignMode;
    }

    private void ToggleOverlayVisibility()
    {
        if (_meter is null)
            return;

        _meter.IsOverlayVisible = !_meter.IsOverlayVisible;
        if (_visibilityItem is not null)
            _visibilityItem.Checked = !_meter.IsOverlayVisible;
    }

    private void TogglePreview()
    {
        if (_meter is null)
            return;

        if (_meter.IsPreviewMode)
            _meter.ClearPreview();
        else
            _meter.LoadPreviewSample();

        if (_previewItem is not null)
            _previewItem.Checked = _meter.IsPreviewMode;
    }

    private void ToggleOnlySelf()
    {
        if (_config is null || _meter is null)
            return;

        _config.ShowOnlySelf = !_config.ShowOnlySelf;
        _config.Save();
        _meter.ApplyPlayerDisplayOptions();
        if (_onlySelfItem is not null)
            _onlySelfItem.Checked = _config.ShowOnlySelf;
    }

    private void SetWidth(int width)
    {
        if (_meter is null || _trayIcon?.ContextMenuStrip is null)
            return;

        _meter.Width = width;
        foreach (WinForms.ToolStripItem item in _trayIcon.ContextMenuStrip.Items)
        {
            if (item is WinForms.ToolStripMenuItem menuItem && menuItem.Text == "窗口宽度")
            {
                foreach (WinForms.ToolStripMenuItem sub in menuItem.DropDownItems)
                    sub.Checked = sub.Text == $"{width} px";
            }
        }
    }
}
