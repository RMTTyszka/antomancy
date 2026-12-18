using Antomancy.Config;
using Godot;

namespace Antomancy.Sim;

/// Nó raiz: roda a simulação em tempo real (sem pausa) e desenha uma visão de depuração.
public partial class SimulationRoot : Node2D
{
    [Export] public SimConfig Config;
    const int Cell = 6;
    Colony _colony;

    public override void _Ready()
    {
        const string path = "res://config/sim_config.tres";
        Config ??= ResourceLoader.Exists(path) ? GD.Load<SimConfig>(path) : null;
        Config ??= new SimConfig();
        _colony = new Colony(Config);
    }

    public override void _Process(double delta)
    {
        _colony.Step((float)delta);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var w = _colony.World;
        for (int y = 0; y < w.H; y++)
            for (int x = 0; x < w.W; x++)
            {
                int i = w.At(x, y);
                Color c = w.Terr[i] switch
                {
                    Terrain.Rock => new Color(0.5f, 0.5f, 0.5f),
                    Terrain.Plant => new Color(0.2f, 0.6f, 0.2f),
                    Terrain.NestRoom or Terrain.Tunnel => new Color(0.35f, 0.25f, 0.15f),
                    _ => w.IsSurface(y) ? new Color(0.6f, 0.5f, 0.3f) : new Color(0.25f, 0.18f, 0.1f),
                };
                DrawRect(new Rect2(x * Cell, y * Cell, Cell, Cell), c);
            }
        foreach (var s in _colony.Spiders)
            DrawCircle(new Vector2(s.Pos.X, s.Pos.Y) * Cell, Cell, Colors.Black);
        foreach (var a in _colony.Ants)
            DrawCircle(new Vector2(a.Pos.X, a.Pos.Y) * Cell, a.Stage == Stage.Egg ? 2 : 3,
                a.Caste == Caste.Soldier ? Colors.Red : Colors.White);
        DrawCircle(new Vector2(_colony.Queen.Pos.X, _colony.Queen.Pos.Y) * Cell, 5, Colors.Gold);
    }
}
