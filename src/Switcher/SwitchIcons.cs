// The app icons and the close button on top of the switcher's pictures. Windows draws live pictures over everything
// in their own window, so what belongs on top of them needs another one. Clicks go through to the switcher.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

class SwitchIcons : Form
{
    const int Tile = 46, Chosen = 54, Inset = 7; // at 100%

    readonly LayeredSurface surface;

    public Func<IntPtr, Bitmap> IconOf;

    public SwitchIcons(Form under)
    {
        Text = "Desk window switcher icons";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Owner = under; // stays right above it
        surface = new LayeredSurface(Handle);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var setup = base.CreateParams;
            setup.ExStyle |= 0x08000000 | Native.WS_EX_TOOLWINDOW | 0x8 | Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT;
            return setup;
        }
    }

    // close: where the close button goes, or empty. solid: how much of it all shows, from 0 to 1.
    public void Draw(List<SwitchCard> cards, Rectangle area, float scale, Color glass, Rectangle close, bool overClose, float solid)
    {
        var g = surface.Canvas(area.Size);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (solid > 0)
        {
            foreach (var card in cards) DrawIcon(g, card, scale, glass, solid);
            if (!close.IsEmpty) DrawClose(g, close, scale, overClose, solid);
        }
        surface.ShowAt(area.Location);
        if (!Visible) Show();
    }

    // In the middle of the picture's lower edge, half on it.
    void DrawIcon(Graphics g, SwitchCard card, float scale, Color glass, float solid)
    {
        var icon = IconOf(card.Window);
        if (icon == null) return;
        float size = (Tile + (Chosen - Tile) * card.Lift) * scale;
        var tile = new RectangleF(card.Drawn.X + (card.Drawn.Width - size) / 2, card.Drawn.Bottom - size * .55f, size, size);
        using (var shape = DockPainter.Rounded(tile, size * .26f))
        using (var fill = new SolidBrush(Faded(Lighter(glass), solid)))
        using (var rim = new Pen(Faded(Color.FromArgb(70, 255, 255, 255), solid), scale))
        {
            g.FillPath(fill, shape);
            g.DrawPath(rim, shape);
        }
        float inset = Inset * scale;
        var place = Rectangle.Round(RectangleF.Inflate(tile, -inset, -inset));
        using (var fade = new System.Drawing.Imaging.ImageAttributes())
        {
            fade.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = solid });
            g.DrawImage(icon, place, 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, fade);
        }
    }

    static void DrawClose(Graphics g, Rectangle close, float scale, bool over, float solid)
    {
        var red = Color.FromArgb(196, 43, 28); // as on Windows' own close buttons
        using (var fill = new SolidBrush(Faded(over ? red : Color.FromArgb(215, 24, 28, 32), solid)))
        using (var pen = new Pen(Faded(Color.White, solid), 1.5f * scale))
        {
            g.FillEllipse(fill, close);
            var cross = RectangleF.Inflate(close, -close.Width * .34f, -close.Height * .34f);
            g.DrawLine(pen, cross.Left, cross.Top, cross.Right, cross.Bottom);
            g.DrawLine(pen, cross.Right, cross.Top, cross.Left, cross.Bottom);
        }
    }

    static Color Faded(Color color, float solid) { return Color.FromArgb((int)(color.A * solid), color); }

    static Color Lighter(Color color)
    {
        return Color.FromArgb(Math.Min(255, color.R + 14), Math.Min(255, color.G + 14), Math.Min(255, color.B + 14));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) surface.Dispose();
        base.Dispose(disposing);
    }
}
