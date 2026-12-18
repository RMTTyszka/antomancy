using Godot;

namespace Antomancy.Sim;

/// Troca de clima em ciclos aleatórios (jogador não dispara).
public class WeatherCycle
{
    float _left;
    public void Step(World w, float dt)
    {
        _left -= dt;
        if (_left > 0) return;
        var r = w.Cfg.WeatherDurationRange;
        _left = w.Rng.RandfRange(r.X, r.Y);
        w.Weather = (Weather)w.Rng.RandiRange(0, 3);
    }
}
