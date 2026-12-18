using System;
using System.Collections.Generic;
using Antomancy.Config;
using Godot;

namespace Antomancy.Sim;

public class Ant
{
    public Caste Caste;
    public Stage Stage = Stage.Adult;
    public Vector2I Pos;
    public float Health;
    public float Energy = 100f;
    public float Threat;
    public bool Diseased;
    public float Progress;            // crescimento da cria no estágio atual
    public Carry Carry = Carry.None;
    public float Frustration;         // sobe quando foi buscar comida para a rainha e não havia
    public Ant CarriedBrood;
    Corpse _corpse;
    public AntAction Current;
    public readonly float[] Will = new float[Actions.Count];
    public bool Alive => Health > 0;

    readonly List<Vector2I> _path = new();
    int _pi;
    float _acc, _attackCd;
    Vector2I _dropCell;
    bool _hasDrop;
    AntAction _prev = (AntAction)(-1);

    public Ant(Caste caste, Vector2I pos, float health)
    { Caste = caste; Pos = pos; Health = health; }

    // ---------- vontade ----------
    public static float Discomfort(World w, EntityComfort e, int cell) =>
        e.Humidity.Discomfort(w.Idx[0][cell]) + e.Heat.Discomfort(w.Idx[1][cell]) + e.Dirt.Discomfort(w.Idx[2][cell]);

    static float DiscomfortOf(EntityComfort e, Index i, float value) => i switch
    {
        Index.Humidity => e.Humidity.Discomfort(value),
        Index.Heat => e.Heat.Discomfort(value),
        _ => e.Dirt.Discomfort(value),
    };

    /// Vontade(ação) = base da casta + Σ desconforto * peso + Σ feromônio local * peso + fome * peso.
    public void Think(World w, EntityComfort ideal)
    {
        var c = w.Cfg;
        int cell = w.At(Pos.X, Pos.Y);
        float hunger = 1f - Mathf.Clamp(Energy / c.AntMaxEnergy, 0f, 1f);
        for (int a = 0; a < Actions.Count; a++)
        {
            float v = c.CasteActionBase[(int)Caste * Actions.Count + a];
            for (int i = 0; i < 3; i++)
                v += DiscomfortOf(ideal, (Index)i, w.Idx[i][cell]) * c.EnvDiscomfortWeight[i * Actions.Count + a];
            for (int p = 0; p < PheromoneKind.Count; p++)
                v += w.Pher[p][cell] * c.PheromoneWeight[p * Actions.Count + a];
            v += hunger * c.HungerWeight[a];
            if (a == (int)AntAction.Forage) v += Frustration * c.ForageFrustrationBoost;
            Will[a] = v;
        }
        int best = 0;
        for (int a = 1; a < Actions.Count; a++) if (Will[a] > Will[best]) best = a;
        Current = (AntAction)best;
    }

    public void EmitPheromones(World w, EntityComfort ideal, float dt)
    {
        var c = w.Cfg;
        int cell = w.At(Pos.X, Pos.Y);
        for (int i = 0; i < 3; i++)
        {
            float d = DiscomfortOf(ideal, (Index)i, w.Idx[i][cell]);
            int kind = d > 0 ? PheromoneKind.Discomfort((Index)i) : PheromoneKind.Comfort((Index)i);
            w.Deposit(kind, Pos.X, Pos.Y, c.PheromoneDeposit * (d > 0 ? d : 1f) * dt);
        }
        if (Threat > 0) w.Deposit(PheromoneKind.Danger, Pos.X, Pos.Y, c.PheromoneDeposit * Threat * dt);
        if (Carry == Carry.Food) w.Deposit(PheromoneKind.Food, Pos.X, Pos.Y, c.PheromoneDeposit * dt);
    }

    public void StepDisease(World w, float dt)
    {
        var c = w.Cfg;
        if (!Diseased)
        {
            int cell = w.At(Pos.X, Pos.Y);
            float risk = 0;
            for (int i = 0; i < 3; i++) risk += w.Idx[i][cell] * c.DiseaseChancePerIndex;
            if (w.Rng.Randf() < risk * dt) Diseased = true;
        }
        else Health -= c.DiseaseDrainPerSecond * dt;
    }

