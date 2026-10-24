using ClassLibrary1.Pieces.Players;
using MattUtil;
using System;
using System.Runtime.Serialization;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace ClassLibrary1.Pieces.Terrain
{
    [Serializable]
    [DataContract(IsReference = true)]
    public abstract class Resource : Piece, IIncome
    {
        public readonly double Sustain;
        public readonly double Resilience;
        protected readonly double _energyMult, _massMult, _rounding;

        private double _value;
        public double Value => _value;
        public double GetValue(Extractor extractor, double valueMult) => Consts.GetDamagedValue(extractor, this.Value * valueMult, 0);

        internal double Rounding => _rounding;

        internal Resource(Tile tile, double baseValue, double sustainMult, bool limit = false)
            : base(null, tile)
        {
            Consts consts = tile.Map.Game.Consts;

            double distMult = Math.Pow((tile.GetDistance(0, 0) + consts.ResourceDistAdd) / consts.ResourceDistDiv, consts.ResourceDistPow);
            while (distMult > 1 && Game.Rand.Bool())
                distMult = Math.Sqrt(distMult);
            if (limit)
                distMult = Math.Sqrt(distMult);

            double extra = 2.1;
            extra = Math.Sqrt(baseValue + extra * extra) - extra;
            double oeDiv = limit ? extra : 1;
            baseValue *= distMult;
            double value = Game.Rand.GaussianOE(baseValue, .21, .26 / oeDiv);
            value += extra;
            if (Game.Rand.GaussianCapped(value, .26) > Game.Rand.GaussianCapped(52, .26))
                value = Consts.IncomeRounding(value);
            else if (Game.Rand.Bool())
                value = Game.Rand.Round(value);
            if (Game.Rand.Next(13) == 0)
                value += Game.Rand.Gaussian();
            double min = 1 + Game.Rand.DoubleHalf();
            if (value < min)
                value = min;

            sustainMult *= Math.Pow(baseValue / value, consts.ResourceSustainValuePow);
            double sustain = Game.Rand.GaussianOE(sustainMult, .39, .26, .05);
            if (Game.Rand.Bool(.91 * sustain / (sustain + 1)))
            {
                double mult = Game.Rand.Next(sustain > 1 ? 2 : 3) == 0 ? 10 : 20;
                sustain = Game.Rand.Round(sustain * mult) / mult;
                const double offset = .01;
                sustain += Game.Rand.Range(1.0, 3.0) * offset / 2.0 - offset;
            }
            this.Sustain = sustain;

            double resilience = consts.ExtractorResilience;
            if (resilience > .5)
                throw new Exception();
            this.Resilience = Game.Rand.Bool() ? Game.Rand.Weighted(resilience) : Game.Rand.Bool()
                ? Game.Rand.GaussianCapped(resilience, Game.Rand.DoubleFull(.169)) : Game.Rand.DoubleFull(resilience);

            this._energyMult = Game.Rand.GaussianOE(1, .065, .021);
            this._massMult = Game.Rand.GaussianOE(Math.Sqrt(1 / this._energyMult), .039, .013);
            this._rounding = Game.Rand.NextDouble();
            this._value = value;
        }

        public void GetIncome(out double energyInc, out double massInc, out double researchInc) =>
            GenerateResources(Value, out energyInc, out massInc, out researchInc); //not using valueMult - values will increase when building extractor
        internal void GenerateResources(Extractor extractor, double valueMult, out double energyInc, out double massInc, out double researchInc) =>
            GenerateResources(GetValue(extractor, valueMult), out energyInc, out massInc, out researchInc);
        protected abstract void GenerateResources(double value, out double energyInc, out double massInc, out double researchInc);

        internal void Extract(Extractor extractor, double valueMult, double sustainMult)
        {
            sustainMult *= Sustain;
            double pow = Game.Consts.ExtractPow / (Game.Consts.ExtractPow + Math.Pow(sustainMult, Game.Consts.ExtractSustainPow));
            double extract = Math.Pow(GetValue(extractor, valueMult) / sustainMult / Game.Consts.ExtractTurns + 1, pow) - 1;
            double cap = Math.Max(0, 2 * extract - this._value);
            this._value -= Game.Rand.GaussianCapped(extract, .13, cap);
        }

        protected void GetCost(double costMult, double inc, double baseEnergy, double baseMass, out int energy, out int mass)
        {
            double mult = Math.Sqrt(inc + 1) - 1;
            mult = Math.Pow((this.Value + mult) / (inc + mult), Game.Consts.ExtractorCostPow);
            mult *= Math.Pow(Sustain, Game.Consts.ExtractorSustainCostPow);
            mult *= Math.Pow(.39 + Resilience * 2, Game.Consts.ExtractorResilienceCostPow);
            mult *= costMult;
            energy = MTRandom.Round(baseEnergy * _energyMult * mult, Consts.MAX_ROUND - _rounding);
            mass = MTRandom.Round(baseMass * _massMult * mult, _rounding);
        }

        internal abstract void GetCost(double costMult, out int energy, out int mass);
        public abstract string GetResourceName();
    }
}
