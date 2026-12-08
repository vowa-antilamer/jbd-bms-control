using System.Drawing.Drawing2D;

namespace BmsApp;

public class CellGrid : Panel
{
    private int[] _cells = Array.Empty<int>();
    private const int CardHeight = 68;
    private const int Gap = 8;

    public CellGrid()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = Theme.Card;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    public void SetCells(int[] cells)
    {
        _cells = cells ?? Array.Empty<int>();
        UpdateScroll();
        Invalidate();
    }

    private int Columns => Math.Max(1, (ClientSize.Width - Gap) / 300);
    private int Rows => _cells.Length == 0 ? 0 : (int)Math.Ceiling(_cells.Length / (double)Columns);

    private void UpdateScroll()
    {
        AutoScrollMinSize = new Size(0, Rows * (CardHeight + Gap) + Gap);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScroll();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        if (_cells.Length == 0)
        {
            using var f = new Font("Segoe UI", 9);
            using var b = new SolidBrush(Theme.Muted);
            g.DrawString(Loc.T("cells.hint"), f, b, 8, 8);
            return;
        }

        int cols = Columns;
        int cardW = (ClientSize.Width - Gap * (cols + 1)) / cols;
        int min = _cells.Min(), max = _cells.Max();
        double avg = _cells.Average();

        for (int i = 0; i < _cells.Length; i++)
        {
            int col = i % cols, row = i / cols;
            var r = new Rectangle(Gap + col * (cardW + Gap), Gap + row * (CardHeight + Gap), cardW, CardHeight);
            bool isMin = _cells[i] == min, isMax = _cells[i] == max;

            using (var path = Card.Rounded(r, 8))
            {
                using var fill = new SolidBrush(Color.FromArgb(248, 250, 252));
                g.FillPath(fill, path);
                var border = isMax ? Theme.Accent : isMin ? Theme.Amber : Theme.Border;
                using var pen = new Pen(border, isMin || isMax ? 2 : 1);
                g.DrawPath(pen, path);
            }

            using (var numFont = new Font("Segoe UI", 9, FontStyle.Bold))
            using (var numBrush = new SolidBrush(Theme.Muted))
                g.DrawString((i + 1).ToString("00"), numFont, numBrush, r.X + 12, r.Y + 10);

            using (var vFont = new Font("Segoe UI", 14, FontStyle.Bold))
            using (var vBrush = new SolidBrush(Theme.Text))
                g.DrawString($"{_cells[i] / 1000.0:0.000} В", vFont, vBrush, r.X + 44, r.Y + 6);

            int delta = _cells[i] - (int)Math.Round(avg);
            using (var dFont = new Font("Segoe UI", 8))
            using (var dBrush = new SolidBrush(delta == 0 ? Theme.Muted : delta > 0 ? Theme.Green : Theme.Amber))
                g.DrawString($"{(delta >= 0 ? "+" : "")}{delta} мВ", dFont, dBrush, r.X + cardW - 70, r.Y + 12);

            var bar = new Rectangle(r.X + 12, r.Y + 42, cardW - 24, 8);
            using (var bg = new SolidBrush(Color.FromArgb(226, 232, 240)))
            using (var bgPath = Card.Rounded(bar, 4))
                g.FillPath(bg, bgPath);

            double ratio = Math.Clamp((_cells[i] - 3000) / 1200.0, 0.02, 1.0);
            var fillRect = new Rectangle(bar.X, bar.Y, Math.Max(4, (int)(bar.Width * ratio)), bar.Height);
            var color = _cells[i] < 3300 ? Theme.Red : _cells[i] < 3550 ? Theme.Amber : Theme.Green;
            using (var fb = new SolidBrush(color))
            using (var fbPath = Card.Rounded(fillRect, 4))
                g.FillPath(fb, fbPath);

            if (isMax || isMin)
            {
                string tag = isMax ? "max" : "min";
                using var tf = new Font("Segoe UI", 7);
                using var tb = new SolidBrush(isMax ? Theme.Accent : Theme.Amber);
                g.DrawString(tag, tf, tb, r.X + 12, r.Y + 52);
            }
        }
    }
}
