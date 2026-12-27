using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

/// <summary>
/// Anchored app-level menu (three-dot) — Relaunch and future app actions.
/// Mirrors ViewMenuForm chrome and behavior.
/// </summary>
internal sealed class AppMenuForm : Form
{
    private Image _icon;
    private Font _labelFont;
    private readonly float _dpi = 96f;
    private readonly float _fit = 1f;
    private Rectangle _relaunchHit;
    private int _hot = -1;
    private int _suspendClose;
    private bool _chosen;

    public event Action RelaunchChosen;

    public AppMenuForm(float dpi, float fit)
    {
        _dpi = dpi < 96f ? 96f : dpi;
        _fit = fit <= 0f ? 1f : fit;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = UiTheme.Bg;
        Opacity = 1.0;
        DoubleBuffered = true;
        Text = "App";
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);

        float em = ChromeLayout.FontEm(_fit, 1f);
        _labelFont = ChromeFonts.CreateLabel(ChromeLayout.UiPt - 0.25f, em);
        _icon = ChromeIcons.Refresh(Math.Max(16, Px(18)));

        LayoutHits();

        KeyDown += OnKeyDown;
        Deactivate += OnDeactivate;
        MouseMove += OnMenuMouseMove;
        MouseLeave += OnMenuMouseLeave;
        MouseClick += OnMenuMouseClick;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            ShellChrome.Prepare(cp);
            cp.ExStyle |= 0x00000008; // WS_EX_TOPMOST
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ChromeVisual.PreferDarkMode(Handle);
        ChromeVisual.ApplyRoundedRegion(this, Px(ChromeVisual.CornerDip - 2));
        ShellChrome.Pin(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_labelFont != null) { _labelFont.Dispose(); _labelFont = null; }
        if (_icon != null) { _icon.Dispose(); _icon = null; }
        base.OnFormClosed(e);
    }

    public void PlaceBelow(Control anchor)
    {
        if (anchor == null || anchor.IsDisposed)
            return;
        LayoutHits();
        Point below = anchor.PointToScreen(new Point(0, anchor.Height));
        Rectangle work = Screen.FromControl(anchor).WorkingArea;
        int gap = Px(6);
        int clear = Px(ChromeLayout.EdgeClearDip);
        int x = below.X + anchor.Width - Width;
        int y = below.Y + gap;
        if (x < work.Left + Px(8))
            x = work.Left + Px(8);
        if (x + Width > work.Right - clear)
            x = Math.Max(work.Left + Px(8), work.Right - clear - Width);
        if (y + Height > work.Bottom - Px(8))
            y = below.Y - gap - Height;
        if (y < work.Top + Px(8))
            y = work.Top + Px(8);
        Location = new Point(x, y);
    }

    private int Px(int dip)
    {
        return DisplayScale.Px(dip, _dpi, _fit);
    }

    private void LayoutHits()
    {
        int pad = Px(8);
        int row = Math.Max(Px(34), Px(ChromeLayout.PinsFlyoutRowDip));
        int width = Px(ChromeLayout.ViewMenuWidthDip);
        Width = width;
        Height = pad * 2 + row;
        _relaunchHit = new Rectangle(pad, pad, width - pad * 2, row);
        if (IsHandleCreated)
            ChromeVisual.ApplyRoundedRegion(this, Px(ChromeVisual.CornerDip - 2));
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnDeactivate(object sender, EventArgs e)
    {
        if (_suspendClose != 0 || _chosen)
            return;
        Timer t = new Timer();
        t.Interval = 160;
        t.Tick += delegate
        {
            t.Stop();
            t.Dispose();
            if (_suspendClose == 0 && !_chosen && !IsDisposed && Form.ActiveForm != this)
                Close();
        };
        t.Start();
    }

    private void OnMenuMouseMove(object sender, MouseEventArgs e)
    {
        int next = _relaunchHit.Contains(e.Location) ? 0 : -1;
        if (next == _hot)
            return;
        _hot = next;
        Invalidate();
    }

    private void OnMenuMouseLeave(object sender, EventArgs e)
    {
        if (_hot < 0)
            return;
        _hot = -1;
        Invalidate();
    }

    private void OnMenuMouseClick(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        if (!_relaunchHit.Contains(e.Location))
            return;
        _chosen = true;
        _suspendClose++;
        try
        {
            Action handler = RelaunchChosen;
            if (handler != null)
                handler();
        }
        finally
        {
            _suspendClose--;
            Close();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        int corner = Px(ChromeVisual.CornerDip - 2);
        ChromeVisual.DrawRoundBorder(g, new Rectangle(0, 0, Width, Height), corner, UiTheme.BorderSoft);

        int chipR = Math.Max(4, Px(ChromeVisual.ChipCornerDip) - 2);
        if (_hot == 0)
            ChromeVisual.FillRound(g, _relaunchHit, chipR, UiTheme.Hover);

        int iconPad = Px(10);
        int gap = Px(10);
        int ix = _relaunchHit.X + iconPad;
        if (_icon != null)
        {
            int iy = _relaunchHit.Y + (_relaunchHit.Height - _icon.Height) / 2;
            g.DrawImage(_icon, new Rectangle(ix, iy, _icon.Width, _icon.Height));
            ix += _icon.Width + gap;
        }

        Rectangle textRect = new Rectangle(ix, _relaunchHit.Y, Math.Max(8, _relaunchHit.Right - ix - Px(10)), _relaunchHit.Height);
        TextRenderer.DrawText(
            g,
            "Relaunch",
            _labelFont,
            textRect,
            UiTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}
