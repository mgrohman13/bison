using ClassLibrary1.Pieces;
using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Terrain;
using MattUtil;
using System;
using System.Runtime.Serialization;
using static ClassLibrary1.Map.Map;
using DefenseType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.DefenseType;

namespace ClassLibrary1
{
    [Serializable]
    [DataContract(IsReference = true)]
    public class Consts
    {
        internal const double MAX_ROUND = MTRandom.DOUBLE_DIV / MTRandom.DOUBLE_DIV_1;

        //internal readonly double Scale;
        internal readonly double PathMinSeparation, PathWidth, PathWidthMin, EnforcePathDist, FeatureDist, FeatureMin, NoiseDistance;
        internal readonly double CaveDistance, CaveMinDist, CaveSize, CavePathWidth;
        internal readonly double TreasureDiv;

        public readonly double ElevationDensity, ElevationMaxEffectDist, ElevationHeight;

        internal readonly double ResearchFactor;
        internal readonly int CombineResearchBuffer, ExploreForResearch, StartResources;

        internal readonly double DifficultySetting, EnemyStartEnergy, ExploreEnergy, EnemyIncomeMatchFactor, EnergyBalanceMult,
            EnemyEnergy, EnemyEnergyRampTurns, EnemyUnlockTurns, EnemyTreasureMatch, DifficultyIncTurns, EnemyResearchAdjust;
        internal readonly double DifficultyEnergyPow, DifficultyResearchPow, DifficultyAIPow, AgressionTurns;
        internal readonly double SpawnEnergyDiv, SpawnTurnAdd, SpawnTurnDiv, SpawnNeg;
        internal readonly double PortalSpawnTime, SpawnStrMult, PortalCost, PortalExitDef, PortalEntranceDef,
            PortalDecayRate, PortalRewardPct, PortalLoan, PortalMinDist, PortalIncomeDiv;

        internal readonly double MoveDev, MoveLimitPow, MoveIncCost, MoveMaxCost, MoveLimitCost;

        public const double CoreEnergy = 550, CoreMass = 350, CoreResearch = 25; //energy -> 650?
        internal readonly double CoreEnergyLow, CoreEnergyMid, CoreEnergyHigh, CoreExtractTurns, IncomeDevAdd, IncomeDevDiv;

        internal readonly double StorageLossPow, StorageLossMult, StorageLossEnergy, StorageLossMass;

        internal readonly double DroneCost, DroneMassCostMult, DroneRefund;

        internal readonly double ResourceAvgDist, ResourceDistAdd, ResourceDistDiv, ResourceDistPow, ResourceSustainValuePow,
            ExtractTurns, ExtractPow, ExtractSustainPow, ExtractorSustainCostPow, ExtractorResilienceCostPow, ExtractorHitsPow, ExtractorMin, FoundationAmt;

        internal readonly double PoolFoundation, PoolArtifact, PoolBiomass, PoolMetal;
        internal readonly double BiomassEnergyInc, BiomassSustain, BiomassResearchDiv, BiomassResearchPow,
            MetalMassInc, MetalSustain, MetalEnergyUpkDiv, ArtifactResearchInc, ArtifactSustain, ArtifactMassIncDiv, ArtifactEnergyUpkMult;
        internal readonly double ExtractorCostPow, ExtractorResilience, BiomassExtractorEnergyCost, BiomassExtractorMassCost,
            MetalExtractorEnergyCost, MetalExtractorMassCost, ArtifactExtractorEnergyCost, ArtifactExtractorMassCost;
        internal readonly double ResearchNextMult, ResearchNextAdd, ResearchNextPow;

        internal readonly double GeneratorEnergyInc, GeneratorResearchUpk, GeneratorEnergyCost, GeneratorMassCost;

        public readonly int EnergyPerFabricateMass, BurnMassPerEnergy, MassForScrapResearch;
        public readonly double BaseConstructorUpkeep, BaseDroneUpkeep, BaseMechUpkeep;

        internal readonly double EnergyPerMove, EnergyPerAttack, EnergyPerShield, MassPerArmor, RegenCostPassiveDiv;

        internal readonly double MechCostMult, MechCostPow, EnergyMassRatio, TurretCost;

