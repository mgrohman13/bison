using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Players;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using static ClassLibrary1.Pieces.Behavior.Combat.CombatTypes;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces
{
    [Serializable]
    [DataContract(IsReference = true)]
    public abstract class Piece : IBehavior
    {
        public readonly Game Game;
        public readonly Side _side;
        public readonly int PieceNum;

        Piece IBehavior.Piece => this;
        protected IReadOnlyList<IBehavior> behavior = [];

        private Tile _tile;

        public Side Side => _side;
        public Tile Tile => _tile;

        public bool IsPlayer => Side?.IsPlayer ?? false;
        public bool IsEnemy => Side?.IsEnemy ?? false;

        protected virtual bool DropsTreasure => false;

        internal Piece(Side side, Tile tile)
        {
            this.Game = tile.Map.Game;
            this._side = side;
            this._tile = tile;
            this.PieceNum = Game.GetPieceNum(this.GetType());
        }
        public IEnumerable<T> GetBehaviors<T>() where T : class, IBehavior
        {
            IEnumerable<T> all = behavior.OfType<T>();
            if (all.Count() > 1 && !all.All(b => b.AllowMultiple))
                throw new Exception();
            return all;
        }
        public T GetBehavior<T>() where T : class, IBehavior
        {
            IEnumerable<T> all = GetBehaviors<T>();
            if (all.All(b => b.AllowMultiple))
                return all.FirstOrDefault();
            return all.SingleOrDefault();
        }
        public bool HasBehavior<T>(out T behavior) where T : class, IBehavior
        {
            return (behavior = GetBehavior<T>()) != null;
        }
        public bool HasBehavior<T>() where T : class, IBehavior
        {
            return GetBehaviors<T>().Any();
        }
        protected void SetBehavior(params IBehavior[] behavior)
        {
            if (this.behavior.Any(b => behavior.Any(b2 => b.GetType() == b2.GetType())))
                throw new Exception();
            this.behavior = this.behavior.Concat(behavior).ToList().AsReadOnly();

            //if (HasBehavior(out IKillable killable) && killable.Hits == null)
            //    throw new Exception();
            //if (HasBehavior(out IAttacker attacker) && !attacker.Attacks.Any())
            //    throw new Exception();
        }

        protected static void Combine(MechBlueprint result, IKillable k1, IKillable k2, IAttacker a1, IAttacker a2, IMovable m1, IMovable m2)
        {
            List<int> curDef = new(result.Killable.Count);
            var allDefs = k1.Protection.Concat(k2.Protection);
            for (int a = 0; a < result.Killable.Count; a++)
            {
                var k = result.Killable[a];
                DefenseType type = k.Type;
                double avg;
                if (type == DefenseType.Hits)
                    avg = Consts.StatValue(k.Defense) * ((Consts.StatValue(k1.Hits.DefenseCur) + Consts.StatValue(k2.Hits.DefenseCur))
                        / (Consts.StatValue(k1.Hits.DefenseMax) + Consts.StatValue(k2.Hits.DefenseMax)));
                else
                    avg = allDefs.Where(a => a.Type == type).Sum(a => (double?)Consts.StatValue(a.DefenseCur)) ?? 0;
                curDef.Add(Game.Rand.Round(Consts.StatValueInverse(avg)));
            }

            List<int> curAtt = new(result.Attacker.Count);
            var allAtts = a1.Attacks.Concat(a2.Attacks);
            for (int b = 0; b < result.Attacker.Count; b++)
            {
                var a = result.Attacker[b];
                AttackType type = a.Type;
                bool ranged = a.Range > Attack.MELEE_RANGE;
                double avg = allAtts.Where(a => a.Type == type && ranged == a.Range > Attack.MELEE_RANGE)
                    .Sum(a => (double?)Consts.StatValue(a.AttackCur)) ?? 0;
                curAtt.Add(Game.Rand.Round(Consts.StatValueInverse(avg)));
            }

            k1.Upgrade(result.Killable, result.Resilience, true, curDef);
            a1.Upgrade(result.Attacker, true, curAtt);
            m1.Upgrade(result.Movable, true, m1.MoveCur + m2.MoveCur);
        }

        internal void Die() => ((IBehavior)this).Die();
        double IBehavior.Die()
        {
            this.Die(out Tile tile, out double treasure);

            if (Side == null)
            {
                CollectTreasure();
            }
            else if (Side is Player && this.DropsTreasure)
            {
                if (this is IKillable.IRepairable repairable)
                {
                    //TODO: consts, rework??
                    double repairMult = Consts.GetRepairMult(this);
                    double value = repairable.RepairCost / repairMult;
                    value *= (1 - repairMult) / 7.8;
                    treasure += Game.Rand.Weighted(value, 1 / 5.2);
                }

                CollectTreasure();
            }
            else
            {
                Game.Enemy.BalanceEnergy(-treasure);
            }

            void CollectTreasure()//bool canCollect)
            {
                int offset = Game.Rand.OEInt(13);
                double min = Game.Rand.Range(1, 13 + offset);
                bool Test(double value) => value > Game.Rand.GaussianCapped(39 + offset, .52, min);

                var adj = tile.GetAdjacentTiles().Where(t => t.Piece == null);
                double treasureFull = treasure / (1 - Game.Consts.EnemyTreasureMatch);
                if (adj.Any() && Test(treasureFull))
                {
                    Tile place = Game.Rand.SelectValue(adj, t =>
                    {
                        double chance = Math.E - t.GetDistance(tile);
                        if (t == tile)
                            chance *= Math.Sqrt(2);
                        return Game.Rand.Round(chance * chance);
                    });
                    Treasure.NewTreasure(place, treasureFull);
                }
                else
                {
                    Game.Enemy.BalanceEnergy(-treasure);
                }
            }

            return 0;
        }

        internal virtual void Die(out Tile tile, out double treasure)
        {
            tile = this.Tile;
            treasure = 0;
            foreach (IBehavior behavior in Game.Rand.Iterate(behavior))
                treasure += behavior.Die();
            Game.RemovePiece(this);
        }

        internal void SetTile(Tile tile)
        {
            if (this.Tile != null)
                Game.Map.RemovePiece(this);
            this._tile = tile;
            if (tile != null)
                Game.Map.AddPiece(this, out _);
        }

        void IBehavior.GetUpkeep(ref double energyUpk, ref double massUpk)
        {
            GetUpkeep(ref energyUpk, ref massUpk);
        }
        internal virtual void GetUpkeep(ref double energyUpk, ref double massUpk)
        {
            foreach (IBehavior behavior in Game.Rand.Iterate(behavior))
                behavior.GetUpkeep(ref energyUpk, ref massUpk);
        }

        void IBehavior.StartTurn()
        {
            StartTurn();
        }
        internal virtual void StartTurn()
        {
            //base.StartTurn();
            foreach (IBehavior behavior in Game.Rand.Iterate(behavior))
                behavior.StartTurn();
        }

        void IBehavior.EndTurn(ref double energyUpk, ref double massUpk)
        {
            EndTurn(ref energyUpk, ref massUpk);
        }
        internal virtual void EndTurn(ref double energyUpk, ref double massUpk)
        {
            //bool moved = HasBehavior(out IMovable movable) && movable.Moved;
            //bool attacked = HasBehavior(out IAttacker attacker) && attacker.Attacked;
            foreach (IBehavior behavior in Game.Rand.Iterate(behavior))
                behavior.EndTurn(ref energyUpk, ref massUpk);
        }

        //internal double Strength() => Side.Research.GetTotalLevel();
        internal double Strength(int research, bool includeImmobile = true)
        {
            IAttacker attacker = GetBehavior<IAttacker>();
            IKillable killable = GetBehavior<IKillable>();
            IMovable movable = GetBehavior<IMovable>();
            if (attacker != null && killable != null && (includeImmobile || movable != null))
            {
                double researchMult = Research.GetResearchMult(Game.Consts, research);
                MechBlueprint.CalcCost(Game, researchMult, 0, killable.AllDefenses.Select(d => new IKillable.Values(d)),
                    killable.Resilience, attacker.Attacks.Select(a => new IAttacker.Values(Game.CombatTypes, a)),
                    new IMovable.Values(movable), out double energy, out double mass);
                return (energy + mass * Game.Consts.EnergyMassRatio) * Consts.GetDamagedValue(killable.Piece, 1, 0);
            }
            return 0;
        }
    }
}
