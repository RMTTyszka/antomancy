#if TOOLS
using Godot;

[Tool]
public partial class SimConfigEditorPlugin : EditorPlugin
{
    SimConfigDock _dock;

    public override void _EnterTree()
    {
        _dock = new SimConfigDock();
        AddControlToBottomPanel(_dock, "SimConfig");
    }

    public override void _ExitTree()
    {
        RemoveControlFromBottomPanel(_dock);
        _dock.QueueFree();
    }
}
#endif
