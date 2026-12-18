#if TOOLS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Antomancy.Config;
using Godot;

/// Tela principal do editor para res://config/sim_config.tres, no mesmo estilo do editor de conteúdo do Rymora:
/// busca + categoria + recarregar, seções com título, linhas "nome | campo | unidade" e salvamento automático.
[Tool]
public partial class SimConfigDock : VBoxContainer
{
    const string Path = "res://config/sim_config.tres";
    const double AutoSaveSeconds = 0.45;
    const int InputWidth = 180;
    const int UnitWidth = 115;

    static readonly string[] Actions = { "Forragear", "Carregar comida", "Alimentar", "Cavar", "Limpar", "Mover cria", "Combater", "Investigar" };
    static readonly Dictionary<string, string[]> MatrixRows = new()
    {
        ["CasteActionBase"] = new[] { "Operária", "Soldado" },
        ["EnvDiscomfortWeight"] = new[] { "Umidade", "Calor", "Sujeira" },
        ["PheromoneWeight"] = new[] { "Perigo", "Alimento", "Conforto umidade", "Desconforto umidade", "Conforto calor", "Desconforto calor", "Conforto sujeira", "Desconforto sujeira", "Fome da rainha" },
        ["HungerWeight"] = new[] { "Fome" },
    };

    sealed class Field
    {
        public string Section;
        public string Label;
        public string Search;
        public Control Row;
        public Func<string> Commit; // devolve mensagem de erro ou null
        public bool Dirty;
    }

    readonly List<Field> _fields = new();
    readonly Dictionary<string, VBoxContainer> _sections = new();
    readonly LineEdit _search = new();
    readonly OptionButton _category = new();
    readonly Label _status = new();
    readonly Label _empty = new();
    readonly VBoxContainer _form = new();
    readonly Timer _timer = new();
    readonly ConfirmationDialog _confirmReload = new();
    Resource _cfg;
    bool _dirty;

    public SimConfigDock()
    {
        Name = "Simulação";
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 10);

        var toolbar = new HBoxContainer();
        _search.PlaceholderText = "Buscar configurações";
        _search.ClearButtonEnabled = true;
        _search.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _search.TextChanged += _ => Filter();
        toolbar.AddChild(_search);
        _category.ItemSelected += _ => Filter();
        toolbar.AddChild(_category);
        var reload = new Button { Text = "Recarregar" };
        reload.Pressed += () =>
        {
            Flush();
            if (_dirty) _confirmReload.PopupCentered();
            else Build();
        };
        toolbar.AddChild(reload);
        AddChild(toolbar);

        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(_status);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _form.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _form.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(_form);
        AddChild(scroll);

        _empty.Text = "Nenhuma configuração encontrada.";
        _empty.Hide();
        AddChild(_empty);

        _timer.WaitTime = AutoSaveSeconds;
        _timer.OneShot = true;
        _timer.Timeout += Save;
        AddChild(_timer);

        _confirmReload.Title = "Recarregar configurações";
        _confirmReload.DialogText = "Descartar as alterações não salvas e recarregar do disco?";
        _confirmReload.Confirmed += Build;
        AddChild(_confirmReload);

