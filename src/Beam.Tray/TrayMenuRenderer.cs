using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Beam.Tray;

/// <summary>
/// Draws the menu's tick as a line in the text colour. The stock tick is a small fixed bitmap
/// in a box: it is clipped on high-DPI displays and hard to see in dark mode.
/// </summary>
internal sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
{
    /// <summary>Gives the tick column the size of a small icon at the menu's own DPI.</summary>
    internal static void Attach(ContextMenuStrip menu)
    {
        menu.ShowImageMargin = true; // the column the tick is drawn in
        menu.ShowCheckMargin = false;
        menu.Renderer = new TrayMenuRenderer();
        ScaleTickColumn(menu);
    }

    internal static void ScaleTickColumn(ContextMenuStrip menu)
    {
        int side = menu.LogicalToDeviceUnits(16);
        menu.ImageScalingSize = new Size(side, side);
    }

    /// <summary>No shaded strip: the tick sits on the plain menu background.</summary>
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Rectangle box = e.ImageRectangle;
        using var pen = new Pen(e.Item.Enabled ? e.Item.ForeColor : SystemColors.GrayText, box.Width / 11f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        SmoothingMode previous = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.DrawLines(pen,
        [
            new PointF(box.Left + box.Width * 0.12f, box.Top + box.Height * 0.53f),
            new PointF(box.Left + box.Width * 0.30f, box.Top + box.Height * 0.71f),
            new PointF(box.Left + box.Width * 0.64f, box.Top + box.Height * 0.33f),
        ]);
        e.Graphics.SmoothingMode = previous;
    }
}
