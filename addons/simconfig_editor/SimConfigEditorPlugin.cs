#if TOOLS
using Godot;

/// Adiciona a aba "Simulação" na barra principal do editor (ao lado de 2D, 3D, Script).
[Tool]
public partial class SimConfigEditorPlugin : EditorPlugin
{
    SimConfigDock _dock;

    public override void _EnterTree()
    {
        _dock = new SimConfigDock();
        _dock.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _dock.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _dock.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _dock.Hide();
        EditorInterface.Singleton.GetEditorMainScreen().AddChild(_dock);
    }

    public override void _ExitTree()
    {
        if (!IsInstanceValid(_dock)) return;
        _dock.Flush();
        _dock.GetParent().RemoveChild(_dock);
        _dock.QueueFree();
    }

    public override bool _HasMainScreen() => true;

    public override void _MakeVisible(bool visible)
    {
        if (!IsInstanceValid(_dock)) return;
        if (!visible) _dock.Flush();
        _dock.Visible = visible;
        if (visible) _dock.ReloadIfClean();
    }

    public override string _GetPluginName() => "Simulação";

    public override Texture2D _GetPluginIcon() =>
        EditorInterface.Singleton.GetBaseControl().GetThemeIcon("Edit", "EditorIcons");
}
#endif
