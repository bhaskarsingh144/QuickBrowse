using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

/// <summary>
/// Dense Recent list beside the rail — date sections, title + relative time.
/// Uses a QuickView-style custom scrollbar (no native white thumb).
/// </summary>
internal sealed class RecentFlyoutForm : Form
{
    private sealed class RowHit
    {
        public Rectangle Bounds;
        public RecentEntry Entry;
        public bool IsSection;
        public string SectionTitle;
    }

    private readonly ShellHost _session;
    private readonly Panel _viewport;
    private readonly CanvasPanel _canvas;
    private readonly ChromeScrollBar _bar;
    private readonly BrowseContextMenu _ctxMenu;
    private readonly ToolTip _tip;

    private readonly List<RecentEntry> _entries = new List<RecentEntry>();
    private readonly List<RowHit> _rows = new List<RowHit>();

    private Font _sectionFont;
    private Font _labelFont;
    private Font _metaFont;
    private Font _emptyFont;
    private float _dpi = 96f;
    private float _fit = 1f;
    private float _textFit = 1f;
    private int _hot = -1;
    private int _active = -1;
    private int _menuIndex = -1;
    private DirEntry _menuEntry;
    private int _scrollY;
    private int _contentH;
    private bool _syncingScroll;
    private bool _loading;

    public RecentFlyoutForm(ShellHost session)
    {
        _session = session;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = false;
        BackColor = UiTheme.Bg;
        Opacity = 0.0;
        DoubleBuffered = true;
        Text = "QuickBrowse Recent";
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);

        _viewport = new Panel();
        _viewport.Dock = DockStyle.Fill;
        _viewport.BackColor = UiTheme.Bg;
        _viewport.AutoScroll = false;
        _viewport.MouseWheel += OnViewportMouseWheel;

        _bar = new ChromeScrollBar();
        _bar.Dock = DockStyle.Right;
        _bar.ValueChanged += OnBarValueChanged;

        // Higher z-order docks first: bar Right, then viewport Fill.
        Controls.Add(_viewport);
        Controls.Add(_bar);

        _canvas = new CanvasPanel();
        _canvas.BackColor = UiTheme.Bg;
        _canvas.Paint += OnCanvasPaint;
        _canvas.MouseMove += OnCanvasMouseMove;
        _canvas.MouseLeave += OnCanvasMouseLeave;
        _canvas.MouseClick += OnCanvasMouseClick;
        _canvas.MouseWheel += OnViewportMouseWheel;
        _viewport.Controls.Add(_canvas);

        _tip = new ToolTip();
        _tip.Popup += delegate
        {
            BeginInvoke(new MethodInvoker(ShellChrome.ElevateProcessToolTips));
        };