        internal readonly int MinCostMin, MaxCostEnemyAddtl, MaxCostPlayerAddtl;
        internal readonly double MinCostPlayerAdd, MinCostPlayerPow, MaxCostPlayerAdd, MaxCostPlayerPow,
            MinCostEnemyAdd, MinCostEnemyPow, MaxCostEnemyAdd, MaxCostEnemyPow, BPUpgCostMin, BPUpgCostMax;

        internal readonly double CostAttMoveDiv, CostAttMovePow, CostVisionAdd, CostVisionMult, CostResilienceHitsPow, // CostResilienceHitsMult,
            CostReloadPow, CostResiliencePow, CostRangePow, CostMoveAdd, CostMoveMult, CostMovePow, CostStatsMult;

        internal readonly double MissileCostMult, MissileEnergyCostRatio, MissileHitRefundPct, MissileScrapRefund, MissileAttImmobileMult, MissileAttMaxMult;

        internal readonly double DisbandValue, RepairableDropValue, RepairCost, PassiveRepairCost, EnergyRepairDiv, UpgRefundValue;
        internal readonly int AutoRepair;

        internal readonly double MassPerResearchConversion, GeneratorConstValue;

        internal double EnergyPerResearchConversion => MassPerResearchConversion * EnergyMassRatio;

        //internal readonly double EnergyPerResearchConversion = MassPerResearchConversion * EnergyMassRatio;

