using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DesignTool.Rendering;

public sealed class ResizeHandle : Border
{
    public int Dx { get; }
    public int Dy { get; }
    public Cursor ResizeCursor { get; }

    public ResizeHandle(int dx, int dy, double size)
    {
        Dx = dx;
        Dy = dy;
        Width = size;
        Height = size;
        Background = Brushes.White;
        BorderBrush = Paint.Brush("#2563EB");
        BorderThickness = new Thickness(Math.Max(1, size * 0.16));
        CornerRadius = new CornerRadius(Math.Max(1, size * 0.2));
        IsHitTestVisible = true;
        ResizeCursor = (dx, dy) switch
        {
            (0, -1) or (0, 1) => Cursors.SizeNS,
            (-1, 0) or (1, 0) => Cursors.SizeWE,
            (-1, -1) or (1, 1) => Cursors.SizeNWSE,
            _ => Cursors.SizeNESW
        };
    }
}
