using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesignTool.Rendering;

public static class Paint
{
    public static readonly string[] Swatches =
    [
        "#FFFFFF", "#F8F9FB", "#F2F4F7", "#E4E7EC", "#D0D5DD",
        "#98A2B3", "#667085", "#344054", "#101828",
        "#E8F0FE", "#2563EB", "#1D4ED8",
        "#E6F4EA", "#039855",
        "#FEF0C7", "#DC6803",
        "#FEE4E2", "#D92D20",
        "#F4EBFF", "#7A5AF8"
    ];

    static readonly Dictionary<string, SolidColorBrush> Brushes = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, ImageSource?> Images = new(StringComparer.OrdinalIgnoreCase);

    public static SolidColorBrush Brush(string? hex)
    {
        var key = Normalize(hex) ?? "#98A2B3";
        if (Brushes.TryGetValue(key, out var brush)) return brush;
        var color = (Color)ColorConverter.ConvertFromString(key)!;
        brush = new SolidColorBrush(color);
        brush.Freeze();
        Brushes[key] = brush;
        return brush;
    }

    public static bool IsClear(string? hex)
    {
        var key = Normalize(hex);
        if (key == null) return true;
        var color = (Color)ColorConverter.ConvertFromString(key)!;
        return color.A == 0;
    }

    public static bool TryNormalize(string? input, out string hex)
    {
        hex = Normalize(input) ?? "";
        return hex.Length > 0;
    }

    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var text = input.Trim();
        if (text.Equals("transparent", StringComparison.OrdinalIgnoreCase) || text.Equals("none", StringComparison.OrdinalIgnoreCase))
            return null;
        if (!text.StartsWith('#')) text = "#" + text;
        if (text.Length == 4)
            text = $"#{text[1]}{text[1]}{text[2]}{text[2]}{text[3]}{text[3]}";
        if (text.Length is not (7 or 9)) return null;
        try
        {
            _ = ColorConverter.ConvertFromString(text);
            return text.ToUpperInvariant();
        }
        catch (FormatException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    public static ImageSource? Image(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (Images.TryGetValue(path, out var cached)) return cached;
        try
        {
            var bytes = File.ReadAllBytes(path);
            using var stream = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            Images[path] = bitmap;
            return bitmap;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            Images[path] = null;
            return null;
        }
    }

    public static void InvalidateImage(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
            Images.Remove(path);
    }
}
