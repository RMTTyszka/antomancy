using System.Collections.Generic;
using Godot;

namespace Antomancy.Sim;

/// Aranha de emboscada: fica no buraco; se faminta, ataca formiga que chegar perto.
public class Spider
{
    public Vector2I Pos;
    public float Hunger;
    public float Health = 100f;
    public bool Alive => Health > 0;

    public void Step(World w, float dt, List<Ant> ants)
    {
        var c = w.Cfg;
        Hunger += c.SpiderHungerPerSecond * dt;
        if (Hunger < c.SpiderHungryThreshold) return;
        foreach (var a in ants)
        {
            if (!a.Alive || a.Stage != Stage.Adult) continue;
            if (((Vector2)(a.Pos - Pos)).Length() <= c.SpiderAttackRadius)
            {
                a.Health = 0; Hunger = 0; return;
            }
        }
    }
}

/// Evento de surgimento: chance maior onde a densidade local de aranhas é menor.
public static class SpiderSpawner
{
    public static void Step(World w, float dt, List<Spider> spiders)
    {
        var c = w.Cfg;
        int x = w.Rng.RandiRange(0, w.W - 1), y = w.Rng.RandiRange(0, System.Math.Min(c.SurfaceRows, w.H) - 1);
        float density = 0;
        foreach (var s in spiders)
            if (((Vector2)(s.Pos - new Vector2I(x, y))).Length() <= c.SpiderDensityRadius) density += 1;
        float chance = c.SpiderSpawnBaseChance * dt / (1f + density);
        if (w.Terr[w.At(x, y)] is Terrain.Rock or Terrain.Plant) return;
        if (w.Rng.Randf() < chance) spiders.Add(new Spider { Pos = new Vector2I(x, y), Health = c.SpiderMaxHealth });
    }
}
