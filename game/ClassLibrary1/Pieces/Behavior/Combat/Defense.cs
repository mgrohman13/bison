using System;
using System.Data;
using System.Linq;
using System.Runtime.Serialization;
using DefenseType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.DefenseType;
using Tile = ClassLibrary1.Map.Map.Tile;
using Values = ClassLibrary1.Pieces.Behavior.Combat.IKillable.Values;

namespace ClassLibrary1.Pieces.Behavior.Combat
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Defense
    {
        public readonly Piece Piece;
        private Values _values;

        private int _defenseCur;

        private int Cur
        {
            get => DefenseCur;
            set
            {
                if (value > DefenseMax || value < 0)
                    throw new Exception();
                _defenseCur = value;
            }
        }

        public DefenseType Type => _values.Type;
        public int DefenseCur => _defenseCur;
        public int DefenseMax => _values.Defense;

        public bool Dead => DefenseCur < 1;
        //|| (Type != DefenseType.Hits && Piece.GetBehavior<IKillable>().Dead == true);

        internal Defense(Piece piece, Values values, int? cur = null)
        {
            Piece = piece;
            _values = values;

            this.Cur = cur ?? CombatTypes.GetStartCur(values.Type, values.Defense);
        }
        public T GetBehavior<T>() where T : class, IBehavior
        {
            return Piece.GetBehavior<T>();
        }

        internal void SetHits(int cur, int max)
        {
            if (cur <= DefenseMax)
                this.Cur = cur;
            if (max != DefenseMax)
                _values = new(Type, max);
            this.Cur = cur;
        }
        internal void Upgrade(Values values, int? cur = null)
        {
            double defPct = Consts.StatValue(DefenseCur) / Consts.StatValue(DefenseMax);
            _values = values;

            double costE = 0, costM = 0;
            if (cur.HasValue)
            {
                this.Cur = cur.Value;
            }
            else if (Type == DefenseType.Hits)
            {
                this.Cur = Game.Rand.Round(Consts.StatValueInverse(Consts.StatValue(DefenseMax) * defPct));
                if (DefenseCur < 1)
                {
                    this.Cur = 1;

                    if (Piece is IKillable.IRepairable repairable)
                        costM = repairable.RepairCost * Consts.StatValue(DefenseCur) / Consts.StatValue(DefenseMax);
                    else
                        costM = 2;
                }
            }

            if (DefenseCur > DefenseMax)
            {
                this.Cur = DefenseMax;

                if (Type != DefenseType.Hits)
                {
                    double cost = Consts.StatValueCost(DefenseCur, DefenseMax, GetRegenCost(out bool mass));
                    if (mass)
                        costM = cost;
                    else
                        costE = cost;
                }
            }

            if (!cur.HasValue)
                Game.AddOrBalancePlayer(Piece.Side, -costE, -costM);
        }

        internal void DoDamage(Attack attack)
        {
            if (CombatTypes.DoSplash(attack.Type))
                foreach (Defense defense in Game.Rand.Iterate(Piece.Tile.GetAdjacentTiles()
                        .Select(t => t?.Piece)
                        .Where(p => p?.Side != attack.Piece.Side)
                        .Select(p => p?.GetBehavior<IKillable>())
                        .Where(k => k != null && !k.Dead)
                        .SelectMany(k => k.AllDefenses)))
                    if (defense != this && CombatTypes.SplashAgainst(defense) && DoCollateralDamage(defense.Piece, defense.DefenseCur))
                        defense.DamageOne(attack);

            if (!Dead) //splash damage can kill a piece before the armor/shield itself is hit
                DamageOne(attack);
            else
                ;
        }
        private void DamageOne(Attack a)
        {
            Tile tile = Piece.Tile;

            if (Type == DefenseType.Hits)
            {
                if (Piece.HasBehavior(out IAttacker attacker))
                    foreach (Attack attack in Game.Rand.Iterate(attacker.Attacks))
                        if (DoCollateralDamage(null, attack.AttackCur))//null to do reduced damage
                            attack.Damage();
                if (Piece.HasBehavior(out IMovable movable))
                    if (DoCollateralDamage(null, DefenseCur))
                        movable.Damage(DefenseCur / Consts.StatValue(DefenseMax));
            }

            if (!Dead)
                this.Cur--;
            else
                ; //remove

            if (Type == DefenseType.Hits && Dead)
                Piece.Die();

            Piece.GetBehavior<IKillable>().RaiseDamagedEvent(a, this, tile);
        }
        private bool DoCollateralDamage(Piece piece, double otherVal)
        {
            double dmgChance = 0;
            if (otherVal > 0)
                if (otherVal > DefenseCur)
                    dmgChance = DefenseCur / otherVal;
                else
                    dmgChance = (otherVal - .5) / (DefenseCur + .5);

            double baseChance = .75;
            if (piece != Piece)
                baseChance = .50;

            return Game.Rand.Bool(baseChance * dmgChance);
        }

        internal void Repair(bool doEndTurn, out double hitsInc, out double massCost)
        {
            hitsInc = 0;
            massCost = 0;
            if (Piece is IKillable.IRepairable repairable && DefenseCur < DefenseMax && CombatTypes.Repair(Type))
            {
                hitsInc = GetRepair(doEndTurn, DefenseMax - DefenseCur);
                if (hitsInc > 0)
                {
                    if (doEndTurn)
                        hitsInc = Game.Rand.Round(hitsInc);
                    hitsInc = Math.Min(hitsInc, DefenseMax - DefenseCur);

                    double valCur = Consts.StatValue(DefenseCur);
                    double valAfter = Consts.StatValue(DefenseCur + hitsInc);
                    double valMax = Consts.StatValue(DefenseMax);
                    massCost = repairable.RepairCost * (valAfter - valCur) / valMax;

                    if (doEndTurn)
                    {
                        this.Cur += (int)hitsInc;
                        if ((int)hitsInc != hitsInc || DefenseCur > DefenseMax)
                            throw new Exception();
                    }
                }
            }
        }
        internal double GetRepair(bool doEndTurn = false, int max = 0)
        {
            double repairInc = 0;
            if (Piece is IKillable.IRepairable repairable && repairable.CanRepair())
            {
                //check blocks
                var repairers = Piece.Side.PiecesOfType<IRepair>()
                    .Where(r => Piece != r.Piece && Piece.Side == r.Piece.Side && Piece.Tile.GetDistance(r.Piece.Tile) <= r.Range);
                double[] repairs = [.. repairers
                    .Select(r => (r?.Rate))
                    .Concat(repairable.AutoRepair ? new double?[] { Piece.Game.Consts.AutoRepair } : [])
                    .Where(v => v.HasValue)
                    .Select(v => v.Value)
                    .OrderByDescending(v => v)];
                //each additional repairer contributes a reduced amount 
                for (int a = 0; a < repairs.Length; a++)
                    repairInc += repairs[a] / (a + 1.0);

                if (doEndTurn)
                {
                    double pct = Math.Min(1, max / repairInc);
                    foreach (var r in repairers)
                        //not the best way to accomplish it, but the *.91 multiplier makes repairing multiple targets matter slightly
                        if (Game.Rand.Bool(pct * .91))
                            r.Repaired = true;
                }
            }
            return repairInc;
        }

        public void GetUpkeep(ref double energyUpk, ref double massUpk)
        {
            EndTurn(false, ref energyUpk, ref massUpk);
        }
        internal void StartTurn()
        {
            ToString();
            //base.StartTurn(); 
        }
        internal void EndTurn(ref double energyUpk, ref double massUpk)
        {
            EndTurn(true, ref energyUpk, ref massUpk);
        }
        private void EndTurn(bool doEndTurn, ref double energyUpk, ref double massUpk)
        {
            double newValue = IncDefense(doEndTurn, ref energyUpk, ref massUpk);
            if (doEndTurn)
            {
                if (newValue != (int)newValue)
                    throw new Exception();
                this.Cur = (int)newValue;
            }

            if (CombatTypes.Repair(Type))
            {
                Repair(doEndTurn, out _, out double massCost);
                massUpk += massCost;
            }
        }
        public double GetRegen()
        {
            double energyUpk = 0, massUpk = 0;
            return IncDefense(false, ref energyUpk, ref massUpk) - DefenseCur;
        }
        private double IncDefense(bool doEndTurn, ref double energyUpk, ref double massUpk)
        {
            return Piece.Game.Consts.IncDefense(doEndTurn, Type, Piece.HasBehavior<IAttacker>(), DefenseCur, DefenseMax, GetRepair(), ref energyUpk, ref massUpk);
        }

        internal double Die()
        {
            bool mass = false;
            double treasure = 0;
            if (Type != DefenseType.Hits)
                treasure = GetRegenCost(out mass);
            if (mass)
                treasure *= Piece.Game.Consts.EnergyMassRatio;

            treasure = Consts.StatValueCost(0, DefenseCur, treasure);
            this.Cur = 0;
            return treasure;
        }
        private double GetRegenCost(out bool mass)
        {
            return CombatTypes.GetRegenCostMult(Piece.Game.Consts, Type, Piece.HasBehavior<IAttacker>(), out mass);
        }
    }
}
