using Godot;

namespace NewKOF.Game;

/// <summary>Drafts are detached from both the live match and the on-disk slots.</summary>
internal sealed partial class PaletteEditor : Control
{
    private readonly IReadOnlyList<RosterEntry> _roster;
    private readonly Font _regular, _bold, _extra;
    private readonly Action _back;
    private readonly List<PalettePreset> _undo = new(), _redo = new();
    private int _form, _slot = 1, _row, _shade, _pose;
    private bool _effect, _whole, _hsv = true, _paused, _compare;
    private PaletteAsset? _asset;
    private PalettePreset _draft = null!, _saved = null!;
    private (PaletteBank Bank, PaletteGroup Group)[] _rows = Array.Empty<(PaletteBank, PaletteGroup)>();
    private string _status = "";
    private RosterEntry Entry => _roster[_form];
    private PaletteBank Bank => _rows[_row].Bank;
    private PaletteGroup Group => _rows[_row].Group;
    private Shade Selected => new(Bank.Id, Group.Indices[_shade]);
    private IReadOnlyList<PaletteChoice> Slots => PaletteLibrary.Slots(Entry);
    private bool Editable => _asset is not null && _rows.Length > 0 && _slot > 0;
    private bool Dirty => !Equal(_draft, _saved);
    private int _drag = -1;
    private PalettePreset? _start;
    private Color _anchor;
    private float _hue;
    private bool _dialog;
    private static string T(string key) => L10n.T("palette." + key);

    internal PaletteEditor(IReadOnlyList<RosterEntry> roster, Font regular, Font bold,
        Font extra, Action back)
    {
        _roster = roster;
        _regular = regular;
        _bold = bold;
        _extra = extra;
        _back = back;
        Size = new(1280, 720);
        Name = "PaletteEditor";
    }

    public override void _Ready()
    {
        CreateInputs();
        LoadForm();
    }

    private void LoadForm()
    {
        _asset = PaletteLibrary.Find(Entry);
        _effect = false;
        _pose = 0;
        SetRows();
        PreparePreview();
        bool unreadable = _asset is not null && PaletteLibrary.Unreadable(Entry, _slot);
        LoadSlot(_asset is null || unreadable ? 0 : _slot);
        if (unreadable) _status = T("failed");
        GD.Print($"[PaletteEditor] fighter={Entry.FighterId} banks={_asset?.Banks.Length ?? 0}");
    }

    private void SetRows()
    {
        _rows = _asset?.Banks.Where(b => b.Effect == _effect)
            .SelectMany(b => b.Groups.Select(g => (b, g))).ToArray()
            ?? Array.Empty<(PaletteBank, PaletteGroup)>();
        _row = _shade = 0;
        if (_effect && _rows.Length > 0) _shade = Group.Indices.Length / 2;
    }

    private void LoadSlot(int slot)
    {
        _slot = slot;
        _undo.Clear();
        _redo.Clear();
        _compare = false;
        _saved = Slots.FirstOrDefault(s => s.Slot == slot)?.Preset
            ?? new(slot == 0 ? T("original") : $"{T("custom")} {slot:00}", new());
        _draft = _saved;
        _status = "";
        Refresh();
    }

    private static bool Equal(PalettePreset a, PalettePreset b) => a.Name == b.Name &&
        a.Changes.Count == b.Changes.Count && a.Changes.All(p => b.Changes.TryGetValue(p.Key, out int c) && c == p.Value);

