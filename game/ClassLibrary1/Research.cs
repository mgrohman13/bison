using ClassLibrary1.Pieces.Players;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace ClassLibrary1
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Research : IResearch
    {
        public const int StartResearch = 0;
        public readonly Game Game;
        Game IResearch.Game => Game;

        private Type _researching;
        private readonly IReadOnlyDictionary<Type, int> _minResearch;
        private readonly Dictionary<Type, Tuple<int, int>> _lastSeen;
        private readonly Dictionary<Type, int> _researchedTypes;
        private readonly Dictionary<Type, int> _progress;
        private readonly Dictionary<Type, int> _choices;

        public const int MaxChoices = 6;
        private int _numChoices = 3;
        private int _researchLast;
        private double _nextAvg;

        private readonly SortedSet<MechBlueprint> _blueprints;

        public Type Researching
        {
            get { return _researching; }
            set
            {
                if (!Available.Contains(value))
                    throw new Exception();
                _researching = value;
            }
        }
        public IReadOnlyCollection<Type> Available => _choices.Keys;
        public IReadOnlyCollection<Type> Done => _researchedTypes.Keys;
        public int ResearchCur => _researchLast + _progress.Values.Sum();
        private int? LastSeenTurn(Type type) => LastSeen(type, 0);
        private int? LastSeenCost(Type type) => LastSeen(type, 1);
        private int? LastSeen(Type type, int idx) => _lastSeen.TryGetValue(type, out var value) ? (int?)((ITuple)value)[idx] : null;
        public int GetLast(Type type)
        {
            _researchedTypes.TryGetValue(type, out int result);
            return result;
        }
        public int GetProgress(Type type)
        {
            _progress.TryGetValue(type, out int result);
            return result;
        }
        public int GetCost(Type type)
        {
            if (_choices.TryGetValue(type, out int result))
                return result;
            throw new Exception();
        }
        public IReadOnlyList<MechBlueprint> Blueprints => _blueprints.ToList().AsReadOnly();
        //public ReadOnlyDictionary<Tuple<MechBlueprint, MechBlueprint>, MechBlueprint> Combinations => _combinations.AsReadOnly();

        public Research(Game Game)
        {
            this.Game = Game;

            this._researching = Type.Mech;
            this._lastSeen = [];
            this._researchedTypes = [];
            this._progress = [];
            this._choices = new() { { _researching, 40 } };

            this._researchLast = 0;
            this._nextAvg = 45;

            this._blueprints = [];

            this._minResearch = CalcMinResearch(Game);
        }
        internal void NewGame()
        {
            this._progress.Add(_researching, StartResearch);
        }

        internal bool HasScrap(int amt)
        {
            return _progress[_researching] >= amt;
        }
        internal void Scrap(int amt)
        {
            this._progress[_researching] -= amt;
        }

        internal Type? AddResearch(int add)
        {
            foreach (Type type in _choices.Keys)
                _lastSeen[type] = Tuple.Create(Game.Turn, _choices[type]);

            //if (_researching != Type.Mech)
            //    research = Consts.Income(research);
            //add = Game.Rand.Round(research);
            this._progress[_researching] += add;

            Type? result = null;
            if (_progress[_researching] >= _choices[_researching])
            {
                //excess research will be applied to a random available next choice
                int excess = _progress[_researching] - _choices[_researching];
                //upgrading researches you have done previously will cause less of an overall research cost increase
                int previous = GetLast(_researching);
                result = OnResearch();
                GetNextChoices(excess, previous, result.Value);
            }

            return result;
        }
        //internal void AddBackground()
        //{
        //    //skip only when starting a new game
        //    if (_progress.Any())
        //    {
        //        var types = _progress.Select(p => p.Key).Where(CanResearch);
        //        if (!types.Any())
        //            types = [_researching];
        //        bool P1(Type t) => _progress[t] > 0;
        //        bool P2(Type t) => !(_choices.TryGetValue(t, out int v) && _progress[t] + 1 >= v);
        //        bool P3(Type t) => !_choices.ContainsKey(t);

        //        var filtered = types.Where(P1).Where(P2);
        //        if (!filtered.Any())
        //        {
        //            filtered = types.Where(P3);
        //            if (!filtered.Any())
        //            {
        //                filtered = types.Where(P2);
        //                if (!filtered.Any())
        //                    filtered = types.Where(P1);
        //                else
        //                    ;
        //            }
        //            else
        //                ;
        //        }
        //        if (filtered.Any())
        //            types = filtered;
        //        else
        //            ;

        //        int max = _choices.Values.Max();
        //        var dict = types.ToDictionary(t => t, t =>
        //        {
        //            int p = _progress[t];
        //            double pLimit = max / 2.0;
        //            if (p > pLimit)
        //            {
        //                double factor = pLimit / (double)p;
        //                p = Game.Rand.Round(pLimit * factor * factor);
        //            }
        //            if (!_choices.TryGetValue(t, out int c))
        //                c = max * 2;
        //            return 6 * p + c + 1;
        //        });

        //        Type select = Game.Rand.SelectValue(dict);
        //        _progress[select]++;
        //    }
        //    else
        //        ;
        //}
        ////internal Type FreeTech(int value)
        ////{            
        ////}

        internal void Combined(MechBlueprint blueprint) => _blueprints.Add(blueprint);
        //no randomness; will be called once per mech
        internal void Obsolete(int level) => _blueprints.RemoveWhere(bp => bp.ResearchLevel < level);

        private Type OnResearch()
        {
            this._researchLast += _choices[_researching];
            this._researchedTypes[_researching] = _researchLast;
            this._progress.Remove(_researching);
            Game.Player.OnResearch(_researching, GetUpgMult(_researching, _researchLast));
            if (_researching == Type.Mech || IsMech(_researching) && _researching != Type.CombineMechs)
                MechBlueprint.OnResearch(this, _blueprints);
            if (_researching == Type.ResearchChoices)
                _numChoices++;

            if (_progress.Any(p => !CanResearch(p.Key) && p.Value > 0))
                throw new Exception();

            return _researching;
        }
        private double GetUpgMult(Type type, int research) => GetResearchMult(Game.Consts, research > _minResearch[type] ? research - _minResearch[type] : 0);
        public string GetUpgInfo(Type type)
        {
            if (!HasMin(type))
                return string.Empty;//Array.Empty<string>();
            if (type == Type.ResearchChoices)
                return ResearchUpgValues.GetUpgInfo(Type.ResearchChoices, _numChoices, _numChoices + 1, v => v.ToString("0"));
            double prevMult = GetUpgMult(type, GetLast(type));
            double nextMult = GetUpgMult(type, _researchLast + _choices[type]);
            return Game.ResearchUpgValues.GetUpgInfo(Game, type, prevMult, nextMult);
        }
        private static bool HasMin(Type type) => !NoUpgrades.Contains(type) && !IsMech(type);

        public static double GetResearchMult(Consts consts, double research) => (research + consts.ResearchFactor) / consts.ResearchFactor;

        private void GetNextChoices(int excess, int previous, Type result)
        {
            GetCostParams(excess, previous, out double nextAvg, out double nextDev, out double nextOE, out double nextMin);

            this._choices.Clear();
            while (!_choices.Any())
            {
                Dictionary<Type, int> types = GetTypeChances(nextAvg);
                while (types.Any() && _choices.Count < _numChoices)
                {
                    Type available = Game.Rand.SelectValue(types);
                    types.Remove(available);
                    if (CanResearch(available))
                    {
                        //cannot have the same research you just did immediately available again
                        if (available == result)
                            continue;
                        //ensure always at least one mech and one non-mech option
                        if (_choices.Count == _numChoices - 1 && (IsMech(available) ? _choices.Keys.All(IsMech) : !_choices.Keys.Any(IsMech)))
                            continue;

                        this._progress.TryAdd(available, 0);
                        this._choices.Add(available, CalcCost(available, nextAvg, nextDev, nextOE, nextMin, excess));
                    }
                }

                this._researching = Game.Rand.SelectValue(_choices.Keys);
                this._progress[_researching] += excess;
            }
        }
        private bool CanResearch(Type type)
        {
            //enforce minimums
            if (_researchLast <= _minResearch[type])
                return false;

            //limit max research choices
            if (type == Type.ResearchChoices && _numChoices == MaxChoices)
                return false;

            bool BlockResearch(Type check, double level) => (type == check && GetTotalLevel() + Game.Rand.OE(16.9) < level);
            //ensure mech upg doesnt come too early to effectively upgrade anything
            if (BlockResearch(Type.MechUpgrades, Game.Consts.ResearchFactor + Game.Rand.OEInt(169)))
                return false;
            //maintain combine mech buffer
            if (BlockResearch(Type.CombineMechs, Mech.CombineLevel(Game) + Game.Consts.CombineResearchBuffer * 1.69))
                return false;

            //certain types can only be researched once
            if (HasType(type) && NoUpgrades.Contains(type))
                return false;
            //check dependencies
            return Dependencies[type].All(HasType);
        }
        private Dictionary<Type, int> GetTypeChances(double nextAvg)
        {
            return Enum.GetValues<Type>().ToDictionary(t => t, type =>
            {
                int lastTurn = LastSeenTurn(type) ?? 0;
                double mult = lastTurn > 0 ? 1 : 1.3;
                mult *= 1.3 - lastTurn / ((double)Game.Turn + 16.9);
                int diff = Game.Turn - lastTurn + 1;
                const int turns = 13;
                if (diff < turns)
                {
                    double m = diff / (double)turns;
                    mult *= m * m;
                }

                int last = GetLast(type);
                bool hasType = last > 0;
                mult *= (_researchLast + Game.Consts.ResearchFactor) / (last + Game.Consts.ResearchFactor);

                if (!hasType)
                {
                    int min = _minResearch[type];
                    double minMult = (_researchLast - min) * 16.9 / (min + _minResearch.Values.Average() + Game.Consts.ResearchFactor);
                    if (minMult > 0)
                        minMult = Math.Sqrt(minMult);
                    mult *= minMult;
                }

                if (IsUpgradeOnly(type, last) && (hasType || GetAllUnlocks(type).All(t => IsUpgradeOnly(t, GetLast(t)))))
                {
                    double upgMult = (_researchLast - last) / Game.Consts.ResearchFactor;
                    upgMult = Math.Pow(upgMult, upgMult > 1 ? .39 : .78);
                    mult *= upgMult;
                }

                int progress = GetProgress(type);
                mult *= Math.Sqrt((nextAvg + progress) / nextAvg);

                return Game.Rand.Round(byte.MaxValue * mult);
            }).Where(p => p.Value > 0).ToDictionary(p => p.Key, p => p.Value);
        }

        private void GetCostParams(int excess, int previous, out double nextAvg, out double nextDev, out double nextOE, out double nextMin)
        {
            //consts?
            double mult = (1 - Math.Pow(previous / (double)_researchLast, _researchLast / Game.Consts.ResearchFactor));
            if (IsUpgradeOnly(Researching, previous))
                mult *= .52;
            else if (previous > 0 && IsMech(Researching))
                mult *= .78;
            double padding = Consts.CoreResearch * 2.1;
            mult *= ((_researchLast + _progress.Values.Sum() + padding) / (1.0 + Game.Turn) + padding) / (26 + Game.Turn / 11.7 + padding);
            nextAvg = GetNext(_nextAvg) * mult;
            this._nextAvg += nextAvg;

            if (IsMech(Researching))
                nextAvg *= 1.69;

            double devDiv = Math.Pow(_researchLast + nextAvg, .21);
            nextDev = 1.04 / devDiv;
            nextOE = 1.69 / devDiv / devDiv;

            nextMin = 1 + Math.Max(excess, 0);
            nextMin = Game.Rand.GaussianOE(nextMin * 1.3 + 26, .13, .13, nextMin);

            nextAvg += padding;
            nextAvg = (GetNext(_researchLast) + nextAvg) / 2.0;
            nextAvg = Game.Rand.GaussianOE(nextAvg, nextDev * 2.1, nextOE * 1.3, nextAvg > nextMin ? nextMin : 1);
            nextAvg = (_researchLast + nextAvg + _nextAvg) / 2.0 - _researchLast;
            if (nextAvg < 1)
                nextAvg = 1;
        }
        private static bool IsUpgradeOnly(Type type, int previous)
        {
            return (previous > 0 && !IsMech(type)) || UpgradeOnly.Contains(type);
        }
        private int CalcCost(Type type, double nextAvg, double nextDev, double nextOE, double nextMin, int excess)
        {
            int last = GetLast(type);
            double mult = (last + GetNext(last)) / (_researchLast + nextAvg);
            mult = 1 + mult * mult;

            double typeCost = (double)type / _avgTypeCost;
            mult *= typeCost;

            typeCost = typeCost > 1 ? 1 + (1.69 * (typeCost - 1) * (typeCost + 1.69)) : typeCost;
            int Add() => Game.Rand.GaussianOEInt(13 * (mult + typeCost), .26, 1 - typeCost / (typeCost + 6.5));

            nextAvg = nextAvg * mult + Add();

            double progress = _progress[type];
            int min = Game.Rand.Round(nextMin + progress);

            int amt;
            if (nextAvg > min)
                amt = Game.Rand.GaussianOEInt(nextAvg, nextDev, nextOE, min);
            else
                amt = min + Add();

            int lastCost = LastSeenCost(type) ?? -1;
            if (lastCost > 0)
            {
                if (lastCost < min)
                    lastCost = Game.Rand.RangeInt(Game.Rand.Round(lastCost + progress + excess), min);
                amt = Game.Rand.RangeInt(amt, lastCost);
            }

            return amt;
        }
        private double GetNext(double v) => GetNext(Game.Consts, v);
        internal static double GetNext(Consts consts, double v) => Math.Pow(v * consts.ResearchNextMult + consts.ResearchNextAdd, consts.ResearchNextPow);

        public bool HasType(Type research)
        {
            return GetLast(research) > 0;
        }

        public int GetBlueprintLevel()
        {
            return Game.Rand.RangeInt((_blueprints.Max(b => (int?)b.ResearchLevel) ?? 0) + 1, GetTotalLevel() - 1);
        }
        public int GetTotalLevel()
        {
            return _researchLast;
        }
        Type IResearch.GetType()
        {
            return _researching;
        }
        public int GetMinCost() => Game.Rand.Round(Math.Pow(GetTotalLevel() + Game.Consts.MinCostPlayerAdd, Game.Consts.MinCostPlayerPow));
        public int GetMaxCost() => Game.Rand.Round(Math.Pow(GetTotalLevel() + Game.Consts.MaxCostPlayerAdd, Game.Consts.MaxCostPlayerPow)) + Game.Consts.MaxCostPlayerAddtl;
        public bool MakeType(Type type)
        {
            double totalPow, typePow;
            switch (type)
            {
                case Type.MechShields:
                case Type.MechLasers:
                    totalPow = .13;
                    typePow = .91;
                    break;
                case Type.MechRange:
                case Type.MechEnergyWeapons:
                    totalPow = .39;
                    typePow = .65;
                    break;
                case Type.MechArmor:
                case Type.MechExplosives:
                    totalPow = 1.3;
                    typePow = .52;
                    break;
                default: throw new Exception();
            }

            double chance = .65;
            chance *= Math.Pow(GetTotalLevel() / (GetTotalLevel() + Game.Consts.ResearchFactor), totalPow);
            chance *= Math.Pow(GetLast(type) / (double)GetTotalLevel(), typePow);

            return HasType(type) && Game.Rand.Bool(chance);
        }
        public double GetMult(Type type, double pow)
        {
            return Math.Pow(GetResearchMult(Game.Consts, GetTotalLevel()) * GetResearchMult(Game.Consts, GetLast(type)), pow / 2.0);
        }

        private static ReadOnlyDictionary<Type, int> CalcMinResearch(Game game)
        {
            Dictionary<Type, int> retVal = [];
            HashSet<Type> all = [.. Enum.GetValues<Type>()];

            double research = 0;//StartResearch;
            double dev = Math.E * _avgTypeCost / (double)all.Min();
            double count = all.Count;
            while (all.Any())
            {
                Type type = Game.Rand.SelectValue(all.Where(t1 => Dependencies[t1].All(t2 => retVal.ContainsKey(t2))),
                    type => Game.Rand.Round(count / (Math.Sqrt(count) + GetAllDependencies(type).Count))
                        + (KeyTechs.Contains(type) ? 2 : 1));
                all.Remove(type);
                research = GetResearch(research, (double)type);
                int min = 0;
                if (GetAllDependencies(type).Count > (IsMech(type) ? 2 : 3))
                {
                    min = Game.Rand.GaussianCappedInt(research, dev / Math.Sqrt(research));
                    if (KeyTechs.Contains(type))
                        min = Game.Rand.Round(Math.Pow(min, .91));
                }
                else
                    Debug.WriteLine($"Early type: {type}");
                retVal.Add(type, min);
            }

            var sort = retVal.OrderBy(p => p.Value);

            //run through each end tech twice to bias towards high side; anything locked behind end techs just once
            IEnumerable<Type> endTechs = EndTechs.Concat(EndTechs).Concat(Enum.GetValues<Type>().Where(t => GetAllDependencies(t).Any(d => EndTechs.Contains(d))));
            foreach (Type end in Game.Rand.Iterate(endTechs))
            {
                research = Game.Rand.Range(research, GetResearch(research, Game.Rand.Range((double)_avgTypeCost, (double)end)));
                retVal[end] = Game.Rand.RangeInt(retVal[end], Game.Rand.Round(research));
            }

            return retVal.AsReadOnly();

            //TODO: const
            double GetResearch(double research, double type) =>
                research + .78 * GetNext(game.Consts, research) * type / _avgTypeCost;
        }

        public static IEnumerable<Type> GetUnlocks(Type selected)
        {
            return GetUnlocks(selected, GetDependencies);
        }
        public static IEnumerable<Type> GetAllUnlocks(Type selected)
        {
            return GetUnlocks(selected, GetAllDependencies);
        }
        private static IEnumerable<Type> GetUnlocks(Type selected, Func<Type, HashSet<Type>> GetDependencies)
        {
            return Enum.GetValues<Type>().Where(t => GetDependencies(t).Contains(selected));
        }
        public static HashSet<Type> GetDependencies(Type type)
        {
            HashSet<Type> allDependencies = GetAllDependencies(type);
            allDependencies.RemoveWhere(a => allDependencies.Any(b => GetAllDependencies(b).Contains(a)));
            return allDependencies;
        }
        public static HashSet<Type> GetAllDependencies(Type type)
        {
            HashSet<Type> allDependencies = [.. Dependencies[type]];
            foreach (Type a in allDependencies.ToArray())
                foreach (Type b in GetAllDependencies(a))
                    allDependencies.Add(b);
            return allDependencies;
        }

        //only researched once
        public static readonly Type[] NoUpgrades = [ Type.Mech, Type.Constructor, Type.Turret, Type.Factory, Type.Outpost,
            Type.Disband, Type.ReplaceBuildings, Type.OutpostAttack, Type.OutpostRepair,
            Type.OutpostArmor, Type.CoreArmor, Type.FactoryShields, Type.ConstructorProtection,
            Type.LaserTurret, Type.TurretShields, Type.TurretAutoRepair, Type.MechUpgrades,
            Type.FactoryAutoRepair, Type.BuildingAutoRepair, Type.BurnMass, Type.ScrapResearch, Type.FabricateMass, ];
        //causes less research cost progression
        public static readonly Type[] UpgradeOnly = [ Type.ConstructorCost, Type.ConstructorMove, // Type.FactoryRepair,
            Type.MissileCost, Type.MissileRange, //Type.TurretRange, Type.TurretAttack, Type.TurretDefense, 
            Type.BuildingCost, Type.BuildingDefense, Type.ResearchChoices, Type.ExtractorValue, ]; //Type.CombineMechs, 
        //pushes down min research requirement
        public static readonly HashSet<Type> KeyTechs = [ Type.TurretRange, Type.ConstructorDefense, Type.ConstructorMove,
            Type.Factory, Type.FactoryRepair, Type.BuildingAutoRepair, Type.ReplaceBuildings, Type.OutpostArmor,
            Type.MechArmor, Type.MechUpgrades, Type.CombineMechs, ];
        //pushes up min research requirement
        public static readonly Type[] EndTechs = [Type.AmbientGenerator, Type.ExtractorValue, Type.RepairDrone, Type.Missile,];

        //public static readonly Dictionary<Type, Type[,]> Dependencies = new()
        //{
        //    { Type.Mech, new Type[,] { } },
        //    { Type.CoreShields, new Type[,]          { { Type.Mech, Type.OptionA1 }, { Type.OptionB1, Type.OptionB2 }, } },
        //    { Type.Constructor, new Type[,]          { { Type.CoreShields, }, } }, 

        //Early type: Mech
        //Early type: CoreDefense
        //Early type: Outpost
        //Early type: MechVision
        //Early type: MechShields
        //Early type: MechAttack
        //Early type: OutpostRepair
        //Early type: Constructor
        //Early type: ConstructorCost
        //Early type: BuildingDefense

        public static readonly Dictionary<Type, Type[]> Dependencies = new()
        {
            { Type.Mech, [] },
            { Type.CoreDefense, new Type[]          { Type.Mech, } },
            { Type.Constructor, new Type[]          { Type.CoreDefense, } },
            { Type.Outpost, new Type[]              { Type.CoreDefense, } },
            { Type.OutpostAttack, new Type[]        { Type.Outpost, Type.MechAttack, } }, //quick
            { Type.Turret, new Type[]               { Type.Outpost, Type.OutpostAttack, } }, //Type.MechRange
            { Type.OutpostRepair, new Type[]        { Type.Outpost, } }, //quick
            { Type.Factory, new Type[]              { Type.Outpost, Type.OutpostRepair, Type.Constructor, } },

            { Type.MechVision, new Type[]           { Type.Mech, } },
            { Type.MechShields, new Type[]          { Type.Mech, Type.MechVision, } },
            { Type.MechMove, new Type[]             { Type.Mech, Type.MechShields, } },
            { Type.MechUpgrades, new Type[]         { Type.Mech, Type.MechMove, } },
            { Type.MechDefense, new Type[]          { Type.Mech, Type.MechShields, } },
            { Type.MechArmor, new Type[]            { Type.Mech, Type.MechDefense, } },
            { Type.MechResilience, new Type[]       { Type.Mech, Type.MechArmor, } },
            { Type.MechAttack, new Type[]           { Type.Mech, Type.MechVision, } },
            { Type.MechEnergyWeapons, new Type[]    { Type.Mech, Type.MechAttack, } },
            { Type.MechRange, new Type[]            { Type.Mech, Type.MechAttack, Type.MechUpgrades, } },
            { Type.MechLasers, new Type[]           { Type.Mech, Type.MechRange, Type.MechEnergyWeapons, } },
            { Type.MechExplosives, new Type[]       { Type.Mech, Type.MechRange, Type.MechResilience, } },
            { Type.CombineMechs, new Type[]         { Type.Mech, Type.MechLasers, Type.MechExplosives, } },

            { Type.TurretAttack, new Type[]         { Type.Turret,Type.Disband, Type.MechAttack, } }, //delay
            { Type.TurretRange, new Type[]          { Type.Turret, Type.TurretAttack, Type.ReplaceBuildings, Type.MechRange, } },
            { Type.LaserTurret, new Type[]          { Type.Turret, Type.TurretRange, Type.MechArmor, Type.MechLasers, } },
            //{ Type.TurretExplosives, new Type[]     { Type.Turret, Type.TurretRange, Type.MechExplosives } }, //end
            { Type.TurretShields, new Type[]        { Type.Turret, Type.MechShields, } },
            { Type.TurretDefense, new Type[]        { Type.Turret, Type.TurretShields, Type.Disband, Type.MechDefense, } }, 
            //{ Type.TurretArmor, new Type[]          { Type.Turret, Type.TurretDefense, Type.OutpostArmor, Type.CoreArmor } },
            { Type.TurretAutoRepair, new Type[]     { Type.Turret, Type.TurretDefense, Type.FactoryAutoRepair, } },

            { Type.ConstructorCost, new Type[]      { Type.Constructor, } }, //quick
            { Type.ConstructorDefense, new Type[]   { Type.Constructor, Type.ConstructorCost, Type.MechDefense, } },
            { Type.ConstructorMove, new Type[]      { Type.Constructor, Type.ConstructorCost, Type.MechMove, } }, // Type.ConstructorDefense, 
            { Type.ConstructorProtection, new Type[]   { Type.Constructor, Type.ConstructorDefense, Type.ConstructorMove, Type.MechArmor, } },
            { Type.RepairDrone, new Type[]          { Type.Constructor, Type.ConstructorProtection, Type.TurretAutoRepair, } }, //end

            { Type.FactoryRepair, new Type[]        { Type.Factory, } },
            { Type.FactoryShields, new Type[]       { Type.Factory, Type.ConstructorDefense, Type.OutpostArmor, } },
            { Type.FactoryAutoRepair, new Type[]    { Type.Factory, Type.FactoryRepair, Type.BuildingAutoRepair, } },
            { Type.Missile, new Type[]              { Type.Factory, Type.FactoryShields, Type.FactoryAutoRepair, Type.TurretRange, Type.ResearchChoices, Type.CombineMechs, } },
            { Type.MissileCost, new Type[]          { Type.Factory, Type.Missile, } }, //end
            { Type.MissileRange, new Type[]         { Type.Factory, Type.Missile, } }, //end
            
            { Type.BuildingDefense, new Type[]      { Type.Constructor, } }, //quick
            { Type.BuildingAutoRepair, new Type[]   { Type.BuildingDefense, Type.Outpost, } },
            { Type.OutpostArmor, new Type[]         { Type.Outpost, Type.MechArmor, } },
            { Type.BuildingCost, new Type[]         { Type.BuildingDefense, Type.Turret, Type.Factory, } },
            { Type.CoreArmor, new Type[]            { Type.FactoryShields, Type.BuildingCost, Type.CoreDefense, } },
            { Type.Disband, new Type[]              { Type.Factory, } }, //quick
            { Type.ReplaceBuildings, new Type[]     { Type.Disband, Type.BuildingCost, Type.Turret, } },
            { Type.AmbientGenerator, new Type[]     { Type.CoreArmor, Type.ReplaceBuildings, Type.LaserTurret, } }, //end
            { Type.ScrapResearch, new Type[]        { Type.Turret, } },
            { Type.BurnMass, new Type[]             { Type.Factory, } },
            { Type.ResearchChoices, new Type[]      { Type.ScrapResearch, Type.BurnMass, } },
            { Type.FabricateMass, new Type[]        { Type.ResearchChoices, Type.FactoryAutoRepair, } },
            { Type.ExtractorValue, new Type[]       { Type.CoreArmor, Type.FabricateMass, } }, //end
            
            //Type.BuildingResilience - not extractor??
            // Constructor resilience ?
        };

        public static bool IsMech(Type type) => (type != Type.Mech && type.ToString().StartsWith("Mech"))
            || type == Type.CombineMechs;

        private const double _avgTypeCost = (double)Type.Mech;
        //int value is used as relative cost
        public enum Type
        {
            CoreDefense = 100,
            Outpost = 150,
            Mech = 169,
            Constructor = 200,
            Turret = 230,
            Factory = 300, //key
            LaserTurret = 330,

            MechEnergyWeapons = 102,
            MechShields = 105,
            MechResilience = 111,
            MechVision = 114,
            MechAttack = 118,
            MechDefense = 121,
            MechLasers = 129,
            MechMove = 133,
            MechRange = 137,
            MechArmor = 146, //key
            MechExplosives = 149,
            MechUpgrades = 197, //key
            CombineMechs = 248, //key

            OutpostAttack = 80, //quick
            TurretShields = 110,
            TurretRange = 120, //key
            OutpostArmor = 130, //key
            TurretDefense = 160,
            //TurretExplosives = 170, //end
            TurretAttack = 180, //delay
            //TurretArmor = 190, //delay
            TurretAutoRepair = 240,

            ConstructorDefense = 125, //key
            ConstructorCost = 225, //quick
            ConstructorMove = 325, //key
            ConstructorProtection = 425,
            RepairDrone = 450, //end

            OutpostRepair = 91, //quick
            MissileCost = 104, //end
            FactoryShields = 143,
            MissileRange = 208, //end
            FactoryAutoRepair = 221,
            FactoryRepair = 234, //key
            Missile = 350,

            Disband = 95, //quick
            BuildingDefense = 115, //quick
            ReplaceBuildings = 135, //key
            FabricateMass = 155,
            ResearchChoices = 165,
            ScrapResearch = 175,
            BurnMass = 185,
            BuildingCost = 215, //delay
            CoreArmor = 255,
            BuildingAutoRepair = 265, //key
            AmbientGenerator = 400, //end   
            ExtractorValue = 500, //end   
        }
    }
}
