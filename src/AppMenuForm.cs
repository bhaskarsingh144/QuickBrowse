using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

/// <summary>
/// Anchored app-level menu (three-dot) — Relaunch, view-mode settings,
/// show-hidden, start-with-Windows, recent-items cap, Exit.
/// Mirrors ViewMenuForm chrome and behavior.
/// </summary>
internal sealed class AppMenuForm : Form
{
    private const int RelaunchHit = 0;
    private const int TilesHit = 1;
    private const int ContentHit = 2;
    private const int DetailsHit = 3;
    private const int HiddenHit = 4;
    private const int StartupHit = 5;
    private const int RecentCapHit = 6;
    private const int ExitHit = 7;
    private const int RowCount = 8;

    private static readonly int[] CapChoices = new int[] { 12, 24, 36, 60, 100 };

    private static readonly BrowseViewMode[] ModeForHit = new BrowseViewMode[]
    {
        BrowseViewMode.Tiles,
        BrowseViewMode.Content,
        BrowseViewMode.Details
    };

    private readonly Image[] _icons = new Image[RowCount];
    private readonly Rectangle[] _hits = new Rectangle[RowCount];
    private Rectangle _sepTop;
    private Rectangle _sepBottom;
    private readonly BrowseViewMode _viewMode;
    private bool _showHidden;
    private bool _startWithWindows;
    private int _recentCap;
    private Font _labelFont;
    private readonly float _dpi = 96f;
    private readonly float _fit = 1f;
    private int _hot = -1;
    private int _suspendClose;
    private bool _chosen;

    public event Action RelaunchChosen;
    public event Action<BrowseViewMode> ModeChosen;
    public event Action<bool> ShowHiddenChanged;
    public event Action<bool> StartWithWindowsChanged;
    public event Action<int> RecentCapChosen;
    public event Action ExitChosen;

