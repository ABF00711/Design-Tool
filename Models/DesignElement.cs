using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace DesignTool.Models;

public sealed class DesignElement : INotifyPropertyChanged
{
    private ElementKind _kind;
    private double _x;
    private double _y;
    private double _width = 120;
    private double _height = 40;
    private string _text = "";
    private string _fill = "#FFFFFF";
    private string _foreground = "#101828";
    private double _fontSize = 14;
    private double _cornerRadius;
    private bool _bold;
    private string _imagePath = "";

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public ElementKind Kind
    {
        get => _kind;
        set
        {
            if (!Set(ref _kind, value)) return;
            Notify(nameof(LayerLabel));
        }
    }

    public double X
    {
        get => _x;
        set => Set(ref _x, Math.Round(value, 2));
    }

    public double Y
    {
        get => _y;
        set => Set(ref _y, Math.Round(value, 2));
    }

    public double Width
    {
        get => _width;
        set => Set(ref _width, Math.Clamp(Math.Round(value, 2), 1, 8000));
    }

    public double Height
    {
        get => _height;
        set => Set(ref _height, Math.Clamp(Math.Round(value, 2), 1, 8000));
    }

    public string Text
    {
        get => _text;
        set
        {
            var next = value ?? "";
            if (_text == next) return;
            _text = next;
            Notify(nameof(Text));
            Notify(nameof(LayerLabel));
        }
    }

    public string Fill
    {
        get => _fill;
        set => Set(ref _fill, value ?? "");
    }

    public string Foreground
    {
        get => _foreground;
        set => Set(ref _foreground, string.IsNullOrWhiteSpace(value) ? "#101828" : value);
    }

    public double FontSize
    {
        get => _fontSize;
        set => Set(ref _fontSize, Math.Clamp(Math.Round(value, 2), 6, 200));
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set => Set(ref _cornerRadius, Math.Clamp(Math.Round(value, 2), 0, 999));
    }

    public bool Bold
    {
        get => _bold;
        set => Set(ref _bold, value);
    }

    public string ImagePath
    {
        get => _imagePath;
        set => Set(ref _imagePath, value ?? "");
    }

    [JsonIgnore]
    public string LayerLabel
    {
        get
        {
            var name = ElementFactory.Display(Kind);
            if (string.IsNullOrWhiteSpace(Text)) return name;
            var flat = Text.Replace('\n', ' ').Trim();
            if (flat.Length > 42) flat = flat[..42] + "…";
            return name + "  ·  " + flat;
        }
    }

    public DesignElement Clone()
    {
        return new DesignElement
        {
            Kind = Kind,
            X = X,
            Y = Y,
            Width = Width,
            Height = Height,
            Text = Text,
            Fill = Fill,
            Foreground = Foreground,
            FontSize = FontSize,
            CornerRadius = CornerRadius,
            Bold = Bold,
            ImagePath = ImagePath
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
    }

    void Notify(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
