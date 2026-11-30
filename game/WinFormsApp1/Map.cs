using ClassLibrary1;
using ClassLibrary1.Pieces;
using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Enemies;
using ClassLibrary1.Pieces.Players;
using ClassLibrary1.Pieces.Terrain;
using MattUtil;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AttackType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.AttackType;
using DefenseType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.DefenseType;
using DPoint = System.Drawing.Point;
using Point = MattUtil.Point;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace WinFormsApp1
{
    public partial class Map : UserControl
    {
        private const float padding = 0f, scrollTime = 39f, scrollSpeed = 13f, scaleCutoff = 13f;

        private float xStart, yStart, _scale;
        private Point? _selected, _moused;
        private bool inEnemyTurn = false;
        //private bool viewAttacks = true, viewMoves = false, inEnemyTurn = false;//extendedRange = false,
        private int rangesIdx = 1;
        private int RangesOption => rangesIdx % 5;
        private bool ViewAttacks => RangesOption == 1 || RangesOption == 2;
        private bool ViewMoves => RangesOption == 2 || RangesOption == 3;
        private bool HideAll => RangesOption == 4;

        private readonly Timer timer;
        private readonly Stopwatch watch = new();
        private bool scrollDown, scrollLeft, scrollUp, scrollRight;

        private readonly HashSet<Point> nullTiles = [];
        private static Pen Red, Green, Blue, White, Tan, AltGreen;
        private Pen[] rangePens = [Red, Green, Blue, White, Tan, AltGreen];
        private Dictionary<Pen, List<HashSet<Point>>> ranges;
        private readonly Dictionary<Point, float> numbers = [];

        private HashSet<Point> researchTiles = [];

        public Map()
        {
            InitializeComponent();
            this.lblMouse.Text = "";
            lblMouseAtt.Font = new Font(FontFamily.GenericSansSerif, 11.7f, FontStyle.Bold);
            //lblMouse.AutoSize\
            //lblMouse.

            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint, true);
            this.ResizeRedraw = true;

            this.MouseWheel += Map_MouseWheel;

            timer = new()
            {
                Interval = Game.Rand.Round(scrollTime)
            };
            timer.Tick += Timer_Tick;
            //watch = new();
        }

        private new float Scale
        {
            get { return _scale; }
            set
            {
                if (_scale != value)
                {
                    float size = Game.Rand.Round(Math.Max(1, Math.Sqrt(value) - 1));
                    penSize = size;
                    if ((Red?.Width ?? -1) != size)
                    {
                        Red = new(Color.Red, size);
                        Green = new(Color.Green, size);
                        Blue = new(Color.Blue, size);
                        White = new(Color.White, size);
                        Tan = new(Color.Tan, size);
                        AltGreen = new(Color.LimeGreen, size);
                        Pen[] rgbwNew = [Red, Green, Blue, White, Tan, AltGreen];
                        if (ranges != null)
                            ranges = ranges.ToDictionary(p => rgbwNew[Array.IndexOf(rangePens, p.Key)], p => p.Value);
                        rangePens = rgbwNew;
                        ranges ??= rangePens.ToDictionary(p => p, p => new List<HashSet<Point>>());
                    }
                }

                _scale = value;
            }
        }
        private float penSize = 4;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Tile SelTile
        {
            get => GetTile(_selected);
            set => SetSelP(GetPoint(value));
        }
        private void SetSelP(Point? p)
        {
            if (!_selected.Equals(p))
            {
                _selected = p;
                Center();
                this.Invalidate();
            }
            if (Program.Form != null && !Program.Form.Info.SelP.Equals(p))
            {
                Program.Form.Info.SelP = p;
                Program.RefreshSelected();
            }
        }
        private List<Point> mousePath = null;
        private HashSet<Point> pathVision = null;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Tile MouseTile
        {
            get => GetTile(_moused);
            set => SetMouseP(GetPoint(value));
        }
        private void SetMouseP(Point? p, bool force = false)
        {
            if (force || !_moused.Equals(p))
            {
                //bool invalidate = InRange();
                _moused = p;

                mousePath = null;
                pathVision = null;
                if (!timer.Enabled && SelTile?.Piece != null && SelTile.Piece.HasBehavior(out IMovable movable))
                {
                    if (_moused.HasValue && (shift))// || MouseTile == null || MouseTile.Piece is Block))
                                                    //|| (SelTile.MoveDistTo(MouseTile) > movable.MoveCur && (MouseTile.Piece?.HasBehavior<IMovable>() ?? false))))
                        mousePath = [SelTile.Location, _moused.Value];
                    else if ((MouseTile != null && MouseTile.Piece is not ITerrain)//&& SelTile.MoveDistTo(MouseTile) > movable.MoveCur 
                            && (!SelTile.Piece.HasBehavior(out IAttacker attacker) || !attacker.Attacks.Any(a =>
                                a.GetDefenders(MouseTile.Piece).Any() && SelTile.GetPointsInRange(a).Contains(MouseTile.Location))))
                        PathFindAsync();
                }
                //if (invalidate || InRange())
                if (!timer.Enabled)
                    this.Invalidate();
                ShowMouseInfo();
            }
        }

        private BackgroundWorker pathFinder;
        private void PathFindAsync()
        {
            CancelPathFind();
            pathFinder = new()
            {
                WorkerSupportsCancellation = true
            };
            pathFinder.DoWork += new DoWorkEventHandler(PathFind);
            pathFinder.RunWorkerAsync();
        }
        private void CancelPathFind()
        {
            pathFinder?.CancelAsync();
        }
        private void PathFind(object sender, DoWorkEventArgs e)
        {
            using BackgroundWorker worker = sender as BackgroundWorker;

            Piece piece = SelTile?.Piece;
            if (piece?.HasBehavior(out IMovable movable) == true && MouseTile != null && worker != null)
            {
                var from = SelTile;
                var to = MouseTile;
                bool Stop() => from != SelTile || to != MouseTile || worker.CancellationPending;

                var path = Program.Game.Map.PathFind(from, to, movable.MoveCur, movable.MoveMax, _ => Stop());
                if (path != null && path.Count > 1 && !Stop())
                {
                    double moveCur = movable.MoveCur;
                    //find the best stopping point on the path if piece move will fill up this turn
                    //otherwise, we don't care and can simply follow the path
                    double innerRange = Consts.LimitedMove(movable, out bool limitMove);
                    if (limitMove)
                    {
                        double pathDist = 0;
                        for (int a = 1; a < path.Count; a++)
                            pathDist += GetTile(path[a - 1]).MoveDistTo(GetTile(path[a]));
                        if (pathDist > moveCur)
                        {
                            List<Tile> tiles = [.. GetTiles(path)];
                            List<Tile> move = [];

                            double stepsDist = 0;
                            double distDiff = double.MaxValue;
                            int skip = 1;
                            for (int b = skip; b < tiles.Count && stepsDist < moveCur && !Stop(); b++)
                            {
                                Tile[] line = [.. GetLine(tiles[b - 1], tiles[b])];
                                double maxHeight = line.Max(Height);

                                double dist = from.MoveDistTo(tiles[b]);
                                //evaluate each potential stopping point in between path tiles
                                for (int c = 1; c < line.Length; c++)
                                {
                                    var other = line[c];
                                    Piece p2 = other.Piece;
                                    if (p2 == null || (p2.IsPlayer && p2.HasBehavior<IMovable>()))
                                    {
                                        //prevent stepping to lower ground where piece would have to climb back up
                                        double height = Height(other);
                                        double minHeight = c + 1 < line.Length ? line.Skip(c + 1).Max(Height) : 0;
                                        minHeight = Math.Min(minHeight, line.Take(c).Max(Height));
                                        if (height >= minHeight)
                                        {
                                            //prevent taking a bad angle that paths through higher ground
                                            double lineHeight = GetLine(tiles[b - 1], other).Max(Height);
                                            if (lineHeight <= maxHeight)
                                            {
                                                //check both direct move and move through last path tile 
                                                dist = tiles[b - 1].MoveDistTo(other);
                                                double newStep = stepsDist + dist;
                                                double direct = from.MoveDistTo(other);
                                                dist = Math.Min(newStep, direct);

                                                //fist look for tiles outside of innerRange, then inside, as close as possible to innerRange
                                                double diff = dist - innerRange;
                                                if (diff < 0)
                                                    diff = moveCur - diff;

                                                if (diff < distDiff)
                                                {
                                                    distDiff = diff;
                                                    if (dist <= moveCur)
                                                    {
                                                        //replace if direct path is better, otherwise append to move one step at a time
                                                        if (direct > newStep)
                                                        {
                                                            //since we aren't actually stopping somewhere on the previous line
                                                            //ensure the rally point is the correct previous path tile
                                                            if (move.Any())
                                                                move[^1] = tiles[b - 1];
                                                            move.Add(other);
                                                        }
                                                        else
                                                        {
                                                            move = [other];
                                                        }
                                                        skip = b;
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                                //anchor to last path tile
                                stepsDist = dist;
                            }

                            //reassemble path back together with new stopping points
                            if (move.Any())
                                path = [from.Location, .. move.Select(t => t.Location), .. path.Skip(skip)];
                        }
                    }

                    if (!Stop())
                    {
                        //remove any unecessary intermediate steps
                        int skip = 1, stop = -1;
                        double total = 0;
                        for (; skip < path.Count; skip++)
                        {
                            Tile next = GetTile(path[skip]);
                            total += GetTile(path[skip - 1]).MoveDistTo(next);
                            double direct = from.MoveDistTo(next);
                            if (direct > moveCur || direct > total + Error())
                                break;
                            //save the initial stopping point 
                            if (limitMove && direct > innerRange && stop < 0)
                                stop = skip;
                            double Error() => total / (1ul << (MTRandom.DOUBLE_BITS - Game.Rand.Round(2 + Math.Log2(skip))));
                        }
                        skip--;
                        //don't use initial stopping point if we can move all the way to the target
                        if (stop > 0 && from.MoveDistTo(GetTile(path[^1])) > moveCur)
                            skip = stop;
                        if (skip > 1)
                            Debug.WriteLine($"path remove {skip} ({path.Count})");
                        path = [path[0], .. path.Skip(skip)];
                    }

                    if (!Stop())
                    {
                        mousePath = [.. path.Distinct()];
                        Invalidate();
                        Invoke(() => ShowMouseInfo());
                    }

                    if (piece is PlayerPiece pp && !Stop())
                    {
                        IEnumerable<Point> enumerable = ShowVision(piece, movable, to, pp);

                        if (!Stop())
                        {
                            pathVision = [.. enumerable];
                            Invalidate();
                            Invoke(() => ShowMouseInfo());
                        }
                    }
                }
            }

            static Tile GetTile(Point p) => Program.Game.Map.GetVisibleTile(p);
            static IEnumerable<Tile> GetLine(Tile a, Tile b) => GetTiles(Tile.GetLinePoints(a.Location, b.Location));
            static IEnumerable<Tile> GetTiles(IEnumerable<Point> e) => e.Select(GetTile).Where(t => t != null);
            static double Height(Tile t) => t?.Height() ?? -1;
        }

        private static Point? GetPoint(Tile value) => value?.Location;
        private static Tile GetTile(Point? p) =>
            p.HasValue ? Program.Game.Map.GetVisibleTile(p.Value) : null;

        private void ClampPath()
        {
            if (mousePath != null && mousePath.Count > 2)
            {
                mousePath = [mousePath[0], mousePath[^1]];
                this.Invalidate();
            }
        }
        //private bool ViewAttacks
        //{
        //    get { return viewAttacks; }
        //    set
        //    {
        //        if (viewAttacks != value)
        //        {
        //            viewAttacks = value;
        //            RefreshRanges();
        //        }
        //    }
        //}
        internal void ToggleViewAttacks()
        {
            this.rangesIdx++;
            RefreshRanges();
        }


        internal void ToggleEnemyTurn(bool inTurn)
        {
            if (!inTurn)
            {
                CancelPathFind();
                scrollDown = scrollLeft = scrollUp = scrollRight = false;
            }

            SelTile = null;
            inEnemyTurn = inTurn;
            researchTiles.Clear();
        }

        private void ShowMouseInfo()
        {
            //Debug.WriteLine("ShowMouseInfo");

            this.lblMouseAtt.Hide();
            this.lblMouse.Text = "";

            if (mousePath != null && mousePath.All(p => GetTile(p) != null))
            {
                float dist = 0;
                Tile t1 = GetTile(mousePath[0]);
                foreach (var p in mousePath.Skip(1))
                {
                    Tile t2 = GetTile(p);
                    dist += (float)(shift ? t1.GetDistance(t2) : t1.MoveDistTo(t2));
                    t1 = t2;
                }
                this.lblMouse.Text = dist.ToString("0.0");
            }
            else if (lastMouse != null)//MouseTile
            {
                int sign = 1;
                Point center = new(0, 0);

                if (!Game.TEST_MAP_GEN.HasValue)
                {
                    center = Program.Game.Player.Core.Tile.Location;
                    sign = -1;
                }
                Point mousePoint = new(GetMapX(lastMouse.X), GetMapY(lastMouse.Y));

                this.lblMouse.Text = string.Format("({0}, {1})", mousePoint.X - center.X, sign * (mousePoint.Y - center.Y));
                if (SelTile != null)//&& SelTile.Piece != null && SelTile.Piece.HasBehavior(out IMovable movable))// && movable.MoveCur >= 1)
                {
                    float distance;
                    if (MouseTile != null && !shift)
                        distance = (float)SelTile.MoveDistTo(MouseTile);
                    else
                        distance = (float)SelTile.GetDistance(mousePoint);
                    //if (distance <= movable.MoveCur)
                    this.lblMouse.Text = distance.ToString("0.0");

                    if ((MouseTile?.Piece?.IsEnemy ?? false) && MouseTile.Piece.HasBehavior(out IKillable killable))
                    {
                        float attack = -1;
                        if ((SelTile?.Piece?.HasBehavior(out IMissileSilo silo) ?? false) && silo.Online)
                            attack = (float)silo.GetAttack(killable);
                        if ((SelTile?.Piece?.HasBehavior(out IAttacker attacker) ?? false) && attacker.Piece.IsPlayer)
                        {
                            float dist = (float)attacker.Piece.Tile.GetDistance(killable.Piece.Tile);
                            int attMod = Attack.TerrainAttMod(SelTile, killable.Piece.Tile);
                            attack = (float)Consts.StatValueInverse(attacker.Attacks.Sum(a =>
                                a.CanAttack() && dist <= a.Range ? Consts.StatValue(a.AttackCur + attMod) : 0));
                        }
                        if (attack > 0)
                        {
                            this.lblMouseAtt.Text = attack.ToString("0.0");
                            this.lblMouseAtt.Location = new(lastMouse.X - lblMouseAtt.Width / 2, lastMouse.Y - (lblMouseAtt.Height * 4) / 3);
                            this.lblMouseAtt.Show();
                            this.Focus();

                            if (!timer.Enabled)
                                this.lblMouseAtt.Invalidate();
                        }
                    }

                    if (!timer.Enabled)
                        this.lblMouse.Invalidate();
                }
            }
        }

        private void Map_Load(object sender, EventArgs e)
        {
            ClassLibrary1.Map.Map.LogEvalTime();

            Rectangle gameRect = Program.Game.Map.GameRect();
            Scale = Math.Min((ClientSize.Width) / ((float)gameRect.Width - 1f),
                (ClientSize.Height) / ((float)gameRect.Height - 1f));
            xStart = GetX(gameRect.X + 1);
            yStart = GetY(gameRect.Y + 1);

            this.lblMouse.Location = new DPoint(0, ClientSize.Height - lblMouse.Height);

            RefreshRanges();

            ClassLibrary1.Map.Map.LogEvalTime();
        }

        public bool Center()
        {
            return Center(SelTile);
        }
        public bool Center(Tile tile)
        {
            Rectangle mapCoords = Rectangle.Inflate(GetMapCoords(), -1, -1);
            if (tile != null && !mapCoords.Contains(tile.X, tile.Y))
            {
                xStart += GetX(tile.X - mapCoords.Width / 2 - 1) + Scale / 2;
                yStart += GetY(tile.Y - mapCoords.Height / 2 - 1) + Scale / 2;
                this.Invalidate();
                return true;
            }
            return false;
        }

        //private readonly float count = 0f, total = 0f;
        private float paintTime;
        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                watch.Reset();
                watch.Start();

                e.Graphics.Clear(Color.Black);

                if (Program.Game != null)
                {
                    Tiles(e);
                    if (!inEnemyTurn && !HideAll)
                        Ranges(e);
                    DrawMove(e);

                    if (Program.Game.Map.EnemyPaths != null)
                        foreach (var path in Program.Game.Map.EnemyPaths.Values.Distinct().Select(f => f.Path))
                        {
                            //var path = found.Path;
                            for (int d = 1; d < path.Count; d++)
                            {
                                var p1 = GetCenter(path[d - 1]);
                                var p2 = GetCenter(path[d]);
                                e.Graphics.DrawLine(new Pen(Color.Magenta, 2f), p1.X, p1.Y, p2.X, p2.Y);
                            }
                        }
                }

                base.OnPaint(e);
                paintTime = watch.ElapsedTicks * 1000f / Stopwatch.Frequency;

                //Debug.WriteLine("OnPaint: " + paintTime);
                watch.Stop();

                ClassLibrary1.Map.Map.LogEvalTime();
            }
            catch (Exception exception)
            {
                Debug.WriteLine(exception.ToString());
            }
        }

        private void DrawMove(PaintEventArgs e)
        {
            if (mousePath != null)
            {
                for (int d = 1; d < mousePath.Count; d++)
                {
                    var p1 = GetCenter(mousePath[d - 1]);
                    var p2 = GetCenter(mousePath[d]);
                    e.Graphics.DrawLine(new Pen(Color.GreenYellow, 2f), p1.X, p1.Y, p2.X, p2.Y);
                }
            }
            //if (SelTile?.Piece is Alien alien)
            //{
            //    bool color = true;
            //    foreach (List<Point> path in new List<Point>[] { alien.PathToCore, alien.RetreatPath })
            //    {
            //        for (int d = 1; d < path.Count; d++)
            //        {
            //            var p1 = GetCenter(path[d - 1]);
            //            var p2 = GetCenter(path[d]);
            //            e.Graphics.DrawLine(new Pen(color ? Color.Orange : Color.Fuchsia, 2f), p1.X, p1.Y, p2.X, p2.Y);
            //        }
            //        color = false;
            //    } 
            //}
        }

        private void Tiles(PaintEventArgs e)
        {
            //move letters up
            const float defHeight = .26f;//, statBarPow = 1;// .39f; 

            List<RectangleF> tileRects = [];
            List<RectangleF> rectangles = [];
            List<RectangleF> rectsAlt = [];
            List<RectangleF> openEllipses = [];
            Dictionary<Brush, List<RectangleF>> ellipses = [];
            Dictionary<Brush, List<PointF[]>> polygons = [];
            Dictionary<Pen, List<Tuple<PointF, PointF>>> lines = new() {
                { Pens.Black, new() },
                { Pens.White, new() },
                { Pens.Yellow, new() },
            };
            //Dictionary<int, Brush> hitsBrushes = new();
            Dictionary<Brush, List<RectangleF>> fill = [];
            Dictionary<RectangleF, string> letters = [];

            using Pen movePen = new(Color.DarkGreen, penSize);
            using Pen attPen = new(Color.DarkRed, penSize);
            using Pen playerPen = new(Color.Blue, penSize * 1.69f - 1f);

            Brush playerBrush = Brushes.Blue;
            Brush playerLight = Brushes.LightGreen;
            Brush indicatorBase = Brushes.Black;
            Brush indicatorAtt = Brushes.Red;
            Brush indicatorAccent = Brushes.DarkGray;
            Brush indicatorMerge = Brushes.LightYellow;
            Brush healBrush = Brushes.HotPink;
            ellipses.Add(playerBrush, []);
            ellipses.Add(playerLight, []);
            ellipses.Add(indicatorBase, []);
            ellipses.Add(indicatorAtt, []);
            ellipses.Add(indicatorAccent, []);
            ellipses.Add(indicatorMerge, []);
            ellipses.Add(healBrush, []);
            polygons.Add(playerBrush, []);
            polygons.Add(playerLight, []);
            polygons.Add(indicatorBase, []);
            polygons.Add(indicatorAtt, []);
            polygons.Add(indicatorAccent, []);
            polygons.Add(indicatorMerge, []);
            polygons.Add(healBrush, []);

            HashSet<Brush> terrainBrushes = [];

            List<List<Point>> paths = [];

            void AddFill(Brush b, RectangleF r)
            {
                if (!fill.TryGetValue(b, out List<RectangleF> l))
                    fill.Add(b, l = []);
                l.Add(r);
            }
            //void AddFillRect(Brush b, float x, float y, float w, float h) => AddFill(b, new(x, y, w, h));

            Rectangle mapCoords = GetMapCoords();
            mapCoords = Rectangle.Intersect(mapCoords, Program.Game.Map.GameRect());

            static IEnumerable<T> GetPieces<T>() where T : class, IBehavior => Program.Game.Map.GetVisiblePieces().SelectMany(p => p.GetBehaviors<T>());
            //static float? SumAttacksCur(IAttacker attacker) => SumAttacks(attacker, a => a.AttackCur);
            static float? SumAttacksMax(IAttacker attacker) => SumAttacks(attacker, a => a.AttackMax);
            static float? SumAttacks(IAttacker attacker, Func<Attack, int> Stat) => attacker.Attacks.Sum(a => StatValue(Stat(a)));
            static float StatValue(float stat) => (float)Consts.StatValue(stat);
            static float StatValueInverse(float stat) => (float)Consts.StatValueInverse(stat);
            const float padding = 1.3f; // 1.69f;  
            float attackMax = (GetPieces<IAttacker>().Where(k => k.Piece.HasBehavior<IKillable>() && k.Piece.HasBehavior<IMovable>())
                .Max<IAttacker>(SumAttacksMax) ?? 1) * padding;
            float defenseMax = (GetPieces<IKillable>().Where(k => k.Piece.HasBehavior<IAttacker>() && k.Piece.HasBehavior<IMovable>())
                .Max(k => (float?)k.MaxDefenseValue) ?? 1) * padding;
            attackMax = defenseMax = (float)StatValueInverse(Math.Max(attackMax, defenseMax));

            Point? moveTile = null;
            if (mousePath != null && mousePath.Count > 1)
                moveTile = mousePath[1];
            else
                moveTile = MouseTile?.Location;
            if (moveTile.HasValue && SelTile?.Piece?.HasBehavior(out IMovable movable) == true && movable.CanMoveTo(GetTile(moveTile)))
                ellipses[Brushes.Black].Add(RectangleF.Inflate(new(GetX(moveTile.Value.X), GetY(moveTile.Value.Y), Scale, Scale), -Scale / 3.9f, -Scale / 3.9f));

            if (!inEnemyTurn)
            {
                foreach (var attack in Program.Game.Enemy.LastAttacks)
                {
                    lines.TryAdd(attPen, []);
                    lines[attPen].Add(new(GetCenter(attack.Item1), GetCenter(attack.Item2)));
                }
                foreach (var move in Program.Game.Enemy.LastMoves)
                {
                    lines.TryAdd(movePen, []);
                    lines[movePen].Add(new(GetCenter(move.Item1), GetCenter(move.Item2)));
                }
            }

            IEnumerable<Mech> mechs = Program.Game.Player.PiecesOfType<Mech>();
            Dictionary<char, bool> reduceBlueprints = [];
            if (mechs.Any(m => m.BlueprintNum.Length > 1))
            {
                var distinct = mechs.Select(m => m.BlueprintNum).Distinct();
                foreach (string mech in distinct)
                {
                    char first = mech[0];
                    reduceBlueprints[first] = distinct.All(bp => bp[0] != first || bp == mech);
                }
            }
            bool canCombine = true;
            bool CanCombine(Piece piece) => canCombine && piece is Mech mech && mech.CanCombine;
            canCombine = mechs.Where(CanCombine).Skip(1).Any();

            foreach (Piece piece in Program.Game.Map.GetVisiblePieces())
                if (mapCoords.Contains(piece.Tile.X, piece.Tile.Y))
                {
                    int x = piece.Tile.X, y = piece.Tile.Y;
                    RectangleF rect = new(GetX(x), GetY(y), Scale, Scale);

                    //var r = rect;
                    if (Scale < scaleCutoff)
                    {
                        rect = RectangleF.Inflate(rect, (13 - Scale) / 2f, (13 - Scale) / 2f);
                        rectangles.Add(rect);
                    }

                    const float ellipseInflate = -.13f;
                    RectangleF ellipse = RectangleF.Inflate(rect, rect.Width * ellipseInflate, rect.Height * ellipseInflate);
                    RectangleF small = RectangleF.Inflate(rect, rect.Width * -.26f, rect.Height * -.26f);

                    Resource resource = piece as Resource;
                    Extractor extractor = piece as Extractor;
                    if (resource == null && extractor != null)
                        resource = extractor.Resource;

                    if (piece is EnemyPiece)
                    {
                        if (piece is Alien alien)
                        {
                            AddFill(indicatorAtt, rect);
                            letters.Add(rect, alien.PieceNum.ToString());
                        }
                        else
                            AddFill(Brushes.IndianRed, rect);
                        //if (piece is Alien alien)
                        //{
                        //    if (alien.LastMove != null)
                        //    {
                        //        var p1 = GetCenter(alien.Tile);
                        //        var p2 = GetCenter(alien.LastMove);
                        //        lines.TryAdd(movePen, new());
                        //        lines[movePen].Add(new(p1, p2));
                        //    }

                        //    //if (SelTile == alien.Tile)
                        //    //{
                        //    //    List<Point> path = null;
                        //    //    if (alien.State == EnemyPiece.AIState.Retreat)
                        //    //        path = (alien.RetreatPath);
                        //    //    else if (alien.State == EnemyPiece.AIState.Rush)
                        //    //        path = (alien.PathToCore);
                        //    //    if (path != null)
                        //    //    {
                        //    //        //if (path[0] != alien.Tile.Location)
                        //    //        //    path.Insert(path.IndexOf(path.OrderBy(p => alien.Tile.MoveDistTo(p)).First()), alien.Tile.Location);
                        //    //        paths.Add(path);
                        //    //    }
                        //    //}
                        //}
                        if (SelTile?.Piece?.IsPlayer ?? false)
                            if (SelTile.Piece.HasBehavior(out IAttacker a)
                                && a.Attacks.Any(a => a.GetDefenders(piece).Any() && SelTile.GetPointsInRange(a).Contains(piece.Tile.Location)))
                            {
                                float scale = Scale / -3.9f;
                                ellipses[indicatorAccent].Add(RectangleF.Inflate(rect, scale, scale));
                            }
                    }
                    else if (piece is Mech mech)
                    {
                        AddFill(Brushes.Green, rect);

                        string blueprint = mech.BlueprintNum;
                        if (reduceBlueprints.Any())
                        {
                            char first = blueprint[0];
                            if (reduceBlueprints[first])
                                blueprint = first.ToString();
                        }
                        letters.Add(rect, blueprint);
                    }
                    else if (piece is Core || piece is Factory)
                    {
                        AddFill(playerBrush, rect);
                        //first digit gets hidden by move left indicator 
                        //if (piece is Core c)
                        //    letters.Add(rect, GetTopIncome(c));
                    }
                    else if (piece is Treasure t)
                    {
                        if (t.IsResources)
                            letters.Add(rect, t.Value.ToString("0"));
                        AddFill(t.IsResources ? Brushes.CornflowerBlue : Brushes.DeepSkyBlue, small);
                    }
                    else if (resource != null)
                    {
                        if (resource is Biomass)
                            AddFill(Brushes.Orange, rect);
                        else if (resource is Metal)
                            AddFill(Brushes.Gray, rect);
                        else if (resource is Artifact)
                            AddFill(Brushes.Magenta, rect);
                        if (extractor != null)
                        {
                            ellipses[playerLight].Add(ellipse);
                            letters.Add(rect, GetTopIncome(extractor));
                        }
                        else
                            letters.Add(rect, GetTopIncome(resource));
                    }
                    else
                    {
                        Generator g = piece as Generator;
                        if (g != null || piece is Foundation)
                        {
                            AddFill(Brushes.DarkKhaki, rect);
                            if (g == null)
                                AddFill(indicatorBase, small);
                            if (g != null)
                                letters.Add(rect, GetTopIncome(g));
                        }
                        if (piece is Turret)
                            ellipses[playerBrush].Add(ellipse);
                        else if (piece is Generator)
                            ellipses[playerLight].Add(ellipse);
                        else if (piece is Outpost)
                            openEllipses.Add(RectangleF.Inflate(ellipse, -penSize, -penSize));
                        else if (piece is PlayerPiece)
                        {
                            AddFill(playerLight, rect);
                            if (piece is Drone drone)
                                letters.Add(rect, drone.Turns.ToString());
                        }
                    }

                    if (piece is PlayerPiece playerPiece)
                    {
                        if (piece is IKillable.IRepairable repairable)
                            if (playerPiece.IsRepairing())
                            {
                                const float div = 7.8f;
                                float w = rect.Width / div, h = rect.Height / div;
                                PointF[] indicator = [ new(2, 1), new(3, 1), new(3, 2), new(4, 2), new(4, 3),
                                    new(3, 3), new(3, 4), new(2, 4), new(2, 3), new(1, 3), new(1, 2), new(2, 2), ];
                                indicator = [.. indicator.Select(p => new PointF(rect.X + p.X * w, rect.Y + p.Y * h))];
                                polygons[healBrush].Add(indicator);
                            }
                            else if (repairable.CanRepair() && (piece.HasBehavior<IMovable>() || piece.HasBehavior<IAttacker>()))
                            {
                                AddEllipse(indicatorAccent, 6.5f);
                            }
                        //Debug.WriteLine($"ElapsedMilliseconds: {watch.ElapsedMilliseconds}"); 
                        if (Program.MoveLeft(playerPiece, out bool canAttack))
                            AddEllipse(canAttack ? indicatorAtt : indicatorBase, 16.9f);
                        //Debug.WriteLine($"ElapsedMilliseconds: {watch.ElapsedMilliseconds} ({playerPiece})");
                        //if (playerPiece.HasBehavior(out IAttacker a) && a.Attacks.Any(a => a.CanAttack()))
                        //    redCircle.Add(GetEllipse(16.9f));
                        void AddEllipse(Brush brush, float padDiv) =>
                            ellipses[brush].Add(GetEllipse(padDiv));
                        RectangleF GetEllipse(float padDiv)
                        {
                            float xPad = rect.Width / padDiv, yPad = rect.Height / padDiv;
                            return new(rect.X + xPad, rect.Y + yPad, rect.Width / 2f - xPad * 2f, rect.Height / 2f - yPad * 2f);
                        }
                    }

                    PointF[] Corner() => [new(rect.X + rect.Width / 2f, rect.Y), new(rect.Right, rect.Y), new(rect.Right, rect.Y + rect.Height / 2f)];
                    bool hasUpgrade = Info.HasAnyUpgrade(piece.Tile);
                    if (hasUpgrade && CanCombine(piece))
                    {
                        PointF[] corner = Corner();
                        PointF mid = new(rect.X + rect.Width * 3f / 4f, rect.Y + rect.Height / 4f);
                        polygons[indicatorMerge].Add([corner[0], corner[1], mid]);
                        polygons[indicatorAccent].Add([corner[1], corner[2], mid]);
                    }
                    else if (hasUpgrade)
                        polygons[indicatorAccent].Add(Corner());
                    else if (CanCombine(piece))
                        polygons[indicatorMerge].Add(Corner());

                    if (piece != null && piece.HasBehavior(out IKillable killable))
                    {
                        float barSize = defHeight * rect.Height;
                        //statBarPow makes smaller bars bigger which helps visual clarity 
                        //float widthTotal = (float)Math.Pow(killable.AllDefenses.Sum(k => StatValue(k.DefenseMax)) / defenseMax, statBarPow);
                        float widthTotal = StatValueInverse((float)killable.MaxDefenseValue) / defenseMax;
                        if (widthTotal > 1)
                            widthTotal = 1;
                        widthTotal *= rect.Width;

                        Func<Defense, int?> Get = d => d.DefenseCur;
                        float cur1 = GetValue(DefenseType.Hits, Get);
                        float cur2 = GetValue(DefenseType.Armor, Get);
                        float cur3 = GetValue(DefenseType.Shield, Get);
                        Get = d => d.DefenseMax;
                        float max1 = GetValue(DefenseType.Hits, Get);
                        float max2 = GetValue(DefenseType.Armor, Get);
                        float max3 = GetValue(DefenseType.Shield, Get);
                        float GetValue(DefenseType type, Func<Defense, int?> GetStat) =>
                            (float)StatValueInverse(killable.AllDefenses.Where(d => d.Type == type).Sum(a => StatValue(GetStat(a) ?? 0)));//StatValue?

                        DrawBar(1, [cur1, cur2, cur3], [max1, max2, max3],
                            [Brushes.DarkGray, Brushes.LightSlateGray, Brushes.SkyBlue,], barSize, widthTotal);
                    }
                    if (piece != null && piece.HasBehavior(out IAttacker attacker))
                    {
                        float barSize = defHeight * rect.Height;
                        //float widthTotal = (float)Math.Pow((SumAttacksMax(attacker) ?? 0) / attackMax, statBarPow);
                        float widthTotal = (float)StatValueInverse((SumAttacksMax(attacker) ?? 0)) / attackMax;
                        if (widthTotal > 1)
                            widthTotal = 1;
                        widthTotal *= rect.Width;

                        Func<Attack, int?> Get = a => a.AttackCur;
                        float cur1 = GetValue(AttackType.Kinetic, Get);
                        float cur2 = GetValue(AttackType.Energy, Get);
                        float cur3 = GetValue(AttackType.Explosive, Get);
                        Get = a => a.AttackMax;
                        float max1 = GetValue(AttackType.Kinetic, Get);
                        float max2 = GetValue(AttackType.Energy, Get);
                        float max3 = GetValue(AttackType.Explosive, Get);
                        float GetValue(AttackType type, Func<Attack, int?> GetStat) =>
                            (float)StatValueInverse(attacker.Attacks.Where(d => d.Type == type).Sum(a => StatValue(GetStat(a) ?? 0)));//StatValue?

                        DrawBar(2, [cur1, cur2, cur3], [max1, max2, max3],
                            [Brushes.DarkGray, Brushes.SandyBrown, Brushes.MediumPurple,], barSize, widthTotal);
                    }

                    void DrawBar(int barNum, float[] curs, float[] maxes, Brush[] brushes, float barSize, float widthTotal)
                    {
                        RectangleF defBar = new(rect.X, rect.Bottom - barSize * barNum, widthTotal, barSize);
                        rectsAlt.Add(defBar);
                        float curX = defBar.X;

                        float total = maxes.Sum();
                        for (int b = 0; b < curs.Length; b++)
                        {
                            float mult = defBar.Width / total;
                            float cur = curs[b] * mult;
                            float max = maxes[b] * mult;
                            AddFill(brushes[b], new(curX, defBar.Y, cur, defBar.Height));
                            curX += cur;
                            if (cur < max)
                                AddFill(indicatorBase, new(curX, defBar.Y, max - cur, defBar.Height));
                            curX += max - cur;
                            if (b + 1 < curs.Length)
                                lines[Pens.Yellow].Add(new(new(curX, defBar.Y), new(curX, defBar.Bottom)));
                        }
                    }

                    //if (piece != null && piece.HasBehavior(out IAttacker attacker))
                    //{
                    //    float attacks = SumAttacksMax(attacker) ?? 0;
                    //    float barSize = defHeight * rect.Height;
                    //    float width = rect.Width * (float)Math.Pow(attacks / attackMax, statBarPow);
                    //    RectangleF hitsBar = new(rect.X, rect.Bottom - barSize * 2, width, barSize);
                    //    rectangles.Add(hitsBar);

                    //    float attPct = (SumAttacksCur(attacker) ?? 0) / attacks;

                    //    RectangleF filled = new(hitsBar.X, hitsBar.Y, hitsBar.Width * attPct, hitsBar.Height);
                    //    AddFill(Brushes.Purple, filled);
                    //    RectangleF empty = new(hitsBar.X + hitsBar.Width * attPct, hitsBar.Y, hitsBar.Width * (1 - attPct), hitsBar.Height);
                    //    AddFill(Brushes.White, empty);
                    //}
                }

            for (int x = mapCoords.Left; x <= mapCoords.Right; x++)
                for (int y = mapCoords.Top; y <= mapCoords.Bottom; y++)
                {
                    RectangleF rect = new(GetX(x), GetY(y), Scale, Scale);
                    if (Program.Game.Map.Visible(x, y))
                    {
                        Tile tile = Program.Game.Map.GetVisibleTile(x, y);
                        ITerrain terrain = tile?.Terrain;
                        if (terrain != null && (tile.Piece == null || tile.Piece is ITerrain))
                        {
                            Color color = Color.Empty;
                            if (terrain is Block block)
                            {
                                float gradient = (float)(1 - block.Value);
                                int v = 210 - Game.Rand.Round(gradient * 169);
                                color = Color.FromArgb(0, v, v);
                            }
                            else if (terrain is Island island)
                            {
                                float height = (float)island.Height;
                                float max = (float)Island.HEIGHT;
                                if (height > max)
                                    height = (float)(max + max * Math.Sqrt((height - max) / height));

                                float gradient = (float)(1 - height / Island.HEIGHT / 2);
                                color = Color.FromArgb(Game.Rand.Round(30 + 110 * gradient),
                                    Game.Rand.Round(15 + 130 * gradient * gradient), 45);
                                tileRects.Add(rect);
                            }
                            var brush = new SolidBrush(color);
                            terrainBrushes.Add(brush);
                            AddFill(brush, rect);
                        }
                        else if (tile != null)// && Scale > scaleCutoff)
                            tileRects.Add(rect);
                        //else if (!Game.TEST_MAP_GEN.HasValue)
                        //    AddFill(Brushes.DarkGray, rect);
                        if (researchTiles.Contains(new(x, y)))
                        {
                            rect.Offset(-Scale / 6f, Scale / 4f);
                            letters.Add(rect, "+1");
                        }
                    }
                }

            if (ViewAttacks && !inEnemyTurn && Scale > scaleCutoff)
            {
                //using Font f = new(FontFamily.GenericMonospace, Scale / 3.9f);
                foreach (var p in numbers)
                {
                    int x = p.Key.X, y = p.Key.Y;
                    if (mapCoords.Contains(p.Key.X, p.Key.Y))
                    {
                        RectangleF rect = new(GetX(x), GetY(y), Scale, Scale);
                        float barSize = defHeight * rect.Height;

                        //float widthTotal = (float)Math.Pow(StatValue(p.Value) / defenseMax, statBarPow);
                        float widthTotal = (float)StatValueInverse(StatValue(p.Value)) / defenseMax;
                        if (widthTotal > 1)
                            widthTotal = 1;
                        widthTotal *= rect.Width;

                        //new(rect.X, rect.Y, cur, defBar.Height));

                        RectangleF attBar = new(rect.X, rect.Bottom - barSize * 1, widthTotal, barSize);
                        if (Program.Game.Map.GetVisibleTile(x, y).Piece != null)
                        {
                            //AddFill(Brushes.PaleVioletRed, attBar);
                        }
                        else
                        {
                            AddFill(Brushes.LightPink, attBar);
                            lines[Pens.Black].Add(new(new(attBar.Left, attBar.Top), new(attBar.Right, attBar.Top)));
                            lines[Pens.Black].Add(new(new(attBar.Right, attBar.Top), new(attBar.Right, attBar.Bottom)));
                        }
                        //SizeF size = e.Graphics.MeasureString(p.Value, f);
                        //e.Graphics.DrawString(p.Value, f, Brushes.Red, new PointF(GetX(p.Key.X) + scale - size.Width, GetY(p.Key.Y) + scale - size.Height));
                    }
                }
            }

            //if (Scale < scaleCutoff)
            //{
            //    //fill.
            //    foreach (var f in fill)
            //        foreach (var r in f.Value)
            //            r.Inflate(13, 13);
            //}

            if (nullTiles.Any())
                e.Graphics.FillRectangles(Brushes.Aqua, nullTiles.Select(p => new RectangleF(GetX(p.X), GetY(p.Y), Scale, Scale)).ToArray());
            //foreach (var n in nullTiles)
            //{
            //    float eval = Program.Game.Map.EvalNull(n);
            //    eval = Math.Sqrt(eval);
            //    int Interp(int orig) => Game.Rand.Round(255 - ((255 - orig) * eval));
            //    Color c = Color.DarkKhaki;
            //    int r = Interp(c.R);
            //    int g = Interp(c.G);
            //    int b = c.B;
            //    AddFill(new SolidBrush(Color.FromArgb(r, g, b)), new RectangleF(GetX(n.X), GetY(n.Y), Scale, Scale));
            //}

            RectangleF[] rects = [.. rectangles];
            RectangleF[] allrects = [.. rectangles, .. tileRects];
            if (allrects.Length > 0)
                e.Graphics.FillRectangles(Brushes.White, allrects);

            HashSet<Brush> afterBrushes = [ Brushes.White, Brushes.Black, Brushes.LightPink,
                Brushes.DarkGray, Brushes.LightSlateGray, Brushes.SkyBlue, Brushes.LightYellow, Brushes.SandyBrown, Brushes.MediumPurple,
            ];
            foreach (var p in Game.Rand.Iterate(fill))
                if (terrainBrushes.Contains(p.Key))
                    e.Graphics.FillRectangles(p.Key, p.Value.ToArray());
            foreach (var p in Game.Rand.Iterate(fill))
                if (!terrainBrushes.Contains(p.Key) && !afterBrushes.Contains(p.Key))
                    e.Graphics.FillRectangles(p.Key, p.Value.ToArray());
            foreach (var ellipse in openEllipses)
                e.Graphics.DrawEllipse(playerPen, ellipse);
            foreach (var p in ellipses)
                foreach (var ellipse in Game.Rand.Iterate(p.Value))
                    e.Graphics.FillEllipse(p.Key, ellipse);
            foreach (var p in Game.Rand.Iterate(fill))
                if (!terrainBrushes.Contains(p.Key) && afterBrushes.Contains(p.Key))
                    e.Graphics.FillRectangles(p.Key, p.Value.ToArray());
            foreach (var p in polygons)
                foreach (var polygon in Game.Rand.Iterate(p.Value))
                    e.Graphics.FillPolygon(p.Key, polygon);

            var rs = Scale > scaleCutoff ? allrects : rects;
            if (rs.Length > 0 && !HideAll)// && Scale > scaleCutoff)
                e.Graphics.DrawRectangles(Pens.Black, rs);
            foreach (var l in lines)
                foreach (var t in l.Value)
                    e.Graphics.DrawLine(l.Key, t.Item1.X, t.Item1.Y, t.Item2.X, t.Item2.Y);
            if (rectsAlt.Any())
                e.Graphics.DrawRectangles(Pens.Yellow, rectsAlt.ToArray());
            if (_selected.HasValue && Program.Game.Map.Visible(_selected.Value))
            {
                using Pen sel = new(Color.Black, penSize + 2);
                e.Graphics.DrawRectangle(sel, GetX(_selected.Value.X), GetY(_selected.Value.Y), Scale, Scale);
            }

            if ((ViewAttacks || ViewMoves) && !inEnemyTurn && Scale > 21f)
            {
                using Font f = new(FontFamily.GenericMonospace, Scale / 3.9f, FontStyle.Bold);
                using Brush b1 = new SolidBrush(Color.FromArgb(169, 0, 0));
                Brush b2 = Brushes.White;// new SolidBrush(Color.FromArgb(210, 39, 39));
                foreach (var p in numbers)
                    if (mapCoords.Contains(p.Key.X, p.Key.Y))
                    {
                        Tile tile = Program.Game.Map.GetVisibleTile(p.Key.X, p.Key.Y);
                        if (tile?.Piece is not ITerrain)
                        {
                            string value = p.Value.ToString("0");
                            SizeF size = e.Graphics.MeasureString(value, f);
                            e.Graphics.DrawString(value, f, tile?.Terrain != null ? b2 : ViewAttacks ? b1 : indicatorBase,
                                new PointF(GetX(p.Key.X) + Scale - size.Width, GetY(p.Key.Y) + Scale - size.Height));
                        }
                    }
            }
            if (Scale > scaleCutoff)
                foreach (var p in letters)
                    using (Font f = new(FontFamily.GenericMonospace, Scale))
                    {
                        string str = p.Value;
                        SizeF size = e.Graphics.MeasureString(str, f);
                        float div = (float)Math.Pow(1.69, 1.0 / str.Length);
                        using Font font = new(f.FontFamily, f.Size * Scale / div / size.Width, FontStyle.Bold);
                        size = e.Graphics.MeasureString(str, font);
                        e.Graphics.DrawString(str, font, indicatorBase,
                            p.Key.X + Scale - size.Width, p.Key.Y - (str.Length == 1 ? Scale / 13f : 0));
                    }

            static string GetTopIncome(IIncome income)
            {
                income.GetIncome(out double ei, out double mi, out double ri);
                float inc = (float)Math.Max(ei, Math.Max(mi, ri));
                if (income is Extractor extractor)
                    income = extractor.Resource;
                if (income is Artifact artifact)
                    inc = (float)ri;
                return inc.ToString("0").PadLeft(3);
            }
            //foreach (IDisposable d in hitsBrushes.Values)
            //    d.Dispose();
        }

        public void RefreshRanges()
        {
            ShowMouseInfo();

            //watch.Reset();
            //watch.Start();

            foreach (var pair in ranges)
                pair.Value.Clear();

            //Debug.WriteLine("1 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            Dictionary<float, List<Point>> heights = [];

            nullTiles.Clear();
            Rectangle rect = Program.Game.Map.GameRect();
            for (int x = rect.Left; x <= rect.Right; x++)
                for (int y = rect.Top; y <= rect.Bottom; y++)
                {
                    Tile tile = Program.Game.Map.GetVisibleTile(x, y);
                    if (Program.Game.Map.Visible(x, y) && tile == null)
                        nullTiles.Add(new(x, y));

                    if (tile?.Terrain is Island island)
                    {
                        float height = (float)island.Height;
                        if (!heights.TryGetValue(height, out List<Point> list))
                            heights.Add(height, []);
                        heights[height].Add(new Point(x, y));
                    }
                }

            foreach (var pair in heights)
                ranges[Tan].Add([.. pair.Value]);

            //Debug.WriteLine("2 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            foreach (IBuilder b in Program.Game.Player.PiecesOfType<IBuilder>())
                if (b.Range >= 1)
                    ranges[Blue].Add([.. b.Piece.Tile.GetPointsInRange(b)]);

            //Debug.WriteLine("3 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            numbers.Clear();

            if (!inEnemyTurn)
            {
                if (ViewAttacks)
                {
                    ////for debugging EnemyMovement
                    //foreach (var p in EnemyMovement.GetPlayerAttacks(Program.Game))
                    //    if (p.Key.Visible)
                    //        numbers.Add(p.Key.Location, (float)Consts.StatValueInverse(p.Value));

                    Dictionary<Tile, float> attStr = [];
                    void AddAttStr(IEnumerable<Point> range, float damage)
                    {
                        foreach (Tile t in range.Select(Program.Game.Map.GetVisibleTile).Where(t => t != null))
                            if (t.Piece == null || !t.Piece.IsEnemy)
                            {
                                attStr.TryGetValue(t, out float total);
                                attStr[t] = (float)(total + Consts.StatValue(damage));
                            }
                    }

                    IEnumerable<Point> allAttacks = [];
                    foreach (IAttacker enemy in Program.Game.Enemy.VisiblePieces.Select(e => e.GetBehavior<IAttacker>()).Where(a => a != null))
                        allAttacks = allAttacks.Union(AddAttacks(enemy, false, AddAttStr).SelectMany(hs => hs));
                    ranges[Red].Add([.. allAttacks]);

                    foreach (var p in attStr)
                        numbers.Add(p.Key.Location, (float)Consts.StatValueInverse(p.Value));
                }

                if (ViewMoves)
                {
                    //var pen = Pens.GreenYellow;
                    //if (!ranges.ContainsKey(pen))
                    //    ranges.Add(pen, new());
                    foreach (IMovable enemy in Program.Game.Enemy.VisiblePieces.Select(e => e.GetBehavior<IMovable>()).Where(m => m != null))
                    {
                        HashSet<Point> moves = [.. enemy.Piece.Tile.GetPointsInRange(enemy)]; //
                        ranges[AltGreen].Add(moves);
                        if (!ViewAttacks && !inEnemyTurn)
                            foreach (var t in moves)
                            {
                                numbers.TryGetValue(t, out float count);
                                numbers[t] = count + 1;
                            }
                    }
                }
            }

            //Program.Game.Map.

            //Debug.WriteLine("4 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            this.Invalidate();

            //Debug.WriteLine("RefreshRanges: " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
            //watch.Stop();
        }
        PointF GetCenter(Point p) => new(GetX(p.X) + Scale / 2f, GetY(p.Y) + Scale / 2f);
        PointF GetCenter(Tile p) => GetCenter(p.Location);
        private void Ranges(PaintEventArgs e)
        {
            //watch.Reset();
            //watch.Start();

            //clone
            Dictionary<Pen, List<HashSet<Point>>> ranges = this.ranges;

            //ranges=ranges.ToDictionary(p => p.Key, p => p.Value.ToList());   Dictionary<float, List<Point>> heights = []; //dup w below
            //for (int x = mapCoords.Left; x <= mapCoords.Right; x++)
            //    for (int y = mapCoords.Top; y <= mapCoords.Bottom; y++)
            //        if (Program.Game.Map.GetVisibleTile(x, y)?.Terrain is Island island)
            //        {
            //            if (!heights.TryGetValue(island.Height, out List<Point> list))
            //                heights.Add(island.Height, []);
            //            heights[island.Height].Add(new Point(x, y));
            //        }
            //foreach (var pair in heights)
            //    ranges[Tan].Add([.. pair.Value]);

            Piece piece = SelTile?.Piece;
            if (piece != null)
            {
                ranges = ranges.ToDictionary(p => p.Key, p => p.Value.ToList());

                //Debug.WriteLine("1 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
                HashSet<Point> moveTiles = [];
                IMovable movable = piece.GetBehavior<IMovable>();
                if (movable != null && movable.MoveCur >= 1 && movable.CanMove)
                {
                    //Debug.WriteLine("2 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
                    moveTiles = GetMoveTiles(movable);
                    ranges[Green].Add(moveTiles);

                    //Debug.WriteLine("3 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
                    if (piece.IsPlayer && movable.MoveCur + movable.MoveInc > movable.MoveMax)
                        //check blocks
                        ranges[Green].Add([.. moveTiles.Where(t =>
                            Math.Min(movable.MoveCur - 1, movable.MoveCur + movable.MoveInc - movable.MoveMax)
                            > SelTile.MoveDistTo(GetTile (t)))]); //

                    //Debug.WriteLine("3 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
                    //if (SelTile.Piece.IsPlayer && movable.MoveCur + movable.MoveInc > movable.MoveMax)
                    //    //check blocks
                    //    ranges[Green].Add(moveTiles.Where(t => Math.Min(movable.MoveCur - 1, movable.MoveCur + movable.MoveInc - movable.MoveMax) < SelTile.MoveDistTo(t)).ToHashSet());
                    ////else
                    ////ranges[Green].Add(moveTiles);
                }

                //Debug.WriteLine("4 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
                if (piece.HasBehavior(out IAttacker attacker))
                    ranges[Red].AddRange(AddAttacks(attacker, true, null));

                //Debug.WriteLine("5 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
                if (piece is PlayerPiece pp && movable != null && MouseTile != null)
                {
                    Tile tile = GetPathTile();
                    if (tile.Piece == null || tile.Piece.HasBehavior<IMovable>())
                    {
                        if (shift)
                            pathVision = [.. ShowVision(piece, movable, tile, pp)];
                        if (pathVision != null)
                            ranges[White].Add(pathVision);

                        if (piece.HasBehavior(out IBuilder b) && b.Range >= 1) //moveTiles.Contains(MouseTile.Location) &&
                            ranges[Blue].Add([.. MouseTile.GetPointsInRange(b)]);
                    }
                }
            }

            Rectangle mapCoords = GetMapCoords();

            //Dictionary<float, List<Point>> heights = [];
            //for (int x = mapCoords.Left; x <= mapCoords.Right; x++)
            //    for (int y = mapCoords.Top; y <= mapCoords.Bottom; y++)
            //        if (Program.Game.Map.GetVisibleTile(x, y)?.Terrain is Island island)
            //        {
            //            if (!heights.TryGetValue(island.Height, out List<Point> list))
            //                heights.Add(island.Height, []);
            //            heights[island.Height].Add(new Point(x, y));
            //        }
            //foreach (var pair in heights)
            //    ranges[Tan].Add([.. pair.Value]);

            //Debug.WriteLine("6 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);
            List<Pen> dipose = [];
            Dictionary<LineSegment, Tuple<Pen, int>> lines = [];
            Dictionary<LineSegment, Tuple<Brush, int>> fill = [];
            foreach (var pair in ranges)
            {
                //bool edge = (pair.Key.Color == Color.White);
                foreach (var tiles in pair.Value)
                    foreach (Point t in tiles)
                        if (mapCoords.Contains(new DPoint(t.X, t.Y)))//edge ||
                        {
                            bool Show(Point p) => !tiles.Contains(p) && (mapCoords.Contains(new DPoint(p.X, p.Y))); //edge ||
                            void AddLine(int x1, int y1, int x2, int y2)
                            {
                                LineSegment l = new(x1, y1, x2, y2);
                                //if (edge)
                                //    ;// fill[l] = new(Brushes.DarkKhaki, 0);
                                //else 
                                if (lines.TryGetValue(l, out Tuple<Pen, int> oth))
                                {
                                    Pen combined;
                                    if (pair.Key != oth.Item1)
                                    {
                                        combined = Combine(pair.Key, oth);
                                        dipose.Add(combined);
                                    }
                                    else
                                        combined = pair.Key;
                                    lines[l] = new(combined, oth.Item2 + 1);
                                }
                                else
                                    lines.Add(l, new(pair.Key, 1));
                            }
                            ;
                            if (Show(new(t.X - 1, t.Y)))
                                AddLine(t.X, t.Y, t.X, t.Y + 1);
                            if (Show(new(t.X + 1, t.Y)))
                                AddLine(t.X + 1, t.Y, t.X + 1, t.Y + 1);
                            if (Show(new(t.X, t.Y - 1)))
                                AddLine(t.X, t.Y, t.X + 1, t.Y);
                            if (Show(new(t.X, t.Y + 1)))
                                AddLine(t.X, t.Y + 1, t.X + 1, t.Y + 1);
                        }
            }

            //Debug.WriteLine("7 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            //foreach (var t in lines)
            //    e.Graphics.DrawLine(t.Value, GetX(t.Key.x1), GetY(t.Key.y1), GetX(t.Key.x2), GetY(t.Key.y2));

            Dictionary<Pen, Range> edges = [];
            foreach (var t in lines)
            {
                if (!edges.TryGetValue(t.Value.Item1, out Range r))
                    edges.Add(t.Value.Item1, r = new());
                r.AddSegment(t.Key);
            }

            Dictionary<Brush, Range> fills = [];
            foreach (var t in fill)
            {
                if (!fills.TryGetValue(t.Value.Item1, out Range r))
                    fills.Add(t.Value.Item1, r = new());
                r.AddSegment(t.Key);
            }

            //Debug.WriteLine("8 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            PointF[] points;
            foreach (var p in fills)
                do
                {
                    points = p.Value.GetNext(GetX, GetY);
                    if (points.Length > 0)
                    {
                        //calls++;
                        //if (p.Key.Color == Color.White)
                        e.Graphics.FillPolygon(p.Key, points);
                        //else
                        //    e.Graphics.DrawLines(p.Key, points);
                    }
                } while (points.Length > 0);

            //int calls = 0;
            points = [];
            foreach (var p in edges)
                do
                {
                    points = p.Value.GetNext(GetX, GetY);
                    if (points.Length > 0)
                    {
                        //calls++;
                        //if (p.Key.Color == Color.White)
                        //    ;// e.Graphics.FillPolygon(new SolidBrush(Color.DarkKhaki), points);
                        //else
                        e.Graphics.DrawLines(p.Key, points);
                    }
                } while (points.Length > 0);
            //Debug.WriteLine("draws: " + calls);

            //Debug.WriteLine("9 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            foreach (var d in dipose)
                d.Dispose();

            //Debug.WriteLine("10 " + watch.ElapsedTicks * 1000f / Stopwatch.Frequency);

            //watch.Stop();
        }
        private IEnumerable<Point> ShowVision(Piece piece, IMovable movable, Tile to, PlayerPiece pp)
        {
            Tile tile = GetPathTile();
            IEnumerable<Point> enumerable = [];
            if (tile != null && piece.Tile.MoveDistTo(tile, movable.MoveCur) && !shift)
                enumerable = Tile.GetVision(pp, tile.Location);
            if (!enumerable.Any())
                enumerable = Tile.GetVision(Program.Game.Map, to.Location, pp.Vision);
            return enumerable;
        }
        private Tile GetPathTile()
        {
            Tile tile = MouseTile;
            var mousePath = this.mousePath;
            if (mousePath != null && mousePath.Count > 1)
                tile = GetTile(mousePath[1]);
            return tile;
        }

        private static HashSet<Point> GetMoveTiles(IMovable movable)
        {
            Tile t;
            bool Filter(Point p) => !Program.Game.Map.Visible(p) ? !movable.Piece.IsPlayer
                : ((t = GetTile(p)) != null && (t.Piece == null
                    || (t.Piece.Side == movable.Piece.Side && t.Piece.HasBehavior<IMovable>())));//&& m2.MoveCur >= 1 

            IEnumerable<Point> enumerable = movable.Piece.Tile.GetPointsInRange(movable);

            if (movable.Piece.IsPlayer)
                enumerable = Program.TurnPath(movable, [.. enumerable]);

            return [.. enumerable.Where(Filter)];
        }

        private List<HashSet<Point>> AddAttacks(IAttacker attacker, bool showAll, Action<IEnumerable<Point>, float> AddAttStr)
        {
            List<HashSet<Point>> retVal = [];

            Tile tile = attacker.Piece.Tile;
            HashSet<Point> moveTiles = (attacker.HasBehavior(out IMovable movable)
                ? GetMoveTiles(movable)
                : [tile.Location]);

            //if (extendedRange && movable == null)
            //    return retVal;

            if (attacker.Piece.IsEnemy)
            {
                //HashSet<Point> moveEdge;
                //if (movable != null)
                //{
                //    moveEdge = new HashSet<Point>(moveTiles.Count);
                //    foreach (Point edge in GetEdge(attacker, moveTiles, movable))
                //        CheckMovable(edge);
                //    void CheckMovable(Point edge)
                //    {
                //        if (moveTiles.Contains(edge) && !moveEdge.Contains(edge))
                //        {
                //            Tile edgeTile = Program.Game.Map.GetVisibleTile(edge);
                //            if (Program.Game.Map.Visible(edge) && (edgeTile == null || (edgeTile.Piece != null
                //                && (SelTile != edgeTile || !SelTile.Piece.IsPlayer || !(SelTile.Piece.HasBehavior(out IMovable selMove) && selMove.MoveCur >= 1))
                //                && (!edgeTile.Piece.IsEnemy || !edgeTile.Piece.HasBehavior<IMovable>()))))
                //            {
                //                moveTiles.Remove(edge);
                //                CheckMovable(new Point(edge.X - 1, edge.Y));
                //                CheckMovable(new Point(edge.X + 1, edge.Y));
                //                CheckMovable(new Point(edge.X, edge.Y - 1));
                //                CheckMovable(new Point(edge.X, edge.Y + 1));
                //            }
                //            else
                //            {
                //                moveEdge.Add(edge);
                //            }
                //        }
                //    }
                //}
                //else
                //{
                //    moveEdge = moveTiles;
                //}
                //if (extendedRange)
                //    ar = ar.Where(a => a.Range > Attack.MELEE_RANGE);

                //Tile.GetAttacks();

                //var ar = attacker.Attacks.Where(a => a.CanAttack());
                //if (ar.Any())
                //{
                //    float moveCur = (float)(movable?.MoveCur ?? 0);
                //    float checkRange = (float)(Math.Max(moveCur + Attack.MELEE_RANGE, ar.Max(a => a.Range)));
                //    var points = tile.GetPointsInRange(checkRange).ToArray();
                //    foreach (var a in ar)
                //    {
                //        Dictionary<Point, Point> result = [];
                //        foreach (var point in points)
                //            if (a.Range > Attack.MELEE_RANGE)
                //            {
                //                if (tile.GetDistance(point) <= a.Range)
                //                    result[point] = tile.Location;
                //            }
                //            else
                //            {
                //                foreach (var t in Tile.GetPointsInRange(point, Attack.MELEE_RANGE).Except([point]))
                //                    if (moveTiles.Contains(t))
                //                        result[point] = t;
                //            }
                //        //result.Where(pair=>GetTile( pair.Value) == null )
                var result = Tile.GetAttacks(attacker);
                foreach (var g in result.GroupBy(pair => pair.Item2))
                    AddAttStr?.Invoke(g.Select(tuple => tuple.Item1), (float)Consts.StatValueInverse(g.Key));
                retVal.Add([.. result.Select(tuple => tuple.Item1)]);
                //    }
                //}
            }
            else
            {
                foreach (var a in attacker.Attacks)
                    if (MouseTile == SelTile)
                        retVal.Add([.. MouseTile.GetPointsInRange(a)]);
                    else if (a.CanAttack() || showAll)
                        if (MouseTile != null && movable != null && (MouseTile.Piece == null || MouseTile.Piece.HasBehavior<IMovable>()))
                            // && moveTiles.Contains(MouseTile.Location))
                            retVal.Add([.. MouseTile.GetPointsInRange(a)]);
                        else if (a.CanAttack())
                            retVal.Add([.. SelTile.GetPointsInRange(a)]);
            }

            foreach (var result in retVal)
                result.RemoveWhere(p => Program.Game.Map.Visible(p) && GetTile(p) == null);

            return retVal;
        }

        //private static IEnumerable<Point> GetEdge(IAttacker attacker, HashSet<Point> moveTiles, IMovable movable)
        //{
        //    //check blocks
        //    return moveTiles.Where(t => attacker.Piece.Tile.MoveDistTo(t) > movable.MoveCur - 1);
        //}

        //private static HashSet<Point> GetPoints(IEnumerable<Tile> ts) => ts.Select(t => new Point(t.X, t.Y)).ToHashSet();
        private static Pen Combine(Pen pen, Tuple<Pen, int> tuple)
        {
            Pen oth = tuple.Item1;
            float factor = tuple.Item2 + 1;
            return new Pen(Color.FromArgb(Game.Rand.Round((pen.Color.R + tuple.Item2 * oth.Color.R) / factor),
                Game.Rand.Round((pen.Color.G + tuple.Item2 * oth.Color.G) / factor),
                Game.Rand.Round((pen.Color.B + tuple.Item2 * oth.Color.B) / factor)),
                (pen.Width + tuple.Item2 * oth.Width) / factor);
        }

        private class Range
        {
            private int count = 1;
            private readonly Dictionary<Point, List<Point>> range = [];
            public void AddSegment(LineSegment key)
            {
                count++;
                Point p1 = new(key.x1, key.y1);
                Point p2 = new(key.x2, key.y2);
                for (int a = 0; a < 2; a++)
                {
                    if (a == 1)
                    {
                        (p2, p1) = (p1, p2);
                    }
                    if (!range.TryGetValue(p1, out List<Point> list))
                        range.Add(p1, list = new(4));
                    list.Add(p2);
                }
            }
            public PointF[] GetNext(Func<int, float> GetX, Func<int, float> GetY)
            {
                List<PointF> all = new(count);
                Point start = range.Keys.FirstOrDefault();// p => OnMap(mapCoords, p));
                                                          //Debug.WriteLine(start);
                Point cur = start;
                while (range.TryGetValue(cur, out List<Point> list))
                {
                    Point next = list[0];

                    list.Remove(next);
                    if (!list.Any())
                        range.Remove(cur);

                    List<Point> other = range[next];
                    other.Remove(cur);
                    if (!other.Any())
                        range.Remove(next);

                    //if (OnMap(mapCoords, cur) || OnMap(mapCoords, next))
                    //{
                    all.Add(GetPoint(GetX, GetY, cur));
                    cur = next;
                    //all.Add(GetPoint(GetX, GetY, next));
                    //}
                }
                if (all.Any())
                    all.Add(GetPoint(GetX, GetY, cur));
                //if (all.Any() && (cur == start || Math.Abs(start.X - cur.X) + Math.Abs(start.Y - cur.Y) == 1))
                //    all.Add(GetPoint(GetX, GetY, start));
                //Debug.WriteLine("count: " + all.Count);
                //Debug.WriteLine("");
                //Debug.WriteLine(count);
                //Debug.WriteLine(all.Capacity);
                //Debug.WriteLine(all.Count);
                if (all.Count > count || all.Capacity > count)
                    ;
                //else if (all.Count == count)
                //    Debug.WriteLine("Capacity");
                return [.. all];
            }
            private static PointF GetPoint(Func<int, float> GetX, Func<int, float> GetY, Point p)
            {
                return new(GetX(p.X), GetY(p.Y));
            }
            //private static bool OnMap(Rectangle mapCoords, Point p)
            //{
            //    //return true;
            //    return mapCoords.Contains(new Point(p.X, p.Y));
            //}
        }
        private class LineSegment
        {
            public int x1, y1, x2, y2;
            public LineSegment(int x1, int y1, int x2, int y2)
            {
                if (x1 < x2 || x1 == x2 && y1 < y2)
                {
                    this.x1 = x1;
                    this.y1 = y1;
                    this.x2 = x2;
                    this.y2 = y2;
                }
                else
                {
                    this.x1 = x2;
                    this.y1 = y2;
                    this.x2 = x1;
                    this.y2 = y1;
                }
            }
            public override int GetHashCode()
            {
                int result = 0;
                int mult = 1 << 8;
                result = mult * result + x1;
                result = mult * result + x2;
                result = mult * result + y1;
                result = mult * result + y2;
                return result;
            }
            public override bool Equals(object obj)
            {
                return obj is LineSegment o && x1 == o.x1 && x2 == o.x2 && y1 == o.y1 && y2 == o.y2;
            }
        }

        //private PointF GetXY(float x, int y)
        //{
        //    if (1 == y1 - y2 % 2)
        //        x += .5f;
        //    float pX = GetCoord(x, xStart);
        //    float pY = GetCoord((float)(y * Math.Sqrt(3) / 2.0), yStart);
        //    return new PointF(pX, pY);
        //}
        private float GetX(int x)
        {
            return GetCoord(x, xStart);
        }
        private float GetY(int y)
        {
            return GetCoord(y, yStart);
        }
        private float GetCoord(float val, float start)
        {
            return val * Scale - start + padding;
        }

        private int GetMapX(float x)
        {
            return GetMapCoord(x, xStart);
        }
        private int GetMapY(float y)
        {
            return GetMapCoord(y, yStart);
        }
        private int GetMapCoord(float val, float start)
        {
            return (int)Math.Floor((start + val - padding) / Scale);
        }

        private Rectangle GetMapCoords()
        {
            int x = GetMapX(0), y = GetMapY(0), w = GetMapX(Width), h = GetMapY(Height);
            return new Rectangle(x, y, w - x + 1, h - y + 1);
        }

        private MouseEventArgs lastMouse;
        public void Map_MouseMove(object sender, MouseEventArgs e)
        {
            if (e != null)
                lastMouse = e;
            if (lastMouse != null && !inEnemyTurn && !timer.Enabled)
                SetMouseP(new(GetMapX(lastMouse.X), GetMapY(lastMouse.Y)));
        }

        bool shift = false;
        public void Map_KeyDown(object sender, KeyEventArgs e)
        {
            if (!inEnemyTurn)
            {
                CancelPathFind();
                //Debug.WriteLine("Map_KeyDown");

                shift = false;
                if (e.Shift)
                {
                    shift = true;
                    ClampPath();
                    SetMouseP(_moused, true);
                }
                else if (e.KeyCode == Keys.W)
                    scrollDown = true;
                else if (e.KeyCode == Keys.A)
                    scrollLeft = true;
                else if (e.KeyCode == Keys.S)
                    scrollUp = true;
                else if (e.KeyCode == Keys.D)
                    scrollRight = true;
                if (scrollDown || scrollLeft || scrollUp || scrollRight)
                {
                    Timer_Tick(sender, null);
                    timer.Start();
                }

                //Debug.WriteLine(scrollDown || scrollLeft || scrollUp || scrollRight);
                //Debug.WriteLine(timer.Enabled);
            }
        }

        public void Map_KeyUp(object sender, KeyEventArgs e)
        {
            if (!inEnemyTurn)
            {
                //Debug.WriteLine("Map_KeyUp");
                //Debug.WriteLine(timer.Enabled);

                if (shift)
                {
                    shift = false;
                    SetMouseP(_moused, true);
                }
                if (e.KeyCode == Keys.W)
                    scrollDown = false;
                else if (e.KeyCode == Keys.A)
                    scrollLeft = false;
                else if (e.KeyCode == Keys.S)
                    scrollUp = false;
                else if (e.KeyCode == Keys.D)
                    scrollRight = false;
                if (!(scrollDown || scrollLeft || scrollUp || scrollRight))
                {
                    timer.Stop();
                    Map_MouseMove(sender, null);
                }
            }
        }
        private void Timer_Tick(object sender, EventArgs e)
        {
            float xs = xStart, ys = yStart;

            float scrollAmt = (float)(scrollSpeed * Math.Sqrt(Scale));
            scrollAmt *= (scrollTime + paintTime) / scrollTime;
            scrollAmt = Game.Rand.Gaussian(scrollAmt, .013f);

            //Debug.WriteLine("scrollAmt " + scrollAmt);

            if (scrollDown && !scrollUp)
                this.yStart -= scrollAmt;
            if (scrollUp && !scrollDown)
                this.yStart += scrollAmt;
            if (scrollLeft && !scrollRight)
                this.xStart -= scrollAmt;
            if (scrollRight && !scrollLeft)
                this.xStart += scrollAmt;

            CheckBounds(xs, ys);
            Invalidate();
            Map_MouseMove(sender, null);

            timer.Interval = Math.Max(1, Game.Rand.Round(scrollTime - paintTime));

            //Debug.WriteLine("timer.Interval " + timer.Interval);
        }
        public void Map_MouseWheel(object sender, MouseEventArgs e)
        {
            if (!inEnemyTurn)
            {
                CancelPathFind();

                float mult = e.Delta / Game.Rand.GaussianCapped(91f, .026f, 1);
                if (mult < 0)
                    mult = -1 / mult;
                else if (mult == 0)
                    mult = 1;

                Tile sel = MouseTile ?? SelTile;
                Point anchor;
                if (sel != null && GetMapCoords().Contains(sel.X, sel.Y))
                    anchor = sel.Location;
                else
                    anchor = new Point(GetMapX(Width / 2f), GetMapY(Height / 2f));
                float selX = GetX(anchor.X) + Scale / 2f;
                float selY = GetY(anchor.Y) + Scale / 2f;

                this.Scale *= mult;
                if (Scale < 1)
                    Scale = 1;
                else if (Scale > 169)
                    Scale = 169;
                if (this.CheckBounds(xStart, yStart) && mult > 1)
                    this.Scale /= mult;

                xStart += GetX(anchor.X) + Scale / 2f - selX;
                yStart += GetY(anchor.Y) + Scale / 2f - selY;

                this.Invalidate();
            }
        }
        private bool CheckBounds(float xs, float ys)
        {
            bool retVal = false;
            Rectangle mapCoords = GetMapCoords();
            Rectangle gameRect = Program.Game.Map.GameRect();
            if (mapCoords.Right - 1 <= gameRect.Left || mapCoords.Left >= gameRect.Right - 1)
            {
                retVal = true;
                this.xStart = xs;
            }
            if (mapCoords.Bottom - 1 <= gameRect.Top || mapCoords.Top >= gameRect.Bottom - 1)
            {
                retVal = true;
                this.yStart = ys;
            }
            return retVal;
        }

        private void Map_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
                researchTiles.Clear();

            if (!inEnemyTurn)
            {
                CancelPathFind();
                scrollDown = scrollLeft = scrollUp = scrollRight = false;

                int x = GetMapX(e.X), y = GetMapY(e.Y);

                Tile clicked = Program.Game.Map.GetVisibleTile(x, y);
                Tile orig = SelTile;
                void Select() => SetSelP(new(x, y));

                if (e.Button == MouseButtons.Left)
                {
                    Select();
                }
                else if (e.Button == MouseButtons.Right && SelTile != null && clicked != null && SelTile.Piece != null)
                {
                    if (SelTile.Piece.HasBehavior(out IAttacker attacker) && clicked.Piece != null && clicked.Piece.HasBehavior(out IKillable killable)
                        && attacker.Fire(killable))
                    {
                        Select();
                        Program.Moved(attacker);
                    }
                    else if (SelTile.Piece.HasBehavior(out IMovable movable))
                    {
                        //if (clicked.Piece is Treasure treasure)
                        //{
                        //    treasure.Collect(SelTile.Piece as PlayerPiece);
                        //}
                        //else
                        //{
                        bool DoMove(Tile dest)
                        {
                            bool moved = movable.Move(dest, out researchTiles);
                            if (dest.Piece is Treasure && !moved)
                            {
                                dest = dest.GetVisibleAdjacentTiles().OrderBy(t => SelTile.MoveDistTo(t)).FirstOrDefault(dest);
                                moved = movable.Move(dest, out researchTiles);
                            }
                            if (moved)
                            {
                                SelTile = movable.Piece.Tile;
                                //if (mousePath != null)
                                //{
                                //    mousePath.RemoveAt(0);
                                //    if (mousePath.Count < 2)
                                //        mousePath = null;
                                //}
                                PathFindAsync();
                                Program.Moved(movable);
                            }
                            return moved;
                        }

                        bool moved = false;
                        if (mousePath != null && mousePath.Count > 1)
                            moved = DoMove(GetTile(mousePath[1]));
                        if (!moved)
                            moved = DoMove(clicked);
                        //{

                        //    ////// if shift, move to closest point to line, respecing limit 
                        //    ////float limitedMove = LimitedMove(movable, out bool limitMove);
                        //    ////var path = limitMove ? mousePath : mousePath.Reverse<Point>();
                        //    //IEnumerable<Point> path = mousePath;
                        //    //foreach (var p in path.Reverse())
                        //    //{
                        //    //    var next = Program.Game.Map.GetVisibleTile(p);
                        //    //    if (next != null && next != SelTile)
                        //    //        if (SelTile.MoveDistTo(next) <= movable.MoveCur)
                        //    //            if (DoMove(next))
                        //    //                break;
                        //    //}
                        //}
                        ////}
                    }
                    else if (SelTile.Piece.HasBehavior(out IMissileSilo silo)
                        && clicked.Piece != null && clicked.Piece.HasBehavior(out IKillable k)
                        && silo.Fire(k))
                    {
                        Select();
                        Program.Moved(attacker);
                    }
                }

                //if (SelTile == orig)
                //{
                //    if (SelTile != null && SelTile == clicked)
                //        Program.Hold();
                //    else
                //        Program.Next(true);
                //}
            }
        }

        private void LblMouseAtt_MouseClick(object sender, MouseEventArgs e)
        {
            lblMouseAtt.Hide();

            var label = (Control)sender;
            DPoint formPoint = this.PointToClient(label.PointToScreen(e.Location));
            Map_MouseClick(this, new MouseEventArgs(e.Button, e.Clicks, formPoint.X, formPoint.Y, e.Delta));
        }
    }
}