        Build();
    }

    public void Flush()
    {
        if (_dirty || !_timer.IsStopped()) Save();
    }

    public void ReloadIfClean()
    {
        if (!_dirty) Build();
    }

    // ---------- construção ----------

    void Build()
    {
        _timer.Stop();
        _dirty = false;
        var previous = _category.Selected > 0 ? _category.GetItemText(_category.Selected) : "";
        foreach (var c in _form.GetChildren()) { _form.RemoveChild(c); c.QueueFree(); }
        _fields.Clear();
        _sections.Clear();
        _category.Clear();
        _category.AddItem("Todas as categorias");

        _cfg = ResourceLoader.Load(Path, "", ResourceLoader.CacheMode.Replace);
        if (_cfg == null) { _status.Text = "Não achei " + Path; return; }

        var section = "Geral";
        foreach (var p in _cfg.GetPropertyList())
        {
            var usage = (PropertyUsageFlags)p["usage"].AsInt64();
            string name = p["name"].AsString();
            if (usage.HasFlag(PropertyUsageFlags.Group)) { section = name; continue; }
            if (!usage.HasFlag(PropertyUsageFlags.ScriptVariable) || name == "script") continue;
            AddProperty(section, _cfg, name, (Variant.Type)p["type"].AsInt32(), Pretty(name), name);
        }

        foreach (var s in _sections.Keys)
        {
            _category.AddItem(s);
            if (s == previous) _category.Select(_category.ItemCount - 1);
        }
        _status.Text = "Alterações são salvas automaticamente e valem na próxima execução do jogo.";
        Filter();
    }

    void AddProperty(string section, GodotObject obj, string name, Variant.Type type, string label, string path)
    {
        switch (type)
        {
            case Variant.Type.Float:
                AddRow(section, label, path, Unit(name), out var holder1, out var _);
                {
                    var edit = NewInput(FormatNumber((double)obj.Get(name)));
                    holder1.AddChild(edit);
                    Register(section, label, path, Unit(name), edit, () => TryParse(edit.Text, label, out var v, false) ?? Apply(() => obj.Set(name, (float)v)), edit);
                }
                break;
            case Variant.Type.Int:
                AddRow(section, label, path, Unit(name), out var holder2, out var _);
                {
                    var edit = NewInput(((long)obj.Get(name)).ToString(CultureInfo.InvariantCulture));
                    holder2.AddChild(edit);
                    Register(section, label, path, Unit(name), edit, () => TryParse(edit.Text, label, out var v, true) ?? Apply(() => obj.Set(name, (long)v)), edit);
                }
                break;
            case Variant.Type.Vector2:
            {
                var vec = (Vector2)obj.Get(name);
                AddRow(section, label, path, "mín / máx", out var holder, out var _);
                var a = NewInput(FormatNumber(vec.X), (InputWidth - 6) / 2);
                var b = NewInput(FormatNumber(vec.Y), (InputWidth - 6) / 2);
                var box = new HBoxContainer();
                box.AddThemeConstantOverride("separation", 6);
                box.AddChild(a); box.AddChild(b);
                holder.AddChild(box);
                Register(section, label, path, "mín máx", a, () =>
                    TryParse(a.Text, label, out var x, false) ?? TryParse(b.Text, label, out var y, false)
                    ?? Apply(() => obj.Set(name, new Vector2((float)x, (float)y))), a, b);
                break;
            }
            case Variant.Type.PackedFloat32Array:
                AddMatrix(section, obj, name, label);
                break;
            case Variant.Type.Object:
            {
                var sub = obj.Get(name).AsGodotObject();
                if (sub is IdealRange range)
                {
                    AddRow(section, label, path, "mín / máx (0–1)", out var holder, out var _);
                    var a = NewInput(FormatNumber(range.Min), (InputWidth - 6) / 2);
                    var b = NewInput(FormatNumber(range.Max), (InputWidth - 6) / 2);
                    var box = new HBoxContainer();
                    box.AddThemeConstantOverride("separation", 6);
                    box.AddChild(a); box.AddChild(b);
                    holder.AddChild(box);
                    Register(section, label, path, "mín máx faixa", a, () =>
                        TryParse(a.Text, label, out var x, false) ?? TryParse(b.Text, label, out var y, false)
                        ?? Apply(() => { range.Min = (float)x; range.Max = (float)y; }), a, b);
                }
                else if (sub != null)
                {
                    foreach (var p in sub.GetPropertyList())
                    {
                        var usage = (PropertyUsageFlags)p["usage"].AsInt64();
                        string n = p["name"].AsString();
                        if (!usage.HasFlag(PropertyUsageFlags.ScriptVariable) || n == "script") continue;
                        AddProperty(section, sub, n, (Variant.Type)p["type"].AsInt32(),
                            label + " — " + SubLabel(n), path + "." + n);
                    }
                }
                break;
            }
        }
    }

    void AddRow(string section, string label, string path, string unit, out Control inputHolder, out Label unitLabel)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var l = new Label { Text = label, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(l);
        var holder = new HBoxContainer { CustomMinimumSize = new Vector2(InputWidth, 0) };
        row.AddChild(holder);
        unitLabel = new Label { Text = unit, CustomMinimumSize = new Vector2(UnitWidth, 0) };
        unitLabel.Modulate = new Color(1, 1, 1, 0.6f);
        row.AddChild(unitLabel);
        GetSection(section).AddChild(row);
        inputHolder = holder;
        _pendingRow = row;
    }

    Control _pendingRow;

    void Register(string section, string label, string path, string unit, LineEdit first, Func<string> commit, params LineEdit[] inputs)
    {
        var field = new Field
        {
            Section = section,
            Label = label,
            Row = _pendingRow,
            Commit = commit,
            Search = $"{section} {label} {path} {unit}".ToLowerInvariant(),
        };
        _fields.Add(field);
        foreach (var input in inputs)
            input.TextChanged += _ => MarkDirty(field);
    }

    void AddMatrix(string section, GodotObject obj, string name, string label)
    {
        var rows = MatrixRows.TryGetValue(name, out var r) ? r : new[] { "" };
        int n = rows.Length * Actions.Length;
        var src = (float[])obj.Get(name);
        var data = new float[n];
        for (int i = 0; i < n && i < src.Length; i++) data[i] = src[i];

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        box.AddChild(new Label { Text = label });
        var grid = new GridContainer { Columns = Actions.Length + 1 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 6);
        grid.AddChild(new Label());
        foreach (var a in Actions) grid.AddChild(new Label { Text = a });
        var inputs = new LineEdit[n];
        for (int ri = 0; ri < rows.Length; ri++)
        {
            grid.AddChild(new Label { Text = rows[ri] });
            for (int ci = 0; ci < Actions.Length; ci++)
            {
                var edit = NewInput(FormatNumber(data[ri * Actions.Length + ci]), 80);
                inputs[ri * Actions.Length + ci] = edit;
                grid.AddChild(edit);
            }
        }
        box.AddChild(grid);
        GetSection(section).AddChild(box);

        var field = new Field
        {
            Section = section,
            Label = label,
            Row = box,
            Search = $"{section} {label} {name} {string.Join(' ', rows)} {string.Join(' ', Actions)}".ToLowerInvariant(),
            Commit = () =>
            {
                var result = new float[n];
                for (int i = 0; i < n; i++)
                {
                    var err = TryParse(inputs[i].Text, label, out var v, false);
                    if (err != null) return err;
                    result[i] = (float)v;
                }
                return Apply(() => obj.Set(name, result));
            },
        };
        _fields.Add(field);
        foreach (var input in inputs) input.TextChanged += _ => MarkDirty(field);
    }

    VBoxContainer GetSection(string title)
    {
        if (_sections.TryGetValue(title, out var existing)) return existing;
        var section = new VBoxContainer();
        section.AddThemeConstantOverride("separation", 5);
        var heading = new Label { Text = title };
        heading.AddThemeFontSizeOverride("font_size", 18);
        section.AddChild(heading);
        _form.AddChild(section);
        _sections[title] = section;
        return section;
    }

    static LineEdit NewInput(string text, int width = InputWidth) =>
        new() { Text = text, CustomMinimumSize = new Vector2(width, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };

    // ---------- filtro / salvamento ----------

    void Filter()
    {
        var selected = _category.Selected > 0 ? _category.GetItemText(_category.Selected) : "";
        var words = _search.Text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var visible = new HashSet<string>();
        foreach (var f in _fields)
        {
            bool match = (selected.Length == 0 || selected == f.Section) && words.All(w => f.Search.Contains(w));
            f.Row.Visible = match;
            if (match) visible.Add(f.Section);
        }
        foreach (var (title, box) in _sections) box.Visible = visible.Contains(title);
        _empty.Visible = visible.Count == 0 && _cfg != null;
    }

    void MarkDirty(Field field)
    {
        field.Dirty = true;
        _dirty = true;
        _timer.Start();
    }

    void Save()
    {
        _timer.Stop();
        if (_cfg == null || !_dirty) return;
        foreach (var f in _fields)
        {
            if (!f.Dirty) continue;
            var error = f.Commit();
            if (error != null) { _status.Text = error; return; }
        }
        var err = ResourceSaver.Save(_cfg, Path);
        if (err != Error.Ok) { _status.Text = "Erro ao salvar: " + err; return; }
        foreach (var f in _fields) f.Dirty = false;
        _dirty = false;
        _status.Text = "Configurações salvas. Valem na próxima execução do jogo.";
    }

    public override void _ExitTree() => Flush();

    // ---------- utilidades ----------

    static string TryParse(string text, string label, out double value, bool integer)
    {
        var t = text.Trim().Replace(',', '.');
        bool ok;
        if (integer)
        {
            ok = long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l);
            value = ok ? l : 0;
        }
        else
        {
            ok = double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
            if (!ok) value = 0;
        }
        return ok ? null :$"“{label}” precisa de um número{(integer ? " inteiro" : "")}.";
    }

    static string Apply(Action action) { action(); return null; }

    static string FormatNumber(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    static string Pretty(string name)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) sb.Append(' ');
            sb.Append(i == 0 || sb[^1] == ' ' ? name[i] : char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }

    static string SubLabel(string n) => n switch
    {
        "Humidity" => "Umidade",
        "Heat" => "Calor",
        "Dirt" => "Sujeira",
        _ => Pretty(n),
    };

    static string Unit(string name)
    {
        if (name.EndsWith("PerSecond")) return "/ s";
        if (name.EndsWith("Seconds") || name.EndsWith("Time") || name.EndsWith("Interval") || name.EndsWith("Duration")) return "s";
        if (name.EndsWith("Radius") || name.Contains("Distance")) return "células";
        if (name.EndsWith("Capacity")) return "unidades";
        if (name.EndsWith("Chance") || name.Contains("Chance")) return "chance";
        return "";
    }
}
#endif
