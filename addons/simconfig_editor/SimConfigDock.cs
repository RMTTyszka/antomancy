#if TOOLS
using System.Collections.Generic;
using Godot;

/// Painel do editor: edita res://config/sim_config.tres em abas por seção (ExportGroup).
[Tool]
public partial class SimConfigDock : VBoxContainer
{
    const string Path = "res://config/sim_config.tres";
    static readonly string[] Actions = { "Forragear", "Carregar comida", "Alimentar", "Cavar", "Limpar", "Mover cria", "Combater", "Investigar" };
    static readonly Dictionary<string, string[]> MatrixRows = new()
    {
        ["CasteActionBase"] = new[] { "Operária", "Soldado" },
        ["EnvDiscomfortWeight"] = new[] { "Umidade", "Calor", "Sujeira" },
        ["PheromoneWeight"] = new[] { "Perigo", "Alimento", "Conforto umidade", "Desconforto umidade", "Conforto calor", "Desconforto calor", "Conforto sujeira", "Desconforto sujeira", "Fome da rainha" },
        ["HungerWeight"] = new[] { "Fome" },
    };

    Resource _cfg;
    TabContainer _tabs;
    Label _status;

    public SimConfigDock()
    {
        Name = "SimConfig";
        CustomMinimumSize = new Vector2(0, 320);
        var bar = new HBoxContainer();
        var save = new Button { Text = "Salvar" };
        var reload = new Button { Text = "Recarregar" };
        _status = new Label();
        save.Pressed += Save;
        reload.Pressed += Build;
        bar.AddChild(save); bar.AddChild(reload); bar.AddChild(_status);
        AddChild(bar);
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(_tabs);
        Build();
    }

    void Save()
    {
        var err = ResourceSaver.Save(_cfg, Path);
        _status.Text = err == Error.Ok ? "Salvo." : "Erro ao salvar: " + err;
    }

    void Build()
    {
        foreach (var c in _tabs.GetChildren()) { _tabs.RemoveChild(c); c.QueueFree(); }
        _cfg = ResourceLoader.Load(Path, "", ResourceLoader.CacheMode.Replace);
        if (_cfg == null) { _status.Text = "Não achei " + Path; return; }
        _status.Text = "";
        VBoxContainer cur = null;
        foreach (var p in _cfg.GetPropertyList())
        {
            var usage = (PropertyUsageFlags)p["usage"].AsInt64();
            string name = p["name"].AsString();
            if (usage.HasFlag(PropertyUsageFlags.Group)) { cur = NewTab(name); continue; }
            if (!usage.HasFlag(PropertyUsageFlags.ScriptVariable) || name == "script") continue;
            cur ??= NewTab("Geral");
            AddEditor(cur, _cfg, name, (Variant.Type)p["type"].AsInt32());
        }
    }

    VBoxContainer NewTab(string title)
    {
        var scroll = new ScrollContainer { Name = title, SizeFlagsVertical = SizeFlags.ExpandFill };
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(box);
        _tabs.AddChild(scroll);
        return box;
    }

    static SpinBox Spin(double value, bool integer, System.Action<double> onChange)
    {
        var s = new SpinBox { AllowGreater = true, AllowLesser = true, Step = integer ? 1 : 0.001, CustomMinimumSize = new Vector2(90, 0) };
        s.SetValueNoSignal(value);
        s.ValueChanged += v => onChange(v);
        return s;
    }

    void AddEditor(Control parent, GodotObject obj, string name, Variant.Type type)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(240, 0) });
        switch (type)
        {
            case Variant.Type.Float:
                row.AddChild(Spin((double)obj.Get(name), false, v => obj.Set(name, (float)v)));
                break;
            case Variant.Type.Int:
                row.AddChild(Spin((long)obj.Get(name), true, v => obj.Set(name, (long)v)));
                break;
            case Variant.Type.Vector2:
            {
                var vec = (Vector2)obj.Get(name);
                row.AddChild(Spin(vec.X, false, v => { vec.X = (float)v; obj.Set(name, vec); }));
                row.AddChild(Spin(vec.Y, false, v => { vec.Y = (float)v; obj.Set(name, vec); }));
                break;
            }
            case Variant.Type.PackedFloat32Array:
                AddMatrix(parent, obj, name);
                return;
            case Variant.Type.Object:
            {
                var sub = obj.Get(name).AsGodotObject();
                parent.AddChild(new Label { Text = name });
                if (sub != null)
                {
                    var indent = new VBoxContainer();
                    var wrap = new MarginContainer();
                    wrap.AddThemeConstantOverride("margin_left", 24);
                    wrap.AddChild(indent);
                    parent.AddChild(wrap);
                    foreach (var p in sub.GetPropertyList())
                    {
                        var usage = (PropertyUsageFlags)p["usage"].AsInt64();
                        string n = p["name"].AsString();
                        if (!usage.HasFlag(PropertyUsageFlags.ScriptVariable) || n == "script") continue;
                        AddEditor(indent, sub, n, (Variant.Type)p["type"].AsInt32());
                    }
                }
                return;
            }
            default:
                return;
        }
        parent.AddChild(row);
    }

    void AddMatrix(Control parent, GodotObject obj, string name)
    {
        var rows = MatrixRows.TryGetValue(name, out var r) ? r : new[] { "" };
        int n = rows.Length * Actions.Length;
        var src = (float[])obj.Get(name);
        var data = new float[n];
        for (int i = 0; i < n && i < src.Length; i++) data[i] = src[i];

        parent.AddChild(new Label { Text = name });
        var grid = new GridContainer { Columns = Actions.Length + 1 };
        grid.AddChild(new Label());
        foreach (var a in Actions) grid.AddChild(new Label { Text = a });
        for (int ri = 0; ri < rows.Length; ri++)
        {
            grid.AddChild(new Label { Text = rows[ri] });
            for (int ci = 0; ci < Actions.Length; ci++)
            {
                int idx = ri * Actions.Length + ci;
                grid.AddChild(Spin(data[idx], false, v => { data[idx] = (float)v; obj.Set(name, data); }));
            }
        }
        parent.AddChild(grid);
    }
}
#endif