    // ---------- movimento ----------
    static readonly Vector2I[] Dirs = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

    void ClearPath() { _path.Clear(); _pi = 0; }

    void Pathfind(World w, Func<int, int, bool> goal)
    {
        ClearPath();
        var prev = new Dictionary<Vector2I, Vector2I>();
        var q = new Queue<Vector2I>();
        q.Enqueue(Pos); prev[Pos] = Pos;
        while (q.Count > 0)
        {
            var cur = q.Dequeue();
            if (goal(cur.X, cur.Y))
            {
                var stack = new List<Vector2I>();
                for (var n = cur; n != Pos; n = prev[n]) stack.Add(n);
                stack.Reverse();
                _path.AddRange(stack);
                return;
            }
            foreach (var d in Dirs)
            {
                var n = cur + d;
                if (prev.ContainsKey(n) || !w.Walkable(n.X, n.Y)) continue;
                prev[n] = cur; q.Enqueue(n);
            }
        }
    }

    /// Anda em direção ao objetivo; true se já está nele.
    bool Follow(World w, float dt, Func<int, int, bool> goal)
    {
        if (goal(Pos.X, Pos.Y)) return true;
        _acc = Mathf.Min(_acc + w.Cfg.AntSpeed * dt, 2f);
        if (_pi >= _path.Count) Pathfind(w, goal);
        while (_acc >= 1f && _pi < _path.Count) { Pos = _path[_pi++]; _acc -= 1f; if (CarriedBrood != null) CarriedBrood.Pos = Pos; }
        return goal(Pos.X, Pos.Y);
    }

    /// Procura comida na superfície seguindo cheiro/trilha; sem rastro, anda aleatório.
    void Wander(World w, float dt)
    {
        _acc = Mathf.Min(_acc + w.Cfg.AntSpeed * dt, 2f);
        while (_acc >= 1f)
        {
            _acc -= 1f;
            float bestV = 0; Vector2I best = Pos; var options = new List<Vector2I>();
            foreach (var d in Dirs)
            {
                var n = Pos + d;
                if (!w.Walkable(n.X, n.Y) || !w.IsSurface(n.Y)) continue;
                options.Add(n);
                int i = w.At(n.X, n.Y);
                float v = w.FoodScent[i] + w.Pher[PheromoneKind.Food][i];
                if (v > bestV) { bestV = v; best = n; }
            }
            if (bestV <= 0 && options.Count > 0) best = options[w.Rng.RandiRange(0, options.Count - 1)];
            Pos = best;
        }
    }

    // ---------- execução das ações ----------
    public void Act(Colony col, float dt)
    {
        var w = col.World; var c = w.Cfg;
        if (Current != _prev) { ClearPath(); _prev = Current; _hasDrop = false; }
        Energy = Mathf.Max(0, Energy - c.AntEnergyDrainPerSecond * dt);
        if (Energy <= 0) Health -= c.StarveDamagePerSecond * dt;
        Frustration = Mathf.Max(0, Frustration - c.FrustrationDecayPerSecond * dt);
        if (Energy < c.AntEatThreshold && col.TakeFood()) Energy = Mathf.Min(c.AntMaxEnergy, Energy + c.FoodUnitEnergy);
        _attackCd -= dt;

        if (Carry == Carry.Corpse && Current != AntAction.Clean) { DropCorpse(false); }
        // Se outra ação passou a ter mais vontade que carregar comida, ela solta a comida onde está.
        if (Carry == Carry.Food && Current != AntAction.CarryFood)
        {
            col.Foods.Add(new FoodItem { Pos = Pos, Units = 1 });
            Carry = Carry.None; _hasDrop = false;
        }

        switch (Current)
        {
            case AntAction.Forage: Forage(col, dt); break;
            case AntAction.CarryFood: CarryFood(col, dt); break;
            case AntAction.FeedQueenAndLarvae: Feed(col, dt); break;
            case AntAction.Dig: Dig(col, dt); break;
            case AntAction.Clean: Clean(col, dt); break;
            case AntAction.MoveBrood: MoveBrood(col, dt); break;
            case AntAction.Fight: Fight(col, dt); break;
            case AntAction.Investigate: break; // design: por enquanto nada
        }
    }

