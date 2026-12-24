using System;
using System.Drawing;
using System.Windows.Forms;

namespace WhaleFocus.Services;

/// <summary>Small system-tray companion so the frameless widget can be recalled at any time.</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _visibilityItem;
    private readonly ToolStripMenuItem _toggleTimerItem;
    private readonly ToolStripMenuItem _muteItem;
    private readonly ToolStripMenuItem _topmostItem;
    private readonly ToolStripMenuItem _exitItem;
    private bool _windowVisible = true;
    private bool _disposed;

    public event Action? ShowRequested;
    public event Action? HideRequested;
    public event Action? ToggleTimerRequested;
    public event Action? ToggleMuteRequested;
    public event Action? ToggleTopmostRequested;
    public event Action? ExitRequested;
    public event Action? MenuOpening;

    public TrayService(Icon icon)
    {
        _menu = new ContextMenuStrip { ShowImageMargin = false };

        _visibilityItem = new ToolStripMenuItem("隐藏到托盘");
        _visibilityItem.Click += (_, _) =>
        {
            if (_windowVisible) HideRequested?.Invoke();
            else ShowRequested?.Invoke();
        };

        _toggleTimerItem = new ToolStripMenuItem("开始计时");
        _toggleTimerItem.Font = new Font(_toggleTimerItem.Font, FontStyle.Bold);
        _toggleTimerItem.Click += (_, _) => ToggleTimerRequested?.Invoke();

        _muteItem = new ToolStripMenuItem("静音提示音");
        _muteItem.Click += (_, _) => ToggleMuteRequested?.Invoke();

        _topmostItem = new ToolStripMenuItem("窗口置顶");
        _topmostItem.Click += (_, _) => ToggleTopmostRequested?.Invoke();

        _exitItem = new ToolStripMenuItem("退出鲸鱼专注");
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.AddRange(new ToolStripItem[]
        {
            _visibilityItem,
            _toggleTimerItem,
            new ToolStripSeparator(),
            _muteItem,
            _topmostItem,
            new ToolStripSeparator(),
            _exitItem,
        });
        _menu.Opening += (_, _) => MenuOpening?.Invoke();

        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "鲸鱼专注 · 桌面提醒",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowRequested?.Invoke();
        };
    }

    public void UpdateContent(bool windowVisible, string toggleText, bool muted, bool topmost, string tooltip)
    {
        if (_disposed) return;
        _windowVisible = windowVisible;
        _visibilityItem.Text = windowVisible ? "隐藏到托盘" : "显示鲸鱼专注";
        _toggleTimerItem.Text = toggleText;
        _toggleTimerItem.Enabled = toggleText != "休息中";
        _muteItem.Checked = muted;
        _muteItem.Text = muted ? "已静音（点击恢复声音）" : "静音提示音";
        _topmostItem.Checked = topmost;
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
    }

    public void ShowBalloon(string title, string text)
    {
        if (_disposed) return;
        try { _notifyIcon.ShowBalloonTip(2400, title, text, ToolTipIcon.None); }
        catch { /* notifications can be disabled by the system */ }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }
}
