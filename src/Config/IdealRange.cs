using Godot;

namespace Antomancy.Config;

/// Faixa ideal de um índice. Fora dela gera desconforto.
[Tool]
[GlobalClass]
public partial class IdealRange : Resource
{
    [Export] public float Min = 0f;
    [Export] public float Max = 1f;

    /// 0 = dentro da faixa (confortável); cresce com a distância da faixa.
    public float Discomfort(float v) => v < Min ? Min - v : v > Max ? v - Max : 0f;
}
