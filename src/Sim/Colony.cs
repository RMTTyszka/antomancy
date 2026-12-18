using System.Collections.Generic;
using Antomancy.Config;
using Godot;

namespace Antomancy.Sim;

public class Colony
{
    public readonly World World;
    public readonly Queen Queen;
    public readonly List<Ant> Ants = new();
    public readonly List<Spider> Spiders = new();
    readonly WeatherCycle _weather = new();
    public bool Lost => !Queen.Alive;

    public Colony(SimConfig cfg)
    {
        World = new World(cfg);
        var c = new Vector2I(cfg.Width / 2, cfg.SurfaceRows + 6);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                World.Terr[World.At(c.X + dx, c.Y + dy)] = Terrain.NestRoom;
        Queen = new Queen { Pos = c };
    }

    static EntityComfort IdealFor(SimConfig c, Ant a) => a.Stage switch
    {
        Stage.Egg => c.EggComfort,
        Stage.Larva => c.LarvaComfort,
        Stage.Pupa => c.PupaComfort,
        _ => c.AdultComfort,
    };

    public void Step(float dt)
    {
        if (Lost) return;
        var cfg = World.Cfg;
        _weather.Step(World, dt);
        World.Step(dt);
        SpiderSpawner.Step(World, dt, Spiders);
        foreach (var s in Spiders) s.Step(World, dt, Ants);

        float totalThreat = 0, comfortSum = 0;
        foreach (var a in Ants)
        {
            if (!a.Alive) continue;
            var ideal = IdealFor(cfg, a);
            a.Threat = World.Pher[PheromoneKind.Danger][World.At(a.Pos.X, a.Pos.Y)] * cfg.ThreatPerDangerPheromone;
            totalThreat += a.Threat;
            a.StepDisease(World, dt);
            a.EmitPheromones(World, ideal);
            if (a.Stage == Stage.Adult) a.Think(World, ideal);
        }
        Ants.RemoveAll(a => !a.Alive);

        int qc = World.At(Queen.Pos.X, Queen.Pos.Y);
        for (int i = 0; i < 3; i++)
        {
            var r = i == 0 ? cfg.QueenComfort.Humidity : i == 1 ? cfg.QueenComfort.Heat : cfg.QueenComfort.Dirt;
            comfortSum -= r.Discomfort(World.Idx[i][qc]);
        }
        var egg = Queen.TryLay(World, dt, totalThreat, comfortSum);
        if (egg != null) Ants.Add(egg);
    }
}
