using System.Globalization;
using System.Windows;
using System.Windows.Media;
using DesignTool.Models;

namespace DesignTool.Rendering;

public static class ElementRenderer
{
    static readonly FontFamily Family = new("Segoe UI, Malgun Gothic");
    static readonly Typeface Regular = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    static readonly Typeface Semi = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly string[] Names = ["Acme", "Northwind", "Contoso", "Fabrikam", "Adventure"];
    static readonly string[] States = ["Active", "Draft", "Review", "Active", "Hold"];
    static readonly string[] People = ["Mina", "Owen", "Priya", "Leo", "Sara"];

    public static void Draw(DrawingContext dc, DesignElement element, Size size, double pixelsPerDip)
    {
        double w = size.Width;
        double h = size.Height;
        if (w < 1 || h < 1 || double.IsNaN(w) || double.IsNaN(h)) return;

        var bounds = new Rect(0, 0, w, h);
        dc.PushClip(new RectangleGeometry(bounds));
        switch (element.Kind)
        {
            case ElementKind.Rectangle:
                Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
                break;
            case ElementKind.Card:
                DrawCard(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Image:
                DrawImage(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Divider:
                DrawDivider(dc, bounds, element);
                break;
            case ElementKind.WindowBar:
                DrawWindowBar(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.BrowserBar:
                DrawBrowserBar(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Navbar:
                DrawNavbar(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Sidebar:
                DrawSidebar(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Button:
                Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
                Label(dc, element.Text, Inset(bounds, 10), element.Bold, element.FontSize, Paint.Brush(element.Foreground), pixelsPerDip, TextAlignment.Center, VerticalAlignment.Center, false);
                break;
            case ElementKind.OutlineButton:
                Box(dc, bounds, Paint.IsClear(element.Fill) ? null : element.Fill, element.Foreground, 1.5, element.CornerRadius);
                Label(dc, element.Text, Inset(bounds, 10), element.Bold, element.FontSize, Paint.Brush(element.Foreground), pixelsPerDip, TextAlignment.Center, VerticalAlignment.Center, false);
                break;
            case ElementKind.TextField:
                Box(dc, bounds, element.Fill, "#D0D5DD", 1, element.CornerRadius);
                Label(dc, element.Text, Inset(bounds, 12, 8), element.Bold, element.FontSize, Paint.Brush(element.Foreground), pixelsPerDip, TextAlignment.Left, VerticalAlignment.Center, false);
                break;
            case ElementKind.Search:
                DrawSearch(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Dropdown:
                DrawDropdown(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Checkbox:
                DrawCheckbox(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Radio:
                DrawRadio(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Toggle:
                DrawToggle(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Badge:
                Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
                Label(dc, element.Text, Inset(bounds, 8, 2), element.Bold, element.FontSize, Paint.Brush(element.Foreground), pixelsPerDip, TextAlignment.Center, VerticalAlignment.Center, false);
                break;
            case ElementKind.Progress:
                DrawProgress(dc, bounds, element);
                break;
            case ElementKind.Heading:
            case ElementKind.Text:
                if (!Paint.IsClear(element.Fill))
                    Box(dc, bounds, element.Fill, null, 0, 4);
                Label(dc, element.Text, bounds, element.Bold, element.FontSize, Paint.Brush(element.Foreground), pixelsPerDip, TextAlignment.Left, VerticalAlignment.Top, true);
                break;
            case ElementKind.Avatar:
                DrawAvatar(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.ListItem:
                DrawListItem(dc, bounds, element, pixelsPerDip);
                break;
            case ElementKind.Table:
                DrawTable(dc, bounds, element, pixelsPerDip);
                break;
        }
        dc.Pop();
    }

    static void DrawCard(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, "#E4E7EC", 1, element.CornerRadius);
        var parts = (element.Text ?? "").Split('\n', 2);
        var title = parts[0];
        var body = parts.Length > 1 ? parts[1] : "Supporting text";
        var inner = Inset(bounds, 16);
        Label(dc, title, new Rect(inner.X, inner.Y, inner.Width, Math.Min(32, inner.Height)), true, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Top, false);
        if (inner.Height > 36)
        {
            Label(dc, body, new Rect(inner.X, inner.Y + 32, inner.Width, inner.Height - 32), false, Math.Max(12, element.FontSize - 2), Paint.Brush("#667085"), ppd, TextAlignment.Left, VerticalAlignment.Top, true);
        }
    }

    static void DrawImage(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        double radius = element.CornerRadius;
        var photo = Paint.Image(element.ImagePath);
        if (photo != null)
        {
            DrawPhoto(dc, photo, bounds, radius);
            return;
        }

        Box(dc, bounds, element.Fill, null, 0, radius);
        var icon = new Rect(bounds.X + bounds.Width * 0.3, bounds.Y + bounds.Height * 0.22, bounds.Width * 0.4, bounds.Height * 0.36);
        PictureIcon(dc, icon, Paint.Brush(element.Foreground));
        if (!string.IsNullOrWhiteSpace(element.Text))
        {
            Label(dc, element.Text, new Rect(12, bounds.Height * 0.62, Math.Max(0, bounds.Width - 24), bounds.Height * 0.28), false, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Center, VerticalAlignment.Top, false);
        }
    }

    static void DrawPhoto(DrawingContext dc, ImageSource source, Rect bounds, double radius)
    {
        double rad = ClampRadius(bounds, radius);
        dc.PushClip(new RectangleGeometry(bounds, rad, rad));
        double bw = source.Width;
        double bh = source.Height;
        if (bw > 1 && bh > 1)
        {
            double scale = Math.Max(bounds.Width / bw, bounds.Height / bh);
            double dw = bw * scale;
            double dh = bh * scale;
            dc.DrawImage(source, new Rect(bounds.X + (bounds.Width - dw) / 2, bounds.Y + (bounds.Height - dh) / 2, dw, dh));
        }
        dc.Pop();
    }

    static void DrawDivider(DrawingContext dc, Rect bounds, DesignElement element)
    {
        var pen = PenOf(element.Fill, 1);
        if (bounds.Width >= bounds.Height)
        {
            double y = bounds.Height / 2;
            dc.DrawLine(pen, new Point(0, y), new Point(bounds.Width, y));
        }
        else
        {
            double x = bounds.Width / 2;
            dc.DrawLine(pen, new Point(x, 0), new Point(x, bounds.Height));
        }
    }

    static void DrawWindowBar(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
        dc.DrawLine(PenOf("#E4E7EC", 1), new Point(0, bounds.Height - 0.5), new Point(bounds.Width, bounds.Height - 0.5));
        double buttons = Math.Min(138, Math.Max(0, bounds.Width - 24));
        Label(dc, element.Text, new Rect(12, 0, Math.Max(0, bounds.Width - buttons - 16), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
        var ink = Paint.Brush("#344054");
        DrawWindowButtons(dc, bounds, ink);
    }

    static void DrawWindowButtons(DrawingContext dc, Rect bounds, Brush ink)
    {
        if (bounds.Width < 80) return;
        double bw = 46;
        double cy = bounds.Height / 2;
        var min = new Point(bounds.Width - bw * 2.5, cy);
        var max = new Point(bounds.Width - bw * 1.5, cy);
        var close = new Point(bounds.Width - bw * 0.5, cy);
        var pen = new Pen(ink, 1.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        dc.DrawLine(pen, new Point(min.X - 5, min.Y), new Point(min.X + 5, min.Y));
        dc.DrawRectangle(null, pen, new Rect(max.X - 5, max.Y - 5, 10, 10));
        dc.DrawLine(pen, new Point(close.X - 5, close.Y - 5), new Point(close.X + 5, close.Y + 5));
        dc.DrawLine(pen, new Point(close.X + 5, close.Y - 5), new Point(close.X - 5, close.Y + 5));
    }

    static void DrawBrowserBar(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
        var tab = new Rect(12, 8, Math.Min(168, Math.Max(48, bounds.Width * 0.22)), 28);
        Box(dc, tab, "#FFFFFF", null, 0, 8);
        Label(dc, "Page", Inset(tab, 10, 0), true, 12, Paint.Brush("#101828"), ppd, TextAlignment.Left, VerticalAlignment.Center, false);

        double rowY = Math.Min(46, Math.Max(36, bounds.Height - 40));
        var ink = Paint.Brush("#344054");
        ArrowLeft(dc, new Point(28, rowY + 16), ink);
        RefreshIcon(dc, new Point(56, rowY + 16), ink);
        var address = new Rect(76, rowY, Math.Max(10, bounds.Width - 92), Math.Min(32, Math.Max(16, bounds.Height - rowY - 8)));
        Box(dc, address, "#FFFFFF", "#E4E7EC", 1, 8);
        Label(dc, element.Text, Inset(address, 12, 0), false, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
    }

    static void DrawNavbar(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
        dc.DrawLine(PenOf("#E4E7EC", 1), new Point(0, bounds.Height - 0.5), new Point(bounds.Width, bounds.Height - 0.5));
        double mark = Math.Min(28, Math.Max(16, bounds.Height - 16));
        var markRect = new Rect(16, (bounds.Height - mark) / 2, mark, mark);
        var markFill = Paint.IsClear(element.Foreground) ? Paint.Brush("#101828") : Paint.Brush(element.Foreground);
        Box(dc, markRect, element.Foreground, null, 0, 7);
        var letter = Paint.IsClear(element.Fill) ? Brushes.White : Paint.Brush(element.Fill);
        Label(dc, Initial(element.Text), markRect, true, Math.Max(11, mark * 0.46), letter, ppd, TextAlignment.Center, VerticalAlignment.Center, false);
        Label(dc, element.Text, new Rect(markRect.Right + 10, 0, Math.Max(0, bounds.Width * 0.4), bounds.Height), element.Bold, element.FontSize, markFill, ppd, TextAlignment.Left, VerticalAlignment.Center, false);
        if (bounds.Width > 520)
        {
            Label(dc, "Home      Products      Account", new Rect(bounds.Width * 0.35, 0, bounds.Width * 0.65 - 20, bounds.Height), false, Math.Max(12, element.FontSize - 2), Paint.Brush("#344054"), ppd, TextAlignment.Right, VerticalAlignment.Center, false);
        }
    }

    static void DrawSidebar(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
        dc.DrawLine(PenOf("#E4E7EC", 1), new Point(bounds.Width - 0.5, 0), new Point(bounds.Width - 0.5, bounds.Height));
        double mark = 28;
        var markRect = new Rect(16, 16, mark, mark);
        Box(dc, markRect, "#2563EB", null, 0, 8);
        Label(dc, Initial(element.Text), markRect, true, 13, Brushes.White, ppd, TextAlignment.Center, VerticalAlignment.Center, false);
        Label(dc, element.Text, new Rect(52, 16, Math.Max(0, bounds.Width - 68), 28), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);

        string[] items = ["Home", "Search", "Projects", "Settings", "Help"];
        double y = 64;
        foreach (var (item, index) in items.Select((item, index) => (item, index)))
        {
            if (y + 36 > bounds.Height - 8) break;
            var row = new Rect(12, y, Math.Max(0, bounds.Width - 24), 34);
            if (index == 0)
                Box(dc, row, "#E8F0FE", null, 0, 8);
            var color = index == 0 ? Paint.Brush("#1D4ED8") : Paint.Brush("#344054");
            Label(dc, item, Inset(row, 12, 0), index == 0, 14, color, ppd, TextAlignment.Left, VerticalAlignment.Center, false);
            y += 38;
        }
    }

    static void DrawSearch(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, null, 0, element.CornerRadius);
        Magnifier(dc, new Point(18, bounds.Height / 2), 6, Paint.Brush(element.Foreground));
        Label(dc, element.Text, new Rect(32, 0, Math.Max(0, bounds.Width - 44), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
    }

    static void DrawDropdown(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, "#D0D5DD", 1, element.CornerRadius);
        Label(dc, element.Text, new Rect(12, 0, Math.Max(0, bounds.Width - 36), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
        Chevron(dc, new Point(bounds.Width - 16, bounds.Height / 2), down: true, Paint.Brush("#667085"));
    }

    static void DrawCheckbox(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        double box = Math.Min(16, Math.Max(10, bounds.Height - 6));
        var rect = new Rect(2, (bounds.Height - box) / 2, box, box);
        Box(dc, rect, element.Fill, null, 0, 4);
        Check(dc, rect);
        Label(dc, element.Text, new Rect(box + 12, 0, Math.Max(0, bounds.Width - box - 14), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
    }

    static void DrawRadio(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        double d = Math.Min(16, Math.Max(10, bounds.Height - 6));
        var center = new Point(2 + d / 2, bounds.Height / 2);
        var accent = Paint.Brush(element.Fill);
        dc.DrawEllipse(null, PenOf(element.Fill, 1.5), center, d / 2 - 0.75, d / 2 - 0.75);
        dc.DrawEllipse(accent, null, center, Math.Max(2, d / 2 - 5), Math.Max(2, d / 2 - 5));
        Label(dc, element.Text, new Rect(d + 12, 0, Math.Max(0, bounds.Width - d - 14), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
    }

    static void DrawToggle(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        double tw = 36;
        double th = Math.Min(20, Math.Max(12, bounds.Height - 4));
        var track = new Rect(2, (bounds.Height - th) / 2, tw, th);
        Box(dc, track, element.Fill, null, 0, 999);
        double knob = Math.Max(6, th - 6);
        dc.DrawEllipse(Brushes.White, null, new Point(track.Right - th / 2, track.Y + th / 2), knob / 2, knob / 2);
        Label(dc, element.Text, new Rect(tw + 12, 0, Math.Max(0, bounds.Width - tw - 14), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
    }

    static void DrawProgress(DrawingContext dc, Rect bounds, DesignElement element)
    {
        double rad = ClampRadius(bounds, element.CornerRadius > 0 ? element.CornerRadius : bounds.Height / 2);
        Box(dc, bounds, "#E4E7EC", null, 0, rad);
        var fill = new Rect(0, 0, Math.Max(4, bounds.Width * 0.65), bounds.Height);
        dc.PushClip(new RectangleGeometry(bounds, rad, rad));
        dc.DrawRoundedRectangle(Paint.Brush(element.Fill), null, fill, rad, rad);
        dc.Pop();
    }

    static void DrawAvatar(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        var center = new Point(bounds.Width / 2, bounds.Height / 2);
        dc.DrawEllipse(Paint.Brush(element.Fill), null, center, bounds.Width / 2, bounds.Height / 2);
        Label(dc, Initials(element.Text), bounds, true, Math.Max(10, Math.Min(element.FontSize, bounds.Height * 0.4)), Paint.Brush(element.Foreground), ppd, TextAlignment.Center, VerticalAlignment.Center, false);
    }

    static void DrawListItem(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        Box(dc, bounds, element.Fill, "#E4E7EC", 1, element.CornerRadius);
        double d = Math.Min(28, Math.Max(16, bounds.Height - 16));
        var avatar = new Rect(12, (bounds.Height - d) / 2, d, d);
        dc.DrawEllipse(Paint.Brush("#E8F0FE"), null, new Point(avatar.X + d / 2, avatar.Y + d / 2), d / 2, d / 2);
        Label(dc, Initials(element.Text), avatar, true, Math.Max(10, d * 0.38), Paint.Brush("#1D4ED8"), ppd, TextAlignment.Center, VerticalAlignment.Center, false);
        Label(dc, element.Text, new Rect(avatar.Right + 10, 0, Math.Max(0, bounds.Width - avatar.Right - 36), bounds.Height), element.Bold, element.FontSize, Paint.Brush(element.Foreground), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
        Chevron(dc, new Point(bounds.Width - 16, bounds.Height / 2), down: false, Paint.Brush("#98A2B3"));
    }

    static void DrawTable(DrawingContext dc, Rect bounds, DesignElement element, double ppd)
    {
        double rad = ClampRadius(bounds, element.CornerRadius);
        Box(dc, bounds, element.Fill, "#E4E7EC", 1, rad);
        var cols = (element.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (cols.Length == 0) cols = ["Name", "Status", "Owner"];
        double headerH = Math.Min(36, Math.Max(22, bounds.Height * 0.22));
        int rows = Math.Max(1, (int)((bounds.Height - headerH) / 28));
        double rowH = (bounds.Height - headerH) / rows;
        double colW = bounds.Width / cols.Length;

        dc.PushClip(new RectangleGeometry(Inset(bounds, 1), Math.Max(0, rad - 1), Math.Max(0, rad - 1)));
        dc.DrawRectangle(Paint.Brush("#F9FAFB"), null, new Rect(0, 0, bounds.Width, headerH));
        var line = PenOf("#E4E7EC", 1);
        dc.DrawLine(line, new Point(0, headerH), new Point(bounds.Width, headerH));
        for (int c = 1; c < cols.Length; c++)
            dc.DrawLine(line, new Point(colW * c, 0), new Point(colW * c, bounds.Height));
        for (int r = 1; r < rows; r++)
            dc.DrawLine(line, new Point(0, headerH + rowH * r), new Point(bounds.Width, headerH + rowH * r));

        for (int c = 0; c < cols.Length; c++)
        {
            Label(dc, cols[c], new Rect(colW * c + 10, 0, Math.Max(0, colW - 16), headerH), true, element.FontSize, Paint.Brush("#101828"), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
        }

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols.Length; c++)
            {
                string value = c switch
                {
                    0 => Names[r % Names.Length],
                    1 => States[r % States.Length],
                    2 => People[r % People.Length],
                    _ => "—"
                };
                Label(dc, value, new Rect(colW * c + 10, headerH + rowH * r, Math.Max(0, colW - 16), rowH), false, Math.Max(11, element.FontSize - 1), Paint.Brush("#344054"), ppd, TextAlignment.Left, VerticalAlignment.Center, false);
            }
        }
        dc.Pop();
    }

    static void Label(DrawingContext dc, string? text, Rect area, bool bold, double size, Brush brush, double ppd, TextAlignment align, VerticalAlignment valign, bool wrap)
    {
        if (string.IsNullOrEmpty(text) || area.Width < 2 || area.Height < 2 || size < 1) return;
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold ? Semi : Regular, size, brush, ppd)
        {
            MaxTextWidth = Math.Max(1, area.Width),
            MaxTextHeight = Math.Max(1, wrap ? area.Height : Math.Min(area.Height, size * 1.8)),
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = align
        };
        double y = valign switch
        {
            VerticalAlignment.Center => area.Y + Math.Max(0, (area.Height - formatted.Height) / 2),
            VerticalAlignment.Bottom => area.Bottom - formatted.Height,
            _ => area.Y
        };
        dc.PushClip(new RectangleGeometry(area));
        dc.DrawText(formatted, new Point(area.X, y));
        dc.Pop();
    }

    static void Box(DrawingContext dc, Rect rect, string? fill, string? stroke, double thickness, double radius)
    {
        if (rect.Width <= 0.5 || rect.Height <= 0.5) return;
        Brush? fillBrush = Paint.IsClear(fill) ? null : Paint.Brush(fill);
        Pen? pen = null;
        if (!Paint.IsClear(stroke) && thickness > 0)
        {
            pen = new Pen(Paint.Brush(stroke), thickness) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            rect = new Rect(rect.X + thickness / 2, rect.Y + thickness / 2, Math.Max(0, rect.Width - thickness), Math.Max(0, rect.Height - thickness));
        }
        if (fillBrush == null && pen == null) return;
        double rad = ClampRadius(rect, radius);
        dc.DrawRoundedRectangle(fillBrush, pen, rect, rad, rad);
    }

    static void Check(DrawingContext dc, Rect box)
    {
        var pen = new Pen(Brushes.White, 1.7)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        double x = box.X, y = box.Y, w = box.Width, h = box.Height;
        dc.DrawLine(pen, new Point(x + w * 0.22, y + h * 0.52), new Point(x + w * 0.42, y + h * 0.72));
        dc.DrawLine(pen, new Point(x + w * 0.42, y + h * 0.72), new Point(x + w * 0.78, y + h * 0.30));
    }

    static void Magnifier(DrawingContext dc, Point center, double radius, Brush brush)
    {
        var pen = RoundPen(brush, 1.6);
        dc.DrawEllipse(null, pen, center, radius, radius);
        dc.DrawLine(pen, new Point(center.X + radius * 0.7, center.Y + radius * 0.7), new Point(center.X + radius * 1.55, center.Y + radius * 1.55));
    }

    static void Chevron(DrawingContext dc, Point tip, bool down, Brush brush)
    {
        var pen = RoundPen(brush, 1.6);
        if (down)
        {
            dc.DrawLine(pen, new Point(tip.X - 4, tip.Y - 2), new Point(tip.X, tip.Y + 2));
            dc.DrawLine(pen, new Point(tip.X, tip.Y + 2), new Point(tip.X + 4, tip.Y - 2));
        }
        else
        {
            dc.DrawLine(pen, new Point(tip.X - 3, tip.Y - 4), new Point(tip.X + 1, tip.Y));
            dc.DrawLine(pen, new Point(tip.X + 1, tip.Y), new Point(tip.X - 3, tip.Y + 4));
        }
    }

    static void ArrowLeft(DrawingContext dc, Point center, Brush brush)
    {
        var pen = RoundPen(brush, 1.6);
        dc.DrawLine(pen, new Point(center.X + 5, center.Y - 5), new Point(center.X - 2, center.Y));
        dc.DrawLine(pen, new Point(center.X - 2, center.Y), new Point(center.X + 5, center.Y + 5));
        dc.DrawLine(pen, new Point(center.X - 2, center.Y), new Point(center.X + 7, center.Y));
    }

    static void RefreshIcon(DrawingContext dc, Point center, Brush brush)
    {
        var pen = RoundPen(brush, 1.5);
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(center.X + 3, center.Y - 6), false, false);
            g.ArcTo(new Point(center.X - 5, center.Y + 2), new Size(6, 6), 0, true, SweepDirection.Counterclockwise, true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
        dc.DrawLine(pen, new Point(center.X + 3, center.Y - 6), new Point(center.X + 3, center.Y - 1));
        dc.DrawLine(pen, new Point(center.X + 3, center.Y - 6), new Point(center.X - 1, center.Y - 6));
    }

    static void PictureIcon(DrawingContext dc, Rect area, Brush brush)
    {
        double s = Math.Min(area.Width, area.Height);
        if (s < 8) return;
        var pen = RoundPen(brush, 1.5);
        double cx = area.X + area.Width / 2;
        double cy = area.Y + area.Height / 2;
        dc.DrawEllipse(null, pen, new Point(cx - s * 0.18, cy - s * 0.12), s * 0.08, s * 0.08);
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(cx - s * 0.34, cy + s * 0.22), false, false);
            g.LineTo(new Point(cx - s * 0.12, cy - s * 0.02), true, true);
            g.LineTo(new Point(cx + s * 0.02, cy + s * 0.12), true, true);
            g.LineTo(new Point(cx + s * 0.16, cy - s * 0.06), true, true);
            g.LineTo(new Point(cx + s * 0.36, cy + s * 0.22), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }

    static Pen RoundPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }

    static Pen PenOf(string? hex, double thickness)
    {
        var pen = new Pen(Paint.Brush(hex), thickness);
        pen.Freeze();
        return pen;
    }

    static string Initial(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0) return "A";
        return char.ToUpperInvariant(trimmed[0]).ToString();
    }

    static string Initials(string? text)
    {
        var parts = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1)
            return parts[0].Length == 1 ? parts[0].ToUpperInvariant() : parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
    }

    static double ClampRadius(Rect rect, double radius)
    {
        if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0) return 0;
        return Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2);
    }

    static Rect Inset(Rect rect, double amount) => Inset(rect, amount, amount);

    static Rect Inset(Rect rect, double x, double y) =>
        new(rect.X + x, rect.Y + y, Math.Max(0, rect.Width - x * 2), Math.Max(0, rect.Height - y * 2));
}
