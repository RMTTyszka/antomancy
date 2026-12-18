using System;
using Antomancy.Config;
using Godot;

namespace Antomancy.Sim;

/// Grade de células: terreno, índices (umidade, calor, sujeira) e feromônios.
public class World
{
    public readonly SimConfig Cfg;
    public readonly int W, H;
    public readonly Terrain[] Terr;
    public readonly float[][] Idx = new float[3][];
    public readonly float[][] Pher;
    public readonly float[] SpiderDensity;
    public readonly float[] FoodScent;
    public Weather Weather = Weather.Clear;
    public readonly RandomNumberGenerator Rng = new();

    float[] _tmp;

    public World(SimConfig cfg)
    {
        Cfg = cfg; W = cfg.Width; H = cfg.Height;
        Rng.Seed = (ulong)cfg.Seed;
        Terr = new Terrain[W * H];
        for (int i = 0; i < 3; i++) Idx[i] = new float[W * H];
        Pher = new float[PheromoneKind.Count][];
        for (int i = 0; i < Pher.Length; i++) Pher[i] = new float[W * H];
        SpiderDensity = new float[W * H];
        FoodScent = new float[W * H];
        Generate();
    }

    public int At(int x, int y) => y * W + x;
    public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
    public bool IsSurface(int y) => y < Cfg.SurfaceRows;

    void Generate()
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var t = Terrain.Soil;
                if (IsSurface(y))
                {
                    float r = Rng.Randf();
                    if (r < Cfg.RockDensity) t = Terrain.Rock;
                    else if (r < Cfg.RockDensity + Cfg.PlantDensity) t = Terrain.Plant;
                }
                Terr[At(x, y)] = t;
            }
    }

    public bool Walkable(int x, int y)
    {
        if (!In(x, y)) return false;
        var t = Terr[At(x, y)];
        if (t == Terrain.Tunnel || t == Terrain.NestRoom) return true;
        return IsSurface(y) && t != Terrain.Rock;
    }

    /// Passo de simulação dos índices e feromônios.
    public void Step(float dt)
    {
        var next = _tmp ??= new float[W * H];
        // Umidade: difunde para vizinhos; pedra bloqueia propagação.
        Diffuse(Idx[(int)Index.Humidity], next, Cfg.HumidityDiffusion * dt, blockRock: true);
        Diffuse(Idx[(int)Index.Heat], next, Cfg.HeatDiffusion * dt, blockRock: false);
        ApplyWeather(dt);
        for (int i = 0; i < Terr.Length; i++)
        {
            ref float h = ref Idx[(int)Index.Humidity][i];
            ref float t = ref Idx[(int)Index.Heat][i];
            h = Mathf.Max(0, h - Cfg.HumidityEvaporation * dt);
            t = Mathf.Max(0, t - Cfg.HeatLoss * dt);
            Idx[(int)Index.Dirt][i] += Cfg.DirtGrowth * dt;
            if (Terr[i] == Terrain.Plant)
            {
                h += Cfg.PlantHumidityHold * dt;
                t = Mathf.Max(0, t - Cfg.PlantHeatReduction * dt);
            }
            else if (Terr[i] == Terrain.Rock)
            {
                h += Cfg.RockHumidityHold * dt;
                t += Cfg.RockHeatHold * dt;
            }
        }
        Diffuse(FoodScent, next, Cfg.FoodScentDiffusion * dt, blockRock: false);
        if (Cfg.FoodScentDecay > 0)
        {
            float f = Mathf.Exp(-Cfg.FoodScentDecay * dt);
            for (int i = 0; i < FoodScent.Length; i++) FoodScent[i] *= f;
        }
        if (Cfg.PheromoneDecayTime > 0)
        {
            float k = Mathf.Exp(-dt / Cfg.PheromoneDecayTime);
            foreach (var layer in Pher) for (int i = 0; i < layer.Length; i++) layer[i] *= k;
        }
    }

    static readonly int[] Dx = { 1, -1, 0, 0 };
    static readonly int[] Dy = { 0, 0, 1, -1 };

    void Diffuse(float[] src, float[] tmp, float rate, bool blockRock)
    {
        if (rate <= 0) return;
        Array.Copy(src, tmp, src.Length);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = At(x, y);
                if (blockRock && Terr[i] == Terrain.Rock) continue;
                float sum = 0; int n = 0;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + Dx[k], ny = y + Dy[k];
                    if (!In(nx, ny)) continue;
                    int j = At(nx, ny);
                    if (blockRock && Terr[j] == Terrain.Rock) continue;
                    sum += tmp[j]; n++;
                }
                if (n > 0) src[i] = tmp[i] + (sum / n - tmp[i]) * Mathf.Min(1f, rate);
            }
    }

    void ApplyWeather(float dt)
    {
        float dh = 0, dt2 = 0;
        switch (Weather)
        {
            case Weather.Rain: dh = Cfg.RainHumidity; dt2 = Cfg.RainHeat; break;
            case Weather.Sun: dh = Cfg.SunHumidity; dt2 = Cfg.SunHeat; break;
            case Weather.Wind: dh = Cfg.WindHumidity; dt2 = Cfg.WindHeat; break;
        }
        if (dh == 0 && dt2 == 0) return;
        // Clima age na superfície; a umidade chega ao ninho por difusão.
        for (int y = 0; y < Cfg.SurfaceRows && y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = At(x, y);
                Idx[(int)Index.Humidity][i] = Mathf.Max(0, Idx[(int)Index.Humidity][i] + dh * dt);
                Idx[(int)Index.Heat][i] = Mathf.Max(0, Idx[(int)Index.Heat][i] + dt2 * dt);
            }
    }

    public void Deposit(int kind, int x, int y, float amount)
    {
        if (In(x, y)) Pher[kind][At(x, y)] = Mathf.Min(1f, Pher[kind][At(x, y)] + amount);
    }
}