        public Consts()
        {
            double Rand(double avg, double div = 1, double cap = .39) => RandCap(avg, Math.Pow(div, .91), avg
                * Game.Rand.GaussianCapped(cap, Dev(div), Math.Max(2 * cap - 1, 0)));
            double RandCap(double avg, double div = 1, double cap = 0) => Game.Rand.GaussianCapped(avg, Dev(div), cap);
            double Dev(double div) => Game.Rand.GaussianOE(.13 / div, .169, .065);

            EnergyPerFabricateMass = 10;
            BurnMassPerEnergy = 2;
            MassForScrapResearch = 5; //inverted value from the other two

            double researchFactor = 780 * Math.E;
            ResearchFactor = Rand(researchFactor, div: 4, cap: .91);
            EnergyMassRatio = RandCap(1.69, div: 5, cap: 1);
            researchFactor = Math.Sqrt(researchFactor / ResearchFactor);
            MassPerResearchConversion = Rand(researchFactor * MassForScrapResearch * Math.Sqrt(EnergyPerFabricateMass * BurnMassPerEnergy), div: 4, cap: .91);

            BaseConstructorUpkeep = 3;
            BaseDroneUpkeep = 2;
            BaseMechUpkeep = 1;

            EnergyPerMove = 1 / 3.0;
            EnergyPerShield = 1;
            EnergyPerAttack = EnergyPerShield / 2.0;
            MassPerArmor = EnergyPerShield / 2.0;
            RegenCostPassiveDiv = 2;

            MechCostPow = Rand(.65, div: 3, cap: .78);
            double mechCostMult = 1040 * (1 + EnergyMassRatio) / Math.Pow(13000, MechCostPow);
            MechCostMult = Rand(mechCostMult, div: 2, cap: .65);  //5.9254650421087161434493828642391 
            mechCostMult = Math.Sqrt(MechCostMult / mechCostMult);

            MinCostMin = Game.Rand.Round(Rand(390));

            MinCostPlayerAdd = Rand(.91 * ResearchFactor, div: 2, cap: .52);
            MaxCostPlayerAdd = Rand(1.69 * ResearchFactor, div: 2, cap: .52);
            MinCostEnemyAdd = Rand(1.3 * ResearchFactor, div: 2, cap: .52);
            MaxCostEnemyAdd = Rand(.39 * ResearchFactor, div: 2, cap: .52);

            MinCostPlayerPow = Rand(.78 * mechCostMult, div: 3);
            MaxCostPlayerPow = RandCap(.91 * mechCostMult, div: 3, cap: MinCostPlayerPow);
            MinCostEnemyPow = Rand(.65 * mechCostMult, div: 3);
            MaxCostEnemyPow = RandCap(1.04 * mechCostMult, div: 3, cap: MinCostEnemyPow);

            double GetMaxCostAddtl(double minAdd, double minPow, double maxAdd, double maxPow) =>
                13 + MinCostMin + Math.Max(-MinCostMin, Math.Pow(minAdd, minPow) - Math.Pow(maxAdd, maxPow));
            double maxCostAddtl = GetMaxCostAddtl(MinCostPlayerAdd, MinCostPlayerPow, MaxCostPlayerAdd, MaxCostPlayerPow);
            MaxCostPlayerAddtl = Game.Rand.Round(Rand(maxCostAddtl));
            maxCostAddtl = GetMaxCostAddtl(MinCostEnemyAdd, MinCostEnemyPow, MaxCostEnemyAdd, MaxCostEnemyPow);
            MaxCostEnemyAddtl = Game.Rand.Round(Rand(maxCostAddtl));

            BPUpgCostMin = Rand(.52);
            BPUpgCostMax = RandCap(2, Game.Rand.Range(1, BPUpgCostMin));

            CombineResearchBuffer = Game.Rand.Round(Rand(ResearchFactor * .78, cap: .78));
            TurretCost = Rand(1.3 / Math.Max(1 / mechCostMult, Math.Sqrt(mechCostMult)), div: 3, cap: .91);

            CostAttMoveDiv = Rand(3.9, div: 2, cap: .52);
            CostAttMovePow = Rand(.21, div: 3, cap: .65);
            CostVisionAdd = Rand(6.5, cap: .39);
            CostVisionMult = Rand(3.9, div: 2, cap: .52);
            //CostResilienceHitsMult = Rand(.78, div: 2, cap: .52);
            CostReloadPow = RandCap(1.69, div: 3, cap: 1);
            CostResiliencePow = Rand(.104, div: 3, cap: .78);
            CostResilienceHitsPow = RandCap(.21 / CostResiliencePow, div: 4, cap: 1);
            CostRangePow = RandCap(1.13, div: 4, cap: 1);
            CostMoveAdd = Rand(3.9, cap: .39);
            CostMoveMult = Rand(6.5, div: 2, cap: .52);
            CostMovePow = RandCap(1.5, div: 4, cap: 1.3);
            CostStatsMult = Rand(2.1, div: 2, cap: .52);

            AutoRepair = 1;

            //swap UpgRefundValue<->DisbandValue and RepairCost<->PassiveRepairCost dependencies?
            double upgRefund = .78;
            UpgRefundValue = Rand(upgRefund, div: 3, cap: .78);
            upgRefund = Math.Sqrt(upgRefund / UpgRefundValue);
            double a = .065 * upgRefund;
            RepairableDropValue = Rand(a, div: 3, cap: .65);
            a = 1 / 3.0 * Math.Sqrt(a / RepairableDropValue) * upgRefund;
            DisbandValue = Rand(a, div: 4, cap: .78);
            a = .169 * Math.Sqrt(DisbandValue / a) / upgRefund;
            RepairCost = Rand(a, div: 5, cap: .91);
            a = Math.Sqrt(a / RepairCost);
            double passive = .91 * RepairCost * a;
            PassiveRepairCost = Rand(passive, div: 4, cap: .91);
            a = Math.Sqrt(PassiveRepairCost / passive) / a;
            EnergyRepairDiv = Rand(EnergyMassRatio / 1.3 * a, div: 4, cap: .78);

            const double scaleAvg = Math.E * .21; //0.57083918397639949942566036898406
            double scale = Rand(scaleAvg, div: 4, cap: .78);

            CaveMinDist = Rand(scale * 91);
            CaveDistance = RandCap(scale * 210, div: 3, cap: CaveMinDist);

            CaveSize = Rand(scale * 13);
            CavePathWidth = Rand(scale * 6.5);
            //CaveDistPow = Rand(1.13);

            PathWidthMin = Rand(Math.E, div: 2, cap: .65);
            PathWidth = RandCap(scale * 16.9, div: 3, cap: PathWidthMin);
            PathMinSeparation = Rand(scale * Math.PI * 1.3);
            EnforcePathDist = RandCap(Math.Sqrt(5), cap: 1);
            FeatureDist = Rand(scale * 260, div: 2);
            FeatureMin = Rand(FeatureDist / Math.PI);
            NoiseDistance = RandCap(CaveDistance / Math.Sqrt(scale), cap: FeatureMin);
            //ShapesDistance = Rand(CaveDistance * Math.PI);

            double treasure = scaleAvg * 13;
            TreasureDiv = Rand(treasure * Math.Sqrt(scale / scaleAvg), div: 3, cap: .78);
            //IslandVisionMult = 6.5;
            ExploreForResearch = Game.Rand.Round(RandCap(5 + 26 * treasure / TreasureDiv, div: 3, cap: 5));
            //TreasureSpacingChance = .5;

            ElevationDensity = Rand(scale * 26, div: 2);
            ElevationMaxEffectDist = Rand(Math.Sqrt(scale) * 39);
            ElevationHeight = Rand(Island.HEIGHT, div: 2, cap: .52);

            const double difficulty = Math.E / Math.PI;
            DifficultySetting = Rand(difficulty, div: 5, cap: .91);
            double difficultyMult = Math.Sqrt(difficulty / DifficultySetting);

            double enemy = 91 / Math.Sqrt(difficulty) / difficultyMult;
            DifficultyIncTurns = Rand(enemy, div: 4, cap: .91);
            enemy = 2600 * Math.Sqrt(DifficultyIncTurns / enemy) * difficultyMult;
            ExploreEnergy = Rand(enemy, div: 4, cap: .78);
            enemy = 5200 * Math.Sqrt(ExploreEnergy / enemy) / difficultyMult;
            EnemyIncomeMatchFactor = Rand(enemy, div: 4, cap: .78);
            enemy = 6500 * Math.Sqrt(EnemyIncomeMatchFactor / enemy) * difficultyMult;
            EnemyStartEnergy = Rand(enemy, div: 2, cap: .52);
            enemy = 78 * Math.Sqrt(enemy / EnemyStartEnergy) * difficultyMult;
            EnemyEnergy = Rand(enemy, div: 3, cap: .65);
            enemy = 104 * Math.Sqrt(EnemyEnergy / enemy) / difficultyMult;
            EnemyEnergyRampTurns = Rand(enemy, div: 2, cap: .52);
            enemy = 210 * Math.Sqrt(enemy / EnemyEnergyRampTurns) / difficultyMult;
            EnemyUnlockTurns = Rand(enemy, div: 2, cap: .65);
            enemy = .65 * Math.Sqrt(difficulty * EnemyUnlockTurns / enemy) * difficultyMult;
            EnemyTreasureMatch = Rand(enemy, div: 2, cap: .52);

            //TODO: continue balancing 
            DifficultyEnergyPow = Rand(.91, div: 4, cap: .78);
            DifficultyResearchPow = Rand(3.9 / Math.E, div: 5, cap: .91);

            EnergyBalanceMult = RandCap(1.5, div: 3, cap: 1);
            EnemyResearchAdjust = Rand(1.0 / 16.9, div: 2, cap: .39);

            DifficultyAIPow = Rand(.91);
            AgressionTurns = Rand(26, div: 2, cap: .65);

            SpawnEnergyDiv = Rand(169 * 169, div: 3, cap: .65);
            SpawnTurnAdd = Rand(13);
            SpawnTurnDiv = Rand(21, div: 2, cap: .52); //lower?  
            SpawnNeg = Rand(.26);
            SpawnStrMult = Rand(1.3, div: 4, cap: .65);

            PortalSpawnTime = Rand(39, div: 3);
            PortalCost = Rand(9.1, div: 3, cap: .65);
            PortalExitDef = Rand(390);
            PortalEntranceDef = Rand(169);
            PortalDecayRate = Rand(16.9, div: 3, cap: .52);
            PortalRewardPct = Rand(.39, div: 3, cap: .65);
            PortalLoan = Rand(3.9);
            PortalMinDist = Rand(Math.Sqrt(scale) * 78, div: 2, cap: .78);
            PortalIncomeDiv = Rand(3.9, div: 2, cap: .13);

            MoveDev = Rand(.013);
            MoveLimitPow = RandCap(1.3, div: 4, cap: 1);
            MoveLimitCost = RandCap(4, cap: 1);
            MoveMaxCost = RandCap(10, cap: MoveLimitCost);
            MoveIncCost = RandCap(25, cap: MoveMaxCost);

            CoreEnergyLow = Rand(260, div: 3, cap: .65);
            CoreEnergyMid = Rand(91, div: 3, cap: .65);
            CoreEnergyHigh = CoreEnergy - CoreEnergyMid - CoreEnergyLow; //199
            CoreExtractTurns = Rand(91, div: 4, cap: .91); //0.98901098901098901098901098901099

            StorageLossPow = Rand(.78, div: 4, cap: .78);
            StorageLossMult = Rand(.13, div: 3, cap: .65);
            StorageLossEnergy = Rand(65);
            StorageLossMass = Rand(169);

            IncomeDevAdd = Rand(.65, div: 2, cap: .39);
            IncomeDevDiv = Rand(65, div: 3, cap: .52);

            DroneCost = Rand(16.9, div: 4, cap: .78);
            DroneMassCostMult = RandCap(1.69, div: 3, cap: 1);
            DroneRefund = Rand(.65, div: 2, cap: .52);

            double resourceDist = 16.9;
            ResourceAvgDist = Rand(resourceDist, div: 4, cap: .91);
            resourceDist /= ResourceAvgDist;
            ResourceDistAdd = Rand(21);
            ResourceDistDiv = Rand(65);
            ResourceDistPow = Rand(.52);
            ResourceSustainValuePow = Rand(.26, div: 2);
            ExtractTurns = Rand(78, div: 5, cap: .91); //0.98717948717948717948717948717949
            ExtractSustainPow = Rand(.26, div: 3, cap: .65);
            ExtractorSustainCostPow = Rand(.65, div: 2, cap: .52);
            ExtractorResilienceCostPow = Rand(.065, div: 3, cap: .65);
            ExtractorHitsPow = Rand(.39, div: 2, cap: .78);
            //ExtractPow=x/(1-x) where x is desired exponent when sustain=1 
            //inverse: x=ExtractPow/(ExtractPow+1)
            ExtractPow = RandCap(3.5, div: 4, cap: 2); //x=0.77777777777777777777777777777778
            ExtractorMin = Rand(13, div: 2);

            double foundation = 11 / 3.0;
            PoolFoundation = Rand(foundation, div: 2, cap: .78);
            foundation = 1.5 * Math.Sqrt(foundation / PoolFoundation); // (Math.E + Math.PI) / 2.0; //~2.930
            FoundationAmt = RandCap(foundation, div: 3, cap: 1);

            const double artifactValue = 6.5;
            double artifact = Math.E / 1.3;
            PoolArtifact = Rand(artifact, div: 1, cap: .52);
            artifact = artifactValue * Math.Sqrt(artifact / PoolArtifact);
            ArtifactResearchInc = Rand(artifact, div: 2, cap: .65);
            artifact = ArtifactResearchInc / artifactValue;
            ArtifactExtractorMassCost = Rand(390 * artifact, div: 3, cap: .78);
            ArtifactExtractorEnergyCost = RandCap(900 * artifact, div: 4, cap: ArtifactExtractorMassCost);

            const double biomassValue = 117;
            double biomass = 3.9;
            PoolBiomass = Rand(biomass, div: 1, cap: .52);
            biomass = biomassValue * Math.Sqrt(biomass / PoolBiomass);
            BiomassEnergyInc = Rand(biomass, div: 2, cap: .65);
            biomass = BiomassEnergyInc / biomassValue;
            BiomassExtractorEnergyCost = Rand(700 * biomass, div: 3, cap: .78);
            BiomassExtractorMassCost = RandCap(910 * biomass, div: 4, cap: BiomassExtractorEnergyCost);

            const double metalValue = 39;
            double metal = 6;
            PoolMetal = Rand(metal, div: 1, cap: .52);
            metal = metalValue * Math.Sqrt(metal / PoolMetal);
            MetalMassInc = Rand(metal, div: 2, cap: .65);
            metal = MetalMassInc / metalValue;
            MetalExtractorMassCost = Rand(500 * metal, div: 3, cap: .78);
            MetalExtractorEnergyCost = RandCap(650 * metal, div: 4, cap: MetalExtractorMassCost);

            double startResources = 16.9 / Math.Pow(resourceDist * artifact * biomass * metal, 1.0 / 4);
            StartResources = Game.Rand.Round(Rand(startResources, div: 3, cap: .65));

            artifact *= PoolArtifact;
            biomass *= PoolBiomass;
            metal *= PoolMetal;
            double resourceAvg = (artifact + biomass + metal) / 3;

            artifact = Math.Sqrt(resourceAvg / artifact);
            ArtifactSustain = Rand(artifact * .91, div: 3);
            ArtifactMassIncDiv = Rand(2 / 3.0, div: 2, cap: .52);
            ArtifactEnergyUpkMult = 2.5;
            biomass = Math.Sqrt(resourceAvg / biomass);
            BiomassSustain = Rand(biomass * .78, div: 3);
            BiomassResearchDiv = Rand(10, div: 3, cap: .65);
            BiomassResearchPow = Rand(1 / 3.0, div: 4, cap: .78);
            metal = Math.Sqrt(resourceAvg / metal);
            MetalSustain = Rand(metal * 1.3, div: 3);
            MetalEnergyUpkDiv = 4;

            double poolMult = Rand(.65);
            PoolFoundation *= poolMult;
            PoolArtifact *= poolMult;
            PoolBiomass *= poolMult;
            PoolMetal *= poolMult;

            ResearchNextAdd = Rand(390, div: 2, cap: .52);
            ResearchNextPow = Rand(.65, div: 4, cap: .78);
            double researchNext = (Math.Pow(200, 1 / ResearchNextPow) - ResearchNextAdd) / 3900;
            ResearchNextMult = Rand(researchNext, div: 3, cap: .65);

            ExtractorCostPow = Rand(1.13, div: 4, cap: .78);
            ExtractorResilience = Rand(.3, div: 2, cap: .39);

            GeneratorEnergyInc = Rand(30, div: 5, cap: .91);
            GeneratorResearchUpk = .5;
            GeneratorEnergyCost = 280;
            GeneratorMassCost = 450;

            MissileHitRefundPct = Rand(.78, div: 3, cap: .78);
            MissileCostMult = Rand((1 - MissileHitRefundPct) / 2.1, div: 4, cap: .65);
            MissileEnergyCostRatio = Rand(2.0 / (3 * EnergyMassRatio + 2), div: 2);
            MissileScrapRefund = Rand((1 - MissileHitRefundPct) * .91 + MissileHitRefundPct * DisbandValue, div: 3, cap: .91);
            MissileAttImmobileMult = Rand((1 / Math.Sqrt(5)), div: 4, cap: .78);
            MissileAttMaxMult = RandCap(Math.Sqrt(2), div: 4, cap: 1);

            GeneratorConstValue = Rand(Math.Sqrt((EnergyPerResearchConversion) * (MassForScrapResearch / (double)BurnMassPerEnergy))
                * GeneratorResearchUpk, div: 4, cap: .91);
        }

