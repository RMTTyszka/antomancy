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
    public readonly List<FoodItem> Foods = new();
    public readonly List<float> Waste = new();   // lixo fora do ninho: segundos restantes até sumir
    public readonly List<Corpse> Corpses = new();
    public float[] Stored;                       // unidades de comida por célula
    public Vector2I Entrance;
    readonly WeatherCycle _weather = new();
    float _insectTimer;
    public bool Lost => !Queen.Alive;

    public Colony(SimConfig cfg)
    {
        World = new World(cfg);
        Stored = new float[cfg.Width * cfg.Height];
        var c = new Vector2I(cfg.Width / 2, cfg.SurfaceRows + 6);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                World.Terr[World.At(c.X + dx, c.Y + dy)] = Terrain.NestRoom;
        Queen = new Queen { Pos = c };
        Entrance = new Vector2I(c.X, cfg.SurfaceRows - 1);
        for (int y = cfg.SurfaceRows; y < c.Y - 1; y++) World.Terr[World.At(c.X, y)] = Terrain.Tunnel;
        for (int i = 0; i < cfg.InitialWorkers; i++) Ants.Add(new Ant(Caste.Worker, c, cfg.AntMaxHealth));
        for (int i = 0; i < cfg.InitialSoldiers; i++) Ants.Add(new Ant(Caste.Soldier, c, cfg.AntMaxHealth));
    }

    public EntityComfort IdealFor(Ant a) => IdealFor(World.Cfg, a);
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
            a.EmitPheromones(World, ideal, dt);
            if (a.Stage == Stage.Adult) { a.Think(World, ideal); a.Act(this, dt); }
            else GrowBrood(a, ideal, dt);
        }
        foreach (var a in Ants) if (!a.Alive) Corpses.Add(new Corpse { Pos = a.Pos });
        Ants.RemoveAll(a => !a.Alive);
        StepCorpses(dt);
        Spiders.RemoveAll(s => !s.Alive);
        Foods.RemoveAll(f => f.Units <= 0);
        for (int i = Waste.Count - 1; i >= 0; i--) { Waste[i] -= dt; if (Waste[i] <= 0) Waste.RemoveAt(i); }
        if (cfg.InsectDeathInterval > 0)
        {
            _insectTimer += dt;
            if (_insectTimer >= cfg.InsectDeathInterval)
            {
                _insectTimer = 0;
                var p = new Vector2I(World.Rng.RandiRange(0, World.W - 1), World.Rng.RandiRange(0, Mathf.Min(cfg.SurfaceRows, World.H) - 1));
                if (World.Walkable(p.X, p.Y)) Foods.Add(new FoodItem { Pos = p, Units = cfg.CarcassFoodUnits });
            }
        }
        StepStorage(dt);
        EmitQueenHunger(dt);
        foreach (var f in Foods) World.FoodScent[World.At(f.Pos.X, f.Pos.Y)] += cfg.FoodScentEmitPerUnit * f.Units * dt;

        int qc = World.At(Queen.Pos.X, Queen.Pos.Y);
        for (int i = 0; i < 3; i++)
        {
            var r = i == 0 ? cfg.QueenComfort.Humidity : i == 1 ? cfg.QueenComfort.Heat : cfg.QueenComfort.Dirt;
            comfortSum -= r.Discomfort(World.Idx[i][qc]);
        }
        var egg = Queen.TryLay(World, dt, totalThreat, comfortSum);
        if (egg != null) Ants.Add(egg);
    }

    void GrowBrood(Ant b, EntityComfort ideal, float dt)
    {
        var c = World.Cfg;
        float rate = Mathf.Max(0f, 1f - c.GrowthDiscomfortPenalty * Ant.Discomfort(World, ideal, World.At(b.Pos.X, b.Pos.Y)));
        switch (b.Stage)
        {
            case Stage.Egg:
                b.Progress += rate * dt;
                if (b.Progress >= c.EggDuration) { b.Stage = Stage.Larva; b.Progress = 0; b.Energy = c.AntMaxEnergy; }
                break;
            case Stage.Larva:
                b.Energy = Mathf.Max(0, b.Energy - c.LarvaHungerPerSecond * dt);
                if (b.Energy > 0) b.Progress += rate * dt;               // cresce por tempo e comida
                else b.Progress = Mathf.Max(0, b.Progress - c.LarvaRegressPerSecond * dt); // fome regride
                if (b.Progress >= c.LarvaGrowthNeeded) { b.Stage = Stage.Pupa; b.Progress = 0; }
                break;
            case Stage.Pupa:
                b.Progress += rate * dt;                                  // só tempo
                if (b.Progress >= c.PupaDuration) { b.Stage = Stage.Adult; b.Progress = 0; b.Energy = c.AntMaxEnergy; }
                break;
        }
    }

    /// Necessidade de novas câmaras cresce com a população em relação à capacidade.
    public bool NeedsChambers()
    {
        int rooms = 0;
        foreach (var t in World.Terr) if (t == Terrain.NestRoom) rooms++;
        if (Ants.Count > rooms * World.Cfg.AntsPerRoomCell) return true;
        // Sem espaço de estoque para a meta (1 comida para cada 2 formigas): precisa de câmara.
        return FoodTarget() > StorageCapacityFree() + StoredTotal();
    }

    public float FoodTarget() => Ants.Count * World.Cfg.FoodPerAnt;

    float StorageCapacityFree()
    {
        float free = 0;
        for (int i = 0; i < Stored.Length; i++)
            if (World.Terr[i] == Terrain.NestRoom) free += Mathf.Max(0, World.Cfg.StorageCellCapacity - Stored[i]);
        return free;
    }

    public float StoredTotal() { float t = 0; foreach (var v in Stored) t += v; return t; }

    /// Melhor célula (menor desconforto de estoque) com espaço livre.
    public bool TryPickStorageCell(out Vector2I cell)
    {
        var c = World.Cfg; float best = float.MaxValue; cell = default; bool found = false;
        for (int y = 0; y < World.H; y++)
            for (int x = 0; x < World.W; x++)
            {
                int i = World.At(x, y);
                if (World.Terr[i] != Terrain.NestRoom || Stored[i] >= c.StorageCellCapacity) continue;
                float d = Ant.Discomfort(World, c.StorageComfort, i);
                if (d < best) { best = d; cell = new Vector2I(x, y); found = true; }
            }
        return found;
    }

    public bool StoreFood(Vector2I cell)
    {
        int i = World.At(cell.X, cell.Y);
        if (Stored[i] + 1 > World.Cfg.StorageCellCapacity) return false;
        Stored[i] += 1; return true;
    }

    public bool TakeFood()
    {
        int best = -1;
        for (int i = 0; i < Stored.Length; i++) if (Stored[i] >= 1f && (best < 0 || Stored[i] > Stored[best])) best = i;
        if (best < 0) return false;
        Stored[best] -= 1; return true;
    }

    /// Comida estraga: dura FoodShelfLifeIdeal em condição ideal e FoodShelfLifeWorst no pior caso.
    void StepStorage(float dt)
    {
        var c = World.Cfg;
        for (int i = 0; i < Stored.Length; i++)
        {
            if (Stored[i] <= 0) continue;
            float d = Ant.Discomfort(World, c.StorageComfort, i);
            float t = c.SpoilWorstDiscomfort > 0 ? Mathf.Clamp(d / c.SpoilWorstDiscomfort, 0f, 1f) : 0f;
            float life = Mathf.Lerp(c.FoodShelfLifeIdeal, c.FoodShelfLifeWorst, t);
            float lost = Mathf.Min(Stored[i], dt / life);
            Stored[i] -= lost;
            World.Idx[2][i] += lost * c.DirtPerSpoiledUnit;   // comida estragada vira sujeira
        }
    }

    void StepCorpses(float dt)
    {
        var c = World.Cfg;
        for (int i = Corpses.Count - 1; i >= 0; i--)
        {
            var b = Corpses[i];
            if (b.Carried) continue;
            int cell = World.At(b.Pos.X, b.Pos.Y);
            if (b.Buried)
            {
                World.Idx[2][cell] += c.GraveDirtPerBodyPerSecond * dt;
                b.Age += dt;
                if (c.CorpseVanishSeconds > 0 && b.Age >= c.CorpseVanishSeconds) Corpses.RemoveAt(i);
            }
            else World.Idx[2][cell] += c.CorpseDirtPerSecond * dt;
        }
    }

    public int BodiesAt(int x, int y)
    {
        int n = 0;
        foreach (var b in Corpses) if (b.Buried && b.Pos.X == x && b.Pos.Y == y) n++;
        return n;
    }

    void EmitQueenHunger(float dt)
    {
        var c = World.Cfg;
        if (Queen.Energy >= c.QueenHungerThreshold) return;
        float k = 1f - Queen.Energy / c.QueenHungerThreshold;
        World.Deposit(PheromoneKind.QueenHunger, Queen.Pos.X, Queen.Pos.Y, c.PheromoneDeposit * k * dt);
    }

    /// Célula do ninho com menor desconforto para a cria.
    public Vector2I BestCellFor(Ant brood)
    {
        var ideal = IdealFor(brood);
        float best = float.MaxValue; var pos = brood.Pos;
        for (int y = 0; y < World.H; y++)
            for (int x = 0; x < World.W; x++)
            {
                int i = World.At(x, y);
                if (World.Terr[i] != Terrain.NestRoom) continue;
                float d = Ant.Discomfort(World, ideal, i);
                if (d < best) { best = d; pos = new Vector2I(x, y); }
            }
        return pos;
    }

    /// API para o jogador (próxima etapa): soltar comida/carcaça no ambiente.
    public void AddFood(Vector2I pos, int units) => Foods.Add(new FoodItem { Pos = pos, Units = units });
}
