using System.Drawing.Drawing2D;
using Felt;

namespace OasisBackgammon;

internal sealed class FeltBoard : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Position State { get; set; } = new();
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal HashSet<int> Sources { get; set; } = [];
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal HashSet<int> Targets { get; set; } = [];
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Selected { get; set; } = -1;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Step? LastStep { get; set; }
    internal Color MoveColor => LastStep?.Die switch
    {
        1 or 4 => Color.FromArgb(255, 218, 75),
        2 or 5 => Color.FromArgb(97, 231, 255),
        _ => Color.FromArgb(255, 160, 205)
    };
    public event Action<int>? Pick;

    // 描画とクリック判定は同じ論理座標を参照する。
    private static Rectangle Area(int point)
    {
        if (point == 25) return new(385, 24, 46, 528);
        if (point == 0) return new(805, 24, 62, 528);
        int column = point <= 12 ? 12 - point : point - 13;
        return new(24 + 60 * column + (column >= 6 ? 48 : 0), point <= 12 ? 315 : 24, 60, 237);
    }

    public FeltBoard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "バックギャモン盤";
    }

    internal int PointAt(Point mouse)
    {
        Point p = new(mouse.X * 888 / Width, mouse.Y * 576 / Height);
        for (int i = 0; i <= 25; i++)
            if (Area(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = PointAt(e.Location);
        Cursor = Sources.Contains(i) || Targets.Contains(i) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Pick?.Invoke(PointAt(e.Location));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.ScaleTransform(Width / 888f, Height / 576f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var wood = new LinearGradientBrush(new Rectangle(0, 0, 888, 576),
            Color.FromArgb(103, 64, 46), Color.FromArgb(54, 30, 29), 84);
        using var felt = new LinearGradientBrush(new Rectangle(0, 0, 888, 576),
            Color.FromArgb(25, 99, 89), Color.FromArgb(10, 57, 58), 82);
        g.FillRectangle(wood, 0, 0, 888, 576);
        g.FillRectangle(felt, 24, 24, 768, 528);
        g.FillRectangle(wood, Area(25));
        using var rail = new Pen(Color.FromArgb(199, 151, 97), 2);
        g.DrawRectangle(rail, 7, 7, 874, 562);
        g.DrawRectangle(rail, 22, 23, 771, 530);
        using var sand = new SolidBrush(Color.FromArgb(227, 204, 163));
        using var rust = new SolidBrush(Color.FromArgb(183, 96, 68));
        using var highlight = new SolidBrush(Color.FromArgb(255, 225, 100));
        using var marker = new Pen(highlight, 4);
        using var active = new Pen(Color.FromArgb(94, 255, 210), 4);
        using var small = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var large = new Font("Yu Gothic UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        void Write(string label, int x, int y, Brush color, Font? font = null) =>
            g.DrawString(label, font ?? small, color, x, y, centered);

        void Stack(int x, int y, int direction, int n)
        {
            int count = Math.Abs(n);
            if (count == 0) return;
            bool blue = n > 0;
            for (int j = 0; j < Math.Min(count, 5); j++)
            {
                int cy = y + j * direction * 42;
                var disk = new Rectangle(x - 21, cy - 21, 42, 42);
                g.FillEllipse(Brushes.Black, disk.X + 1, disk.Y + 3, 42, 42);
                using var face = new LinearGradientBrush(disk, blue ? Color.FromArgb(107, 199, 255) : Color.FromArgb(255, 226, 147),
                    blue ? Color.FromArgb(28, 95, 185) : Color.FromArgb(214, 111, 19), 80);
                g.FillEllipse(face, disk);
                g.DrawEllipse(blue ? Pens.LightCyan : Pens.LemonChiffon, disk);
                g.DrawEllipse(blue ? Pens.RoyalBlue : Pens.Peru, x - 16, cy - 16, 32, 32);
                if (j == 4 && count > 5) Write(count.ToString(), x, cy, Brushes.Black, large);
            }
        }

        for (int i = 1; i <= 24; i++)
        {
            var r = Area(i);
            int x = r.X + 30, dir = i <= 12 ? -1 : 1, y = i <= 12 ? 552 : 24;
            g.FillPolygon(i % 2 == 0 ? sand : rust, new Point[] {
                new(x - 28, y), new(x + 28, y), new(x, y + dir * 212) });
            Write(i.ToString(), x, y - dir * 12, Brushes.White);
            Stack(x, y + dir * 26, dir, State[i]);
            if (Sources.Contains(i)) g.DrawEllipse(active, x - 24, y + dir * 26 - 24, 48, 48);
        }

        Stack(408, 50, 1, -State.AmberBar);
        Stack(408, 526, -1, State.BlueBar);
        Write("BAR", 408, 287, sand);
        Write("琥珀", 836, 57, sand, large);
        Write("青", 836, 451, Brushes.LightSkyBlue, large);
        Write("上がり", 836, 288, Brushes.White, large);
        foreach (bool blue in new[] { false, true })
        {
            int off = State.Off(blue);
            Write($"{off}/15", 836, blue ? 482 : 88, Brushes.White, large);
            for (int j = 0; j < off; j++)
                g.FillRectangle(blue ? Brushes.DeepSkyBlue : Brushes.Orange, 814, blue ? 425 - 7*j : 116 + 7*j, 44, 5);
        }
        if (Sources.Contains(25)) g.DrawRectangle(active, Area(25));
        if (Selected >= 0) g.DrawRectangle(marker, Area(Selected));
        foreach (int point in Targets)
        {
            var r = Area(point);
            g.DrawRectangle(marker, r);
            int x = r.X + r.Width / 2;
            int y = point == 0 ? 332 : point <= 12 ? 332 : 244;
            g.FillEllipse(highlight, x - 14, y - 14, 28, 28);
            Write(point == 0 ? "上" : point.ToString(), x, y, Brushes.Black);
        }
        if (LastStep is Step step)
        {
            // 駒の枚数が変わっても、矢印の両端は同じ番号を指す。
            static Point End(int point) => point switch
            {
                25 => new(408, 239),
                0 => new(836, 244),
                _ => new(Area(point).X + 30, point <= 12 ? 332 : 244)
            };
            using var accent = new SolidBrush(MoveColor);
            using var outline = new Pen(Color.FromArgb(36, 31, 24), 9);
            using var arrow = new Pen(accent, 5);
            // 琥珀は 12→13 で段を移る。上がりの余り目には架空のマスを描かない。
            int start = step.From == 25 ? 0 : step.From;
            int finish = step.To == 0 ? 25 : step.To;
            var from = End(step.From);
            g.FillEllipse(accent, from.X - 8, from.Y - 8, 16, 16);
            for (int number = start + 1; number <= finish; number++)
            {
                var to = End(number == 25 ? 0 : number);
                g.DrawLine(outline, from, to);
                g.DrawLine(arrow, from, to);
                if (number == finish)
                {
                    var angle = Math.Atan2(to.Y - from.Y, to.X - from.X);
                    PointF Wing(double offset) => new(to.X - 33 * (float)Math.Cos(angle + offset),
                        to.Y - 33 * (float)Math.Sin(angle + offset));
                    var tip = new PointF(to.X - 16 * (float)Math.Cos(angle), to.Y - 16 * (float)Math.Sin(angle));
                    g.DrawLines(arrow, new PointF[] { Wing(-0.34), tip, Wing(0.34) });
                }
                from = to;
            }
            for (int number = start + 1; number <= finish; number++)
            {
                var at = End(number == 25 ? 0 : number);
                int radius = number == finish ? 16 : 12;
                g.FillEllipse(Brushes.Black, at.X - radius - 2, at.Y - radius - 2, radius * 2 + 4, radius * 2 + 4);
                g.FillEllipse(accent, at.X - radius, at.Y - radius, radius * 2, radius * 2);
                Write(number == 25 ? "上" : number.ToString(), at.X, at.Y, Brushes.Black);
            }
        }
        else
        {
            Write("青の道順     13 → 12 に折り返す     ←     24", 204, 288, Brushes.White);
            Write("下段は右へ →     ６〜１に集合   →   上がり", 610, 288, Brushes.White);
        }
    }
}
