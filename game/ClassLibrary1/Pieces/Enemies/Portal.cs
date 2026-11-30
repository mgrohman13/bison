using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using DefenseType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.DefenseType;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces.Enemies
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Portal : EnemyPiece, IDeserializationCallback
    {
        internal const double AvgRange = 6.5, MIN_RANGE = Attack.MELEE_RANGE;// Attack.MIN_RANGED;
                                                                             //private readonly SpawnChance spawner;

        private readonly Killable killable;
        private readonly PieceSpawn spawn;
        //private readonly IAttacker attacker;

        private Alien _lastPorted;

        private readonly bool _exit;
        private int _decay;
        private double _range, _collect;
        private readonly double _cost;

        //internal readonly double Cost;
        //private double energy;

        public bool Exit => _exit;
        public bool Dead => killable.Dead;
        internal override double Cost => _cost;

        private Portal(Tile tile, bool exit, IEnumerable<IKillable.Values> killable,
            double resilience, double range, double cost, PieceSpawn spawn)
            : base(tile, AIState.Fight, spawn)
        {
            this._exit = exit;
            this._decay = 0;
            this._range = range;
            this._collect = cost;
            this._cost = cost;

            //this.Cost = cost + energy;
            //this.energy = energy;

            this.killable = new Killable(this, killable, resilience);
            this.spawn = spawn;
            //this.attacker = new Attacker(this, attacks);
            SetBehavior(this.killable);

            OnDeserialization(this);
        }
        public override void OnDeserialization(object sender)
        {
            base.OnDeserialization(sender);
            spawn?.OnDeserialization(GetOutTile);
        }
        internal static Portal NewPortal(Tile tile, double difficulty, bool exit, out double cost)
        {
            Consts consts = tile.Map.Game.Consts;
            IEnumerable<IKillable.Values> killable = GenKillable(consts, difficulty, exit);
            //double resilience = MechBlueprint.GenResilience(.26, .169, 1 + hiveIdx);
            //IEnumerable<IAttacker.Values> attacks = GenAttacker(hiveIdx);
            //double strInc = Math.Pow(1.5, hiveIdx);
            //MechBlueprint.CalcCost(3.9 + strInc / 2.1, 0, killable, resilience, attacks, null, out double energy, out double mass);
            //double cost = energy + mass * Consts.MechMassDiv;
            //energy = Game.Rand.Gaussian(Consts.EnemyEnergy * (52 + 2.6 * strInc) - cost, .13);
            //Debug.WriteLine($"hiveCost #{hiveIdx + 1}: {cost} ({energy})");

            double range = Game.Rand.GaussianCapped(AvgRange, .13, MIN_RANGE);
            cost = consts.PortalCost * (Consts.StatValue(killable.First().Defense) + consts.PortalDecayRate * range);

            PieceSpawn spawn = exit ? new PieceSpawn() : null;
            spawn?.Spawner?.Mult(3.9); //
            Portal obj = new(tile, exit, killable, 1, range, cost, spawn);
            tile.Map.Game.AddPiece(obj);

            //if (exit)
            //    cost *= Consts.PortalExitCost;
            return obj;
        }

        internal override void StartTurn()
        {
            base.StartTurn();
            if (Side.PiecesOfType<Portal>().Any(p => p.Exit != Exit))
                Decay();
            else
                base._spawn = null;
        }

        private void Decay()
        {
            base._spawn = spawn;

            IKillable killable1 = GetBehavior<IKillable>();
            Defense hits = killable1.Hits;
            int def = hits.DefenseCur;

            double pct = Math.Max(0, 1 - Game.Rand.DoubleFull(Game.Consts.PortalDecayRate) / Consts.StatValue(def));
            _range = MIN_RANGE + pct * (_range - MIN_RANGE);
            int decay = Game.Rand.OEInt(Game.Consts.PortalDecayRate);
            _collect *= 1 - decay / (decay + Game.Consts.PortalExitDef);

            pct = 2 / (1 + pct);
            spawn?.Spawner.Mult(pct * pct);

            this._decay += decay;
            while (_decay >= def && def > 0)
            {
                _decay -= def;
                def--;
            }

            if (def > 0)
                killable1.SetHits(def, hits.DefenseMax);
            else
                Die();
        }

        internal override void Die(out Tile tile, out double treasure)
        {
            base.Die(out tile, out double energy);
            Side.AddResources(energy + (_cost - _collect) * Game.Consts.PortalRewardPct);

            Treasure.NewTreasure(tile, _collect * Game.Consts.PortalRewardPct);
            treasure = 0;
        }

        private static List<IKillable.Values> GenKillable(Consts consts, double difficulty, bool exit)
        {
            double avg = GetDefAvg(consts, difficulty, exit);
            IKillable.Values hits = new(DefenseType.Hits, Game.Rand.GaussianOEInt(avg, .13, .13, 10));

            List<IKillable.Values> defenses = [hits];
            return defenses;
        }
        internal static double GetDefAvg(Consts consts, double difficulty, bool exit)
        {
            double avg = exit ? consts.PortalExitDef : consts.PortalEntranceDef;
            avg = Consts.StatValueInverse(avg * difficulty);
            return avg;
        }

        public bool CanPort(IMovable movable, out Portal exit, out double dist)
        {
            Piece piece = movable.Piece;
            exit = null;

            dist = movable.DistTo(this.Tile);
            if (this.Side == piece.Side && !this.Exit && movable.CanMove && dist <= movable.MoveCur)
            {
                var exits = this.Side.PiecesOfType<Portal>().Where(p => p.Exit);
                if (exits.Any())
                    exit = Game.Rand.SelectValue(exits);
            }
            return exit != null;
        }
        internal Tile GetOutTile()
        {
            if (Exit)
                return Game.Map.RandTile(Tile.LocationD, _range);
            return null;
        }
        internal Alien Ported(Piece piece, double combineCost)
        {
            Alien combine = null;
            if (Exit && piece is Alien alien)
            {
                if (Game.Rand.Bool())
                {
                    var choices = Side.PiecesOfType<Alien>().Where(CheckDist).ToArray();
                    if (choices.Any()) //TODO: add existing _lastPorted (and weight by dist??)
                        _lastPorted = Game.Rand.SelectValue(choices, a =>
                        {
                            double m = combineCost / (combineCost + a.Cost);
                            return Game.Rand.Round(ushort.MaxValue * m * m);
                        });
                }
                if (_lastPorted != null && _lastPorted != alien && !_lastPorted.Dead && CheckDist(_lastPorted))
                    combine = _lastPorted;
                if (combine != null)
                {
                    double c = combine.Cost + Game.Rand.DoubleHalf(alien.Cost);
                    double mult = c / (c + combineCost);
                    if (Game.Rand.Bool(mult * mult))
                        _lastPorted = null;
                }
                if (Game.Rand.Bool(combineCost / (combineCost + alien.Cost)))
                    _lastPorted = alien;
                bool CheckDist(Alien alien) => this.Tile.GetDistance(alien.Tile) < Game.Rand.DoubleFull(_range) + Math.Abs(Game.Rand.Gaussian(_range));
            }
            return combine;
        }

        public override string ToString()
        {
            return "Wormhole " + (_exit ? "Exit " : "Entrance ") + PieceNum;
        }
    }
}
