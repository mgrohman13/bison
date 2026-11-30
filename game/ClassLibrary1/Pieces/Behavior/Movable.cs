using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Enemies;
using ClassLibrary1.Pieces.Players;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Point = MattUtil.Point;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces.Behavior
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Movable(Piece piece, IMovable.Values values, double moveCur) : IMovable
    {
        private readonly Piece _piece = piece;
        private IMovable.Values _values = values;

        private double _moveCur = moveCur;
        private bool _moved, _restrictMove;
        internal bool RestrictMove => _restrictMove;

        public Piece Piece => _piece;

        public Movable(Piece piece, IMovable.Values values)
            : this(piece, values, 0)
        {
            ResetFlags();
        }
        private void ResetFlags()
        {
            _restrictMove = true;
            _moved = true;
        }

        public T GetBehavior<T>() where T : class, IBehavior
        {
            return _piece.GetBehavior<T>();
        }

        public double MoveCur => _moveCur;
        public double MoveInc => Consts.GetDamagedValue(Piece, MoveIncBase, 1);//, true);
        public double MoveIncBase => _values.MoveInc;
        public int MoveMax => _values.MoveMax;
        public int MoveLimit => _values.MoveLimit;
        public bool Moved => _moved;

        void IMovable.Upgrade(IMovable.Values values, bool resetFlags, double? setCur)
        {
            _values = values;

            if (setCur.HasValue)
                _moveCur = setCur.Value;

            if (MoveCur > MoveLimit)
            {
                double costE = (MoveLimit - MoveCur) * Piece.Game.Consts.EnergyPerMove;
                Game.AddOrBalancePlayer(Piece.Side, -costE);
                _moveCur = MoveLimit;
            }

            if (!_values.Equals(values))
                _moved = true;

            if (resetFlags)
                ResetFlags();
        }

        void IMovable.Damage(double dmgPct)
        {
            _moveCur -= Game.Rand.DoubleHalf(MoveCur * dmgPct);
        }

        bool IMovable.Move(Tile to, out HashSet<Point> researchTiles)
        {
            researchTiles = [];
            Tile from = Piece.Tile;
            //bool move = Piece.IsPlayer && to != null && to.Piece == null && Piece.Tile != to && CanMove;

            if (CanMoveTo(to) && to.Visible && Piece is PlayerPiece piece)
            {
                Point[] ps = [.. Tile.GetLinePoints(from.Location, to.Location)];

                bool stop = false;
                for (int a = 1; a < ps.Length; a++)
                {
                    Point point = ps[a];
                    Tile tile = from.Map.GetTile(point);
                    stop |= from.Map.UpdateVision(point, piece.Vision, out researchTiles);
                    if (stop && tile != null && tile.Piece == null
                        && Tile.Height(tile) >= Math.Min(Height(0, a), Height(a + 1, ps.Length)))
                    {
                        to = tile;
                        break;
                    }
                    double Height(int b, int c) => ps[b..c].Max(p => (double?)Tile.Height(to.Map.GetTile(p))) ?? 0;

                    //if we scouted a blocking plateau
                    if (!CanMoveTo(to))
                    {
                        to = Enumerable.Range(a, ps.Length - a).Concat(Enumerable.Range(0, a).Reverse())
                            .Select(b => ps[b]).Select(from.Map.GetTile)
                            .Where(t => t != null && t.Piece == null && CanMoveTo(t)).FirstOrDefault(from);
                        //pay the enemy for any "free" scouting 
                        double extra = from.MoveDistTo(point) - from.MoveDistTo(to);
                        if (extra > 0)
                            Piece.Game.Enemy.BalanceEnergy(extra * Piece.Game.Consts.EnergyPerMove);
                        break;
                    }
                }

                if (from != to && !Move(to))
                    throw new Exception();
                return true;
            }
            else if (to.Piece is Treasure t && MoveCur >= 1 && from.GetAdjacentTiles().Contains(to))
            {
                _restrictMove = true;
                _moved = true;
                _moveCur -= 1;
                if (Piece.HasBehavior(out IAttacker attacker))
                    attacker.Attacked = true;
                t.Collect();
                return true;
            }

            return false;
        }

        bool IMovable.EnemyMove(Tile to) => Piece.IsEnemy && Move(to);
        private bool Move(Tile to)
        {
            if (CanMoveTo(to))
            {
                double dist = Piece.Tile.MoveDistTo(to);
                _moved = true;
                _moveCur -= dist;
                Piece.SetTile(to);
                return true;
            }
            return false;
        }
        public bool CanMoveTo(Tile to) =>
            Piece.Tile != to && CanMove && to != null && to.Piece == null && ((IMovable)this).DistTo(to) <= MoveCur;
        public bool CanMove => !_restrictMove && !(_moved && Piece.HasBehavior(out IAttacker attacker) && attacker.RestrictMove);

        bool IMovable.Port(Portal portal, out Alien combine, double combineCost)
        {
            if (portal.CanPort(this, out Portal exit, out double dist))
            {
                _moveCur -= dist;
                _moved = true;
                if (Piece.HasBehavior(out IAttacker attacker))
                    attacker.Attacked = true;
                // Piece.DrainMove();

                Piece.SetTile(exit.GetOutTile());
                combine = exit.Ported(Piece, combineCost);

                if (Piece is Alien a)
                    a.RecoverMorale();

                return true;
            }
            combine = null;
            return false;
        }

        public double GetInc()
        {
            return IncMove(false);
        }
        private double IncMove(bool doEndTurn)
        {
            double moveInc = Consts.IncValueWithMaxLimit(MoveCur, MoveInc, Piece.Game.Consts.MoveDev, MoveMax, MoveLimit, Piece.Game.Consts.MoveLimitPow, doEndTurn);
            if (doEndTurn)
            {
                //this._moved = false;
                _moveCur += moveInc;
            }
            return moveInc;
        }
        void IBehavior.GetUpkeep(ref double energyUpk, ref double massUpk)
        {
            EndTurn(false, ref energyUpk);
        }
        void IBehavior.StartTurn()
        {
            //base.StartTurn();
            _restrictMove = false;
            _moved = false;
        }
        void IBehavior.EndTurn(ref double energyUpk, ref double massUpk)
        {
            EndTurn(true, ref energyUpk);
        }
        private void EndTurn(bool doEndTurn, ref double energyUpk)
        {
            energyUpk += IncMove(doEndTurn) * Piece.Game.Consts.EnergyPerMove;
        }
        double IBehavior.Die()
        {
            double treasure = MoveCur * Piece.Game.Consts.EnergyPerMove;
            this._moveCur = 0;
            return treasure;
        }
    }
}
