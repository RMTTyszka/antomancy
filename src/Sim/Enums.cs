using Godot;
namespace Antomancy.Sim;

public enum Terrain { Soil, Rock, Plant, NestRoom, Tunnel, Air }
public enum Caste { Worker = 0, Soldier = 1 }
public enum Stage { Egg, Larva, Pupa, Adult }

/// Ordem usada nos arrays de pesos de SimConfig.
public enum AntAction
{
    Forage = 0, CarryFood, FeedQueenAndLarvae, Dig, Clean, MoveBrood, Fight, Investigate
}

public enum Index { Humidity = 0, Heat = 1, Dirt = 2 }
public enum Weather { Clear, Rain, Sun, Wind }

public static class PheromoneKind
{
    public const int Danger = 0, Food = 1;
    /// 2 + 2*i = conforto do índice i, 3 + 2*i = desconforto do índice i
    public static int Comfort(Index i) => 2 + 2 * (int)i;
    public static int Discomfort(Index i) => 3 + 2 * (int)i;
    public const int Count = 9;
    public const int QueenHunger = 8;
}

public static class Actions { public const int Count = 8; }

public enum Carry { None, Food, Waste, Corpse }

public class Corpse
{
    public Vector2I Pos;
    public bool Carried;
    public bool Buried;      // já está no cemitério (superfície)
    public float Age;        // segundos desde que foi enterrado
}

public class FoodItem
{
    public Vector2I Pos;
    public int Units;
}
