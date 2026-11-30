using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Tile = ClassLibrary1.Map.Map.Tile;
using UpgType = ClassLibrary1.ResearchUpgValues.UpgType;

namespace ClassLibrary1.Pieces.Players
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Turret : FoundationPiece, IKillable.IRepairable
    {
        //public const int MAX_ATTACKS = 3;
        //public const int MAX_DEFENSES = 3;
        //public static double Resilience => Values.Resilience;

        //private readonly double _shieldMult, _armorMult, _rounding;
        //private readonly double[] _attMult = new double[MAX_ATTACKS];

        public Blueprint Version
        {
            get;
            private set;
        }

        private Turret(Tile tile, bool laser)
            : base(tile, GetBlueprint(laser, GetValues(tile.Map.Game)).Vision)
        {
            //this._shieldMult = Game.Rand.GaussianCapped(1, .13, .5);
            //this._armorMult = Game.Rand.GaussianCapped(1 / _shieldMult, .13, .5 / _shieldMult);
            //this._rounding = Game.Rand.NextDouble();
            //double attMults = 1;
            //for (int a = 0; a < MAX_ATTACKS; a++)
            //{
            //    double devMult = (MAX_ATTACKS - a) / (double)MAX_ATTACKS;
            //    double mult = 1 / Game.Rand.GaussianCapped(attMults, .13 * devMult, attMults * (1 - .5 * devMult));
            //    this._attMult[a] = mult;
            //    attMults *= mult;
            //}

            this.Version = GetBlueprint(laser, GetValues(Game));

            SetBehavior(
                new Killable(this, Version.Killable, Version.Resilience),
                new Attacker(this, Version.Attacker),
                new Builder.BuildTurret(this, new())
            );
            Unlock();
        }
        private static Blueprint GetBlueprint(bool laser, Values values)
        {
            return laser ? values.Laser : values.Turret;
        }

        internal static Turret NewTurret(Foundation foundation, bool laser)
        {
            Tile tile = foundation.Tile;
            foundation.Die();

            Turret obj = new(tile, laser);
            foundation.Game.AddPiece(obj);
            return obj;
        }
        //public static void Cost(Game game, out int energy, out int mass)
        //{
        //    Values values = GetValues(game);
        //    energy = values.Energy;
        //    mass = values.Mass;
        //}
        //internal override void Cost(out int energy, out int mass) =>
        //    Cost(Game, out energy, out mass);
        internal override void Cost(out int energy, out int mass)
        {
            energy = Version.Energy;
            mass = Version.Mass;
        }

        public bool CanUpgrade(Game game) => CanUpgrade(game, out _);
        public bool CanUpgrade(Game game, out string version)
        {
            Values values = GetValues(game);
            Blueprint bp = GetBlueprint(Version.Laser, values);
            version = (bp.Laser ? "Laser " : "Kinetic ") + bp.Version.ToString();
            return Version.Version < bp.Version;
        }

        public static List<Blueprint> GetBlueprints(Game game)
        {
            List<Blueprint> blueprints = [];
            Values values = GetValues(game);
            if (game.Player.Research.HasType(Research.Type.Turret))
                blueprints.Add(values.Turret);
            if (game.Player.Research.HasType(Research.Type.LaserTurret))
                blueprints.Add(values.Laser);
            return blueprints;
        }

        protected override bool CanReplace<T>(out Tuple<double, double> rounding)
        {
            rounding = new(GetValues(Game).Rounding, 0);
            return (typeof(T) == typeof(Turret) || typeof(T) == typeof(Generator));
        }
        internal void Upgrade(Blueprint upgradeTo)
        {
            this.Vision = upgradeTo.Vision;
            GetBehavior<IKillable>().Upgrade(upgradeTo.Killable, upgradeTo.Resilience, true);
            GetBehavior<IAttacker>().Upgrade(upgradeTo.Attacker, true);
            this.Version = upgradeTo;
        }

        internal override void OnResearch(Research.Type type)
        {
            Unlock();
        }
        private void Unlock()
        {
            Research research = Game.Player.Research;
            if (!HasBehavior<IBuilder.IBuildGenerator>() && research.HasType(Research.Type.AmbientGenerator))
                SetBehavior(new Builder.BuildGenerator(this, new()));
            Builder.UpgradeAll(this, new(.5));
        }
        private static Values GetValues(Game game) => game.Player.GetUpgradeValues<Values>();

        double IKillable.IRepairable.RepairCost
        {
            get
            {
                Cost(out int energy, out int mass);
                return Consts.GetRepairCost(this, energy, mass);
            }
        }
        bool IKillable.IRepairable.AutoRepair => Game.Player.Research.HasType(Research.Type.TurretAutoRepair);
        public bool CanRepair() => Consts.CanRepair(this);

        public override string ToString()
        {
            return "Turret " + PieceNum;
        }

        internal const double LASER_RANGE_MULT = 1.5;

        [Serializable]
        [DataContract(IsReference = true)]
        private class Values() : IUpgradeValues
        {
            private readonly double attLaser = Rand(.78), rangeLaser = Rand(LASER_RANGE_MULT, min: 1),
                defLaser = Rand(.65), protLaser = Rand(1.3);
            private double energy, mass, energyLaser, massLaser;
            private double costMult, att, def, protection, range, resilience, vision;

            public double Rounding
            {
                get;
                private set;
            }
            public Blueprint Turret
            {
                get;
                private set;
            }
            public Blueprint Laser
            {
                get;
                private set;
            }

            public void Init(Game game)
            {
                UpgradeBuildingCost(game, 1);

                Consts consts = game.Consts;
                SetCost(consts, .52, .91, out this.energy, out this.mass);
                SetCost(consts, 1, consts.EnergyMassRatio, out this.energyLaser, out this.massLaser);

                UpgradeTurretDefense(game, 1);
                UpgradeTurretRange(game, 1);
                UpgradeTurretAttack(game, 1);
            }
            private void SetCost(Consts consts, ref double energy, ref double mass)
            {
                double r = energy / mass;
                SetCost(consts, r, r, out energy, out mass);
            }
            private void SetCost(Consts consts, double r1, double r2, out double e, out double m)
            {
                double r = Game.Rand.Range(r1, r2);
                double c = consts.EnergyMassRatio;
                double v = consts.TurretCost * costMult;
                //equivalencies:
                //e + m * c = v  
                //e = m * r
                e = v / (1 + c / r);
                e = Game.Rand.GaussianCapped(e, .091, Math.Max(2 * e - v, 0));
                m = (v - e) / c;
                m = Rand(m, .039, 0);
            }

            private void Generate(Game game, bool laser)
            {
                Research research = game.Player.Research;
                Research.Type type = ((IResearch)research).GetType();
                Blueprint Gen()
                {
                    double mult = 1;

                    var prev = GetBlueprint(laser, this);
                    double energyCost = laser ? this.energyLaser : this.energy;
                    double massCost = laser ? this.massLaser : this.mass;
                    byte version = (laser ? Laser : Turret)?.Version ?? 0;

                    List<IAttacker.Values> attacker = GetAttacks(game, laser, prev, ref mult);
                    List<IKillable.Values> killable = GetKillable(research, laser, prev, ref mult);

                    double resilience = Game.Rand.GaussianCapped(mult * this.resilience, .169 / this.resilience, Math.Max(2 * this.resilience - 1, 0));
                    if (type != Research.Type.TurretDefense && prev != null) //check lower?
                        resilience = Game.Rand.Range(resilience, prev.Resilience);
                    mult = Math.Sqrt(mult * this.resilience / resilience);

                    double vision = Rand(mult * this.vision, .21, 1);
                    if (type != Research.Type.TurretRange && prev != null)
                        vision = Game.Rand.Range(vision, prev.Vision);
                    mult = Math.Sqrt(mult * this.vision / vision);

                    return new(game, energyCost, massCost, laser, ++version, research.GetTotalLevel(), vision, resilience, killable, attacker);
                }

                if (!laser)
                    this.Turret = Gen();
                else if (research.HasType(Research.Type.LaserTurret))
                    this.Laser = Gen();

                this.Rounding = Game.Rand.NextDouble();
            }
            public List<IKillable.Values> GetKillable(IResearch research, bool laser, Blueprint prev, ref double mult)
            {
                List<IKillable.Values> results = [];
                bool isDef = research.GetType() == Research.Type.TurretDefense;

                double d = this.def * (laser ? this.defLaser : 1);
                int def = RandInt(mult * d);
                if (prev != null)
                {
                    int prevDef = prev.Killable[0].Defense;
                    if (!isDef)
                        def = Game.Rand.RangeInt(def, prevDef);
                    else if (def < prevDef)
                        def = prevDef;
                }
                mult = Math.Sqrt(mult * Consts.StatValue(d) / Consts.StatValue(def));
                results.Add(new(CombatTypes.DefenseType.Hits, def));

                if (laser || research.HasType(Research.Type.TurretShields))
                {
                    CombatTypes.DefenseType type = laser ? CombatTypes.DefenseType.Armor : CombatTypes.DefenseType.Shield;
                    d = this.protection * (laser ? this.protLaser : 1);
                    def = RandInt(mult * d);
                    if (prev != null && prev.Killable.Count > 1)
                    {
                        int prevDef = prev.Killable[1].Defense;
                        if (!isDef)
                            def = Game.Rand.RangeInt(def, prevDef);
                        else if (def < prevDef)
                            def = prevDef;
                    }
                    mult = Math.Sqrt(mult * Consts.StatValue(d) / Consts.StatValue(def));
                    results.Add(new(type, def));
                }

                return results;
            }
            public List<IAttacker.Values> GetAttacks(Game game, bool laser, Blueprint prev, ref double mult)
            {
                Research.Type research = ((IResearch)game.Player.Research).GetType();
                CombatTypes.AttackType type = laser ? CombatTypes.AttackType.Energy : CombatTypes.AttackType.Kinetic;

                double a = this.att * (laser ? this.attLaser : 1);
                int att = RandInt(mult * a);
                if (prev != null)
                {
                    int prevAtt = prev.Attacker[0].Attack;
                    if (research != Research.Type.TurretAttack)
                        att = Game.Rand.RangeInt(att, prevAtt);
                    else if (att < prevAtt)
                        att = prevAtt;
                }
                mult = Math.Sqrt(mult * Consts.StatValue(a) / Consts.StatValue(att));

                double r = this.range * (laser ? this.rangeLaser : 1);
                double range = Rand(mult * r, .13, Attack.MIN_RANGED);
                if (prev != null)
                {
                    double prevRange = prev.Attacker[0].Range;
                    if (research != Research.Type.TurretRange)
                        range = Game.Rand.Range(range, prevRange);
                    else if (range < prevRange)
                        range = prevRange;
                }
                mult = Math.Sqrt(mult * r / range);

                int reload = Reload(type, att, mult, out double avgR, out int max);
                if (laser)
                {
                    avgR++;
                    reload += Game.Rand.Next(3);
                }
                if (prev != null)
                {
                    int prevReload = prev.Attacker[0].Reload;
                    if (research != Research.Type.TurretAttack)
                        reload = Game.Rand.RangeInt(reload, prevReload);
                    else if (reload < prevReload)
                        reload = prevReload;
                }
                reload = Math.Min(Math.Max(reload, 1), max);
                mult = Math.Sqrt(mult * avgR / reload);

                List<IAttacker.Values> attacks = [new(type, att, range, reload)];

                if (!laser || Game.Rand.Bool())
                {
                    type = CombatTypes.AttackType.Kinetic;
                    double m = laser ? .52 : .65;
                    m = Math.Pow(1 + m * a * Math.Sqrt(a / (double)att), .91);
                    int melee = RandInt(mult * m);
                    mult = Math.Sqrt(mult * Consts.StatValue(m) / Consts.StatValue(melee));
                    int mr = Reload(type, melee, mult, out double amr, out _);
                    mult = Math.Sqrt(mult * amr / mr);
                    attacks.Add(new(type, melee, Attack.MELEE_RANGE, mr));
                }

                int Reload(CombatTypes.AttackType type, int att, double mult, out double avg, out int max)
                {
                    avg = (1 + game.CombatTypes.ReloadAvg(type, att)) / 2.0;
                    max = att == 1 ? att : att - 1;
                    double r = avg * mult;
                    int min = (int)Math.Ceiling(Math.Max(2 * r - max, 1));
                    return r > min ? Game.Rand.GaussianCappedInt(r, .13, min) : min;
                }

                return attacks;
            }
            private static double Rand(double avg, double dev = .169, double min = .5) =>
                Game.Rand.GaussianOE(avg, dev, dev / Math.E, min);
            private static int RandInt(double a) =>
                Game.Rand.GaussianOEInt(a, .21, .091, 1);

            public void Upgrade(Game game, Research.Type type, double researchMult)
            {
                if (type == Research.Type.BuildingCost)
                    UpgradeBuildingCost(game, researchMult);
                else if (type == Research.Type.TurretDefense)
                    UpgradeTurretDefense(game, researchMult);
                else if (type == Research.Type.TurretRange)
                    UpgradeTurretRange(game, researchMult);
                else if (type == Research.Type.TurretAttack)
                    UpgradeTurretAttack(game, researchMult);
                else if (type == Research.Type.TurretShields)
                    UpgradeTurretShields(game);//, researchMult);

                switch (type)
                {
                    case Research.Type.TurretDefense:
                    case Research.Type.TurretRange:
                    case Research.Type.TurretAttack:
                        Generate(game, false);
                        Generate(game, true);
                        break;
                    case Research.Type.Turret:
                    case Research.Type.TurretShields:
                        Generate(game, false);
                        break;
                    case Research.Type.LaserTurret:
                        Generate(game, true);
                        break;
                }
            }

            private void UpgradeBuildingCost(Game game, double researchMult)
            {
                this.costMult = game.ResearchUpgValues.Calc(UpgType.TurretCost, researchMult);
                SetCost(game.Consts, ref this.energy, ref this.mass);
                SetCost(game.Consts, ref this.energyLaser, ref this.massLaser);
            }
            private void UpgradeTurretDefense(Game game, double researchMult)
            {
                this.def = game.ResearchUpgValues.Calc(UpgType.TurretDefense, researchMult);
                this.protection = game.ResearchUpgValues.Calc(UpgType.TurretProtection, researchMult);
                double resilience = game.ResearchUpgValues.Calc(UpgType.TurretResilience, researchMult);
                this.resilience = ResearchUpgValues.TurretResilience + (1 - ResearchUpgValues.TurretResilience) * (1 - resilience);
            }
            private void UpgradeTurretRange(Game game, double researchMult)
            {
                this.range = game.ResearchUpgValues.Calc(UpgType.TurretRange, researchMult);
                this.vision = game.ResearchUpgValues.Calc(UpgType.TurretVision, researchMult);
            }
            private void UpgradeTurretAttack(Game game, double researchMult)
            {
                this.att = game.ResearchUpgValues.Calc(UpgType.TurretAttack, researchMult);
            }
            private void UpgradeTurretShields(Game game)//, double researchMult)
            {
                SetCost(game.Consts, this.energy / this.mass, 1.3, out this.energy, out this.mass);
            }
        }

        [Serializable]
        [DataContract(IsReference = true)]
        public class Blueprint(bool laser, byte version, int researchLevel, double vision, double resilience,
            IReadOnlyList<IKillable.Values> killable, IReadOnlyList<IAttacker.Values> attacker) : IBlueprint
        {
            public static string GetName(bool laser) => (laser ? "Laser " : "") + "Turret";
            public string Name => GetName(Laser);

            public readonly bool Laser = laser;
            public readonly byte Version = version;
            public int ResearchLevel => researchLevel;

            public readonly int Energy;
            public readonly int Mass;

            public double Vision => vision;
            public readonly double Resilience = resilience;
            public IReadOnlyList<IKillable.Values> Killable => killable;
            public IReadOnlyList<IAttacker.Values> Attacker => attacker;

            public Blueprint(Game game, double e1, double m1, bool laser, byte version, int researchLevel, double vision, double resilience,
                IReadOnlyList<IKillable.Values> killable, IReadOnlyList<IAttacker.Values> attacker)
                    : this(laser, version, researchLevel, vision, resilience, killable, attacker)
            {
                MechBlueprint.CalcCost(game, Research.GetResearchMult(game.Consts, researchLevel), vision / Math.PI,
                    killable, resilience, attacker, null, out double energy, out double mass);

                //actual energy/mass ratio is the geomean of the preset turret target ratio and the blueprint ratio
                double r = Math.Sqrt(energy / mass * e1 / m1);
                double c = game.Consts.EnergyMassRatio;
                //e + m * c = e1 + m1 * c   
                double e = (e1 + m1 * c) / (c / r + 1);
                double m = e / r;

                double total = energy + mass * c;
                energy = total * e;
                mass = total * m;
                MechBlueprint.RoundCosts(game, energy, mass, out this.Energy, out this.Mass);
            }

            public override string ToString() => $"{Name} {Version}";
        }
    }
}
