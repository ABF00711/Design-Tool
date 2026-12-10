using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesignTool.Models;

public sealed class DesignDocument : INotifyPropertyChanged
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    readonly List<string> _undo = [];
    readonly List<string> _redo = [];
    string _cleanJson = "";
    DesignElement? _selected;

    public double ArtboardWidth { get; private set; } = 1280;
    public double ArtboardHeight { get; private set; } = 800;
    public string ArtboardColor { get; private set; } = "#FFFFFF";
    public ObservableCollection<DesignElement> Elements { get; } = [];

    public DesignElement? Selected => _selected;
    public bool IsDirty { get; private set; }
    public bool IsRestoring { get; private set; }
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? Rebuilt;
    public event EventHandler? StateChanged;

    public void Select(DesignElement? element)
    {
        if (ReferenceEquals(_selected, element)) return;
        _selected = element;
        RaiseState();
    }

    public void ApplyArtboard(double width, double height, string? color = null)
    {
        ArtboardWidth = Math.Clamp(Math.Round(width), 80, 4096);
        ArtboardHeight = Math.Clamp(Math.Round(height), 80, 4096);
        if (color != null)
            ArtboardColor = string.IsNullOrWhiteSpace(color) ? "#FFFFFF" : color;
        Notify(nameof(ArtboardWidth));
        Notify(nameof(ArtboardHeight));
        Notify(nameof(ArtboardColor));
        RaiseState();
    }

    public void Add(DesignElement element)
    {
        Capture();
        Elements.Insert(0, element);
        _selected = element;
        Touch();
        RaiseState();
    }

    public void Remove(DesignElement element)
    {
        int index = Elements.IndexOf(element);
        if (index < 0) return;
        Capture();
        Elements.RemoveAt(index);
        _selected = Elements.Count == 0 ? null : Elements[Math.Min(index, Elements.Count - 1)];
        Touch();
        RaiseState();
    }

    public void BringForward(DesignElement element) => Move(element, -1);

    public void SendBackward(DesignElement element) => Move(element, 1);

    public void BringToFront(DesignElement element)
    {
        int index = Elements.IndexOf(element);
        if (index <= 0) return;
        Capture();
        Elements.Move(index, 0);
        Touch();
        RaiseState();
    }

    public void SendToBack(DesignElement element)
    {
        int index = Elements.IndexOf(element);
        if (index < 0 || index == Elements.Count - 1) return;
        Capture();
        Elements.Move(index, Elements.Count - 1);
        Touch();
        RaiseState();
    }

    public void Capture()
    {
        if (IsRestoring) return;
        var json = ToJson();
        if (_undo.Count > 0 && _undo[^1] == json) return;
        _undo.Add(json);
        if (_undo.Count > 80) _undo.RemoveAt(0);
        _redo.Clear();
        Notify(nameof(CanUndo));
        Notify(nameof(CanRedo));
    }

    public void Undo()
    {
        if (_undo.Count == 0) return;
        var current = ToJson();
        var previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(current);
        Restore(previous);
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        var current = ToJson();
        var next = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(current);
        Restore(next);
    }

    public void MarkDirty()
    {
        if (IsDirty || IsRestoring) return;
        IsDirty = true;
        Notify(nameof(IsDirty));
    }

    public void Touch()
    {
        if (IsRestoring) return;
        bool dirty = ToJson() != _cleanJson;
        if (dirty == IsDirty) return;
        IsDirty = dirty;
        Notify(nameof(IsDirty));
    }

    public void MarkClean()
    {
        _cleanJson = ToJson();
        if (!IsDirty) return;
        IsDirty = false;
        Notify(nameof(IsDirty));
    }

    public void ResetBlank()
    {
        IsRestoring = true;
        ArtboardWidth = 1280;
        ArtboardHeight = 800;
        ArtboardColor = "#FFFFFF";
        _selected = null;
        Elements.Clear();
        _undo.Clear();
        _redo.Clear();
        IsRestoring = false;
        _cleanJson = ToJson();
        IsDirty = false;
        Notify(nameof(IsDirty));
        Notify(nameof(CanUndo));
        Notify(nameof(CanRedo));
        Rebuilt?.Invoke(this, EventArgs.Empty);
        RaiseState();
    }

    public void LoadJson(string json)
    {
        var snap = JsonSerializer.Deserialize<Snapshot>(json, JsonOptions)
            ?? throw new InvalidDataException("This file is empty.");
        IsRestoring = true;
        ArtboardWidth = Math.Clamp(snap.ArtboardWidth <= 0 ? 1280 : Math.Round(snap.ArtboardWidth), 80, 4096);
        ArtboardHeight = Math.Clamp(snap.ArtboardHeight <= 0 ? 800 : Math.Round(snap.ArtboardHeight), 80, 4096);
        ArtboardColor = string.IsNullOrWhiteSpace(snap.ArtboardColor) ? "#FFFFFF" : snap.ArtboardColor;
        var keep = _selected?.Id;
        _selected = null;
        Elements.Clear();
        foreach (var element in snap.Elements ?? [])
        {
            if (element == null) continue;
            if (string.IsNullOrWhiteSpace(element.Id))
                element.Id = Guid.NewGuid().ToString("N");
            if (element.Width < 1) element.Width = 1;
            if (element.Height < 1) element.Height = 1;
            Elements.Add(element);
        }
        _selected = Elements.FirstOrDefault(element => element.Id == keep);
        _undo.Clear();
        _redo.Clear();
        IsRestoring = false;
        _cleanJson = ToJson();
        IsDirty = false;
        Notify(nameof(IsDirty));
        Notify(nameof(CanUndo));
        Notify(nameof(CanRedo));
        Rebuilt?.Invoke(this, EventArgs.Empty);
        RaiseState();
    }

    public string ToJson()
    {
        var snap = new Snapshot
        {
            Version = 1,
            ArtboardWidth = ArtboardWidth,
            ArtboardHeight = ArtboardHeight,
            ArtboardColor = ArtboardColor,
            Elements = Elements.ToList()
        };
        return JsonSerializer.Serialize(snap, JsonOptions);
    }

    void Move(DesignElement element, int delta)
    {
        int index = Elements.IndexOf(element);
        int target = index + delta;
        if (index < 0 || target < 0 || target >= Elements.Count) return;
        Capture();
        Elements.Move(index, target);
        Touch();
        RaiseState();
    }

    void Restore(string json)
    {
        var snap = JsonSerializer.Deserialize<Snapshot>(json, JsonOptions)
            ?? throw new InvalidDataException("Could not restore this edit.");
        var keep = _selected?.Id;
        IsRestoring = true;
        ArtboardWidth = Math.Clamp(snap.ArtboardWidth <= 0 ? 1280 : snap.ArtboardWidth, 80, 4096);
        ArtboardHeight = Math.Clamp(snap.ArtboardHeight <= 0 ? 800 : snap.ArtboardHeight, 80, 4096);
        ArtboardColor = string.IsNullOrWhiteSpace(snap.ArtboardColor) ? "#FFFFFF" : snap.ArtboardColor;
        Elements.Clear();
        foreach (var element in snap.Elements ?? [])
        {
            if (element == null) continue;
            if (string.IsNullOrWhiteSpace(element.Id))
                element.Id = Guid.NewGuid().ToString("N");
            Elements.Add(element);
        }
        _selected = Elements.FirstOrDefault(element => element.Id == keep);
        IsRestoring = false;
        Notify(nameof(CanUndo));
        Notify(nameof(CanRedo));
        Touch();
        Rebuilt?.Invoke(this, EventArgs.Empty);
        RaiseState();
    }

    void RaiseState() => StateChanged?.Invoke(this, EventArgs.Empty);

    void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    sealed class Snapshot
    {
        public int Version { get; set; } = 1;
        public double ArtboardWidth { get; set; }
        public double ArtboardHeight { get; set; }
        public string ArtboardColor { get; set; } = "#FFFFFF";
        public List<DesignElement>? Elements { get; set; }
    }
}
