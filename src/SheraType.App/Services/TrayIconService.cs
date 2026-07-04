using System.Windows;
using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace SheraType.App.Services;

internal sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly System.Drawing.Icon _icon;
    private readonly Forms.ToolStripMenuItem _toggleItem;

    public TrayIconService(Action showMain, Action showSearch, Action toggleEnabled, Func<bool> isEnabled, Action exit)
    {
        var menu = CreateContextMenu();
        menu.Items.Add(CreateMenuItem("打开 SheraType", (_, _) => showMain()));
        menu.Items.Add(CreateMenuItem("搜索片段", (_, _) => showSearch()));
        _toggleItem = CreateMenuItem("关闭扩展", (_, _) => toggleEnabled());
        menu.Items.Add(_toggleItem);
        menu.Items.Add(CreateSeparator());
        menu.Items.Add(CreateMenuItem("退出", (_, _) => exit()));
        menu.Opening += (_, _) => UpdateToggleItem(isEnabled());
        menu.Opened += (_, _) => ApplyRoundedRegion(menu);
        menu.SizeChanged += (_, _) => ApplyRoundedRegion(menu);

        _icon = LoadAppIcon();
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "SheraType - 本地快捷短语",
            Icon = _icon,
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => showMain();
    }

    private void UpdateToggleItem(bool isEnabled)
    {
        _toggleItem.Text = isEnabled ? "关闭扩展" : "开启扩展";
        _toggleItem.ForeColor = Colors.Ink;
    }

    public void ShowBalloon(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(1600);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }

    private static System.Drawing.Icon LoadAppIcon()
    {
        var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/AppIcon.ico"));
        if (streamInfo?.Stream is null)
        {
            return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
        }

        using var stream = streamInfo.Stream;
        using var icon = new System.Drawing.Icon(stream);
        return (System.Drawing.Icon)icon.Clone();
    }

    private static Forms.ContextMenuStrip CreateContextMenu()
    {
        return new Forms.ContextMenuStrip
        {
            AutoSize = true,
            BackColor = Colors.Surface,
            ForeColor = Colors.Ink,
            Font = CreateMenuFont(),
            Padding = new Forms.Padding(6),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            DropShadowEnabled = true,
            Renderer = new ModernTrayMenuRenderer()
        };
    }

    private static Forms.ToolStripMenuItem CreateMenuItem(string text, EventHandler onClick)
    {
        return new Forms.ToolStripMenuItem(text, null, onClick)
        {
            AutoSize = false,
            Size = new System.Drawing.Size(176, 34),
            Padding = new Forms.Padding(12, 0, 12, 0),
            Margin = new Forms.Padding(2),
            BackColor = Colors.Surface,
            ForeColor = Colors.Ink,
            Font = CreateMenuFont()
        };
    }

    private static Forms.ToolStripSeparator CreateSeparator()
    {
        return new Forms.ToolStripSeparator
        {
            AutoSize = false,
            Size = new System.Drawing.Size(176, 9),
            Margin = new Forms.Padding(2, 3, 2, 3)
        };
    }

    private static System.Drawing.Font CreateMenuFont()
    {
        try
        {
            return new System.Drawing.Font("Segoe UI Variable Text", 9.2f, System.Drawing.FontStyle.Regular, GraphicsUnit.Point);
        }
        catch
        {
            return new System.Drawing.Font("Segoe UI", 9.2f, System.Drawing.FontStyle.Regular, GraphicsUnit.Point);
        }
    }

    private static void ApplyRoundedRegion(Forms.ToolStripDropDown menu)
    {
        if (menu.Width <= 0 || menu.Height <= 0) return;
        using var path = CreateRoundedRectangle(new Rectangle(0, 0, menu.Width, menu.Height), 9);
        menu.Region?.Dispose();
        menu.Region = new Region(path);
    }

    private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter - 1, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter - 1, bounds.Bottom - diameter - 1, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter - 1, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static class Colors
    {
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);
        public static readonly Color Ink = Color.FromArgb(24, 27, 32);
        public static readonly Color Muted = Color.FromArgb(96, 105, 118);
        public static readonly Color Line = Color.FromArgb(225, 229, 234);
        public static readonly Color Active = Color.FromArgb(29, 95, 209);
        public static readonly Color ActiveSoft = Color.FromArgb(238, 245, 255);
        public static readonly Color ActiveLine = Color.FromArgb(188, 211, 255);
    }

    private sealed class ModernTrayMenuRenderer : Forms.ToolStripProfessionalRenderer
    {
        public ModernTrayMenuRenderer() : base(new ModernColorTable())
        {
            RoundedEdges = true;
        }

        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(Colors.Surface);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Colors.Line);
            var rect = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedRectangle(rect, 9);
            e.Graphics.DrawPath(pen, path);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            var rect = new Rectangle(3, 1, item.Width - 6, item.Height - 2);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            if (item.Selected && item.Enabled)
            {
                using var fill = new SolidBrush(Colors.ActiveSoft);
                using var border = new Pen(Colors.ActiveLine);
                using var path = CreateRoundedRectangle(rect, 7);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
                return;
            }

            using var clear = new SolidBrush(Colors.Surface);
            e.Graphics.FillRectangle(clear, 0, 0, item.Width, item.Height);
        }

        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            var y = e.Item.Height / 2;
            using var pen = new Pen(Colors.Line);
            e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled
                ? e.Item.Selected ? Colors.Active : e.Item.ForeColor
                : Colors.Muted;
            e.TextRectangle = new Rectangle(e.TextRectangle.Left + 2, e.TextRectangle.Top, e.TextRectangle.Width, e.TextRectangle.Height);
            base.OnRenderItemText(e);
        }
    }

    private sealed class ModernColorTable : Forms.ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Colors.Surface;
        public override Color ImageMarginGradientBegin => Colors.Surface;
        public override Color ImageMarginGradientMiddle => Colors.Surface;
        public override Color ImageMarginGradientEnd => Colors.Surface;
        public override Color MenuBorder => Colors.Line;
        public override Color MenuItemBorder => Colors.ActiveLine;
        public override Color MenuItemSelected => Colors.ActiveSoft;
        public override Color MenuItemSelectedGradientBegin => Colors.ActiveSoft;
        public override Color MenuItemSelectedGradientEnd => Colors.ActiveSoft;
        public override Color SeparatorDark => Colors.Line;
        public override Color SeparatorLight => Colors.Surface;
    }
}
