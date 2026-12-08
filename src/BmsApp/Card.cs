using System.Drawing.Drawing2D;

namespace BmsApp;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(241, 245, 249);
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Accent = Color.FromArgb(2, 132, 199);
    public static readonly Color Green = Color.FromArgb(22, 163, 74);
    public static readonly Color Amber = Color.FromArgb(217, 119, 6);
    public static readonly Color Red = Color.FromArgb(220, 38, 38);
}

public class Card : Panel
{
    public string Title = "";
    public string Value = "—";
    public string Unit = "";
    public Color Accent = Theme.Accent;

    public Card()
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    public void Set(string value, string unit = "")
    {
        Value = value;
        Unit = unit;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Rounded(r, 10))
        {
            using var fill = new SolidBrush(Theme.Card);
            g.FillPath(fill, path);
            using var pen = new Pen(Theme.Border);
            g.DrawPath(pen, path);
        }
        using (var ab = new SolidBrush(Accent))
            g.FillRectangle(ab, 1, 14, 4, Height - 28);

        using var tf = new Font("Segoe UI", 9);
        using var tb = new SolidBrush(Theme.Muted);
        g.DrawString(Title, tf, tb, 16, 12);

        using var vf = new Font("Segoe UI", 19, FontStyle.Bold);
        using var vb = new SolidBrush(Theme.Text);
        g.DrawString(Value, vf, vb, 14, 34);

        if (!string.IsNullOrEmpty(Unit))
        {
            var size = g.MeasureString(Value, vf);
            using var uf = new Font("Segoe UI", 9);
            g.DrawString(Unit, uf, tb, 14 + size.Width - 6, 50);
        }
    }

    internal static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

public class Section : Panel
{
    public string Title = "";
    public Section()
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        Padding = new Padding(14, 42, 14, 14);
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Card.Rounded(r, 10))
        {
            using var fill = new SolidBrush(Theme.Card);
            g.FillPath(fill, path);
            using var pen = new Pen(Theme.Border);
            g.DrawPath(pen, path);
        }
        using var f = new Font("Segoe UI", 10, FontStyle.Bold);
        using var b = new SolidBrush(Theme.Text);
        g.DrawString(Title, f, b, 16, 12);
        base.OnPaint(e);
    }
}
