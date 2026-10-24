using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Players;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.Serialization;
using static ClassLibrary1.Map.Map;
using AttackType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.AttackType;
using DefenseType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.DefenseType;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces.Enemies
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Hive : EnemyPiece, IDeserializationCallback
    {
        private readonly SpawnChance spawner;

        private readonly Killable killable;
        private readonly Attacker attacker;

        internal override double Cost => _cost;

        private readonly double _cost;
        private double _energy;

        public bool Dead => killable.Dead;

        private Hive(Tile tile, SpawnChance spawner, IEnumerable<IKillable.Values> killable, double resilience, IEnumerable<IAttacker.Values> attacks, double cost, double energy)
            : base(tile, AIState.Fight)
        {
            this.spawner = spawner;

            this._cost = cost + energy / 1.69;
            this._energy = energy;

            this.killable = new Killable(this, killable, resilience);
            this.attacker = new Attacker(this, attacks);
            SetBehavior(this.killable, this.attacker);

            OnDeserialization(this);
        }
        internal static Hive NewHive(Tile tile, int hiveIdx, SpawnChance spawner)
        {
            Game game = tile.Map.Game;
            Consts consts = game.Consts;

            IEnumerable<IKillable.Values> killable = GenKillable(hiveIdx);
            double resilience = MechBlueprint.GenResilience(.26, .169, 1 + hiveIdx);
            IEnumerable<IAttacker.Values> attacks = GenAttacker(game.CombatTypes, hiveIdx);
            double strInc = Math.Pow(1.5, hiveIdx);
            MechBlueprint.CalcCost(game, 3.9 + strInc / 2.1, 0, killable, resilience, attacks, null, out double energy, out double mass);
            double cost = energy + mass * consts.EnergyMassRatio;
            energy = Game.Rand.Gaussian(consts.EnemyEnergy * (26 + 1.69 * strInc) - cost, .13);
            Debug.WriteLine($"hiveCost #{hiveIdx + 1}: {cost} ({energy})");

            Hive obj = new(tile, spawner, killable, resilience, attacks, cost, energy);
            game.AddPiece(obj);

            Tile ResourceSpawn() => Game.Rand.SelectValue(tile.GetTilesInRange(obj.attacker).Where(t => t.Piece == null));
            if (Game.Rand.Bool())
                Artifact.NewArtifact(ResourceSpawn());
            else if (Game.Rand.Bool())
                Biomass.NewBiomass(ResourceSpawn());
            else if (Game.Rand.Bool())
                Metal.NewMetal(ResourceSpawn());

            return obj;
        }
        public override void OnDeserialization(object sender)
        {
            base.OnDeserialization(sender);
            if (killable != null)
            {
                ((Killable)killable).OnDeserialization(this);
                killable.Event.DamagedEvent += Killable_DamagedEvent;
            }
            if (attacker != null)
            {
                ((Attacker)attacker).OnDeserialization(this);
                attacker.Event.AttackEvent += Attacker_AttackEvent;
            }
        }

        private void Attacker_AttackEvent(object sender, Attacker.AttackEventArgs e)
        {
            Tile.Map.UpdateVision(Tile.Location, Math.Sqrt(SumRange + Attack.MIN_RANGED), out _);
        }
        private void Killable_DamagedEvent(object sender, Killable.DamagedEventArgs e)
        {
            double cur = ((IKillable)killable).CurDefenseValue;
            double max = ((IKillable)killable).MaxDefenseValue;
            Game.Enemy.HiveDamaged(this, e.DefTile, spawner, ref _energy,
                killable.Hits.DefenseCur, cur / max, MaxRange / 2.1 + Attack.MELEE_RANGE);
        }
        public double SumRange => attacker.Attacks.Sum(a => a.Range);
        public double MaxRange => attacker.Attacks.Max(a => a.Range);

        internal override void StartTurn()
        {
            base.StartTurn();
            spawner.Mult(1 + 1.0 / 65);
        }

        internal override void Die(out Tile tile, out double treasure)
        {
            base.Die(out Tile t, out double energy);
            Game.VictoryPoint();
            t.Map.GenResources(() => t, .39);

            treasure = Cost / 1.69;
            //double treasureFull = treasure / (1 - Game.Consts.EnemyTreasureMatch);
            Game.CollectResources(t, treasure, out _, out _);
            //Treasure.NewTreasure();
            Side.AddResources(energy + treasure / 1.69);  // treasure / 1

            tile = t;
            treasure = 0;
        }

        private static List<IKillable.Values> GenKillable(int hiveIdx)
        {
            hiveIdx += Game.Rand.Next(3);
            IKillable.Values hits = new(DefenseType.Hits, 1 + Gen(16.9 + 1.69 * hiveIdx, 14));

            List<IKillable.Values> defenses = [hits];

            double def = 9.1 + .39 * hiveIdx;
            bool armor = Game.Rand.Bool();
            if (armor)
            {
                int shield = 0;
                if (Game.Rand.Bool())
                {
                    shield = Gen(5.2 + .26 * hiveIdx, 4);
                    defenses.Add(new(DefenseType.Shield, shield));
                }
                def = Consts.StatValueInverse(1.3 * Consts.StatValue(def) - Consts.StatValue(Math.Min(def, shield)));
                defenses.Add(new(DefenseType.Armor, Gen(def, Math.Min((int)def, 9))));
            }
            else
            {
                defenses.Add(new(DefenseType.Shield, Gen(def, 9)));
            }
            static int Gen(double v, int m) => Game.Rand.GaussianOEInt(v, .13, .13, Game.Rand.RangeInt(1, m));

            return defenses;
        }
        private static IEnumerable<IAttacker.Values> GenAttacker(CombatTypes combatTypes, int hiveIdx)
        {
            hiveIdx += Game.Rand.Next(3);
            bool flag = Game.Rand.Bool();

            int att = Game.Rand.GaussianOEInt(6.5 + .52 * hiveIdx, .13, .13, 5);
            double range = Game.Rand.GaussianOE(16.9 + 2.1 * hiveIdx, .13, .13, 10);
            IAttacker.Values att1 = new(combatTypes, flag ? AttackType.Energy : AttackType.Kinetic, att, range);

            att = Game.Rand.GaussianOEInt(2.6 + 1.17 * hiveIdx, .13, .13, 1);
            range = Game.Rand.GaussianOE(10.4 + 1.3 * hiveIdx, .13, .13, 10);
            IAttacker.Values att2 = new(combatTypes, flag ? AttackType.Kinetic : AttackType.Energy, att, range);

            return [att1, att2];
        }

        public override string ToString()
        {
            return "Hive " + PieceNum;
        }
    }
}