    void Forage(Colony col, float dt)
    {
        var w = col.World;
        if (Carry != Carry.None) return;
        if (!w.IsSurface(Pos.Y)) { Follow(w, dt, (x, y) => w.IsSurface(y)); return; }
        foreach (var f in col.Foods)
            if (f.Units > 0 && Math.Abs(f.Pos.X - Pos.X) <= 1 && Math.Abs(f.Pos.Y - Pos.Y) <= 1)
            { f.Units--; Carry = Carry.Food; return; }
        Wander(w, dt);
    }

    void CarryFood(Colony col, float dt)
    {
        var w = col.World;
        if (Carry != Carry.Food) return;
        // Destino = célula de ninho mais confortável para guardar comida, com espaço livre.
        if (!_hasDrop) { if (!col.TryPickStorageCell(out _dropCell)) return; _hasDrop = true; }
        var d = _dropCell;
        if (Follow(w, dt, (x, y) => x == d.X && y == d.Y))
        {
            _hasDrop = false;
            if (col.StoreFood(d)) Carry = Carry.None;
        }
    }

    void Feed(Colony col, float dt)
    {
        var w = col.World; var c = w.Cfg;
        bool queenHungry = col.Queen.Energy < c.QueenHungerThreshold;
        if (col.StoredTotal() < 1f)
        {
            if (queenHungry) Frustration = Mathf.Min(1f, Frustration + c.FrustrationGainPerSecond * dt);
            return;
        }
        Vector2I target; Ant larva = null;
        if (col.Queen.Energy <= c.QueenMaxEnergy - c.FoodUnitEnergy) target = col.Queen.Pos;
        else
        {
            foreach (var a in col.Ants)
                if (a.Stage == Stage.Larva && a.Alive && a.Energy <= c.AntMaxEnergy - c.FoodUnitEnergy) { larva = a; break; }
            if (larva == null) return;
            target = larva.Pos;
        }
        if (!Follow(w, dt, (x, y) => x == target.X && y == target.Y)) return;
        if (!col.TakeFood()) return;
        if (larva == null) col.Queen.Energy = Mathf.Min(c.QueenMaxEnergy, col.Queen.Energy + c.FoodUnitEnergy);
        else larva.Energy = Mathf.Min(c.AntMaxEnergy, larva.Energy + c.FoodUnitEnergy);
    }

    bool NextToDiggable(World w, int x, int y)
    {
        if (!w.Walkable(x, y) || w.IsSurface(y)) return false;
        foreach (var d in Dirs)
        {
            int nx = x + d.X, ny = y + d.Y;
            if (w.In(nx, ny) && !w.IsSurface(ny) && w.Terr[w.At(nx, ny)] == Terrain.Soil) return true;
        }
        return false;
    }

    void Dig(Colony col, float dt)
    {
        var w = col.World; var c = w.Cfg;
        if (!col.NeedsChambers() || Energy < c.DigEnergyCost) return;
        if (!Follow(w, dt, NextToDiggable2(w))) return;
        foreach (var d in Dirs)
        {
            int nx = Pos.X + d.X, ny = Pos.Y + d.Y;
            if (w.In(nx, ny) && !w.IsSurface(ny) && w.Terr[w.At(nx, ny)] == Terrain.Soil)
            { w.Terr[w.At(nx, ny)] = Terrain.NestRoom; Energy -= c.DigEnergyCost; ClearPath(); return; }
        }
    }
    Func<int, int, bool> NextToDiggable2(World w) => (x, y) => NextToDiggable(w, x, y);

