namespace AutoClick;

public sealed class SelectionForm : Form
{
    Point start, current; bool dragging; public Rectangle Selected { get; private set; }
    public SelectionForm() { FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = SystemInformation.VirtualScreen; BackColor = Color.Black; Opacity = .32; TopMost = true; DoubleBuffered = true; Cursor = Cursors.Cross; KeyPreview = true; ShowInTaskbar = false; KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } }; MouseDown += (_, e) => { start = current = e.Location; dragging = true; Capture = true; }; MouseMove += (_, e) => { current = e.Location; Invalidate(); }; MouseUp += (_, e) => { if (!dragging) return; var r = GetRegion(); if (r.Width < 2 || r.Height < 2) return; Selected = new(r.X + Left, r.Y + Top, r.Width, r.Height); DialogResult = DialogResult.OK; Close(); }; }
    Rectangle GetRegion() => Rectangle.FromLTRB(Math.Min(start.X, current.X), Math.Min(start.Y, current.Y), Math.Max(start.X, current.X), Math.Max(start.Y, current.Y));
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); using var p = new Pen(Color.Cyan, 3); if (dragging) { var r = GetRegion(); e.Graphics.DrawRectangle(p, r); e.Graphics.DrawString($"{r.Width} × {r.Height}", Font, Brushes.White, r.Left, r.Top); } e.Graphics.DrawString("拖动框选操作位置 · Esc 取消", new Font("Microsoft YaHei UI", 18), Brushes.White, 30, 30); }
    public static Rectangle? Pick() { using var f = new SelectionForm(); return f.ShowDialog() == DialogResult.OK ? f.Selected : null; }
}
public sealed class HighlightForm : Form
{
    public HighlightForm(int x, int y) { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; Bounds = new(x - 20, y - 20, 40, 40); BackColor = Color.Magenta; TransparencyKey = Color.Magenta; }
    protected override bool ShowWithoutActivation => true;
    protected override void OnPaint(PaintEventArgs e) { using var p = new Pen(Color.Red, 3); e.Graphics.DrawEllipse(p, 3, 3, 33, 33); }
}