    public AppMenuForm(float dpi, float fit, BrowseViewMode viewMode, bool showHidden,
        bool startWithWindows, int recentCap)
    {
        _dpi = dpi < 96f ? 96f : dpi;
        _fit = fit <= 0f ? 1f : fit;
        _viewMode = viewMode;
        _showHidden = showHidden;
        _startWithWindows = startWithWindows;
        _recentCap = recentCap;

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

        int icon = Math.Max(16, Px(18));
        _icons[RelaunchHit] = ChromeIcons.Refresh(icon);
        _icons[TilesHit] = ChromeIcons.TilesView(icon);
        _icons[ContentHit] = ChromeIcons.ContentView(icon);
        _icons[DetailsHit] = ChromeIcons.DetailsView(icon);
        _icons[HiddenHit] = ChromeIcons.Eye(icon);
        _icons[StartupHit] = ChromeIcons.Startup(icon);
        _icons[RecentCapHit] = ChromeIcons.Recent(icon);
        _icons[ExitHit] = ChromeIcons.Power(icon);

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

    protected override void WndProc(ref Message m)
    {
        if (ShellChrome.SwallowMinimize(ref m))
            return;
        base.WndProc(ref m);
        if (IsHandleCreated)
            ShellChrome.RestoreIfIconic(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_labelFont != null) { _labelFont.Dispose(); _labelFont = null; }
        for (int i = 0; i < _icons.Length; i++)
        {
            if (_icons[i] != null) { _icons[i].Dispose(); _icons[i] = null; }
        }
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

    /// <summary>Dock beside a tall anchor (the rail) like the pins/recent flyouts.</summary>
    public void PlaceRightOf(Control anchor)
    {
        if (anchor == null || anchor.IsDisposed)
            return;
        PlaceBesideChip(anchor.RectangleToScreen(anchor.ClientRectangle), anchor);
    }

    /// <summary>Open beside the rail menu chip, aligned to that chip (upward if needed).</summary>
    public void PlaceBesideChip(Rectangle chipScreen, Control rail)
    {
        if (rail == null || rail.IsDisposed)
            return;
        LayoutHits();
        Rectangle railScreen = rail.RectangleToScreen(rail.ClientRectangle);
        Rectangle work = Screen.FromControl(rail).WorkingArea;
        int gap = Px(ChromeLayout.PinsFlyoutGapDip);
        int clear = Px(ChromeLayout.EdgeClearDip);
        int topClear = Px(ChromeLayout.TopClearDip);
        int x = railScreen.Right + gap;
        int y = chipScreen.Top;
        if (y + Height > work.Bottom - clear)
            y = chipScreen.Bottom - Height;
        if (y + Height > work.Bottom - clear)
            y = Math.Max(work.Top + topClear, work.Bottom - Height - clear);
        if (y < work.Top + topClear)
            y = work.Top + topClear;
        if (x + Width > work.Right - clear)
            x = Math.Max(work.Left + Px(8), railScreen.Left - gap - Width);
        if (x < work.Left + Px(8))
            x = work.Left + Px(8);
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
        int sep = Px(9);
        int width = Px(ChromeLayout.AppMenuWidthDip);
        Width = width;
        // Relaunch, sep, 3 view modes, hidden, startup, recent cap, sep, Exit
        Height = pad * 2 + row * RowCount + sep * 2;
        int y = pad;
        for (int i = 0; i < RowCount; i++)
        {
            _hits[i] = new Rectangle(pad, y, width - pad * 2, row);
            y += row;
            if (i == RelaunchHit)
            {
                _sepTop = new Rectangle(pad + Px(4), y + sep / 2, width - pad * 2 - Px(8), 1);
                y += sep;
            }
            else if (i == RecentCapHit)
            {
                _sepBottom = new Rectangle(pad + Px(4), y + sep / 2, width - pad * 2 - Px(8), 1);
                y += sep;
            }
        }
        if (IsHandleCreated)
            ChromeVisual.ApplyRoundedRegion(this, Px(ChromeVisual.CornerDip - 2));
    }

    private string LabelFor(int hit)
    {
        switch (hit)
        {
            case RelaunchHit: return "Relaunch";
            case TilesHit: return "Tiles";
            case ContentHit: return "Content";
            case DetailsHit: return "Details";
            case HiddenHit: return "Show hidden items";
            case StartupHit: return "Start with Windows";
            case RecentCapHit: return "Recent items: " + _recentCap;
            case ExitHit: return "Exit";
            default: return "";
        }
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
        int next = HitIndex(e.Location);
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
        int idx = HitIndex(e.Location);
        if (idx < 0)
            return;
        if (idx == HiddenHit)
        {
            _showHidden = !_showHidden;
            Action<bool> hidden = ShowHiddenChanged;
            if (hidden != null)
                hidden(_showHidden);
            Invalidate();
            return;
        }
        if (idx == StartupHit)
        {
            _startWithWindows = !_startWithWindows;
            Action<bool> startup = StartWithWindowsChanged;
            if (startup != null)
                startup(_startWithWindows);
            Invalidate();
            return;
        }
        if (idx == RecentCapHit)
        {
            _recentCap = NextCap(_recentCap);
            Action<int> cap = RecentCapChosen;
            if (cap != null)
                cap(_recentCap);
            Invalidate();
            return;
        }
        if (idx == RelaunchHit)
        {
            FireAndClose(RelaunchChosen);
            return;
        }
        if (idx == ExitHit)
        {
            FireAndClose(ExitChosen);
            return;
        }
        if (idx >= TilesHit && idx <= DetailsHit)
        {
            BrowseViewMode mode = ModeForHit[idx - TilesHit];
            if (mode == _viewMode)
                return;
            FireAndClose(delegate { Action<BrowseViewMode> h = ModeChosen; if (h != null) h(mode); });
        }
    }

    private static int NextCap(int current)
    {
        for (int i = 0; i < CapChoices.Length; i++)
        {
            if (CapChoices[i] >= current)
                return CapChoices[(i + 1) % CapChoices.Length];
        }
        return CapChoices[0];
    }

    private void FireAndClose(Action handler)
    {
        _chosen = true;
        _suspendClose++;
        try
        {
            if (handler != null)
                handler();
        }
        finally
        {
            _suspendClose--;
            Close();
        }
    }

    private int HitIndex(Point pt)
    {
        for (int i = 0; i < _hits.Length; i++)
        {
            if (_hits[i].Contains(pt))
                return i;
        }
        return -1;
    }

    private bool RowSelected(int hit)
    {
        if (hit == HiddenHit)
            return _showHidden;
        if (hit == StartupHit)
            return _startWithWindows;
        if (hit >= TilesHit && hit <= DetailsHit)
            return ModeForHit[hit - TilesHit] == _viewMode;
        return false;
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
        int iconPad = Px(10);
        int gap = Px(10);

        using (SolidBrush sep = new SolidBrush(UiTheme.Border))
        {
            if (_sepTop.Height > 0)
                g.FillRectangle(sep, _sepTop);
            if (_sepBottom.Height > 0)
                g.FillRectangle(sep, _sepBottom);
        }

        for (int i = 0; i < RowCount; i++)
        {
            Rectangle hit = _hits[i];
            bool selected = RowSelected(i);
            bool hot = i == _hot;
            if (selected)
                ChromeVisual.FillRound(g, hit, chipR, Color.FromArgb(255, 0x2F, 0x3A, 0x48));
            else if (hot)
                ChromeVisual.FillRound(g, hit, chipR, UiTheme.Hover);

            Image icon = _icons[i];
            int ix = hit.X + iconPad;
            if (icon != null)
            {
                int iy = hit.Y + (hit.Height - icon.Height) / 2;
                g.DrawImage(icon, new Rectangle(ix, iy, icon.Width, icon.Height));
                ix += icon.Width + gap;
            }

            Color ink = selected ? UiTheme.Accent : UiTheme.Text;
            Rectangle textRect = new Rectangle(ix, hit.Y, Math.Max(8, hit.Right - ix - Px(10)), hit.Height);
            TextRenderer.DrawText(
                g,
                LabelFor(i),
                _labelFont,
                textRect,
                ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            if (selected && i != ExitHit && i != RecentCapHit)
                DrawCheck(g, hit);
        }
    }

    private void DrawCheck(Graphics g, Rectangle hit)
    {
        using (Pen pen = new Pen(UiTheme.Accent, 1.4f))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            int cx = hit.Right - Px(18);
            int cy = hit.Y + hit.Height / 2;
            g.DrawLines(pen, new Point[]
            {
                new Point(cx - Px(5), cy),
                new Point(cx - Px(1), cy + Px(4)),
                new Point(cx + Px(6), cy - Px(5))
            });
        }
    }
}