        _ctxMenu = new BrowseContextMenu();
        _ctxMenu.OpenRequested += delegate { ActivateHit(_menuIndex); };
        _ctxMenu.OpenWithRequested += OpenMenuWith;
        _ctxMenu.OpenInRequested += OpenMenuIn;
        _ctxMenu.PinToggleRequested += PinMenuFolder;
        _ctxMenu.CutRequested += delegate { ClipboardMenu(true); };
        _ctxMenu.CopyRequested += delegate { ClipboardMenu(false); };
        _ctxMenu.PasteRequested += PasteMenu;
        _ctxMenu.CopyPathRequested += CopyMenuPath;
        _ctxMenu.CopyNameRequested += CopyMenuName;
        _ctxMenu.CopyPathQuotedRequested += CopyMenuPathQuoted;
        _ctxMenu.CopyHashRequested += CopyMenuHash;
        _ctxMenu.RenameRequested += RenameMenu;
        _ctxMenu.DeleteRequested += DeleteMenu;
        _ctxMenu.DuplicateRequested += DuplicateMenu;
        _ctxMenu.CreateShortcutRequested += ShortcutMenu;
        _ctxMenu.RunAsAdminRequested += RunMenuAsAdmin;
        _ctxMenu.ExplorerRequested += ShowMenuInExplorer;
        _ctxMenu.PropertiesRequested += ShowMenuProperties;
        _ctxMenu.CompressWithRequested += CompressMenu;
        _ctxMenu.ExtractWithRequested += ExtractMenu;
        _ctxMenu.TerminalRequested += TerminalMenu;
        _ctxMenu.SendToRequested += SendToMenu;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            ShellChrome.Prepare(cp);
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ChromeVisual.PreferDarkMode(Handle);
        Remeasure();
        ShellChrome.Pin(Handle);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_tip != null) _tip.Dispose();
        if (_ctxMenu != null) _ctxMenu.Dispose();
        DisposeFonts();
        base.OnFormClosed(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        ChromeVisual.DrawRoundBorder(e.Graphics, new Rectangle(0, 0, Width, Height), Px(ChromeVisual.CornerDip), UiTheme.BorderSoft);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        SyncScrollMetrics(false);
        ChromeVisual.ApplyRoundedRegion(this, Px(ChromeVisual.CornerDip));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        _session.NoteActivity();
        if (keyData == Keys.Escape)
        {
            _session.CloseRecentFlyout();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void WndProc(ref Message m)
    {
        if (ShellChrome.SwallowMinimize(ref m))
            return;
        base.WndProc(ref m);
    }

    private int Px(int dip)
    {
        return DisplayScale.Px(dip, _dpi, _fit);
    }

    private void DisposeFonts()
    {
        if (_sectionFont != null) { _sectionFont.Dispose(); _sectionFont = null; }
        if (_labelFont != null) { _labelFont.Dispose(); _labelFont = null; }
        if (_metaFont != null) { _metaFont.Dispose(); _metaFont = null; }
        if (_emptyFont != null) { _emptyFont.Dispose(); _emptyFont = null; }
    }

    public bool IsContextMenuOpen
    {
        get { return _ctxMenu != null && _ctxMenu.IsOpen; }
    }

    public void Remeasure()
    {
        try
        {
            if (IsHandleCreated)
                _dpi = NativeDpi();
        }
        catch { _dpi = 96f; }
        if (_dpi < 96f) _dpi = 96f;
        DisplayProfile profile = DisplayScale.Measure(_dpi, DisplayScale.BoundsFor(this));
        _dpi = profile.Dpi;
        _fit = profile.Fit;
        float textFit = profile.TextFit < 0.8f ? 0.8f : profile.TextFit;
        _textFit = textFit;
        float em = ChromeLayout.FontEm(_fit, textFit);
        if (_ctxMenu != null)
            _ctxMenu.ApplyMetrics(_dpi, _fit, _textFit);

        DisposeFonts();
        _sectionFont = ChromeFonts.CreateLabel(ChromeLayout.UiPt - 1f, em);
        _labelFont = ChromeFonts.CreateLabel(ChromeLayout.UiPt - 0.5f, em);
        _metaFont = ChromeFonts.CreateUi(ChromeLayout.MetricMinPt + 0.5f, em);
        _emptyFont = ChromeFonts.CreateUi(ChromeLayout.MetricMinPt + 1f, em);

        Width = Px(ChromeLayout.RecentFlyoutWidthDip);
        _bar.Width = Math.Max(Px(8), Px(ChromeLayout.ChromeScrollWidthDip));
        LayoutRows();
        ChromeVisual.ApplyRoundedRegion(this, Px(ChromeVisual.CornerDip));
        Invalidate();
    }

    public void SetLoading(bool loading)
    {
        if (_loading == loading)
            return;
        _loading = loading;
        LayoutRows();
        _canvas.Invalidate();
    }

    public void SetEntries(IList<RecentEntry> entries, string activePath)
    {
        int preserve = _scrollY;
        _loading = false;
        _entries.Clear();
        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null)
                    _entries.Add(entries[i]);
            }
        }

        _active = -1;
        string norm = PinStore.Normalize(activePath);
        if (norm != null)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (string.Equals(PinStore.Normalize(_entries[i].Path), norm, StringComparison.OrdinalIgnoreCase))
                {
                    _active = i;
                    break;
                }
            }
        }
        _hot = -1;
        LayoutRows();
        _scrollY = preserve;
        SyncScrollMetrics(true);
        _canvas.Invalidate();
    }

    public int DesiredHeight()
    {
        int pad = Px(ChromeLayout.RecentFlyoutPadDip);
        int row = RowHeight();
        int section = SectionHeight();
        int content = pad * 2;
        if (_entries.Count == 0)
            content += row * 2;
        else
        {
            IList<RecentBucketGroup> groups = RecentSource.GroupByDateBucket(_entries);
            for (int g = 0; g < groups.Count; g++)
            {
                if (g > 0)
                    content += Px(ChromeLayout.RecentSectionGapDip);
                content += section;
                content += groups[g].Entries.Count * row;
            }
        }
        int max = Px(ChromeLayout.RecentFlyoutMaxHeightDip);
        if (content > max)
            return max;
        int min = pad * 2 + row * 2;
        return content < min ? min : content;
    }

    private int RowHeight()
    {
        return Math.Max(Px(30), Px(ChromeLayout.PinsFlyoutRowDip) + Px(2));
    }

    private int SectionHeight()
    {
        return Math.Max(Px(24), Px(ChromeLayout.RecentSectionHeaderDip));
    }

    private void LayoutRows()
    {
        _rows.Clear();
        int pad = Px(ChromeLayout.RecentFlyoutPadDip);
        int rowH = RowHeight();
        int sectionH = SectionHeight();
        int sectionGap = Px(ChromeLayout.RecentSectionGapDip);
        int y = pad;

        Height = DesiredHeight();
        int innerW = Math.Max(8, _viewport.ClientSize.Width > 0 ? _viewport.ClientSize.Width : Width - _bar.Width);

        if (_entries.Count == 0)
        {
            _contentH = pad * 2 + rowH * 2;
            _canvas.Size = new Size(innerW, Math.Max(_viewport.ClientSize.Height, _contentH));
            SyncScrollMetrics(true);
            return;
        }

        IList<RecentBucketGroup> groups = RecentSource.GroupByDateBucket(_entries);
        for (int g = 0; g < groups.Count; g++)
        {
            if (g > 0)
                y += sectionGap;
            RecentBucketGroup group = groups[g];
            _rows.Add(new RowHit
            {
                Bounds = new Rectangle(0, y, innerW, sectionH),
                IsSection = true,
                SectionTitle = group.Title
            });
            y += sectionH;

            for (int i = 0; i < group.Entries.Count; i++)
            {
                _rows.Add(new RowHit
                {
                    Bounds = new Rectangle(0, y, innerW, rowH),
                    Entry = group.Entries[i],
                    IsSection = false
                });
                y += rowH;
            }
        }

        _contentH = y + pad;
        _canvas.Size = new Size(innerW, Math.Max(_viewport.ClientSize.Height, _contentH));
        SyncScrollMetrics(true);
    }

    private void SyncScrollMetrics(bool clampValue)
    {
        int viewH = Math.Max(1, _viewport.ClientSize.Height);
        int maxScroll = Math.Max(0, _contentH - viewH);
        if (clampValue || _scrollY > maxScroll)
            _scrollY = Math.Min(_scrollY, maxScroll);
        if (_scrollY < 0)
            _scrollY = 0;

        _syncingScroll = true;
        try
        {
            // Gutter always reserved; when content fits, thumb fills the track (no white native bar).
            _bar.SetMetrics(0, Math.Max(viewH, _contentH), viewH, _scrollY);
            _bar.Enabled = maxScroll > 0;
        }
        finally
        {
            _syncingScroll = false;
        }
        ApplyCanvasOffset();
    }

    private void ApplyCanvasOffset()
    {
        _canvas.Location = new Point(0, -_scrollY);
    }

    private void OnBarValueChanged(object sender, EventArgs e)
    {
        if (_syncingScroll)
            return;
        _scrollY = _bar.Value;
        ApplyCanvasOffset();
        _session.NoteActivity();
    }

    private void OnViewportMouseWheel(object sender, MouseEventArgs e)
    {
        _session.NoteActivity();
        int step = Math.Max(RowHeight(), Math.Abs(e.Delta) / 3);
        if (e.Delta > 0)
            _scrollY -= step;
        else
            _scrollY += step;
        SyncScrollMetrics(true);
        if (_bar.Visible)
            _bar.Value = _scrollY;
    }

    private void OnCanvasPaint(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        int side = Px(ChromeLayout.RecentFlyoutPadDip);

        if (_entries.Count == 0)
        {
            if (_emptyFont != null)
            {
                Rectangle r = new Rectangle(side, Px(16), Math.Max(8, _canvas.Width - side * 2), Math.Max(40, _viewport.Height - Px(32)));
                TextRenderer.DrawText(g,
                    _loading ? "Loading…" : "No recent items yet",
                    _emptyFont,
                    r,
                    UiTheme.TextSecondary,
                    TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            return;
        }

        int chipR = Math.Max(4, Px(ChromeVisual.ChipCornerDip) - 2);
        int iconSize = Px(ChromeLayout.PinsFlyoutIconDip);
        int insetX = side;
        int insetY = Px(2);
        int gap = Px(10);
        DateTime nowUtc = DateTime.UtcNow;
        string activeNorm = _active >= 0 && _active < _entries.Count
            ? PinStore.Normalize(_entries[_active].Path)
            : null;

        for (int i = 0; i < _rows.Count; i++)
        {
            RowHit hit = _rows[i];
            if (hit.IsSection)
            {
                if (_sectionFont != null)
                {
                    Rectangle label = new Rectangle(
                        insetX,
                        hit.Bounds.Y,
                        Math.Max(8, hit.Bounds.Width - insetX * 2),
                        hit.Bounds.Height);
                    TextRenderer.DrawText(g, hit.SectionTitle ?? "", _sectionFont, label, UiTheme.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
                continue;
            }

            RecentEntry entry = hit.Entry;
            bool isHot = i == _hot;
            bool isActive = activeNorm != null
                && string.Equals(PinStore.Normalize(entry.Path), activeNorm, StringComparison.OrdinalIgnoreCase);

            Rectangle chip = new Rectangle(
                insetX,
                hit.Bounds.Y + insetY,
                Math.Max(8, hit.Bounds.Width - insetX * 2),
                hit.Bounds.Height - insetY * 2);
            if (isActive)
                ChromeVisual.FillRound(g, chip, chipR, UiTheme.Raised);
            else if (isHot)
                ChromeVisual.FillRound(g, chip, chipR, UiTheme.Hover);

            Bitmap bmp = IconCache.GetForPath(entry.Path, entry.IsDirectory, false);
            int ix = chip.X + Px(8);
            int iy = chip.Y + (chip.Height - iconSize) / 2;
            if (bmp != null)
                g.DrawImage(bmp, new Rectangle(ix, iy, iconSize, iconSize));

            string meta = RecentSource.FormatRelativeTime(entry.LastAccessUtc, nowUtc);
            int metaW = 0;
            int gutter = Px(16);
            int titleMin = Px(80);
            int tx = ix + iconSize + gap;
            if (_metaFont != null && !string.IsNullOrEmpty(meta))
            {
                Size mz = TextRenderer.MeasureText(meta, _metaFont, new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                int metaCap = Math.Max(Px(40), chip.Right - tx - titleMin - gutter - Px(8));
                metaW = Math.Min(metaCap, mz.Width + Px(6));
                if (metaW < Px(28))
                    metaW = 0;
                if (metaW > 0)
                {
                    Rectangle metaR = new Rectangle(chip.Right - metaW - Px(8), chip.Y, metaW, chip.Height);
                    TextRenderer.DrawText(g, meta, _metaFont, metaR, UiTheme.Muted,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }

            if (_labelFont != null)
            {
                int titleRight = metaW > 0 ? (chip.Right - metaW - Px(8) - gutter) : (chip.Right - Px(8));
                int tw = Math.Max(8, titleRight - tx);
                Rectangle titleR = new Rectangle(tx, chip.Y, tw, chip.Height);
                Color ink = isActive ? UiTheme.Accent : UiTheme.Text;
                TextRenderer.DrawText(g, entry.Title ?? "", _labelFont, titleR, ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        _session.NoteActivity();
        int index = HitIndex(e.Location);
        if (index != _hot)
        {
            _hot = index;
            _canvas.Invalidate();
            if (index >= 0 && index < _rows.Count && !_rows[index].IsSection && _rows[index].Entry != null)
                _tip.SetToolTip(_canvas, _rows[index].Entry.Path);
            else
                _tip.SetToolTip(_canvas, "");
        }
    }

    private void OnCanvasMouseLeave(object sender, EventArgs e)
    {
        if (_hot != -1)
        {
            _hot = -1;
            _canvas.Invalidate();
        }
    }

    private void OnCanvasMouseClick(object sender, MouseEventArgs e)
    {
        _session.NoteActivity();
        int index = HitIndex(e.Location);
        if (index < 0 || index >= _rows.Count || _rows[index].IsSection)
            return;
        if (e.Button == MouseButtons.Left)
            ActivateHit(index);
        else if (e.Button == MouseButtons.Right)
        {
            _menuIndex = index;
            RecentEntry recent = _rows[index].Entry;
            _tip.Hide(_canvas);
            _tip.SetToolTip(_canvas, "");
            _menuEntry = ToDirEntry(recent);
            if (_menuEntry == null)
                return;
            bool pinned = _menuEntry.IsDirectory && _session.IsPathPinned(_menuEntry.FullPath);
            string pasteFolder = _menuEntry.IsDirectory
                ? _menuEntry.FullPath
                : Path.GetDirectoryName(_menuEntry.FullPath);
            bool canPaste = !string.IsNullOrEmpty(pasteFolder) && Directory.Exists(pasteFolder)
                && ShellClipboard.CanPaste();
            try
            {
                _ctxMenu.ShowForItem(_canvas, e.Location, _menuEntry, pinned, canPaste);
            }
            catch (Exception ex)
            {
                Program.LogError(ex, "context-menu");
                Status("Menu failed: " + ex.Message);
            }
        }
    }

    private void ActivateHit(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _rows.Count || _rows[rowIndex].IsSection)
            return;
        RecentEntry entry = _rows[rowIndex].Entry;
        if (entry == null)
            return;
        _session.OnRecentItemClicked(entry.Path);
    }

    private static DirEntry ToDirEntry(RecentEntry recent)
    {
        if (recent == null || string.IsNullOrEmpty(recent.Path))
            return null;
        DirEntry entry = new DirEntry();
        entry.FullPath = recent.Path;
        entry.IsDirectory = recent.IsDirectory;
        entry.Name = PinStore.TitleFromPath(recent.Path);
        if (string.IsNullOrEmpty(entry.Name))
            entry.Name = recent.Title;
        if (string.IsNullOrEmpty(entry.Name))
            entry.Name = recent.Path;
        try
        {
            if (recent.IsDirectory)
            {
                DirectoryInfo dir = new DirectoryInfo(recent.Path);
                entry.TypeName = "File folder";
                entry.LastWriteTime = dir.LastWriteTime;
                entry.HasDate = true;
            }
            else
            {
                FileInfo file = new FileInfo(recent.Path);
                entry.TypeName = string.IsNullOrEmpty(file.Extension) ? "File" : file.Extension.TrimStart('.').ToUpperInvariant() + " File";
                entry.Length = file.Exists ? file.Length : 0;
                entry.HasSize = file.Exists;
                entry.LastWriteTime = file.Exists ? file.LastWriteTime : DateTime.MinValue;
                entry.HasDate = file.Exists;
            }
        }
        catch
        {
        }
        return entry;
    }

    private bool HasMenuPath()
    {
        return _menuEntry != null && !string.IsNullOrEmpty(_menuEntry.FullPath);
    }

    private void Status(string text)
    {
        _session.ShowStatus(text);
    }

    private void RefreshAfterChange()
    {
        _session.NotifyRecentMenuClosed();
    }

    private void OpenMenuWith()
    {
        if (!HasMenuPath() || _menuEntry.IsDirectory)
            return;
        if (!ShellFileOps.OpenWith(_menuEntry.FullPath))
            Status("Could not open Open with dialog");
        else
            RecentSource.NotifyAccess(_menuEntry.FullPath);
    }

    private void OpenMenuIn(string appId)
    {
        if (!HasMenuPath())
            return;
        if (!OpenInCatalog.LaunchById(appId, _menuEntry.FullPath))
            Status("Could not open with " + appId);
        else
            Status("Opened with " + appId);
    }

    private void PinMenuFolder()
    {
        if (!HasMenuPath() || !_menuEntry.IsDirectory)
            return;
        if (_session.IsPathPinned(_menuEntry.FullPath))
        {
            _session.OnUnpinPath(_menuEntry.FullPath);
            Status("Unpinned");
        }
        else if (_session.PinFolderPath(_menuEntry.FullPath))
            Status("Pinned " + _menuEntry.Name);
        else
            Status("Could not pin");
    }

    private void ClipboardMenu(bool cut)
    {
        if (!HasMenuPath())
            return;
        if (ShellClipboard.SetFiles(new string[] { _menuEntry.FullPath }, cut))
            Status(cut ? "Cut to clipboard" : "Copied to clipboard");
        else
            Status("Clipboard failed");
    }

    private void PasteMenu()
    {
        if (!HasMenuPath())
            return;
        string folder = _menuEntry.IsDirectory ? _menuEntry.FullPath : Path.GetDirectoryName(_menuEntry.FullPath);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            Status("Cannot paste here");
            return;
        }
        string status;
        if (ShellClipboard.PasteInto(folder, out status))
        {
            Status(status ?? "Pasted");
            RefreshAfterChange();
        }
        else
            Status(status ?? "Paste failed");
    }

    private void CopyMenuPath()
    {
        if (!HasMenuPath())
            return;
        try
        {
            Clipboard.SetText(_menuEntry.FullPath);
            Status("Path copied");
        }
        catch
        {
        }
    }

    private void CopyMenuName()
    {
        if (!HasMenuPath())
            return;
        string name = Path.GetFileName(_menuEntry.FullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrEmpty(name))
            name = _menuEntry.Name;
        try
        {
            Clipboard.SetText(name ?? "");
            Status("Name copied");
        }
        catch
        {
        }
    }

    private void CopyMenuPathQuoted()
    {
        if (!HasMenuPath())
            return;
        try
        {
            Clipboard.SetText("\"" + _menuEntry.FullPath + "\"");
            Status("Copied quoted path");
        }
        catch (Exception ex)
        {
            Status(ex.Message);
        }
    }

    private void CopyMenuHash()
    {
        if (!HasMenuPath() || _menuEntry.IsDirectory)
            return;
        string error;
        string hash = ShellFileOps.Sha256Hex(_menuEntry.FullPath, out error);
        if (hash == null)
        {
            Status("Hash failed: " + (error ?? "unknown error"));
            return;
        }
        try
        {
            Clipboard.SetText(hash);
            Status("Copied SHA-256");
        }
        catch (Exception ex)
        {
            Status(ex.Message);
        }
    }

    private void RenameMenu()
    {
        if (!HasMenuPath())
            return;
        string newName = NamePromptForm.Ask(this, "Rename", "New name:", _menuEntry.Name);
        if (string.IsNullOrEmpty(newName) || string.Equals(newName, _menuEntry.Name, StringComparison.Ordinal))
            return;
        string error;
        string dest = ShellFileOps.Rename(_menuEntry.FullPath, newName, out error);
        if (dest == null)
        {
            Status("Rename failed: " + (error ?? "unknown error"));
            return;
        }
        Status("Renamed to " + Path.GetFileName(dest));
        RefreshAfterChange();
    }

    private void DeleteMenu()
    {
        if (!HasMenuPath())
            return;
        string kind = _menuEntry.IsDirectory ? "folder" : "file";
        DialogResult answer = MessageBox.Show(
            this,
            "Send this " + kind + " to the Recycle Bin?\n\n" + _menuEntry.FullPath,
            "QuickBrowse",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return;
        if (ShellFileOps.SendToRecycleBin(Handle, new string[] { _menuEntry.FullPath }))
        {
            Status("Moved to Recycle Bin: " + _menuEntry.Name);
            RefreshAfterChange();
        }
        else
            Status("Could not delete");
    }

    private void DuplicateMenu()
    {
        if (!HasMenuPath())
            return;
        string error;
        string dest = ShellFileOps.Duplicate(_menuEntry.FullPath, out error);
        if (dest == null)
        {
            Status("Duplicate failed: " + (error ?? "unknown error"));
            return;
        }
        Status("Duplicated " + Path.GetFileName(dest));
        RefreshAfterChange();
    }

    private void ShortcutMenu()
    {
        if (!HasMenuPath())
            return;
        string error;
        string lnk = ShellFileOps.CreateShortcut(_menuEntry.FullPath, out error);
        if (lnk == null)
        {
            Status("Shortcut failed: " + (error ?? "unknown error"));
            return;
        }
        Status("Created " + Path.GetFileName(lnk));
        RefreshAfterChange();
    }

    private void RunMenuAsAdmin()
    {
        if (!HasMenuPath() || _menuEntry.IsDirectory)
            return;
        if (!ShellFileOps.RunAsAdministrator(_menuEntry.FullPath))
            Status("Could not elevate");
        else
            Status("Started elevated");
    }

    private void ShowMenuInExplorer()
    {
        if (!HasMenuPath())
            return;
        try
        {
            Process.Start("explorer.exe", "/select,\"" + _menuEntry.FullPath + "\"");
        }
        catch (Exception ex)
        {
            Status(ex.Message);
        }
    }

    private void ShowMenuProperties()
    {
        if (!HasMenuPath())
            return;
        if (!ShellFileOps.ShowProperties(Handle, _menuEntry.FullPath))
            Status("Could not open Properties");
    }

    private void SendToMenu(string destId)
    {
        if (!HasMenuPath())
            return;
        string error;
        string dest = SendToCatalog.CopyTo(destId, _menuEntry.FullPath, out error);
        if (dest == null)
            Status("Send to failed: " + (error ?? "unknown error"));
        else
            Status("Sent to " + destId + ": " + Path.GetFileName(dest));
    }

    private void CompressMenu(string kindName)
    {
        if (!HasMenuPath())
            return;
        ArchiveProviderKind kind;
        if (!TryParseArchiveKind(kindName, out kind))
        {
            Status("Unknown archive tool");
            return;
        }
        if (kind == ArchiveProviderKind.ZipManaged)
        {
            string error;
            string zip = ZipOps.Compress(_menuEntry.FullPath, out error);
            if (zip == null)
                Status("Compress failed: " + (error ?? "unknown error"));
            else
            {
                Status("Created " + Path.GetFileName(zip));
                RefreshAfterChange();
            }
            return;
        }
        ArchiveProvider provider = FindArchiveProvider(kind);
        if (provider == null)
        {
            Status("Archive tool not found");
            return;
        }
        string dest = ArchiveCatalog.SuggestZipPath(_menuEntry.FullPath);
        if (string.IsNullOrEmpty(dest))
        {
            Status("Could not choose archive path");
            return;
        }
        string args = ArchiveCatalog.CompressArgs(kind, _menuEntry.FullPath, dest);
        string runError;
        if (!ArchiveCatalog.Run(provider, args, out runError))
            Status("Compress failed: " + (runError ?? "unknown error"));
        else
            Status("Compressing with " + provider.Title + "…");
    }

    private void ExtractMenu(string kindName, string mode)
    {
        if (!HasMenuPath() || !ArchiveCatalog.IsArchivePath(_menuEntry.FullPath))
            return;
        ArchiveProviderKind kind;
        if (!TryParseArchiveKind(kindName, out kind))
        {
            Status("Unknown archive tool");
            return;
        }
        if (kind == ArchiveProviderKind.ZipManaged)
        {
            if (!ZipOps.IsZipPath(_menuEntry.FullPath))
            {
                Status("Built-in extract supports ZIP only");
                return;
            }
            string error;
            string folder = ZipOps.ExtractAll(_menuEntry.FullPath, out error);
            if (folder == null)
                Status("Extract failed: " + (error ?? "unknown error"));
            else
            {
                Status("Extracted to " + Path.GetFileName(folder));
                RefreshAfterChange();
            }
            return;
        }
        ArchiveProvider provider = FindArchiveProvider(kind);
        if (provider == null)
        {
            Status("Archive tool not found");
            return;
        }
        string args;
        if (string.Equals(mode, "here", StringComparison.OrdinalIgnoreCase))
            args = ArchiveCatalog.ExtractHereArgs(kind, _menuEntry.FullPath);
        else
        {
            string destFolder = ArchiveCatalog.SuggestExtractFolder(_menuEntry.FullPath);
            if (string.IsNullOrEmpty(destFolder))
            {
                Status("Could not choose extract folder");
                return;
            }
            try { Directory.CreateDirectory(destFolder); }
            catch { }
            args = ArchiveCatalog.ExtractToFolderArgs(kind, _menuEntry.FullPath, destFolder);
        }
        string runError;
        if (!ArchiveCatalog.Run(provider, args, out runError))
            Status("Extract failed: " + (runError ?? "unknown error"));
        else
            Status("Extracting with " + provider.Title + "…");
    }

    private void TerminalMenu(string kind)
    {
        if (!HasMenuPath())
            return;
        string folder = _menuEntry.IsDirectory ? _menuEntry.FullPath : Path.GetDirectoryName(_menuEntry.FullPath);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            Status("No folder for Terminal");
            return;
        }
        if (!ShellFileOps.OpenTerminalHere(folder, kind))
            Status("Could not open Terminal");
        else
            Status("Opened Terminal");
    }

    private static bool TryParseArchiveKind(string name, out ArchiveProviderKind kind)
    {
        kind = ArchiveProviderKind.ZipManaged;
        if (string.IsNullOrEmpty(name))
            return false;
        try
        {
            kind = (ArchiveProviderKind)Enum.Parse(typeof(ArchiveProviderKind), name, true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static ArchiveProvider FindArchiveProvider(ArchiveProviderKind kind)
    {
        IList<ArchiveProvider> all = ArchiveCatalog.DetectedProviders();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Kind == kind)
                return all[i];
        }
        return null;
    }

    private int HitIndex(Point pt)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].Bounds.Contains(pt))
                return i;
        }
        return -1;
    }

    private uint NativeDpi()
    {
        try { return GetDpiForWindow(Handle); }
        catch { return 96; }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private sealed class CanvasPanel : Panel
    {
        public CanvasPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            UpdateStyles();
        }
    }
}
