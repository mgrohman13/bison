using ClassLibrary1.Pieces.Behavior.Combat;
using System.Collections.Generic;

namespace ClassLibrary1.Pieces.Players
{
    public interface IBlueprint
    {
        int ResearchLevel { get; }
        double Vision { get; }
        IReadOnlyList<IKillable.Values> Killable { get; }
        IReadOnlyList<IAttacker.Values> Attacker { get; }
    }
}