        public static double StatValue(double stat)
        {
            if (stat < 0) throw new Exception();
            return (stat * stat + stat) / 2.0;
        }
        public static double StatValueInverse(double value)
        {
            if (value < 0) throw new Exception();
            return (Math.Sqrt(8 * value + 1) - 1) / 2.0;
        }
        //internal static double SumStats(IEnumerable<int> stats)
        //{
        //    return SumStats(stats.Select(s => (double)s));
        //}
        //internal static double SumStats(IEnumerable<double> stats)
        //{
        //    return StatValueInverse(stats.Sum(StatValue));
        //}
        internal double MoveValue(IMovable.Values? movable) =>
            Math.Pow(MoveValue(movable?.MoveInc ?? 0, movable?.MoveMax ?? 0, movable?.MoveLimit ?? 0), CostMovePow);
        internal double MoveValue(double moveInc, double moveMax, double moveLimit)
        {
            double move = MoveIncCost * moveInc / 1.0 + MoveMaxCost * moveMax / 2.0 + MoveLimitCost * moveLimit / 5.0;
            move /= MoveIncCost + MoveMaxCost + MoveLimitCost;
            return move;
        }

        public static float LimitedMove(IMovable movable, out bool limitMove)
        {
            if (movable == null)
            {
                limitMove = false;
                return 0;
            }
            limitMove = movable.MoveCur + movable.MoveInc > movable.MoveMax;
            return (float)(limitMove ? movable.MoveCur + movable.MoveInc - movable.MoveMax : movable.MoveCur);
        }

