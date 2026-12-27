using System;
using System.Drawing;
using System.Drawing.Drawing2D;

/// <summary>
/// Small colored toolbar glyphs (vector-ish) for chrome chips.
/// </summary>
internal static class ChromeIcons
{
    public static readonly Color CopyInk = Color.FromArgb(255, 0x60, 0xCD, 0xFF);
    public static readonly Color DeleteInk = Color.FromArgb(255, 0xFF, 0x6B, 0x6B);
    public static readonly Color ExplorerInk = Color.FromArgb(255, 0xF2, 0xC4, 0x6D);
    public static readonly Color TilesInk = Color.FromArgb(255, 0x9B, 0xD4, 0xFF);
    public static readonly Color ContentInk = Color.FromArgb(255, 0xA8, 0xD5, 0xA2);
    public static readonly Color DetailsInk = Color.FromArgb(255, 0xD0, 0xD4, 0xDC);
    public static readonly Color NavInk = Color.FromArgb(255, 0xE8, 0xEB, 0xF0);
    public static readonly Color CloseInk = Color.FromArgb(255, 0xB8, 0xBE, 0xC8);
    public static readonly Color NewFolderInk = Color.FromArgb(255, 0xF2, 0xC4, 0x6D);
    public static readonly Color RefreshInk = Color.FromArgb(255, 0x9B, 0xD4, 0xFF);
    public static readonly Color ClipboardInk = Color.FromArgb(255, 0xC5, 0xCB, 0xD6);
    public static readonly Color CutInk = Color.FromArgb(255, 0xF2, 0xC4, 0x6D);
    public static readonly Color PasteInk = Color.FromArgb(255, 0xA8, 0xD5, 0xA2);
    public static readonly Color RenameInk = Color.FromArgb(255, 0x9B, 0xD4, 0xFF);
    public static readonly Color SendToInk = Color.FromArgb(255, 0xC5, 0xCB, 0xD6);
    public static readonly Color OpenWithInk = Color.FromArgb(255, 0x60, 0xCD, 0xFF);
    public static readonly Color CompressInk = Color.FromArgb(255, 0xF2, 0xC4, 0x6D);
    public static readonly Color ExtractInk = Color.FromArgb(255, 0xA8, 0xD5, 0xA2);
    public static readonly Color MultiSelectInk = Color.FromArgb(255, 0x60, 0xCD, 0xFF);

