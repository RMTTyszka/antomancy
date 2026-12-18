using Godot;

namespace Antomancy.Sim;

public class Queen
{
    public Vector2I Pos;
    public float Health = 1f;
    public float Energy;
    float _timer;
    public bool Alive => Health > 0;

    /// Bota ovo se conforto bom e energia suficiente. Chance de soldado cresce com a ameaça total da colônia.
    public Ant TryLay(World w, float dt, float colonyThreat, float comfortMeasure)
    {
        var c = w.Cfg;
        Energy = Mathf.Min(c.QueenMaxEnergy, Energy + c.QueenEnergyRegen * dt);
        _timer += dt;
        if (_timer < c.EggLayInterval) return null;
        if (Energy < c.QueenEnergyPerEgg || comfortMeasure < c.QueenMinComfortToLay) return null;
        _timer = 0;
        Energy -= c.QueenEnergyPerEgg;
        var caste = w.Rng.Randf() < colonyThreat * c.SoldierChancePerThreat ? Caste.Soldier : Caste.Worker;
        return new Ant(caste, Pos, c.AntMaxHealth) { Stage = Stage.Egg };
    }
}
