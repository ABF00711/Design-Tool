namespace DesignTool.Models;

public readonly record struct PaletteEntry(string Group, string Name, string Tip, ElementKind Kind);

public static class ElementFactory
{
    public static IReadOnlyList<PaletteEntry> Palette { get; } =
    [
        new("Layout", "Rectangle", "Colored block", ElementKind.Rectangle),
        new("Layout", "Card", "Title and description", ElementKind.Card),
        new("Layout", "Image", "Picture placeholder. Drop an image file onto the page to fill it.", ElementKind.Image),
        new("Layout", "Divider", "Rule. Make it tall and narrow for a vertical line.", ElementKind.Divider),
        new("Chrome", "Window bar", "Title bar for a Windows app mockup", ElementKind.WindowBar),
        new("Chrome", "Browser bar", "Address bar for a website mockup", ElementKind.BrowserBar),
        new("Chrome", "Navbar", "Top navigation", ElementKind.Navbar),
        new("Chrome", "Sidebar", "Side navigation", ElementKind.Sidebar),
        new("Controls", "Button", "Primary button", ElementKind.Button),
        new("Controls", "Outline button", "Secondary button", ElementKind.OutlineButton),
        new("Controls", "Text field", "Single-line input", ElementKind.TextField),
        new("Controls", "Search", "Search box", ElementKind.Search),
        new("Controls", "Dropdown", "Select control", ElementKind.Dropdown),
        new("Controls", "Checkbox", "Checked option", ElementKind.Checkbox),
        new("Controls", "Radio", "Radio option", ElementKind.Radio),
        new("Controls", "Toggle", "On or off switch", ElementKind.Toggle),
        new("Controls", "Badge", "Small status pill", ElementKind.Badge),
        new("Controls", "Progress", "Progress bar", ElementKind.Progress),
        new("Content", "Heading", "Large title", ElementKind.Heading),
        new("Content", "Text", "Paragraph", ElementKind.Text),
        new("Content", "Avatar", "Initials in a circle", ElementKind.Avatar),
        new("Content", "List item", "Row with an avatar", ElementKind.ListItem),
        new("Content", "Table", "Header and rows", ElementKind.Table)
    ];

    public static string Display(ElementKind kind)
    {
        foreach (var item in Palette)
        {
            if (item.Kind == kind) return item.Name;
        }
        return kind.ToString();
    }

    public static bool UsesText(ElementKind kind) =>
        kind is not (ElementKind.Rectangle or ElementKind.Divider or ElementKind.Progress);

    public static bool UsesRadius(ElementKind kind) =>
        kind is not (ElementKind.Divider or ElementKind.Checkbox or ElementKind.Radio or ElementKind.Toggle
            or ElementKind.Heading or ElementKind.Text or ElementKind.Avatar);

    public static DesignElement Create(ElementKind kind) => kind switch
    {
        ElementKind.Rectangle => New(kind, 200, 120, "", "#E4E7EC", "#101828", 14, 8, false),
        ElementKind.Card => New(kind, 280, 168, "Card title\nA short description of this block.", "#FFFFFF", "#101828", 16, 12, true),
        ElementKind.Image => New(kind, 240, 150, "Image", "#F2F4F7", "#667085", 13, 8, false),
        ElementKind.Divider => New(kind, 240, 8, "", "#D0D5DD", "#D0D5DD", 14, 0, false),
        ElementKind.WindowBar => New(kind, 640, 40, "Contoso", "#F8F9FB", "#101828", 13, 0, false),
        ElementKind.BrowserBar => New(kind, 800, 88, "contoso.com", "#F2F4F7", "#101828", 13, 0, false),
        ElementKind.Navbar => New(kind, 800, 56, "Northwind", "#FFFFFF", "#101828", 16, 0, true),
        ElementKind.Sidebar => New(kind, 232, 480, "Studio", "#F8F9FB", "#101828", 15, 0, true),
        ElementKind.Button => New(kind, 128, 40, "Continue", "#2563EB", "#FFFFFF", 14, 8, true),
        ElementKind.OutlineButton => New(kind, 120, 40, "Cancel", "", "#2563EB", 14, 8, true),
        ElementKind.TextField => New(kind, 240, 40, "Email address", "#FFFFFF", "#98A2B3", 14, 8, false),
        ElementKind.Search => New(kind, 240, 40, "Search", "#F2F4F7", "#667085", 14, 20, false),
        ElementKind.Dropdown => New(kind, 220, 40, "Choose one", "#FFFFFF", "#101828", 14, 8, false),
        ElementKind.Checkbox => New(kind, 180, 28, "Remember me", "#2563EB", "#101828", 14, 4, false),
        ElementKind.Radio => New(kind, 160, 28, "Option A", "#2563EB", "#101828", 14, 0, false),
        ElementKind.Toggle => New(kind, 200, 28, "Notifications", "#039855", "#101828", 14, 0, false),
        ElementKind.Badge => New(kind, 72, 26, "New", "#E8F0FE", "#1D4ED8", 12, 999, true),
        ElementKind.Progress => New(kind, 220, 8, "", "#2563EB", "#E4E7EC", 14, 999, false),
        ElementKind.Heading => New(kind, 360, 44, "Welcome back", "", "#101828", 28, 0, true),
        ElementKind.Text => New(kind, 360, 72, "Describe the screen in a sentence or two.", "", "#344054", 15, 0, false),
        ElementKind.Avatar => New(kind, 40, 40, "JS", "#E8F0FE", "#1D4ED8", 14, 0, true),
        ElementKind.ListItem => New(kind, 320, 52, "Inbox", "#FFFFFF", "#101828", 14, 8, false),
        ElementKind.Table => New(kind, 520, 180, "Name, Status, Owner", "#FFFFFF", "#101828", 13, 8, false),
        _ => New(kind, 120, 40, "Item", "#FFFFFF", "#101828", 14, 8, false)
    };

    static DesignElement New(ElementKind kind, double w, double h, string text, string fill, string foreground, double font, double radius, bool bold)
    {
        return new DesignElement
        {
            Kind = kind,
            Width = w,
            Height = h,
            Text = text,
            Fill = fill,
            Foreground = foreground,
            FontSize = font,
            CornerRadius = radius,
            Bold = bold
        };
    }
}