    void Clean(Colony col, float dt)
    {
        var w = col.World;
        if (Carry == Carry.Corpse)
        {
            if (Follow(w, dt, (x, y) => w.IsSurface(y) && col.BodiesAt(x, y) < w.Cfg.GraveCellCapacity
                && new Vector2(x - col.Entrance.X, y - col.Entrance.Y).Length() >= w.Cfg.GraveMinDistanceFromNest))
            { _corpse.Pos = Pos; DropCorpse(true); }
            return;
        }
        if (Carry == Carry.None && col.Corpses.Exists(b => !b.Carried && !b.Buried))
        {
            bool HasBody(int x, int y) { foreach (var b in col.Corpses) if (!b.Carried && !b.Buried && b.Pos.X == x && b.Pos.Y == y) return true; return false; }
            if (Follow(w, dt, HasBody))
            {
                foreach (var b in col.Corpses)
                    if (!b.Carried && !b.Buried && b.Pos == Pos) { b.Carried = true; _corpse = b; Carry = Carry.Corpse; ClearPath(); return; }
            }
            return;
        }
        if (Carry == Carry.Waste)
        {
            if (Follow(w, dt, (x, y) => w.IsSurface(y))) { col.Waste.Add(w.Cfg.WasteVanishSeconds); Carry = Carry.None; }
            return;
        }
        if (Carry != Carry.None) return;
        bool Dirty(int x, int y) => !w.IsSurface(y) && w.Idx[2][w.At(x, y)] >= 1f;
        if (Follow(w, dt, Dirty)) { w.Idx[2][w.At(Pos.X, Pos.Y)] -= 1f; Carry = Carry.Waste; }
    }

    void DropCorpse(bool bury)
    {
        if (_corpse == null) { Carry = Carry.None; return; }
        _corpse.Carried = false; _corpse.Pos = Pos; _corpse.Buried = bury; _corpse.Age = 0;
        _corpse = null; Carry = Carry.None; ClearPath();
    }

    void MoveBrood(Colony col, float dt)
    {
        var w = col.World;
        if (CarriedBrood == null)
        {
            Ant worst = null; float wd = 0;
            foreach (var b in col.Ants)
            {
                if (b.Stage == Stage.Adult || !b.Alive) continue;
                float d = Discomfort(w, col.IdealFor(b), w.At(b.Pos.X, b.Pos.Y));
                if (d > wd) { wd = d; worst = b; }
            }
            if (worst == null) return;
            var t = worst.Pos;
            if (Follow(w, dt, (x, y) => x == t.X && y == t.Y))
            {
                CarriedBrood = worst; ClearPath();
                _dropCell = col.BestCellFor(worst); _hasDrop = true;
            }
            return;
        }
        if (!_hasDrop) { _dropCell = col.BestCellFor(CarriedBrood); _hasDrop = true; }
        var d2 = _dropCell;
        if (Follow(w, dt, (x, y) => x == d2.X && y == d2.Y)) { CarriedBrood.Pos = Pos; CarriedBrood = null; _hasDrop = false; }
    }

    void Fight(Colony col, float dt)
    {
        var w = col.World; var c = w.Cfg;
        Spider target = null; float best = c.FightSenseRadius;
        foreach (var s in col.Spiders)
        {
            float d = ((Vector2)(s.Pos - Pos)).Length();
            if (s.Alive && d <= best) { best = d; target = s; }
        }
        if (target == null) return;
        var tp = target.Pos;
        if (!Follow(w, dt, (x, y) => Math.Abs(x - tp.X) <= 1 && Math.Abs(y - tp.Y) <= 1)) return;
        if (_attackCd > 0) return;
        _attackCd = c.AttackInterval;
        target.Health -= Caste == Caste.Soldier ? c.SoldierDamage : c.WorkerDamage;
        if (!target.Alive) col.Foods.Add(new FoodItem { Pos = target.Pos, Units = c.CarcassFoodUnits });
    }
}