        internal int Income(int cur, double income) => IncomeRounding(cur + Income(income));
        internal static int IncomeRounding(double avg)
        {
            const int divMult = 5;
            int div = 1 + Game.Rand.OEInt(1 / 2.0);
            if (Game.Rand.Bool())
                div = Game.Rand.WeightedInt(div * divMult, 1 - 1.0 / divMult / Math.Sqrt(div * divMult));
            else
                div = Game.Rand.RangeInt(0, div) * divMult;
            if (div < 1)
                div = Game.Rand.Bool() ? 1 : divMult;
            return Game.Rand.Round(avg / div) * div;
        }
        internal double Income(double income) => income + Game.Rand.Gaussian(IncomeDev(income));
        internal double IncomeDev(double income) => IncomeDevAdd + Math.Abs(income) / IncomeDevDiv;

        internal static double GetPct(double pct, double mult)
        {
            return 1 - Math.Pow(1 - pct, mult);
        }

        internal static bool CanRepair(Piece piece)
        {
            bool canRepair = (piece.GetBehavior<IKillable>()?.Defended != true)
                && (piece.GetBehavior<IMovable>()?.Moved != true)
                && (piece.GetBehavior<IAttacker>()?.Attacked != true)
                && (piece.GetBehavior<IMissileSilo>()?.Attacked != true)
                && (piece.GetBehavior<IBuilder>()?.Built != true);
            if (canRepair && piece.Side.Mass < 0)
            {
                if (piece.Side.IsEnemy)
                    throw new Exception();
                canRepair = false;
            }
            return canRepair;
        }
        internal static double GetRepairCost(Piece piece, double energy, double mass) =>
            (mass + energy / piece.Game.Consts.EnergyRepairDiv) * GetRepairMult(piece);
        internal static double GetRepairMult(Piece piece) =>
            piece.HasBehavior<IAttacker>() ? piece.Game.Consts.RepairCost : piece.Game.Consts.PassiveRepairCost;
        public static double GetDamagedValue(Piece piece, double value, double min) =>
            GetDamagedValue(piece, value, min, false);
        internal static double GetDamagedValue(Piece piece, double value, double min, bool sqrt)
        {
            IKillable killable = piece.GetBehavior<IKillable>();
            double resilience = killable.Resilience;
            if (sqrt)
                resilience = Math.Sqrt(resilience);
            return min + (value - min)
                * Math.Pow(StatValue(killable.Hits.DefenseCur) / StatValue(killable.Hits.DefenseMax), (1 - resilience) / 2.0);
        }
        internal static int ModAtt(int att, int mod) => att + (att > 0 ? mod : 0);

