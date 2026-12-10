using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DesignTool.Models;
using DesignTool.Rendering;
using DesignTool.Services;
using Microsoft.Win32;

namespace DesignTool;

public partial class MainWindow : Window
{
    const string ClipPrefix = "dtmock:";

    readonly DesignDocument _doc = new();
    readonly Dictionary<DesignElement, ElementView> _views = [];
    readonly List<PagePreset> _presets = [];

    string? _path;
    string _notice = "";
    string? _clipboard;
    bool _updatingProps;
    bool _syncingPreset;
    bool _syncingSelection;
    bool _textCaptured;
    bool _fitted;
    int _pasteIndex;

    DragMode _mode;
    DesignElement? _dragElement;
    Point _dragStart;
    double _origX, _origY, _origW, _origH;
    int _hx, _hy;
    bool _didCapture;

    bool _panning;
    Point _panMouse;
    double _panX, _panY;

    public MainWindow()
    {
        InitializeComponent();
        var area = SystemParameters.WorkArea;
        Width = Math.Min(1440, Math.Max(MinWidth, area.Width - 48));
        Height = Math.Min(940, Math.Max(MinHeight, area.Height - 48));

        BuildPresets();
        BuildPalette();
        BuildSwatches(FillSwatches, ApplyFill);
        BuildSwatches(TextSwatches, ApplyForeground);
        BuildSwatches(ArtboardSwatches, ApplyArtboardColor);

        LayersList.ItemsSource = _doc.Elements;
        _doc.Elements.CollectionChanged += OnElementsChanged;
        _doc.Rebuilt += OnRebuilt;
        _doc.StateChanged += OnStateChanged;

        Overlay.PreviewMouseLeftButtonDown += OnPointerDown;
        Overlay.PreviewMouseRightButtonDown += OnRightClick;
        Overlay.PreviewMouseMove += OnPointerMove;
        Overlay.PreviewMouseLeftButtonUp += (_, e) =>
        {
            EndDrag();
            e.Handled = true;
        };
        Overlay.LostMouseCapture += (_, _) => EndDrag();

        Scroller.PreviewMouseDown += OnPanDown;
        Scroller.PreviewMouseMove += OnPanMove;
        Scroller.PreviewMouseUp += OnPanUp;

        AddHandler(DragOverEvent, new DragEventHandler(Window_DragOver), true);
        AddHandler(DropEvent, new DragEventHandler(Window_Drop), true);

        ContentRendered += (_, _) =>
        {
            if (_fitted) return;
            _fitted = true;
            FitZoom();
        };

        _doc.ResetBlank();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ConfirmDiscard()) e.Cancel = true;
        base.OnClosing(e);
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1);
            e.Handled = true;
            return;
        }
        base.OnPreviewMouseWheel(e);
    }

    void BuildPresets()
    {
        _presets.Add(new PagePreset("Website", 1440, 900));
        _presets.Add(new PagePreset("Desktop app", 1280, 800));
        _presets.Add(new PagePreset("Laptop", 1366, 768));
        _presets.Add(new PagePreset("Tablet", 768, 1024));
        _presets.Add(new PagePreset("Phone", 390, 844));
        _presets.Add(new PagePreset("Dialog", 480, 360));
        _presets.Add(new PagePreset("Custom size", 0, 0, custom: true));
        PresetCombo.ItemsSource = _presets;
    }

    void BuildPalette()
    {
        string? group = null;
        foreach (var item in ElementFactory.Palette)
        {
            if (item.Group != group)
            {
                group = item.Group;
                PaletteHost.Children.Add(new TextBlock
                {
                    Text = group.ToUpperInvariant(),
                    Margin = new Thickness(16, 14, 16, 4),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Paint.Brush("#667085")
                });
            }

            var button = new Button
            {
                Style = (Style)FindResource("PaletteButton"),
                Content = item.Name,
                ToolTip = item.Tip,
                Tag = item.Kind
            };
            button.Click += Palette_Click;
            PaletteHost.Children.Add(button);
        }
    }

    void BuildSwatches(Panel panel, Action<string> apply)
    {
        foreach (var hex in Paint.Swatches)
        {
            var button = new Button
            {
                Style = (Style)FindResource("SwatchButton"),
                Background = Paint.Brush(hex),
                ToolTip = hex,
                Tag = hex
            };
            button.Click += (_, _) => apply(hex);
            panel.Children.Add(button);
        }
    }

    void Palette_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ElementKind kind }) return;
        var element = ElementFactory.Create(kind);
        Place(element);
        _doc.Add(element);
        Notice("Added " + ElementFactory.Display(kind));
        Focus();
    }

    void Place(DesignElement element)
    {
        double chromeBottom = 0;
        double sideRight = 0;
        foreach (var other in _doc.Elements)
        {
            if (other.Kind is ElementKind.WindowBar or ElementKind.BrowserBar or ElementKind.Navbar)
                chromeBottom = Math.Max(chromeBottom, other.Y + other.Height);
            if (other.Kind == ElementKind.Sidebar)
                sideRight = Math.Max(sideRight, other.X + other.Width);
        }

        if (element.Kind is ElementKind.WindowBar or ElementKind.BrowserBar or ElementKind.Navbar)
        {
            element.X = 0;
            element.Y = chromeBottom;
            element.Width = _doc.ArtboardWidth;
            return;
        }

        if (element.Kind == ElementKind.Sidebar)
        {
            element.X = 0;
            element.Y = chromeBottom;
            element.Height = Math.Max(120, _doc.ArtboardHeight - chromeBottom);
            return;
        }

        double x = sideRight > 0 ? sideRight + 24 : 32;
        double y = chromeBottom > 0 ? chromeBottom + 24 : 32;
        var content = _doc.Elements.Where(item => item.Kind is not (
            ElementKind.WindowBar or ElementKind.BrowserBar or ElementKind.Navbar or ElementKind.Sidebar)).ToList();
        if (content.Count > 0)
            y = Math.Max(y, content.Max(item => item.Y + item.Height) + 16);

        if (y + element.Height > _doc.ArtboardHeight - 16)
        {
            double nextX = content.Count > 0 ? content.Max(item => item.X + item.Width) + 24 : x + element.Width + 24;
            if (nextX + element.Width <= _doc.ArtboardWidth - 16)
            {
                x = nextX;
                y = chromeBottom > 0 ? chromeBottom + 24 : 32;
            }
        }

        if (x + element.Width > _doc.ArtboardWidth)
            x = Math.Max(0, _doc.ArtboardWidth - element.Width);
        if (y + element.Height > _doc.ArtboardHeight)
            y = Math.Max(0, _doc.ArtboardHeight - element.Height);
        element.X = x;
        element.Y = y;
    }

    void OnElementsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_doc.IsRestoring) return;
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                foreach (DesignElement element in e.NewItems!)
                    AddView(element);
                UpdateZ();
                break;
            case NotifyCollectionChangedAction.Remove:
                foreach (DesignElement element in e.OldItems!)
                    RemoveView(element);
                UpdateZ();
                break;
            case NotifyCollectionChangedAction.Move:
                UpdateZ();
                break;
            default:
                RebuildViews();
                break;
        }
        UpdateEmpty();
        UpdateHandles();
    }

    void OnRebuilt(object? sender, EventArgs e)
    {
        RebuildViews();
        OnStateChanged(sender, e);
    }

    void OnStateChanged(object? sender, EventArgs e)
    {
        ApplyArtboardVisual();
        _syncingSelection = true;
        LayersList.SelectedItem = _doc.Selected;
        _syncingSelection = false;
        if (_doc.Selected != null)
            LayersList.ScrollIntoView(_doc.Selected);
        SyncPreset();
        if (!_updatingProps)
            RefreshProperties();
        UpdateHandles();
        UpdateEmpty();
        UpdateTitle();
        UpdateStatus();
        UpdateCommands();
    }

    void AddView(DesignElement element)
    {
        if (_views.ContainsKey(element)) return;
        element.PropertyChanged += OnElementProperty;
        var view = new ElementView(element);
        view.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding(nameof(DesignElement.X)) { Source = element });
        view.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding(nameof(DesignElement.Y)) { Source = element });
        view.SetBinding(WidthProperty, new System.Windows.Data.Binding(nameof(DesignElement.Width)) { Source = element });
        view.SetBinding(HeightProperty, new System.Windows.Data.Binding(nameof(DesignElement.Height)) { Source = element });
        _views.Add(element, view);
        Host.Children.Add(view);
    }

    void RemoveView(DesignElement element)
    {
        element.PropertyChanged -= OnElementProperty;
        if (_views.Remove(element, out var view))
        {
            view.Detach();
            Host.Children.Remove(view);
        }
    }

    void RebuildViews()
    {
        foreach (var element in _views.Keys.ToList())
            RemoveView(element);
        foreach (var element in _doc.Elements)
            AddView(element);
        UpdateZ();
        UpdateEmpty();
    }

    void UpdateZ()
    {
        int count = _doc.Elements.Count;
        for (int i = 0; i < count; i++)
        {
            if (_views.TryGetValue(_doc.Elements[i], out var view))
                Panel.SetZIndex(view, count - i);
        }
    }

    void OnElementProperty(object? sender, PropertyChangedEventArgs e)
    {
        if (_doc.IsRestoring) return;
        if (_notice.Length > 0) _notice = "";
        _doc.MarkDirty();
        UpdateTitle();
        UpdateStatus();
        if (ReferenceEquals(sender, _doc.Selected) &&
            e.PropertyName is nameof(DesignElement.X) or nameof(DesignElement.Y) or nameof(DesignElement.Width) or nameof(DesignElement.Height))
            UpdateHandles();
    }

    void ApplyArtboardVisual()
    {
        Artboard.Width = _doc.ArtboardWidth;
        Artboard.Height = _doc.ArtboardHeight;
        Artboard.Background = Paint.Brush(_doc.ArtboardColor);
        EmptyHint.MaxWidth = Math.Max(160, _doc.ArtboardWidth - 48);
    }

    void UpdateEmpty()
    {
        EmptyHint.Visibility = _doc.Elements.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void UpdateTitle()
    {
        var name = string.IsNullOrEmpty(_path) ? "Untitled" : Path.GetFileName(_path);
        Title = _doc.IsDirty ? $"Design Tool — {name}*" : $"Design Tool — {name}";
    }

    void UpdateStatus()
    {
        StatusLeft.Text = $"{CurrentPresetName()}    {_doc.ArtboardWidth:0} × {_doc.ArtboardHeight:0}";
        string count = _doc.Elements.Count == 1 ? "1 element" : $"{_doc.Elements.Count} elements";
        string zoom = $"{Math.Round(ZoomTf.ScaleX * 100)}%";
        StatusRight.Text = string.IsNullOrEmpty(_notice) ? $"{count}    {zoom}" : $"{count}    {zoom}    {_notice}";
    }

    void UpdateCommands()
    {
        BtnUndo.IsEnabled = _doc.CanUndo;
        BtnRedo.IsEnabled = _doc.CanRedo;
        int index = _doc.Selected == null ? -1 : _doc.Elements.IndexOf(_doc.Selected);
        LayerForward.IsEnabled = index > 0;
        LayerBack.IsEnabled = index >= 0 && index < _doc.Elements.Count - 1;
    }

    void Notice(string text)
    {
        _notice = text;
        UpdateStatus();
    }

    string CurrentPresetName()
    {
        foreach (var preset in _presets)
        {
            if (!preset.IsCustom && Math.Abs(preset.Width - _doc.ArtboardWidth) < 0.1 && Math.Abs(preset.Height - _doc.ArtboardHeight) < 0.1)
                return preset.Name;
        }
        return "Custom size";
    }

    void SyncPreset()
    {
        PagePreset match = _presets[^1];
        foreach (var preset in _presets)
        {
            if (!preset.IsCustom && Math.Abs(preset.Width - _doc.ArtboardWidth) < 0.1 && Math.Abs(preset.Height - _doc.ArtboardHeight) < 0.1)
            {
                match = preset;
                break;
            }
        }
        _syncingPreset = true;
        PresetCombo.SelectedItem = match;
        _syncingPreset = false;
    }

    void RefreshProperties()
    {
        _updatingProps = true;
        try
        {
            var element = _doc.Selected;
            ArtboardProps.Visibility = element == null ? Visibility.Visible : Visibility.Collapsed;
            ElementProps.Visibility = element == null ? Visibility.Collapsed : Visibility.Visible;
            ArtW.Text = Fmt(_doc.ArtboardWidth);
            ArtH.Text = Fmt(_doc.ArtboardHeight);
            ArtHex.Text = FmtHex(_doc.ArtboardColor);
            if (element == null) return;

            KindLabel.Text = ElementFactory.Display(element.Kind);
            TextCaption.Text = element.Kind == ElementKind.Image ? "Caption" : "Text";
            FillCaption.Text = element.Kind is ElementKind.Checkbox or ElementKind.Radio or ElementKind.Toggle or ElementKind.Progress
                ? "Accent"
                : "Fill";
            bool usesText = ElementFactory.UsesText(element.Kind);
            TextSection.Visibility = usesText ? Visibility.Visible : Visibility.Collapsed;
            FontSection.Visibility = usesText ? Visibility.Visible : Visibility.Collapsed;
            RadiusSection.Visibility = ElementFactory.UsesRadius(element.Kind) ? Visibility.Visible : Visibility.Collapsed;
            ImageSection.Visibility = element.Kind == ElementKind.Image ? Visibility.Visible : Visibility.Collapsed;
            PropText.Text = element.Text;
            PropFont.Text = Fmt(element.FontSize);
            PropRadius.Text = Fmt(element.CornerRadius);
            BoldCheck.IsChecked = element.Bold;
            PropX.Text = Fmt(element.X);
            PropY.Text = Fmt(element.Y);
            PropW.Text = Fmt(element.Width);
            PropH.Text = Fmt(element.Height);
            PropFillHex.Text = FmtHex(element.Fill);
            PropForeHex.Text = FmtHex(element.Foreground);
            ImageNameLabel.Text = string.IsNullOrWhiteSpace(element.ImagePath) ? "No picture" : Path.GetFileName(element.ImagePath);
            ImageNameLabel.ToolTip = string.IsNullOrWhiteSpace(element.ImagePath) ? null : element.ImagePath;
        }
        finally
        {
            _updatingProps = false;
        }
    }

    void Preset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingPreset || PresetCombo.SelectedItem is not PagePreset preset || preset.IsCustom) return;
        if (Math.Abs(preset.Width - _doc.ArtboardWidth) < 0.1 && Math.Abs(preset.Height - _doc.ArtboardHeight) < 0.1) return;
        _doc.Capture();
        _doc.ApplyArtboard(preset.Width, preset.Height);
        _doc.Touch();
        FitZoom();
    }

    void Layers_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection) return;
        var item = LayersList.SelectedItem as DesignElement;
        if (ReferenceEquals(_doc.Selected, item)) return;
        _doc.Select(item);
    }

    void OnPointerDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        var position = e.GetPosition(Host);
        var handle = FindHandle(e.OriginalSource as DependencyObject);
        if (handle != null && _doc.Selected != null)
        {
            FocusCanvas();
            BeginResize(_doc.Selected, handle, position);
            e.Handled = true;
            return;
        }

        var hit = HitElement(position);
        if (e.ClickCount == 2 && hit != null)
        {
            _doc.Select(hit);
            FocusTextEditor();
            e.Handled = true;
            return;
        }

        if (hit != null)
        {
            _doc.Select(hit);
            FocusCanvas();
            BeginMove(hit, position);
            e.Handled = true;
            return;
        }

        _doc.Select(null);
        FocusCanvas();
        e.Handled = true;
    }

    void OnRightClick(object sender, MouseButtonEventArgs e)
    {
        var hit = HitElement(e.GetPosition(Host));
        if (hit == null) return;
        _doc.Select(hit);
        var menu = new ContextMenu { PlacementTarget = Overlay, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        int index = _doc.Elements.IndexOf(hit);
        MenuItem(menu, "Duplicate", () => DuplicateSelected(), true);
        MenuItem(menu, "Bring forward", () => _doc.BringForward(hit), index > 0);
        MenuItem(menu, "Send backward", () => _doc.SendBackward(hit), index >= 0 && index < _doc.Elements.Count - 1);
        MenuItem(menu, "Bring to front", () => _doc.BringToFront(hit), index > 0);
        MenuItem(menu, "Send to back", () => _doc.SendToBack(hit), index >= 0 && index < _doc.Elements.Count - 1);
        menu.Items.Add(new Separator());
        MenuItem(menu, "Delete", () => _doc.Remove(hit), true);
        menu.IsOpen = true;
        e.Handled = true;
    }

    static void MenuItem(ContextMenu menu, string header, Action action, bool enabled)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    void OnPointerMove(object sender, MouseEventArgs e)
    {
        if (_mode != DragMode.None)
        {
            ApplyDrag(e.GetPosition(Host));
            e.Handled = true;
            return;
        }

        var handle = FindHandle(e.OriginalSource as DependencyObject);
        if (handle != null)
            Overlay.Cursor = handle.ResizeCursor;
        else
            Overlay.Cursor = HitElement(e.GetPosition(Host)) != null ? Cursors.SizeAll : Cursors.Arrow;
    }

    void BeginMove(DesignElement element, Point position)
    {
        _mode = DragMode.Move;
        _dragElement = element;
        _dragStart = position;
        _origX = element.X;
        _origY = element.Y;
        _origW = element.Width;
        _origH = element.Height;
        _didCapture = false;
        Overlay.Cursor = Cursors.SizeAll;
        Overlay.CaptureMouse();
    }

    void BeginResize(DesignElement element, ResizeHandle handle, Point position)
    {
        _mode = DragMode.Resize;
        _dragElement = element;
        _hx = handle.Dx;
        _hy = handle.Dy;
        _dragStart = position;
        _origX = element.X;
        _origY = element.Y;
        _origW = element.Width;
        _origH = element.Height;
        _didCapture = false;
        Overlay.Cursor = handle.ResizeCursor;
        Overlay.CaptureMouse();
    }

    void ApplyDrag(Point position)
    {
        if (_dragElement == null) return;
        double dx = position.X - _dragStart.X;
        double dy = position.Y - _dragStart.Y;
        if (!_didCapture && Math.Abs(dx) < 1 && Math.Abs(dy) < 1) return;
        EnsureUndo();

        if (_mode == DragMode.Move)
        {
            _dragElement.X = Snap(_origX + dx);
            _dragElement.Y = Snap(_origY + dy);
            return;
        }

        double x = _origX;
        double y = _origY;
        double w = _origW;
        double h = _origH;
        if (_hx < 0) { x = _origX + dx; w = _origW - dx; }
        else if (_hx > 0) w = _origW + dx;
        if (_hy < 0) { y = _origY + dy; h = _origH - dy; }
        else if (_hy > 0) h = _origH + dy;

        const double min = 8;
        if (w < min)
        {
            if (_hx < 0) x -= min - w;
            w = min;
        }
        if (h < min)
        {
            if (_hy < 0) y -= min - h;
            h = min;
        }

        _dragElement.X = Snap(x);
        _dragElement.Y = Snap(y);
        _dragElement.Width = Math.Max(min, Snap(w));
        _dragElement.Height = Math.Max(min, Snap(h));
    }

    void EnsureUndo()
    {
        if (_didCapture) return;
        _doc.Capture();
        _didCapture = true;
        _doc.MarkDirty();
    }

    void EndDrag()
    {
        if (_mode == DragMode.None) return;
        _mode = DragMode.None;
        bool changed = _didCapture;
        _didCapture = false;
        _dragElement = null;
        if (Overlay.IsMouseCaptured)
            Overlay.ReleaseMouseCapture();
        if (changed) _doc.Touch();
        RefreshProperties();
        UpdateStatus();
        UpdateHandles();
    }

    double Snap(double value)
    {
        if (SnapCheck.IsChecked == true)
            return Math.Round(value / 8.0) * 8.0;
        return Math.Round(value);
    }

    DesignElement? HitElement(Point position)
    {
        DesignElement? found = null;
        VisualTreeHelper.HitTest(
            Host,
            null,
            result =>
            {
                for (DependencyObject? node = result.VisualHit; node != null; node = VisualTreeHelper.GetParent(node))
                {
                    if (node is ElementView view)
                    {
                        found = view.Element;
                        return HitTestResultBehavior.Stop;
                    }
                }
                return HitTestResultBehavior.Continue;
            },
            new PointHitTestParameters(position));
        return found;
    }

    static ResizeHandle? FindHandle(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is ResizeHandle handle) return handle;
            source = VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    void UpdateHandles()
    {
        Overlay.Children.Clear();
        var element = _doc.Selected;
        if (element == null) return;

        double zoom = Math.Max(ZoomTf.ScaleX, 0.1);
        var rect = new Border
        {
            Width = Math.Max(0, element.Width),
            Height = Math.Max(0, element.Height),
            BorderBrush = Paint.Brush("#2563EB"),
            BorderThickness = new Thickness(1.5 / zoom),
            Background = Brushes.Transparent,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        Canvas.SetLeft(rect, element.X);
        Canvas.SetTop(rect, element.Y);
        Overlay.Children.Add(rect);

        double size = 10 / zoom;
        (int dx, int dy)[] dirs = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
        foreach (var (dx, dy) in dirs)
        {
            var handle = new ResizeHandle(dx, dy, size);
            double ax = dx < 0 ? element.X : dx > 0 ? element.X + element.Width : element.X + element.Width / 2;
            double ay = dy < 0 ? element.Y : dy > 0 ? element.Y + element.Height : element.Y + element.Height / 2;
            Canvas.SetLeft(handle, ax - size / 2);
            Canvas.SetTop(handle, ay - size / 2);
            Overlay.Children.Add(handle);
        }
    }

    void FocusCanvas()
    {
        if (Keyboard.FocusedElement is TextBox)
            Keyboard.ClearFocus();
        Focus();
    }

    void FocusTextEditor()
    {
        if (TextSection.Visibility != Visibility.Visible) return;
        PropText.Focus();
        PropText.SelectAll();
    }

    void OnPanDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle) return;
        _panning = true;
        _panMouse = e.GetPosition(Scroller);
        _panX = Scroller.HorizontalOffset;
        _panY = Scroller.VerticalOffset;
        Scroller.CaptureMouse();
        Scroller.Cursor = Cursors.Hand;
        e.Handled = true;
    }

    void OnPanMove(object sender, MouseEventArgs e)
    {
        if (!_panning) return;
        var point = e.GetPosition(Scroller);
        Scroller.ScrollToHorizontalOffset(_panX - (point.X - _panMouse.X));
        Scroller.ScrollToVerticalOffset(_panY - (point.Y - _panMouse.Y));
        e.Handled = true;
    }

    void OnPanUp(object sender, MouseButtonEventArgs e)
    {
        if (!_panning || e.ChangedButton != MouseButton.Middle) return;
        _panning = false;
        if (Scroller.IsMouseCaptured) Scroller.ReleaseMouseCapture();
        Scroller.Cursor = Cursors.Arrow;
        e.Handled = true;
    }

    void SetZoom(double zoom)
    {
        zoom = Math.Clamp(zoom, 0.1, 4);
        ZoomTf.ScaleX = ZoomTf.ScaleY = zoom;
        ZoomLabel.Content = $"{Math.Round(zoom * 100)}%";
        UpdateZoomAlignment();
        UpdateStatus();
        UpdateHandles();
    }

    void ZoomBy(double factor) => SetZoom(ZoomTf.ScaleX * factor);

    void UpdateZoomAlignment()
    {
        Scroller.UpdateLayout();
        double viewportW = Scroller.ViewportWidth;
        double viewportH = Scroller.ViewportHeight;
        if (viewportW <= 0 || viewportH <= 0) return;
        ScrollerContent.MinWidth = viewportW;
        ScrollerContent.MinHeight = viewportH;
        ZoomRoot.HorizontalAlignment = ZoomRoot.ActualWidth < viewportW ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        ZoomRoot.VerticalAlignment = ZoomRoot.ActualHeight < viewportH ? VerticalAlignment.Center : VerticalAlignment.Top;
    }

    void FitZoom()
    {
        UpdateLayout();
        double availW = Math.Max(80, Scroller.ViewportWidth - 80);
        double availH = Math.Max(80, Scroller.ViewportHeight - 80);
        double zoom = Math.Min(availW / _doc.ArtboardWidth, availH / _doc.ArtboardHeight);
        SetZoom(Math.Clamp(zoom, 0.1, 1));
        Scroller.UpdateLayout();
        Scroller.ScrollToHorizontalOffset(Math.Max(0, (Scroller.ExtentWidth - Scroller.ViewportWidth) / 2));
        Scroller.ScrollToVerticalOffset(Math.Max(0, (Scroller.ExtentHeight - Scroller.ViewportHeight) / 2));
    }

    void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        bool ctrl = mods == ModifierKeys.Control;
        bool ctrlShift = mods == (ModifierKeys.Control | ModifierKeys.Shift);

        if (ctrlShift && e.Key == Key.S) { SaveAs(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.S) { Save(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.O) { Open(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.N) { NewDocument(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.E) { ExportPng(); e.Handled = true; return; }

        if (Keyboard.FocusedElement is TextBox) return;

        if (ctrl && e.Key == Key.Z) { _doc.Undo(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.Y) { _doc.Redo(); e.Handled = true; return; }
        if (ctrlShift && e.Key == Key.Z) { _doc.Redo(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.D) { DuplicateSelected(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.C) { CopySelected(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.V) { Paste(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.OemCloseBrackets) { if (_doc.Selected != null) _doc.BringForward(_doc.Selected); e.Handled = true; return; }
        if (ctrl && e.Key == Key.OemOpenBrackets) { if (_doc.Selected != null) _doc.SendBackward(_doc.Selected); e.Handled = true; return; }
        if (ctrl && (e.Key == Key.D0 || e.Key == Key.NumPad0)) { FitZoom(); e.Handled = true; return; }
        if (ctrl && (e.Key == Key.D1 || e.Key == Key.NumPad1)) { SetZoom(1); e.Handled = true; return; }
        if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add)) { ZoomBy(1.1); e.Handled = true; return; }
        if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) { ZoomBy(1 / 1.1); e.Handled = true; return; }

        if (e.Key == Key.Escape)
        {
            EndDrag();
            _doc.Select(null);
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Delete or Key.Back)
        {
            if (_doc.Selected != null) _doc.Remove(_doc.Selected);
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is ListBox or ListBoxItem) return;

        double nudge = mods == ModifierKeys.Shift ? 10 : SnapCheck.IsChecked == true ? 8 : 1;
        double dx = 0, dy = 0;
        if (e.Key == Key.Left) dx = -nudge;
        else if (e.Key == Key.Right) dx = nudge;
        else if (e.Key == Key.Up) dy = -nudge;
        else if (e.Key == Key.Down) dy = nudge;
        else return;

        if (_doc.Selected == null) return;
        _doc.Capture();
        _doc.Selected.X += dx;
        _doc.Selected.Y += dy;
        _doc.Touch();
        RefreshProperties();
        e.Handled = true;
    }

    void New_Click(object sender, RoutedEventArgs e) => NewDocument();
    void Open_Click(object sender, RoutedEventArgs e) => Open();
    void Save_Click(object sender, RoutedEventArgs e) => Save();
    void SaveAs_Click(object sender, RoutedEventArgs e) => SaveAs();
    void Undo_Click(object sender, RoutedEventArgs e) => _doc.Undo();
    void Redo_Click(object sender, RoutedEventArgs e) => _doc.Redo();
    void Export_Click(object sender, RoutedEventArgs e) => ExportPng();
    void ZoomIn_Click(object sender, RoutedEventArgs e) => ZoomBy(1.1);
    void ZoomOut_Click(object sender, RoutedEventArgs e) => ZoomBy(1 / 1.1);
    void ZoomReset_Click(object sender, RoutedEventArgs e) => SetZoom(1);
    void Fit_Click(object sender, RoutedEventArgs e) => FitZoom();
    void Delete_Click(object sender, RoutedEventArgs e) { if (_doc.Selected != null) _doc.Remove(_doc.Selected); }
    void Duplicate_Click(object sender, RoutedEventArgs e) => DuplicateSelected();
    void LayerForward_Click(object sender, RoutedEventArgs e) { if (_doc.Selected != null) _doc.BringForward(_doc.Selected); }
    void LayerBack_Click(object sender, RoutedEventArgs e) { if (_doc.Selected != null) _doc.SendBackward(_doc.Selected); }
    void FillNone_Click(object sender, RoutedEventArgs e) => ApplyFill("");

    void Align_Click(object sender, RoutedEventArgs e)
    {
        if (_doc.Selected == null || sender is not Button { Tag: string tag }) return;
        var element = _doc.Selected;
        _doc.Capture();
        switch (tag)
        {
            case "left": element.X = 0; break;
            case "center": element.X = Math.Round((_doc.ArtboardWidth - element.Width) / 2); break;
            case "right": element.X = Math.Round(_doc.ArtboardWidth - element.Width); break;
            case "top": element.Y = 0; break;
            case "middle": element.Y = Math.Round((_doc.ArtboardHeight - element.Height) / 2); break;
            case "bottom": element.Y = Math.Round(_doc.ArtboardHeight - element.Height); break;
            case "fullw": element.X = 0; element.Width = _doc.ArtboardWidth; break;
            case "fullh": element.Y = 0; element.Height = _doc.ArtboardHeight; break;
        }
        _doc.Touch();
        RefreshProperties();
        UpdateHandles();
    }

    void NewDocument()
    {
        if (!ConfirmDiscard()) return;
        _path = null;
        _pasteIndex = 0;
        _doc.ResetBlank();
        FitZoom();
        Notice("");
    }

    void Open()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Design Tool mockup (*.dtmock)|*.dtmock|JSON (*.json)|*.json"
        };
        if (!string.IsNullOrEmpty(_path))
            dialog.InitialDirectory = Path.GetDirectoryName(_path);
        if (dialog.ShowDialog(this) != true) return;
        OpenPath(dialog.FileName);
    }

    void OpenPath(string path)
    {
        if (!ConfirmDiscard()) return;
        try
        {
            _doc.LoadJson(File.ReadAllText(path));
            _path = path;
            _pasteIndex = 0;
            UpdateTitle();
            FitZoom();
            Notice("Opened " + Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or NotSupportedException)
        {
            ShowError("Could not open this mockup.", ex);
        }
    }

    bool Save()
    {
        if (string.IsNullOrEmpty(_path)) return SaveAs();
        try
        {
            File.WriteAllText(_path, _doc.ToJson());
            _doc.MarkClean();
            UpdateTitle();
            Notice("Saved " + Path.GetFileName(_path));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("Could not save the mockup.", ex);
            return false;
        }
    }

    bool SaveAs()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "Design Tool mockup (*.dtmock)|*.dtmock",
            DefaultExt = ".dtmock",
            FileName = string.IsNullOrEmpty(_path) ? "Mockup.dtmock" : Path.GetFileName(_path),
            InitialDirectory = InitialFolder()
        };
        if (dialog.ShowDialog(this) != true) return false;
        _path = dialog.FileName;
        return Save();
    }

    void ExportPng()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "PNG image (*.png)|*.png",
            DefaultExt = ".png",
            FileName = string.IsNullOrEmpty(_path) ? "Mockup.png" : Path.GetFileNameWithoutExtension(_path) + ".png",
            InitialDirectory = InitialFolder()
        };
        if (dialog.ShowDialog(this) != true) return;

        var visibility = Overlay.Visibility;
        try
        {
            Overlay.Visibility = Visibility.Collapsed;
            Artboard.UpdateLayout();
            var (width, height) = PngExporter.Export(Artboard, dialog.FileName, 2);
            Notice($"Exported {width} × {height}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ShowError("Could not export the PNG.", ex);
        }
        finally
        {
            Overlay.Visibility = visibility;
            UpdateHandles();
        }
    }

    string InitialFolder()
    {
        if (!string.IsNullOrEmpty(_path))
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) return directory;
        }
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    void DuplicateSelected()
    {
        if (_doc.Selected == null) return;
        var copy = _doc.Selected.Clone();
        copy.X += 16;
        copy.Y += 16;
        _doc.Add(copy);
    }

    void CopySelected()
    {
        if (_doc.Selected == null) return;
        _pasteIndex = 0;
        _clipboard = ClipPrefix + JsonSerializer.Serialize(_doc.Selected, DesignDocument.JsonOptions);
        try { Clipboard.SetText(_clipboard); }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException) { }
    }

    void Paste()
    {
        string? payload = _clipboard;
        try
        {
            if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText();
                if (text.StartsWith(ClipPrefix, StringComparison.Ordinal))
                    payload = text;
            }
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException) { }

        if (string.IsNullOrWhiteSpace(payload) || !payload.StartsWith(ClipPrefix, StringComparison.Ordinal)) return;
        DesignElement? element;
        try
        {
            element = JsonSerializer.Deserialize<DesignElement>(payload[ClipPrefix.Length..], DesignDocument.JsonOptions);
        }
        catch (JsonException)
        {
            return;
        }
        if (element == null) return;
        element.Id = Guid.NewGuid().ToString("N");
        _pasteIndex++;
        element.X += 16 * _pasteIndex;
        element.Y += 16 * _pasteIndex;
        _doc.Add(element);
    }

    void ApplyFill(string hex)
    {
        var element = _doc.Selected;
        if (element == null) return;
        if (string.Equals(element.Fill, hex, StringComparison.OrdinalIgnoreCase))
        {
            RefreshProperties();
            return;
        }
        _doc.Capture();
        element.Fill = hex;
        _doc.Touch();
        RefreshProperties();
    }

    void ApplyForeground(string hex)
    {
        var element = _doc.Selected;
        if (element == null || string.IsNullOrWhiteSpace(hex)) return;
        if (string.Equals(element.Foreground, hex, StringComparison.OrdinalIgnoreCase))
        {
            RefreshProperties();
            return;
        }
        _doc.Capture();
        element.Foreground = hex;
        _doc.Touch();
        RefreshProperties();
    }

    void ApplyArtboardColor(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return;
        if (string.Equals(_doc.ArtboardColor, hex, StringComparison.OrdinalIgnoreCase))
        {
            RefreshProperties();
            return;
        }
        _doc.Capture();
        _doc.ApplyArtboard(_doc.ArtboardWidth, _doc.ArtboardHeight, hex);
        _doc.Touch();
    }

    void Number_LostFocus(object sender, RoutedEventArgs e) => CommitNumber((TextBox)sender);

    void Number_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitNumber((TextBox)sender);
        e.Handled = true;
    }

    void CommitNumber(TextBox box)
    {
        if (_updatingProps) return;
        if (!TryNum(box.Text, out var value))
        {
            RefreshProperties();
            return;
        }

        var element = _doc.Selected;
        switch (box.Tag as string)
        {
            case "x" when element != null && Different(element.X, value):
                _doc.Capture(); element.X = value; _doc.Touch(); break;
            case "y" when element != null && Different(element.Y, value):
                _doc.Capture(); element.Y = value; _doc.Touch(); break;
            case "w" when element != null && Different(element.Width, value):
                _doc.Capture(); element.Width = value; _doc.Touch(); break;
            case "h" when element != null && Different(element.Height, value):
                _doc.Capture(); element.Height = value; _doc.Touch(); break;
            case "font" when element != null && Different(element.FontSize, value):
                _doc.Capture(); element.FontSize = value; _doc.Touch(); break;
            case "radius" when element != null && Different(element.CornerRadius, value):
                _doc.Capture(); element.CornerRadius = value; _doc.Touch(); break;
            case "artw":
            case "arth":
                CommitArtboard();
                return;
            default:
                RefreshProperties();
                return;
        }
        RefreshProperties();
    }

    void CommitArtboard()
    {
        if (_updatingProps) return;
        if (!TryNum(ArtW.Text, out var width) || !TryNum(ArtH.Text, out var height))
        {
            RefreshProperties();
            return;
        }
        if (!Different(_doc.ArtboardWidth, width) && !Different(_doc.ArtboardHeight, height)) return;
        _doc.Capture();
        _doc.ApplyArtboard(width, height);
        _doc.Touch();
    }

    void Hex_LostFocus(object sender, RoutedEventArgs e) => CommitHexBox((TextBox)sender);

    void Hex_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitHexBox((TextBox)sender);
        e.Handled = true;
    }

    void CommitHexBox(TextBox box)
    {
        if (_updatingProps) return;
        var raw = box.Text.Trim();
        bool allowClear = box == PropFillHex;
        if ((raw.Length == 0 || raw.Equals("none", StringComparison.OrdinalIgnoreCase)) && allowClear)
        {
            ApplyFill("");
            return;
        }
        if (!Paint.TryNormalize(raw, out var hex))
        {
            RefreshProperties();
            return;
        }
        if (box == PropFillHex) ApplyFill(hex);
        else if (box == PropForeHex) ApplyForeground(hex);
        else ApplyArtboardColor(hex);
    }

    void Bold_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingProps || _doc.Selected == null) return;
        bool bold = BoldCheck.IsChecked == true;
        if (_doc.Selected.Bold == bold) return;
        _doc.Capture();
        _doc.Selected.Bold = bold;
        _doc.Touch();
    }

    void PropText_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingProps || _doc.Selected == null) return;
        if (!_textCaptured)
        {
            _doc.Capture();
            _textCaptured = true;
        }
        _doc.Selected.Text = PropText.Text;
        _doc.MarkDirty();
        UpdateTitle();
    }

    void PropText_GotFocus(object sender, RoutedEventArgs e) => _textCaptured = false;

    void PropText_LostFocus(object sender, RoutedEventArgs e)
    {
        _textCaptured = false;
        _doc.Touch();
    }

    void SelectAll_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox box) return;
        box.Dispatcher.BeginInvoke(() => box.SelectAll());
    }

    void ChooseImage_Click(object sender, RoutedEventArgs e)
    {
        if (_doc.Selected == null) return;
        var dialog = new OpenFileDialog
        {
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        if (dialog.ShowDialog(this) != true) return;
        SetImage(dialog.FileName);
    }

    void ClearImage_Click(object sender, RoutedEventArgs e)
    {
        if (_doc.Selected == null) return;
        _doc.Capture();
        _doc.Selected.ImagePath = "";
        _doc.Touch();
        RefreshProperties();
    }

    void SetImage(string path)
    {
        if (_doc.Selected == null) return;
        Paint.InvalidateImage(path);
        _doc.Capture();
        _doc.Selected.ImagePath = path;
        if (string.IsNullOrWhiteSpace(_doc.Selected.Text) || _doc.Selected.Text == "Image")
            _doc.Selected.Text = Path.GetFileNameWithoutExtension(path);
        _doc.Touch();
        RefreshProperties();
    }

    void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        var file = files[0];
        if (file.EndsWith(".dtmock", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            OpenPath(file);
            e.Handled = true;
            return;
        }
        if (!IsImageFile(file)) return;
        if (_doc.Selected?.Kind == ElementKind.Image)
            SetImage(file);
        else
        {
            var element = ElementFactory.Create(ElementKind.Image);
            element.ImagePath = file;
            element.Text = Path.GetFileNameWithoutExtension(file);
            Place(element);
            _doc.Add(element);
        }
        e.Handled = true;
    }

    static bool IsImageFile(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".gif", StringComparison.OrdinalIgnoreCase);
    }

    bool ConfirmDiscard()
    {
        if (!_doc.IsDirty) return true;
        var result = MessageBox.Show(this, "Save changes to this mockup?", "Design Tool", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (result == MessageBoxResult.Cancel) return false;
        if (result == MessageBoxResult.No) return true;
        return Save();
    }

    void ShowError(string message, Exception ex)
    {
        MessageBox.Show(this, message + "\n\n" + ex.Message, "Design Tool", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    static bool TryNum(string text, out double value)
    {
        var trimmed = text.Trim();
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    static string Fmt(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    static string FmtHex(string? hex) => Paint.IsClear(hex) ? "" : Paint.Normalize(hex) ?? "";

    static bool Different(double a, double b) => Math.Abs(a - b) > 0.001;
}

enum DragMode { None, Move, Resize }

sealed class PagePreset(string name, double width, double height, bool custom = false)
{
    public string Name { get; } = name;
    public double Width { get; } = width;
    public double Height { get; } = height;
    public bool IsCustom { get; } = custom;
    public override string ToString() => IsCustom ? Name : $"{Name}    {Width:0} × {Height:0}";
}