    private static int Pack(Color c) => (c.R8 << 16) | (c.G8 << 8) | c.B8;
    private static Color Unpack(int rgb) => Color.Color8((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    private Color Get(PaletteBank bank, int index, PalettePreset? source = null) =>
        Unpack((source ?? _draft).Changes.GetValueOrDefault(new(bank.Id, index), bank.Colors[index]));
    private Color Current => Get(Bank, Selected.Index);

    private void Refresh()
    {
        _name.Text = _draft.Name;
        _name.Editable = _slot > 0;
        if (_rows.Length > 0 && Current.S > 0) _hue = Current.H;
        SyncInputs();
        UpdatePreview();
        QueueRedraw();
    }

    private void Record(PalettePreset old)
    {
        if (Equal(old, _draft)) return;
        if (_undo.Count == 100) _undo.RemoveAt(0);
        _undo.Add(old);
        _redo.Clear();
        _status = "";
    }

    private void Change(PalettePreset value)
    {
        var previous = _draft;
        _draft = value;
        Record(previous);
        Refresh();
    }

    private void History(bool redo)
    {
        var list = redo ? _redo : _undo;
        if (list.Count == 0) return;
        (redo ? _undo : _redo).Add(_draft);
        _draft = list[^1];
        list.RemoveAt(list.Count - 1);
        _status = "";
        Refresh();
    }

    // A piecewise linear scale pins black/white and passes through the anchor.
    // Other shades keep their order even when the anchor is moved near an end.
    private static float Remap(float value, float from, float to) =>
        value == from ? to : value < from ? value * to / from
            : to + (value - from) * (1 - to) / (1 - from);

    private void SetColor(Color target, PalettePreset? original = null)
    {
        if (!Editable) return;
        var source = original ?? _draft;
        Color from = Get(Bank, Selected.Index, source);
        var changes = new Dictionary<Shade, int>(source.Changes);
        foreach (int i in Group.Indices)
        {
            if (i != Selected.Index && !_whole) continue;
            var key = new Shade(Bank.Id, i);
            Color color = Get(Bank, i, source);
            if (i == Selected.Index) color = target;
            else if (Pack(from) != Pack(target))
            {
                float hue = target.S == 0 ? color.H : from.S == 0 ? target.H : color.H + target.H - from.H;
                color = Color.FromHsv(Mathf.PosMod(hue, 1f), Remap(color.S, from.S, target.S),
                    Remap(color.V, from.V, target.V));
            }
            int rgb = Pack(color);
            if (rgb == Bank.Colors[i]) changes.Remove(key);
            else changes[key] = rgb;
        }
        var next = source with { Changes = changes };
        if (original is null) Change(next);
        else { _draft = next; Refresh(); }
    }

    private void Reset(bool all)
    {
        if (!Editable) return;
        var copy = new Dictionary<Shade, int>(_draft.Changes);
        if (all) copy.Clear();
        else foreach (int i in Group.Indices) copy.Remove(new(Bank.Id, i));
        Change(_draft with { Changes = copy });
    }

    private void Attempt(Action action, string message)
    {
        try { action(); _status = T(message); }
        catch (Exception ex) when (PaletteLibrary.Recoverable(ex))
        {
            _status = T("failed");
            GD.PushWarning($"[Palette] {ex.Message}");
        }
        QueueRedraw();
    }

    private void Save()
    {
        if (_asset is null || _slot == 0) return;
        Attempt(() =>
        {
            PaletteLibrary.Save(new(_slot, Entry.FighterId, _asset, _draft),
                overwrite: Slots.Any(s => s.Slot == _slot));
            _saved = _draft;
            GD.Print($"[PaletteEditor] saved fighter={Entry.FighterId} slot={_slot} edits={_draft.Changes.Count}");
        }, "saved");
    }

    private void Copy()
    {
        int target = Enumerable.Range(1, PaletteLibrary.Capacity)
            .FirstOrDefault(i => i != _slot && !PaletteLibrary.Unreadable(Entry, i) && Slots.All(s => s.Slot != i));
        if (target == 0) { _status = T("full"); QueueRedraw(); return; }
        var copy = _draft;
        LoadSlot(target);
        Change(new($"{T("copy")} {target:00}", new(copy.Changes)));
        _status = T("copied");
    }

    private void Delete()
    {
        Confirm(T("deletePrompt"), () => Attempt(() =>
        {
            PaletteLibrary.Delete(Entry.FighterId, _slot);
            LoadSlot(_slot);
        }, "deleted"));
    }

    private void Exchange(bool export)
    {
        if (_asset is null || _dialog) return;
        var picker = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = export ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Filters = new[] { "*.json ; Palette JSON" },
            Title = T(export ? "export" : "import"),
            CurrentDir = ProjectSettings.GlobalizePath("user://"),
            CurrentFile = export ? $"palette-{_slot:00}.json" : "",
            Exclusive = true,
        };
        _dialog = true;
        AddChild(picker);
        picker.FileSelected += path =>
        {
            Attempt(() =>
            {
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                if (export)
                {
                    // FileDialog returns a filesystem path. LocalizePath can leave
                    // paths below user:// absolute, including existing save files.
                    static string DiskPath(string uri) => Path.GetFullPath(ProjectSettings.GlobalizePath(uri));
                    const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
                    string target = Path.GetFullPath(path);
                    string slots = DiskPath("user://palettes") + Path.DirectorySeparatorChar;
                    if (ProjectSettings.LocalizePath(target.Replace('\\', '/')).StartsWith("res://", comparison) ||
                        target.StartsWith(slots, comparison) ||
                        target.StartsWith(DiskPath(TrainingRecordingLibrary.UserDirectory) + Path.DirectorySeparatorChar, comparison) ||
                        target.Equals(DiskPath(GameSettings.Path), comparison) ||
                        target.Equals(DiskPath(InputBindings.Path), comparison))
                        throw new InvalidDataException("Protected game data.");
                    PaletteLibrary.Write(target, _asset, Entry.FighterId, _draft);
                }
                else Change(PaletteLibrary.Read(path, _asset, Entry.FighterId));
            }, export ? "exported" : "imported");
        };
        picker.VisibilityChanged += () =>
        {
            if (!picker.Visible) { _dialog = false; picker.QueueFree(); }
        };
        picker.PopupCentered(new Vector2I(860, 530));
    }

    private void Navigate(Action action)
    {
        if (Dirty) Confirm(T("discard"), action);
        else action();
    }

    private void Confirm(string question, Action action)
    {
        if (_dialog) return;
        var dialog = new ConfirmationDialog
        {
            Title = T("title"), DialogText = question, OkButtonText = T("confirm"),
            CancelButtonText = T("cancel"), Exclusive = true,
        };
        _dialog = true;
        AddChild(dialog);
        dialog.Confirmed += () => { _dialog = false; action(); };
        dialog.Canceled += () => _dialog = false;
        dialog.VisibilityChanged += () => { if (!dialog.Visible) dialog.QueueFree(); };
        dialog.PopupCentered(new Vector2I(480, 160));
    }

    private void Choose(int row, int shade)
    {
        bool restart = _row != row && _effect;
        _row = row;
        _shade = shade < 0 ? (_effect ? Group.Indices.Length / 2 : 0) : shade;
        if (restart) StartPose();
        Refresh();
    }

    private void Tab(bool effects)
    {
        if (effects == _effect) return;
        _effect = effects;
        SetRows();
        StartPose();
        Refresh();
    }
}
