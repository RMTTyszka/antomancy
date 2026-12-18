using Godot;

namespace Antomancy.Config;

/// Faixas ideais de uma entidade (ovo, larva, pupa, rainha, adulta).
/// Editável no Inspector do Godot (abra o .tres em config/).
[Tool]
[GlobalClass]
public partial class EntityComfort : Resource
{
    [Export] public IdealRange Humidity = new();
    [Export] public IdealRange Heat = new();
    [Export] public IdealRange Dirt = new();
}