    public static Bitmap Make(int size, Action<Graphics, int> draw)
    {
        if (size < 12) size = 12;
        Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            draw(g, size);
        }
        return bmp;
    }

    public static Bitmap Back(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            using (Pen pen = new Pen(NavInk, Math.Max(1.5f, s / 10f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float m = s * 0.22f;
                float cx = s * 0.55f;
                float cy = s * 0.5f;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(cx + s * 0.12f, m),
                    new PointF(m + s * 0.08f, cy),
                    new PointF(cx + s * 0.12f, s - m)
                });
            }
        });
    }

    public static Bitmap Up(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            using (Pen pen = new Pen(NavInk, Math.Max(1.5f, s / 10f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float m = s * 0.22f;
                float cx = s * 0.5f;
                float cy = s * 0.55f;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(m, cy + s * 0.12f),
                    new PointF(cx, m + s * 0.08f),
                    new PointF(s - m, cy + s * 0.12f)
                });
            }
        });
    }

    public static Bitmap Copy(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            RectangleF back = new RectangleF(3.5f * u, 2.5f * u, 8f * u, 9.5f * u);
            RectangleF front = new RectangleF(5.5f * u, 4.5f * u, 8f * u, 9.5f * u);
            using (Pen pen = new Pen(CopyInk, Math.Max(1.4f, 1.4f * u)))
            {
                g.DrawRectangle(pen, back.X, back.Y, back.Width, back.Height);
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(40, CopyInk)))
                    g.FillRectangle(fill, front);
                g.DrawRectangle(pen, front.X, front.Y, front.Width, front.Height);
            }
        });
    }

    public static Bitmap Delete(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(DeleteInk, Math.Max(1.4f, 1.5f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                // lid
                g.DrawLine(pen, 4f * u, 5f * u, 12f * u, 5f * u);
                g.DrawLine(pen, 6.5f * u, 3.5f * u, 9.5f * u, 3.5f * u);
                // can
                g.DrawLine(pen, 5f * u, 5f * u, 5.8f * u, 13f * u);
                g.DrawLine(pen, 11f * u, 5f * u, 10.2f * u, 13f * u);
                g.DrawLine(pen, 5.8f * u, 13f * u, 10.2f * u, 13f * u);
                g.DrawLine(pen, 7.5f * u, 6.5f * u, 7.5f * u, 11.5f * u);
                g.DrawLine(pen, 9.2f * u, 6.5f * u, 9.2f * u, 11.5f * u);
            }
        });
    }

    public static Bitmap Explorer(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(70, ExplorerInk)))
            using (Pen pen = new Pen(ExplorerInk, Math.Max(1.3f, 1.4f * u)))
            {
                // tab
                g.FillRectangle(fill, 3f * u, 4f * u, 5f * u, 2.2f * u);
                g.DrawRectangle(pen, 3f * u, 4f * u, 5f * u, 2.2f * u);
                // body
                RectangleF body = new RectangleF(3f * u, 6f * u, 10f * u, 7f * u);
                g.FillRectangle(fill, body);
                g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
            }
        });
    }

    public static Bitmap TilesView(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(TilesInk, Math.Max(1.3f, 1.3f * u)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(55, TilesInk)))
            {
                RectangleF icon = new RectangleF(3f * u, 3.5f * u, 4.5f * u, 4.5f * u);
                g.FillRectangle(fill, icon);
                g.DrawRectangle(pen, icon.X, icon.Y, icon.Width, icon.Height);
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 9f * u, 4.5f * u, 13f * u, 4.5f * u);
                g.DrawLine(pen, 9f * u, 7f * u, 12f * u, 7f * u);
                g.DrawLine(pen, 9f * u, 10.5f * u, 13f * u, 10.5f * u);
                g.DrawLine(pen, 9f * u, 12.5f * u, 11.5f * u, 12.5f * u);
            }
        });
    }

    public static Bitmap ContentView(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(ContentInk, Math.Max(1.3f, 1.3f * u)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(55, ContentInk)))
            {
                RectangleF icon = new RectangleF(3f * u, 4f * u, 5f * u, 8f * u);
                g.FillRectangle(fill, icon);
                g.DrawRectangle(pen, icon.X, icon.Y, icon.Width, icon.Height);
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 9.5f * u, 5.5f * u, 13f * u, 5.5f * u);
                g.DrawLine(pen, 9.5f * u, 8.5f * u, 12.5f * u, 8.5f * u);
                g.DrawLine(pen, 9.5f * u, 11.5f * u, 13f * u, 11.5f * u);
            }
        });
    }

    public static Bitmap DetailsView(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(DetailsInk, Math.Max(1.3f, 1.35f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 3f * u, 3.5f * u, 13f * u, 3.5f * u);
                for (int i = 0; i < 3; i++)
                {
                    float y = (6.2f + i * 2.8f) * u;
                    g.DrawLine(pen, 3.5f * u, y, 7.2f * u, y);
                    g.DrawLine(pen, 8.2f * u, y, 10.2f * u, y);
                    g.DrawLine(pen, 11f * u, y, 13f * u, y);
                }
            }
        });
    }

    public static Bitmap Close(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            using (Pen pen = new Pen(CloseInk, Math.Max(1.5f, s / 10f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float m = s * 0.28f;
                g.DrawLine(pen, m, m, s - m, s - m);
                g.DrawLine(pen, s - m, m, m, s - m);
            }
        });
    }

    public static Bitmap NewFolder(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(70, NewFolderInk)))
            using (Pen pen = new Pen(NewFolderInk, Math.Max(1.3f, 1.4f * u)))
            {
                g.FillRectangle(fill, 3f * u, 4f * u, 5f * u, 2.2f * u);
                g.DrawRectangle(pen, 3f * u, 4f * u, 5f * u, 2.2f * u);
                RectangleF body = new RectangleF(3f * u, 6f * u, 10f * u, 7f * u);
                g.FillRectangle(fill, body);
                g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 10.5f * u, 8f * u, 10.5f * u, 12f * u);
                g.DrawLine(pen, 8.5f * u, 10f * u, 12.5f * u, 10f * u);
            }
        });
    }

    public static Bitmap Refresh(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(RefreshInk, Math.Max(1.5f, 1.5f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                RectangleF arc = new RectangleF(3.5f * u, 3.5f * u, 9f * u, 9f * u);
                g.DrawArc(pen, arc, 40f, 250f);
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(11.5f * u, 3.2f * u),
                    new PointF(13f * u, 5.5f * u),
                    new PointF(10.2f * u, 6.2f * u)
                });
            }
        });
    }

    public static Bitmap Clipboard(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(ClipboardInk, Math.Max(1.3f, 1.35f * u)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(50, ClipboardInk)))
            {
                RectangleF board = new RectangleF(4.5f * u, 3.5f * u, 7f * u, 10f * u);
                g.FillRectangle(fill, board);
                g.DrawRectangle(pen, board.X, board.Y, board.Width, board.Height);
                g.DrawRectangle(pen, 6f * u, 2.5f * u, 4f * u, 2.2f * u);
            }
        });
    }

    public static Bitmap Cut(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(CutInk, Math.Max(1.4f, 1.45f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawEllipse(pen, 2.8f * u, 2.8f * u, 4.2f * u, 4.2f * u);
                g.DrawEllipse(pen, 9f * u, 2.8f * u, 4.2f * u, 4.2f * u);
                g.DrawLine(pen, 5f * u, 7f * u, 8f * u, 13f * u);
                g.DrawLine(pen, 11f * u, 7f * u, 8f * u, 13f * u);
            }
        });
    }

    public static Bitmap Paste(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(PasteInk, Math.Max(1.3f, 1.35f * u)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(50, PasteInk)))
            {
                RectangleF board = new RectangleF(4f * u, 4f * u, 8f * u, 9.5f * u);
                g.FillRectangle(fill, board);
                g.DrawRectangle(pen, board.X, board.Y, board.Width, board.Height);
                g.DrawRectangle(pen, 5.5f * u, 2.5f * u, 5f * u, 2.4f * u);
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 6.2f * u, 8f * u, 9.8f * u, 8f * u);
                g.DrawLine(pen, 6.2f * u, 10.2f * u, 9.8f * u, 10.2f * u);
            }
        });
    }

    public static Bitmap Rename(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(RenameInk, Math.Max(1.35f, 1.4f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, 3.5f * u, 12.5f * u, 9.5f * u, 3.5f * u);
                g.DrawLine(pen, 9.5f * u, 3.5f * u, 12.2f * u, 5.2f * u);
                g.DrawLine(pen, 3.5f * u, 12.5f * u, 6.2f * u, 12.5f * u);
            }
        });
    }

    public static Bitmap SendTo(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(SendToInk, Math.Max(1.4f, 1.45f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(3f * u, 8f * u),
                    new PointF(10f * u, 8f * u),
                    new PointF(7.5f * u, 5f * u)
                });
                g.DrawLine(pen, 10f * u, 8f * u, 7.5f * u, 11f * u);
                g.DrawLine(pen, 12.5f * u, 4f * u, 12.5f * u, 12f * u);
            }
        });
    }

    public static Bitmap OpenWith(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(OpenWithInk, Math.Max(1.35f, 1.4f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawRectangle(pen, 3f * u, 3.5f * u, 7f * u, 9f * u);
                g.DrawLine(pen, 8.5f * u, 7.5f * u, 13f * u, 4f * u);
                g.DrawLine(pen, 10.5f * u, 4.2f * u, 13f * u, 4f * u);
                g.DrawLine(pen, 13f * u, 4f * u, 12.5f * u, 6.5f * u);
            }
        });
    }

    public static Bitmap Compress(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(CompressInk, Math.Max(1.3f, 1.35f * u)))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(55, CompressInk)))
            {
                RectangleF body = new RectangleF(4f * u, 3f * u, 8f * u, 10.5f * u);
                g.FillRectangle(fill, body);
                g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                for (float y = 5.5f; y <= 11f; y += 1.8f)
                    g.DrawLine(pen, 5.5f * u, y * u, 10.5f * u, y * u);
            }
        });
    }

    public static Bitmap Extract(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(ExtractInk, Math.Max(1.35f, 1.4f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawRectangle(pen, 3.5f * u, 3f * u, 6f * u, 8f * u);
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(10f * u, 6f * u),
                    new PointF(13f * u, 9f * u),
                    new PointF(10f * u, 12f * u)
                });
                g.DrawLine(pen, 13f * u, 9f * u, 7.5f * u, 9f * u);
            }
        });
    }

    public static readonly Color SearchInk = Color.FromArgb(255, 0xA8, 0xB0, 0xBC);

    public static Bitmap Search(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(SearchInk, Math.Max(1.4f, 1.45f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawEllipse(pen, 3.2f * u, 3.2f * u, 7.2f * u, 7.2f * u);
                g.DrawLine(pen, 9.2f * u, 9.2f * u, 12.8f * u, 12.8f * u);
            }
        });
    }

    public static readonly Color MoreInk = Color.FromArgb(255, 0xC5, 0xCB, 0xD6);
    public static readonly Color PinInk = Color.FromArgb(255, 0xF2, 0xC4, 0x6D);
    public static readonly Color RecentInk = Color.FromArgb(255, 0x9B, 0xD4, 0xFF);

    public static Bitmap More(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            float r = Math.Max(1.7f, 1.8f * u);
            float cy = 8f * u - r;
            using (SolidBrush brush = new SolidBrush(MoreInk))
            {
                g.FillEllipse(brush, 4f * u - r, cy, r * 2, r * 2);
                g.FillEllipse(brush, 8f * u - r, cy, r * 2, r * 2);
                g.FillEllipse(brush, 12f * u - r, cy, r * 2, r * 2);
            }
        });
    }

    public static Bitmap Pin(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(PinInk, Math.Max(1.4f, 1.45f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                // pin head
                g.DrawEllipse(pen, 5.5f * u, 2.5f * u, 5f * u, 5f * u);
                // stem
                g.DrawLine(pen, 8f * u, 7.5f * u, 8f * u, 13.5f * u);
            }
        });
    }

    /// <summary>Clock / history glyph for the Recent rail chip.</summary>
    public static Bitmap Recent(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(RecentInk, Math.Max(1.4f, 1.45f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawEllipse(pen, 3.2f * u, 3.2f * u, 9.6f * u, 9.6f * u);
                g.DrawLine(pen, 8f * u, 5.2f * u, 8f * u, 8.2f * u);
                g.DrawLine(pen, 8f * u, 8.2f * u, 10.4f * u, 9.6f * u);
            }
        });
    }

    /// <summary>Checklist glyph for multi-select mode toggle.</summary>
    public static Bitmap MultiSelect(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(MultiSelectInk, Math.Max(1.3f, 1.35f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawRectangle(pen, 2.5f * u, 3f * u, 4.2f * u, 4.2f * u);
                g.DrawRectangle(pen, 2.5f * u, 9f * u, 4.2f * u, 4.2f * u);
                g.DrawLine(pen, 8.2f * u, 5.1f * u, 13.2f * u, 5.1f * u);
                g.DrawLine(pen, 8.2f * u, 11.1f * u, 13.2f * u, 11.1f * u);
            }
            using (Pen check = new Pen(MultiSelectInk, Math.Max(1.4f, 1.4f * u)))
            {
                check.StartCap = LineCap.Round;
                check.EndCap = LineCap.Round;
                check.LineJoin = LineJoin.Round;
                g.DrawLines(check, new PointF[]
                {
                    new PointF(3.2f * u, 5.1f * u),
                    new PointF(4.2f * u, 6.2f * u),
                    new PointF(6f * u, 3.8f * u)
                });
            }
        });
    }

    public static readonly Color EyeInk = Color.FromArgb(255, 0xC5, 0xCB, 0xD6);
    public static readonly Color PowerInk = Color.FromArgb(255, 0xFF, 0x6B, 0x6B);

    public static Bitmap Eye(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(EyeInk, Math.Max(1.4f, 1.4f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                // Eye outline: upper and lower arcs meeting at the corners.
                g.DrawBezier(pen,
                    new PointF(1.8f * u, 8f * u),
                    new PointF(4f * u, 2.4f * u),
                    new PointF(12f * u, 2.4f * u),
                    new PointF(14.2f * u, 8f * u));
                g.DrawBezier(pen,
                    new PointF(14.2f * u, 8f * u),
                    new PointF(12f * u, 13.6f * u),
                    new PointF(4f * u, 13.6f * u),
                    new PointF(1.8f * u, 8f * u));
            }
            using (SolidBrush fill = new SolidBrush(EyeInk))
            {
                g.FillEllipse(fill, 6.4f * u, 6.4f * u, 3.2f * u, 3.2f * u);
            }
        });
    }

    public static Bitmap Power(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(PowerInk, Math.Max(1.5f, 1.5f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, new RectangleF(3f * u, 3f * u, 10f * u, 10f * u), 305f, 250f);
                g.DrawLine(pen, 8f * u, 2.4f * u, 8f * u, 7.6f * u);
            }
        });
    }

    public static Bitmap Startup(int size)
    {
        return Make(size, delegate(Graphics g, int s)
        {
            float u = s / 16f;
            using (Pen pen = new Pen(NavInk, Math.Max(1.4f, 1.4f * u)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawEllipse(pen, 1.6f * u, 1.6f * u, 12.8f * u, 12.8f * u);
            }
            using (SolidBrush fill = new SolidBrush(NavInk))
            {
                PointF[] tri = new PointF[]
                {
                    new PointF(6.4f * u, 4.8f * u),
                    new PointF(6.4f * u, 11.2f * u),
                    new PointF(11.4f * u, 8f * u)
                };
                g.FillPolygon(fill, tri);
            }
        });
    }
}
