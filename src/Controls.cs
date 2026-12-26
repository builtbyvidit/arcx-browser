// The arcX controls: sidebar rows, mode banner, buttons, switches.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Shared by every painted control: double buffering, hover, focus.
internal abstract class Painted : Control
{
    protected bool Hover, Pressed;

    protected Painted()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
    }

    protected Color Behind { get { return Parent != null ? Parent.BackColor : Theme.Page; } }
    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = Pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected Graphics Begin(PaintEventArgs e)
    {
        e.Graphics.Clear(Behind);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        return e.Graphics;
    }

    protected void FocusRing(Graphics g, float radius)
    {
        if (!Focused || !ShowFocusCues) return;
        float w = Theme.Px(2);
        using (var pen = new Pen(Theme.Ink, w))
        using (var ring = Theme.Round(new RectangleF(w / 2, w / 2, Width - w - 1, Height - w - 1), radius)) g.DrawPath(pen, ring);
    }
}

// A rounded field that holds other controls. Children should use its Fill as their BackColor.
internal sealed class Card : Panel
{
    public float Radius = 12;
    public Color Fill = Theme.Field, Border = Theme.Edge;
    public float BorderWidth = 1;

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Field; // what the controls inside paint behind themselves
    }

    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Page); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float w = BorderWidth <= 1 ? 1 : Theme.Px(BorderWidth);
        using (var path = Theme.Round(new RectangleF(w / 2, w / 2, Width - w - 0.5f, Height - w - 0.5f), Theme.Px(Radius)))
        using (var brush = new SolidBrush(Fill))
        using (var pen = new Pen(Border, w)) { e.Graphics.FillPath(brush, path); e.Graphics.DrawPath(pen, path); }
        base.OnPaint(e);
    }
}

// One row in the sidebar: a browsing mode (radio button) or a page such as Apps.
internal sealed class RailItem : Painted
{
    public string Icon, Tagline;
    public Color Tone; // the mode's own color; empty for pages
    public event Action<int> Step; // arrow keys: -1 or +1
    private bool selected;

    public RailItem() { AccessibleRole = AccessibleRole.RadioButton; }

    public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }

    protected override bool IsInputKey(Keys key)
    {
        return key == Keys.Up || key == Keys.Down || (key == Keys.Enter && Tagline == null) || base.IsInputKey(key);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Step != null && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) { Step(e.KeyCode == Keys.Up ? -1 : 1); e.Handled = true; }
        else if (e.KeyCode == Keys.Space || (e.KeyCode == Keys.Enter && Tagline == null)) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override AccessibleObject CreateAccessibilityInstance() { return new Access(this); }
    private sealed class Access : ControlAccessibleObject
    {
        private readonly RailItem item;
        public Access(RailItem owner) : base(owner) { item = owner; }
        public override string Description { get { return item.Tagline; } }
        public override AccessibleStates State { get { return base.State | (item.selected ? AccessibleStates.Checked : AccessibleStates.None); } }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        bool mode = Tagline != null;
        float radius = Theme.Px(10);
        if (selected || Hover)
            using (var path = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), radius))
            using (var brush = new SolidBrush(selected ? Theme.RailOn : Theme.RailHover)) g.FillPath(brush, path);

        // Modes carry their color in the icon badge, so the list is easy to scan.
        float badge = Theme.Px(mode ? 34 : 22), x = Theme.Px(mode ? 9 : 15), y = (Height - badge) / 2f;
        if (mode)
        {
            using (var path = Theme.Round(new RectangleF(x, y, badge, badge), Theme.Px(9)))
            using (var brush = new SolidBrush(selected ? Tone : Theme.Mix(Theme.Rail, Tone, Theme.Dark ? 0.38f : 0.16f))) g.FillPath(brush, path);
            float icon = Theme.Px(19), gap = (badge - icon) / 2f;
            Theme.DrawIcon(g, Icon, new RectangleF(x + gap, y + gap, icon, icon), selected ? Color.White : Theme.Dark ? Theme.Mix(Tone, Color.White, 0.62f) : Tone);
        }
        else Theme.DrawIcon(g, Icon, new RectangleF(x + Theme.Px(1), y + Theme.Px(1), Theme.Px(20), Theme.Px(20)), selected ? Theme.Ink : Theme.Muted);

        int left = Theme.Px(53), width = Width - left - Theme.Px(6);
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        using (var title = Theme.Strong(10f))
            TextRenderer.DrawText(g, Text, title, mode ? new Rectangle(left, Theme.Px(7), width, Theme.Px(20)) : new Rectangle(left, 0, width, Height), Theme.Ink, flags);
        if (mode)
            using (var small = Theme.Font(8.75f)) TextRenderer.DrawText(g, Tagline, small, new Rectangle(left, Theme.Px(27), width, Theme.Px(18)), Theme.Muted, flags);
        FocusRing(g, radius);
    }
}

