using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using DesignTool.Models;

namespace DesignTool.Rendering;

public sealed class ElementView : FrameworkElement
{
    public DesignElement Element { get; }

    public ElementView(DesignElement element)
    {
        Element = element;
        Focusable = false;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        element.PropertyChanged += OnElementChanged;
        if (element.Kind == ElementKind.Card)
        {
            Effect = new DropShadowEffect
            {
                BlurRadius = 16,
                ShadowDepth = 1,
                Direction = 270,
                Opacity = 0.12,
                Color = Color.FromRgb(16, 24, 40)
            };
        }
    }

    public void Detach() => Element.PropertyChanged -= OnElementChanged;

    void OnElementChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

    protected override void OnRender(DrawingContext drawingContext)
    {
        double pixelsPerDip = 1;
        try
        {
            pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        }
        catch (InvalidOperationException)
        {
            pixelsPerDip = 1;
        }

        ElementRenderer.Draw(drawingContext, Element, RenderSize, pixelsPerDip);
    }
}
