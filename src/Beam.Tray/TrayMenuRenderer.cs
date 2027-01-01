using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Beam.Tray;

/// <summary>
/// Gives the tray menu the Windows 11 look: rounded corners, roomy rows, a soft rounded
/// highlight, and the colours of Beam's own windows in light and dark. In high contrast the
/// system colours are used instead.
/// </summary>
internal sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly record struct Palette(Color Back, Color Hover, Color Line, Color Text, Color Muted, Color HoverText);

    private static readonly Palette Light = new(
        Color.FromArgb(0xF9, 0xF9, 0xF9), Color.FromArgb(0xEC, 0xEC, 0xEC), Color.FromArgb(0xE0, 0xE0, 0xE0),
        Color.FromArgb(0x1B, 0x1B, 0x1B), Color.FromArgb(0x6E, 0x6E, 0x6E), Color.FromArgb(0x1B, 0x1B, 0x1B));

    private static readonly Palette Dark = new(
        Color.FromArgb(0x2C, 0x2C, 0x2C), Color.FromArgb(0x3D, 0x3D, 0x3D), Color.FromArgb(0x45, 0x45, 0x45),
        Color.White, Color.FromArgb(0xA0, 0xA0, 0xA0), Color.White);

    // Read on every use: the user can switch themes while Beam runs.
    private static Palette Colors =>
        SystemInformation.HighContrast
            ? new Palette(SystemColors.Menu, SystemColors.Highlight, SystemColors.MenuText,
                SystemColors.MenuText, SystemColors.GrayText, SystemColors.HighlightText)
        : Application.IsDarkModeEnabled ? Dark
        : Light;

    private static bool HasRoundedCorners => Environment.OSVersion.Version.Build >= 22000;

    private TrayMenuRenderer() => RoundedEdges = false;

    internal static void Attach(ToolStripDropDownMenu menu)
    {
        menu.ShowImageMargin = true; // the column the tick is drawn in
        menu.ShowCheckMargin = false;
        menu.Renderer = new TrayMenuRenderer();
        menu.HandleCreated += (_, _) => RoundCorners(menu);
        menu.Opening += (_, _) => Measure(menu);
        Measure(menu);
    }

    /// <summary>Sizes the rows for the menu's own DPI, which can change between two openings.</summary>
    private static void Measure(ToolStripDropDownMenu menu)
    {
        int side = menu.LogicalToDeviceUnits(16);
        menu.ImageScalingSize = new Size(side, side);
        menu.BackColor = Colors.Back;

        int gap = menu.LogicalToDeviceUnits(4);
        var row = new Padding(gap, gap, 3 * gap, gap);
        foreach (ToolStripMenuItem item in menu.Items.OfType<ToolStripMenuItem>())
        {
            item.Padding = row;
            item.Margin = Padding.Empty;
        }

        if (menu.Items.Count > 0)
        {
            // Keep the first and last highlight clear of the rounded corners.
            menu.Items[0].Margin = new Padding(0, gap, 0, menu.Items[0].Margin.Bottom);
            menu.Items[^1].Margin = new Padding(0, menu.Items[^1].Margin.Top, 0, gap);
        }
    }

    private static void RoundCorners(ToolStripDropDownMenu menu)
    {
        if (HasRoundedCorners)
        {
            const int cornerPreference = 33; // DWMWA_WINDOW_CORNER_PREFERENCE
            int round = 2;                   // DWMWCP_ROUND
            _ = DwmSetWindowAttribute(menu.Handle, cornerPreference, ref round, sizeof(int));
        }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(Colors.Back);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (HasRoundedCorners)
        {
            return; // Windows draws the edge and shadow along the rounded corners
        }

        using var pen = new Pen(Colors.Line);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    /// <summary>No shaded strip: the tick sits on the plain menu background.</summary>
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled)
        {
            return;
        }

        int inset = e.ToolStrip!.LogicalToDeviceUnits(4);
        int radius = e.ToolStrip.LogicalToDeviceUnits(4);
        var box = new Rectangle(inset, 1, e.ToolStrip.Width - e.Item.Bounds.X - 2 * inset, e.Item.Height - 2);
        using var brush = new SolidBrush(Colors.Hover);
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(box, new Size(2 * radius, 2 * radius));
        DrawSmooth(e.Graphics, g => g.FillPath(brush, path));
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Colors.Line);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 0, y, e.Item.Width, y);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // WinForms draws the shortcut hint as a second text on the same item.
        bool isShortcut = e.Item is ToolStripMenuItem { ShortcutKeyDisplayString: { Length: > 0 } hint } && e.Text == hint;
        e.TextColor = ForegroundOf(e.Item, muted: isShortcut);
        // The padding pushes the stock text off centre, and the base class repaints disabled
        // text in its own grey, so draw it here over the full height of the row.
        int shift = e.Item.Owner!.LogicalToDeviceUnits(4); // room for the tick
        var row = new Rectangle(e.TextRectangle.X + shift, 0, e.TextRectangle.Width, e.Item.Height);
        TextFormatFlags format = (e.TextFormat & ~TextFormatFlags.Bottom) | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, row, e.TextColor, format);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        ToolStripItem item = e.Item!;
        float size = item.Owner!.LogicalToDeviceUnits(4);
        float x = item.Owner.Width - item.Bounds.X - 4 * size;
        float y = item.Height / 2f;
        DrawLine(e.Graphics, item, new PointF(x, y - size), new PointF(x + size, y), new PointF(x, y + size));
    }

    /// <summary>The stock tick is a small fixed bitmap, which is clipped on high-DPI displays.</summary>
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        float unit = e.ToolStrip!.LogicalToDeviceUnits(10) / 10f;
        float x = 7 * unit;
        float y = e.Item.Height / 2f;
        DrawLine(e.Graphics, e.Item, new PointF(x, y), new PointF(x + 3 * unit, y + 3 * unit), new PointF(x + 8.5f * unit, y - 3.5f * unit));
    }

    private static Color ForegroundOf(ToolStripItem item, bool muted)
    {
        Palette colors = Colors;
        return !item.Enabled ? colors.Muted
            : item.Selected ? colors.HoverText
            : muted ? colors.Muted
            : colors.Text;
    }

    private static void DrawLine(Graphics graphics, ToolStripItem item, params PointF[] points)
    {
        using var pen = new Pen(ForegroundOf(item, muted: false), item.Owner!.LogicalToDeviceUnits(14) / 10f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        DrawSmooth(graphics, g => g.DrawLines(pen, points));
    }

    private static void DrawSmooth(Graphics graphics, Action<Graphics> draw)
    {
        SmoothingMode previous = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        draw(graphics);
        graphics.SmoothingMode = previous;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
