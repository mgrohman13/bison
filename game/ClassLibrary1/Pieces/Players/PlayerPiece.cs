using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Runtime.Serialization;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces.Players
{
    [Serializable]
    [DataContract(IsReference = true)]
    public abstract class PlayerPiece : Piece, IIncome
    {
        private double _vision;
        public double Vision
        {
            get => VisionBase >= 1 ? Consts.GetDamagedValue(this, VisionBase, 1) : 0;
            protected set
            {
                this._vision = value;
                Game.Map.UpdateVision(this, out _);
            }
        }

        //protected override bool DropsTreasure => true;// HasBehavior<IMovable>();
        public double VisionBase => _vision;

        internal PlayerPiece(Tile tile, double vision)
            : base(tile.Map.Game.Player, tile)
        {
            this._vision = vision;
        }

        void IIncome.GetIncome(out double energyInc, out double massInc, out double researchInc)
        {
            energyInc = massInc = researchInc = 0;
            GetIncome(ref energyInc, ref massInc, ref researchInc);
        }
        public void GetIncome(ref double energyInc, ref double massInc, ref double researchInc)
        {
            GenerateResources(ref energyInc, ref massInc, ref researchInc);

            double energyUpk = 0, massUpk = 0;
            GetUpkeep(ref energyUpk, ref massUpk);
            energyInc -= energyUpk;
            massInc -= massUpk;
        }
        internal virtual void GenerateResources(ref double energyInc, ref double massInc, ref double researchInc)
        {
        }

        public double GetRepairInc()
        {
            double result = 0;
            if (HasBehavior(out IKillable killable))
                killable.GetHitsRepair(out result, out _);
            return result;
        }
        public bool IsRepairing() => HasBehavior(out IKillable killable) && killable.IsRepairing();

        public virtual void Disband()
        {
            if (Game.Player.CanDisband())
                Die(DisbandEnergy());
        }
        public double DisbandAvgValue() =>
            (DisbandEnergy() + DeathDrop()) / (1 - Game.Consts.EnemyTreasureMatch) * 2 / (1.0 + Game.Consts.EnergyMassRatio);
        private double DisbandEnergy()
        {
            DisbandValue(out double energy, out double mass);
            return energy / Game.Consts.EnergyRepairDiv + mass * Game.Consts.EnergyMassRatio;
        }
        internal virtual void DisbandValue(out double energy, out double mass)
        {
            double pct = Game.Consts.DisbandValue;
            if (HasBehavior(out IKillable killable))
            {
                double totCur = 0, totMax = 0;
                foreach (var d in killable.AllDefenses)
                {
                    double mult = d.Type switch
                    {
                        CombatTypes.DefenseType.Hits => 3,
                        CombatTypes.DefenseType.Shield => 1.5,
                        CombatTypes.DefenseType.Armor => 2.5,
                        _ => throw new Exception(),
                    };
                    totCur += Consts.StatValue(d.DefenseCur) * mult;
                    totMax += Consts.StatValue(d.DefenseMax) * mult;
                }
                if (HasBehavior(out IAttacker attacker))
                {
                    const double mult = 1;
                    foreach (var a in attacker.Attacks)
                    {
                        totCur += Consts.StatValue(a.AttackCur) * mult;
                        totMax += Consts.StatValue(a.AttackMax) * mult;
                    }
                }
                pct *= totCur / totMax;
            }

            Cost(out int e, out int m);
            energy = e * pct;
            mass = m * pct;
        }
        internal abstract void Cost(out int energy, out int mass);

        internal abstract void OnResearch(Research.Type type);
    }
}
