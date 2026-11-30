using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Terrain;
using MattUtil;
using System;
using System.Runtime.Serialization;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces.Players
{
    [Serializable]
    [DataContract(IsReference = true)]
    public abstract class FoundationPiece : PlayerPiece
    {
        internal FoundationPiece(Tile tile, double vision)
            : base(tile, vision)
        {
        }

        internal override void Die(out Tile tile, out double treasure)
        {
            base.Die(out tile, out treasure);
            Foundation.NewFoundation(tile);
        }

        protected abstract bool CanReplace<T>(out Tuple<double, double> rounding);
        public Outpost ReplaceOutpost(bool doReplace, out int energy, out int mass, out bool replaceable)
        {
            replaceable = HasBehavior<IBuilder.IBuildOutpost>();
            Outpost.Cost(Game, out int energyCost, out int massCost);
            return Replace(doReplace, ref replaceable, out energy, out mass, energyCost, massCost, f => Outpost.NewOutpost(f));
        }
        public Factory ReplaceFactory(bool doReplace, out int energy, out int mass, out bool replaceable)
        {
            replaceable = HasBehavior<IBuilder.IBuildFactory>();
            Factory.Cost(Game, out int energyCost, out int massCost);
            return Replace(doReplace, ref replaceable, out energy, out mass, energyCost, massCost, f => Factory.NewFactory(f));
        }
        public Turret ReplaceTurret(bool doReplace, bool laser, out int energy, out int mass, out int version, out bool replaceable)
        {
            replaceable = HasBehavior<IBuilder.IBuildTurret>();

            int a = laser ? 1 : 0;
            var blueprints = Turret.GetBlueprints(Game);
            replaceable &= a < blueprints.Count;
            if (!replaceable)
            {
                energy = mass = version = 0;
                return null;
            }

            var b = blueprints[a];
            int energyCost = b.Energy;
            int massCost = b.Mass;
            version = b.Version;

            Func<Foundation, Turret> NewPiece = f => Turret.NewTurret(f, laser);
            if (this is Turret turret)
            {
                replaceable &= (turret.Version.Laser != laser || turret.Version.Version < version);
                NewPiece = _ =>
                {
                    turret.Upgrade(b);
                    return turret;
                };
            }

            return Replace(doReplace, ref replaceable, out energy, out mass, energyCost, massCost, NewPiece);
        }
        public Generator ReplaceGenerator(bool doReplace, out int energy, out int mass, out bool replaceable)
        {
            replaceable = HasBehavior<IBuilder.IBuildGenerator>();
            Generator.Cost(Game, out int energyCost, out int massCost);
            return Replace(doReplace, ref replaceable, out energy, out mass, energyCost, massCost, f => Generator.NewGenerator(f));
        }
        private T Replace<T>(bool doReplace, ref bool replaceable, out int energy, out int mass,
            double energyCost, double massCost, Func<Foundation, T> NewPiece) where T : FoundationPiece
        {
            T newPiece = null;

            replaceable &= CanReplace<T>(out var tuple) && Game.Player.Research.HasType(Research.Type.ReplaceBuildings);
            if (replaceable)
            {
                Turret turret = this as Turret;
                bool upg = turret != null && typeof(T) == typeof(Turret);

                double e, m, mult = Game.Consts.UpgRefundValue;
                if (upg)
                {
                    e = turret.Version.Energy;
                    m = turret.Version.Mass;
                }
                else
                {
                    DisbandValue(out e, out m);
                    mult /= Game.Consts.DisbandValue;
                }
                e *= mult;
                m *= mult;

                double rounding = (tuple.Item1 + tuple.Item2) % 1;
                energy = MTRandom.Round(energyCost - e, Consts.MAX_ROUND - rounding);
                mass = MTRandom.Round(massCost - m, rounding);

                if (doReplace && Game.Player.Spend(energy, mass))
                {
                    Tile tile = null;
                    if (!upg)
                    {
                        Die(out tile, out double treasure);
                        Game.Enemy.BalanceEnergy(-treasure);
                    }
                    else
                        ;
                    newPiece = NewPiece(tile?.Piece as Foundation);
                }
            }
            else
            {
                energy = mass = 0;
            }

            return newPiece;
        }
    }
}