// The banner of the chosen mode: its name, what it does, and a drawing of how it works.
internal sealed class Banner : Control
{
    private ModeInfo info;

    public Banner()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        AccessibleRole = AccessibleRole.StaticText;
        TabStop = false;
    }

    public void Show(ModeInfo value)
    {
        info = value;
        AccessibleName = info.Title + ". " + info.Description;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
        if (info == null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color tone = Theme.Tone(info.Mode);
        using (var path = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), Theme.Px(18)))
        using (var brush = new SolidBrush(tone)) g.FillPath(brush, path);

        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        using (var big = Theme.Display(25f)) TextRenderer.DrawText(g, info.Title, big, new Point(Theme.Px(28), Theme.Px(26)), Color.White, flags);
        using (var body = Theme.Font(10.5f))
            TextRenderer.DrawText(g, info.Description, body, new Rectangle(Theme.Px(29), Theme.Px(80), Theme.Px(312), Height - Theme.Px(88)), Theme.Mix(tone, Color.White, 0.88f), flags | TextFormatFlags.WordBreak);

        var state = g.Save();
        g.TranslateTransform(Width - Theme.Px(212), (Height - Theme.Px(140)) / 2f);
        g.ScaleTransform(Theme.Scale, Theme.Scale); // drawings are 184 x 140
        Draw(g, info.Mode, tone);
        g.Restore(state);
    }

    private static void Draw(Graphics g, Mode mode, Color tone)
    {
        using (var solid = new SolidBrush(Color.White))
        using (var soft = new SolidBrush(Color.FromArgb(60, Color.White)))
        using (var line = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var faint = new Pen(Color.FromArgb(120, Color.White), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var small = new Font("Segoe UI Semibold", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
        using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            if (mode == Mode.Daily)
            {
                // A page with its ads taken out.
                using (var page = Theme.Round(new RectangleF(12, 12, 160, 116), 10)) { g.FillPath(soft, page); g.DrawPath(line, page); }
                g.DrawLine(line, 12, 36, 172, 36);
                for (int i = 0; i < 3; i++) g.FillEllipse(solid, 22 + i * 10, 21, 6, 6);
                foreach (var bar in new[] { new RectangleF(26, 50, 78, 8), new RectangleF(26, 66, 66, 6), new RectangleF(26, 79, 72, 6), new RectangleF(26, 92, 50, 6) })
                    using (var path = Theme.Round(bar, 3)) g.FillPath(solid, path);
                using (var dashed = new Pen(Color.FromArgb(190, Color.White), 1.8f) { DashStyle = DashStyle.Dash })
                    foreach (var ad in new[] { new RectangleF(118, 50, 40, 28), new RectangleF(118, 88, 40, 28) })
                    {
                        using (var path = Theme.Round(ad, 4)) g.DrawPath(dashed, path);
                        float cx = ad.X + 20, cy = ad.Y + 14;
                        g.DrawLine(line, cx - 5, cy - 5, cx + 5, cy + 5); g.DrawLine(line, cx - 5, cy + 5, cx + 5, cy - 5);
                    }
            }
            else if (mode == Mode.MaxPrivacy)
            {
                // You, three relays, the site.
                var stops = new[] { new PointF(20, 104), new PointF(52, 44), new PointF(92, 88), new PointF(132, 32), new PointF(164, 86) };
                g.DrawLines(line, stops);
                for (int i = 0; i < stops.Length; i++)
                {
                    bool relay = i > 0 && i < 4;
                    float r = relay ? 14 : 8;
                    g.FillEllipse(relay ? (Brush)solid : new SolidBrush(tone), stops[i].X - r, stops[i].Y - r, r * 2, r * 2);
                    if (!relay) g.DrawEllipse(line, stops[i].X - r, stops[i].Y - r, r * 2, r * 2);
                    else using (var ink = new SolidBrush(tone)) g.DrawString(i.ToString(), small, ink, new RectangleF(stops[i].X - 14, stops[i].Y - 13, 28, 28), center);
                }
                g.DrawString("You", small, solid, new RectangleF(0, 114, 40, 18), center);
                g.DrawString("Site", small, solid, new RectangleF(144, 96, 40, 18), center);
            }
            else if (mode == Mode.LowRam)
            {
                // Many tabs, three processes.
                for (int row = 0; row < 4; row++)
                    for (int column = 0; column < 4; column++)
                        using (var tab = Theme.Round(new RectangleF(10 + column * 42, 8 + row * 32, 36, 24), 6))
                        {
                            bool working = row == 0 && column == 1 || row == 1 && column == 3 || row == 2 && column == 0;
                            g.FillPath(working ? solid : soft, tab);
                            if (!working) g.DrawPath(faint, tab);
                        }
            }
            else if (mode == Mode.LowStorage)
            {
                // A thin slice of the drive.
                using (var track = new Pen(Color.FromArgb(70, Color.White), 16)) g.DrawEllipse(track, 38, 16, 108, 108);
                using (var used = new Pen(Color.White, 16) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(used, 38, 16, 108, 108, -90, 26);
                using (var big = new Font("Segoe UI Semibold", 21f, FontStyle.Regular, GraphicsUnit.Pixel)) g.DrawString("16 MB", big, solid, new RectangleF(42, 48, 100, 28), center);
                g.DrawString("cache, at most", small, solid, new RectangleF(42, 72, 100, 18), center);
            }
            else
            {
                // A gauge at full.
                using (var track = new Pen(Color.White, 14) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(track, 28, 20, 128, 128, 160, 220);
                for (int i = 0; i <= 8; i++)
                {
                    double a = (160 + i * 27.5) * Math.PI / 180;
                    g.DrawLine(faint, 92 + (float)Math.Cos(a) * 48, 84 + (float)Math.Sin(a) * 48, 92 + (float)Math.Cos(a) * 42, 84 + (float)Math.Sin(a) * 42);
                }
                using (var needle = new Pen(Color.White, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(needle, 92, 84, 121, 94.5f);
                g.FillEllipse(solid, 83, 75, 18, 18);
            }
        }
    }
}

// Buttons. Primary: the one main action. Quiet: everything else. Option: an answer in a list.
internal sealed class Pill : Painted, IButtonControl
{
    public enum Kind { Primary, Quiet, Option }
    public Kind Style = Kind.Quiet;
    public string Icon; // Option only
    public bool Chevron; // opens a menu
    private bool selected;

    public Pill()
    {
        Font = Theme.Strong(10f);
        AccessibleRole = AccessibleRole.PushButton;
    }

    public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
    public DialogResult DialogResult { get; set; }
    public void NotifyDefault(bool value) { }
    public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

    protected override bool IsInputKey(Keys key) { return key == Keys.Enter || base.IsInputKey(key); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { PerformClick(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float radius = Theme.Px(9);
        Color text = Theme.Ink;
        using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), radius))
        {
            if (Style == Kind.Primary)
            {
                Color fill = !Enabled ? Theme.Disabled : Pressed ? Theme.Mix(Theme.Accent, Color.Black, 0.18f) : Hover ? Theme.Mix(Theme.Accent, Theme.Dark ? Color.White : Color.Black, 0.12f) : Theme.Accent;
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                text = Color.White;
            }
            else
            {
                bool on = Style == Kind.Option && selected;
                Color fill = on ? Theme.Mix(Theme.Page, Theme.Accent, Theme.Dark ? 0.28f : 0.09f) : Hover && Enabled ? Theme.Hover : Chevron ? Behind : Theme.Page;
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (!Chevron) using (var pen = new Pen(on ? Theme.AccentInk : Theme.Edge, on ? Theme.Px(1.6f) : 1)) g.DrawPath(pen, path);
            }
        }

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        var box = new Rectangle(0, 0, Width, Height);
        if (Style == Kind.Option)
        {
            float d = Theme.Px(20);
            Theme.DrawIcon(g, Icon, new RectangleF(Theme.Px(14), (Height - d) / 2f, d, d), selected ? Theme.AccentInk : Theme.Muted);
            box = new Rectangle(Theme.Px(44), 0, Width - Theme.Px(54), Height);
        }
        else if (Chevron)
        {
            box = new Rectangle(Theme.Px(8), 0, Width - Theme.Px(30), Height);
            float x = Width - Theme.Px(20), y = Height / 2f - Theme.Px(1.5f);
            using (var pen = new Pen(Theme.Muted, Theme.Px(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(x, y), new PointF(x + Theme.Px(4), y + Theme.Px(4)), new PointF(x + Theme.Px(8), y) });
        }
        else flags |= TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(g, Text, Font, box, Enabled ? text : Theme.Faint, flags);
        FocusRing(g, radius);
    }
}

// A full-width row with a label on the left and a switch on the right.
internal sealed class Toggle : Painted
{
    private bool on;
    public event EventHandler CheckedChanged;

    public Toggle() { Font = Theme.Font(10f); }

    protected override AccessibleObject CreateAccessibilityInstance() { return new Access(this); }
    private sealed class Access : ControlAccessibleObject
    {
        private readonly Toggle toggle;
        public Access(Toggle owner) : base(owner) { toggle = owner; }
        public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
        public override AccessibleStates State { get { return base.State | (toggle.on ? AccessibleStates.Checked : AccessibleStates.None); } }
    }

    public bool Checked
    {
        get { return on; }
        set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
    }

    protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space && Enabled) Checked = !Checked; base.OnKeyDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float h = Theme.Px(22), w = Theme.Px(40), x = Width - w - Theme.Px(3), y = (Height - h) / 2f, gap = Theme.Px(3);
        Color track = on ? (Enabled ? Theme.Accent : Theme.Mix(Theme.Page, Theme.Accent, 0.45f)) : Hover ? Theme.Faint : Theme.Off;
        using (var path = Theme.Round(new RectangleF(x, y, w, h), h / 2))
        using (var brush = new SolidBrush(track)) g.FillPath(brush, path);
        float knob = h - gap * 2;
        using (var brush = new SolidBrush(Color.White)) g.FillEllipse(brush, on ? x + w - knob - gap : x + gap, y + gap, knob, knob);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, (int)x - Theme.Px(8), Height), Theme.Ink,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        FocusRing(g, Theme.Px(8));
    }
}

// Popup menus in the arcX colors.
internal sealed class MenuPainter : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Field); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using (var pen = new Pen(Theme.Edge)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        using (var brush = new SolidBrush(e.Item.Selected ? Theme.Hover : Theme.Field)) e.Graphics.FillRectangle(brush, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
    }
}
