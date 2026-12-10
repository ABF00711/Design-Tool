using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesignTool.Services;

public static class PngExporter
{
    public static (int PixelWidth, int PixelHeight) Export(FrameworkElement visual, string path, int scale)
    {
        visual.UpdateLayout();
        double width = visual.ActualWidth;
        double height = visual.ActualHeight;
        if (width < 1 || height < 1)
            throw new InvalidOperationException("The page does not have a size yet.");

        while (scale > 1 && (width * scale > 8192 || height * scale > 8192))
            scale--;

        int pixelWidth = Math.Max(1, (int)Math.Round(width * scale));
        int pixelHeight = Math.Max(1, (int)Math.Round(height * scale));
        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        using var stream = File.Create(path);
        encoder.Save(stream);
        return (pixelWidth, pixelHeight);
    }
}