        internal double IncDefense(bool doEndTurn, DefenseType type, bool isAttacker, int cur, int max, double repairAmt, ref double energyUpk, ref double massUpk)
        {
            double newValue = cur;
            double regen = CombatTypes.GetRegen(type, repairAmt);
            if (regen > 0)
            {
                double costMult = CombatTypes.GetRegenCostMult(this, type, isAttacker, out bool mass);
                double upkeep = 0;
                newValue = IncStatValue(doEndTurn, cur, max, regen, costMult, ref upkeep);
                if (mass)
                    massUpk += upkeep;
                else
                    energyUpk += upkeep;
            }
            return newValue;
        }
        internal static double IncStatValue(bool doEndTurn, int cur, int max, double regen, double upkeepRate, ref double upkeep)
        {
            double newValue = cur;
            if (cur < max)
            {
                newValue = Math.Min(max, cur + regen);
                if (doEndTurn)
                    newValue = Game.Rand.Round(newValue);
                upkeep += StatValueCost(cur, newValue, upkeepRate);
            }
            return newValue;
        }
        internal static double StatValueCost(double before, double after, double upkeepRate) =>
            (StatValue(after) - StatValue(before)) * upkeepRate;

        internal static double IncValueWithMaxLimit(double cur, double inc, double dev, double max, double limit, double pow, bool rand)
        {
            double start = cur;
            if (inc > 0)
            {
                double startMax = Math.Max(cur, max);

                if (rand)
                    inc = Game.Rand.GaussianCapped(inc, dev);
                cur += inc;

                double extra = cur - startMax;
                if (extra > 0)
                {
                    limit -= startMax;
                    double mult = limit / (limit + max);
                    extra *= Math.Pow(mult, pow);
                    extra += startMax;

                    cur = extra;
                }
            }
            return cur - start;
        }

        internal double MapDistMult(Tile tile, double mapSize) =>
            MapDistMult(Tile.GetDistanceD(tile.LocationD, new(0, 0)), mapSize);
        internal double MapDistMult(double dist, double mapSize)
        {
            dist -= mapSize + CaveSize;
            return dist > 0 ? 1 / Math.Pow(13, dist / CaveSize) : 1;
        }
    }
}
