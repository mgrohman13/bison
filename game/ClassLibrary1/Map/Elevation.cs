using MattUtil;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace ClassLibrary1.Map
{
    public partial class Map
    {
        [Serializable]
        [DataContract(IsReference = true)]
        private class Elevation(PointD center)
        {
            private readonly PointD _center = center;
            private readonly List<double> _steps = [];
            private readonly double _rounding = Game.Rand.NextDouble();
            private readonly double _fudge = Game.Rand.Gaussian();
            //private readonly double[] _fudge =
            //    [Game.Rand.Gaussian(), Game.Rand.Gaussian(), Game.Rand.Gaussian(), Game.Rand.Gaussian()];

            public static IEnumerable<Elevation> GeneratePlateaus(Consts consts, double curExplore, ref double nextElevation)
            {
                double generationBuffer = 2 * consts.ElevationMaxEffectDist;
                if (Game.TEST_MAP_GEN.HasValue)
                    generationBuffer += Game.TEST_MAP_GEN.Value;
                curExplore += generationBuffer;

                List<Elevation> ret = [];
                while (curExplore > nextElevation)
                {
                    double angle = Game.Rand.NextDouble() * TWO_PI;
                    PointD next = GetPoint(angle, nextElevation);
                    nextElevation += Game.Rand.OE(consts.ElevationDensity / (nextElevation / consts.ElevationDensity + 1));

                    ret.Add(new Elevation(next));
                }
                return ret;
            }

            public double Dist(Consts consts, Point p, Tuple<float, float> evaluate)
            {
                double h = Math.Pow(2 * evaluate.Item1, 3.9) - 1;
                h *= Math.Sqrt(consts.ElevationMaxEffectDist) * _fudge;
                if (h < 0)
                    h *= consts.ElevationMaxEffectDist / (consts.ElevationMaxEffectDist - h) / 2;
                return Tile.GetDistanceD(_center.X, _center.Y, p.X, p.Y) + h;
            }
            public static double Evaluate(Consts consts, double dist) =>
                1.75 * consts.ElevationMaxEffectDist / (2 * Math.Min(dist + 1, consts.ElevationMaxEffectDist) + consts.ElevationMaxEffectDist);
            public double Round(Consts consts, double height, IEnumerable<Elevation> all)
            {
                //var ordered = all.SelectMany(e => e._steps).Order().ToList();

                List<double> adjacent = null;

                double max = _steps.Count > 0 ? _steps[^1] : 0;
                while (height > max)
                {
                    //TODO: Consts
                    double next = 1 + Game.Rand.Weighted(.91) + Game.Rand.OE(.39) + Game.Rand.GaussianCapped(.78, .65) + Game.Rand.DoubleHalf(max); //3.08+max/2
                    max += next;

                    adjacent ??= [.. all.Where(e => e != this && Tile.GetDistanceD(e._center, this._center) < consts.ElevationMaxEffectDist * 2)
                        .SelectMany(e => e._steps)];
                    var match = adjacent.Where(s => Math.Abs(s - max) <= Game.Rand.GaussianOE(1.69, .21, .13, .1)).ToArray();
                    if (!match.Any())
                        match = all.SelectMany(e => e._steps).Where(s => Math.Abs(s - max) <= Game.Rand.GaussianCapped(.15, .05, .1)).ToArray();
                    if (match.Any())
                        //{
                        max = Game.Rand.SelectValue(match);
                    //}
                    //else if (ordered.Any())
                    //{
                    //    int low = 0, high = ordered.Count - 1;
                    //    while (high - low > 1)
                    //    {
                    //        int b = Game.Rand.Round((low + high) / 2.0);
                    //        double val = ordered[b];
                    //        if (val < max)
                    //            high = b;
                    //        else
                    //            low = b;
                    //    }

                    //    if (Game.Rand.Bool())
                    //        (low, high) = (high, low);
                    //    double lowVal = ordered[low];
                    //    double highVal = ordered[high];
                    //    double select = max;
                    //    if (Math.Abs(lowVal - max) < Math.Abs(highVal - max))
                    //        select = lowVal;
                    //    else
                    //        select = highVal;

                    //    if (Math.Abs(select - max) <= .1)
                    //        max = select;
                    //}

                    _steps.Add(max);
                }
                for (int a = 0; a < _steps.Count; a++)
                {
                    double low = a == 0 ? 0 : _steps[a - 1];
                    double high = _steps[a];
                    if (height >= low && height <= high)
                    {
                        double value = (height - low) / (high - low);
                        if (_rounding < value)
                            return high;
                        return low;
                    }
                }

                throw new Exception();
            }
        }
    }
}
