using System;
using Antomancy.Config;
using Godot;

namespace Antomancy.Sim;

public class Ant
{
    public Caste Caste;
    public Stage Stage = Stage.Adult;
    public Vector2I Pos;
    public float Health;
    public float Threat;          // quão ameaçada se sente
    public bool Diseased;
    public bool Alive => Health > 0;
    public AntAction Current;
    public readonly float[] Will = new float[Actions.Count];

    public Ant(Caste caste, Vector2I pos, float health)
    { Caste = caste; Pos = pos; Health = health; }

    /// Vontade(ação) = base da casta + Σ desconforto do ambiente * peso + Σ feromônio local * peso.
    /// A formiga executa sempre a ação de maior vontade (empate: menor índice).
    public void Think(World w, EntityComfort ideal)
    {
        var c = w.Cfg;
        int cell = w.At(Pos.X, Pos.Y);
        for (int a = 0; a < Actions.Count; a++)
        {
            float v = c.CasteActionBase[(int)Caste * Actions.Count + a];
            for (int i = 0; i < 3; i++)
            {
                float d = DiscomfortOf(ideal, (Index)i, w.Idx[i][cell]);
                v += d * c.EnvDiscomfortWeight[i * Actions.Count + a];
            }
            for (int p = 0; p < PheromoneKind.Count; p++)
                v += w.Pher[p][cell] * c.PheromoneWeight[p * Actions.Count + a];
            Will[a] = v;
        }
        int best = 0;
        for (int a = 1; a < Actions.Count; a++) if (Will[a] > Will[best]) best = a;
        Current = (AntAction)best;
    }

    static float DiscomfortOf(EntityComfort e, Index i, float value) => i switch
    {
        Index.Humidity => e.Humidity.Discomfort(value),
        Index.Heat => e.Heat.Discomfort(value),
        _ => e.Dirt.Discomfort(value),
    };

    /// Deposita feromônio de conforto/desconforto por índice e de perigo (conforme ameaça).
    public void EmitPheromones(World w, EntityComfort ideal)
    {
        var c = w.Cfg;
        int cell = w.At(Pos.X, Pos.Y);
        for (int i = 0; i < 3; i++)
        {
            float d = DiscomfortOf(ideal, (Index)i, w.Idx[i][cell]);
            int kind = d > 0 ? PheromoneKind.Discomfort((Index)i) : PheromoneKind.Comfort((Index)i);
            w.Deposit(kind, Pos.X, Pos.Y, c.PheromoneDeposit * (d > 0 ? d : 1f));
        }
        if (Threat > 0) w.Deposit(PheromoneKind.Danger, Pos.X, Pos.Y, c.PheromoneDeposit * Threat);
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
}
