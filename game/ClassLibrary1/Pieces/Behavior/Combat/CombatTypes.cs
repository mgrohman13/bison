using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.Serialization;

namespace ClassLibrary1.Pieces.Behavior.Combat
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class CombatTypes
    {
        public enum AttackType
        {
            Explosive,
            Energy,
            Kinetic,
        }
        public enum DefenseType
        {
            Hits,
            Armor,
            Shield,
        }

        private readonly Dictionary<AttackType, AttTypeConsts> _attConsts = [];
        private readonly Dictionary<DefenseType, TypeConsts> _defConsts = [];
        public CombatTypes()
        {
            foreach (AttackType type in Enum.GetValues(typeof(AttackType)))
                _attConsts.Add(type, new(type));
            foreach (DefenseType type in Enum.GetValues(typeof(DefenseType)))
                _defConsts.Add(type, new(type));
        }

        internal static int GetStartCur(AttackType type, int attack) =>
            type == AttackType.Energy ? 0 : attack;
        internal static int GetStartCur(DefenseType type, int defense) =>
            type == DefenseType.Shield ? 0 : defense;

        internal double GetDamageMult(AttackType type) => _attConsts[type].DamageMult;
        internal int GetReload(AttackType attackType, int attack)
        {
            double avg = ReloadAvg(attackType, attack);
            int lowerCap = 1;
            int upperCap = Math.Max(attack - 1, lowerCap);
            return Math.Min(Math.Max(lowerCap, Game.Rand.GaussianInt(avg, .13)), upperCap);
        }
        internal double ReloadAvg(AttackType attackType, int attack)
        {
            double avg = ReloadAvg(attack) - 1;
            avg *= _attConsts[attackType].ReloadMult;
            return avg + 1;
        }
        internal static double ReloadAvg(int attack) => Math.Sqrt(attack);

        internal static int GetPieceDefenceChance(IKillable killable)//double attackValue)
        {
            return killable.AllDefenses.Sum(GetDefenceChance);
        }
        internal static int GetDefenceChance(Defense defense)
        {
            if (defense.DefenseCur == 0)
                return 0;

            double offset = defense.Type == DefenseType.Hits ? .5 : 0;
            double cur = Consts.StatValue(defense.DefenseCur - offset);
            //chance += 13 * Tile.Height(defense.Piece.Tile) / Terrain.Island.HEIGHT;
            double pct = cur / Consts.StatValue(defense.DefenseMax - offset);
            double mult = 1 + pct;

            double chance = cur;
            switch (defense.Type)
            {
                case DefenseType.Hits:
                    chance = Math.Pow(chance, 1 - 1 / 15.0);
                    chance /= 3.0;
                    chance *= LowMult(cur);
                    break;
                case DefenseType.Shield:
                    chance *= mult * mult;
                    if (pct >= 1)
                        chance *= 2;
                    break;
                case DefenseType.Armor:
                    chance *= mult;
                    if (pct >= 1)
                        chance *= Math.Sqrt(2);
                    break;
            }

            double piece = defense.Piece.GetBehavior<IKillable>().CurDefenseValue;
            chance *= LowMult(piece);
            static double LowMult(double value)
            {
                const double cutoff = 50; //9.5124921972503928638486060741613
                double m = 1;
                if (value < cutoff)
                    m = (1 + value / cutoff) / 2.0;
                return m * m;
            }

            return Game.Rand.Round(1 + 10 * chance);
        }

        internal static IReadOnlyList<IAttacker.Values> OrderAtt(IEnumerable<IAttacker.Values> attacks) =>
            OrderAtt(attacks, a => a.Attack, a => a.Range, a => a.Type);
        internal static IReadOnlyList<Attack> OrderAtt(IEnumerable<Attack> attacks) =>
            OrderAtt(attacks, a => a.AttackMax, a => a.RangeBase, a => a.Type);
        private static ReadOnlyCollection<T> OrderAtt<T>(IEnumerable<T> attacks, Func<T, int> AttMax, Func<T, double> Range, Func<T, AttackType> Type) =>
            Game.Rand.Iterate(attacks).OrderByDescending(AttMax).ThenByDescending(Range).ThenBy(Type).ToList().AsReadOnly();
        internal static IReadOnlyList<IKillable.Values> OrderDef(IEnumerable<IKillable.Values> killable) =>
            OrderDef(killable, d => d.Type);
        internal static IReadOnlyList<Defense> OrderDef(IEnumerable<Defense> killable) =>
            OrderDef(killable, d => d.Type);
        private static ReadOnlyCollection<T> OrderDef<T>(IEnumerable<T> killable, Func<T, DefenseType> Type) =>
            Game.Rand.Iterate(killable).OrderBy(Type).ToList().AsReadOnly();

        internal static bool DoSplash(AttackType type) => type == AttackType.Explosive;
        internal static bool SplashAgainst(Defense defense)
        {
            if (defense.Type == DefenseType.Hits && Game.Rand.Bool())
                return !defense.Piece.GetBehavior<IKillable>().Protection.Any(d => d.Type == DefenseType.Armor && !d.Dead);
            return true;
        }

        internal static double GetReload(Attack attack, bool attacked, double repairAmt)
        {
            double reload = attack.Type switch
            {
                AttackType.Kinetic or AttackType.Explosive => attacked ? 0 : attack.ReloadBase + repairAmt,
                AttackType.Energy => attack.ReloadBase + (attacked ? 0 : 1),
                _ => throw new Exception(),
            };
            return Consts.GetDamagedValue(attack.Piece, reload, 0);
        }
        internal static double GetRegen(DefenseType defenseType, double repairAmt) => defenseType switch
        {
            DefenseType.Hits => 0,
            DefenseType.Shield => 1, //make variable, reduce with dmg pct
            DefenseType.Armor => repairAmt,
            _ => throw new Exception(),
        };
        internal static double GetRegenCostMult(Consts consts, DefenseType defenseType, bool isAttacker, out bool mass)
        {
            double result;
            switch (defenseType)
            {
                case DefenseType.Shield:
                    mass = false;
                    result = consts.EnergyPerShield;
                    break;
                case DefenseType.Armor:
                    mass = true;
                    result = consts.MassPerArmor;
                    break;
                default: throw new Exception();
            }
            if (!isAttacker)
                result /= consts.RegenCostPassiveDiv;
            return result;
        }
        internal static bool Repair(DefenseType defenseType) => defenseType == DefenseType.Hits;

        internal double Cost(AttackType attackType) => _attConsts[attackType].Cost;
        internal double Cost(DefenseType defenseType) => _defConsts[defenseType].Cost;

        internal double EnergyCostRatio(AttackType attackType) => _attConsts[attackType].EnergyCostRatio;
        internal double EnergyCostRatio(DefenseType defenseType) => _defConsts[defenseType].EnergyCostRatio;

        [Serializable]
        [DataContract(IsReference = true)]
        private class AttTypeConsts(CombatTypes.AttackType type) : TypeConsts(Cost(type), EnergyCostRatio(type))
        {
            public readonly double DamageMult = Rand(GetDamageMult(type)), ReloadMult = Rand(GetReloadMult(type));

            private static double GetDamageMult(AttackType type) => type switch
            {
                AttackType.Kinetic => .91,
                AttackType.Energy => 1,
                AttackType.Explosive => 1.3,
                _ => throw new Exception()
            };
            private static double GetReloadMult(AttackType type) => type switch
            {
                AttackType.Kinetic => 1.5,
                AttackType.Energy => .78,
                AttackType.Explosive => .65,
                _ => throw new Exception(),
            };
            private static new double Cost(AttackType type) => type switch
            {
                AttackType.Kinetic => .75,
                AttackType.Energy => 1.13,
                AttackType.Explosive => 1,
                _ => throw new Exception(),
            };
            private static new double EnergyCostRatio(AttackType type) => type switch
            {
                AttackType.Kinetic => .21,
                AttackType.Energy => .65,
                AttackType.Explosive => .39,
                _ => throw new Exception(),
            };
        }
        [Serializable]
        [DataContract(IsReference = true)]
        private class TypeConsts(double cost, double energyCostRatio)
        {
            public readonly double Cost = Rand(cost), EnergyCostRatio = Rand(energyCostRatio);
            public TypeConsts(DefenseType type)
                : this(GetCost(type), GetEnergyCostRatio(type))
            { }

            private static double GetCost(DefenseType type) => type switch
            {
                DefenseType.Hits => .65,
                DefenseType.Shield => 1.3,
                DefenseType.Armor => 1,
                _ => throw new Exception(),
            };
            private static double GetEnergyCostRatio(DefenseType type) => type switch
            {
                DefenseType.Hits => .26,
                DefenseType.Shield => .78,
                DefenseType.Armor => .13,
                _ => throw new Exception(),
            };

            protected static double Rand(double value) => Game.Rand.GaussianCapped(value, .13, .01);
        }
    }
}
