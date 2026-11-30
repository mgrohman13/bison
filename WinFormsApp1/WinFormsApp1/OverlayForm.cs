using System.Diagnostics;

namespace WinFormsApp1
{
    public partial class OverlayForm : Form
    {
        //private readonly ControlForm control;

        private readonly Piece?[,] grid;
        private bool direction, spectate;
        private readonly Dictionary<Point, Enemy> graveyard = [];

        private int state = 0;
        private readonly List<Piece?[,]> states = [];
        private readonly List<Dictionary<Point, Enemy>> graveyards = [];

        private Piece? select;
        private Tuple<Piece, Piece>? combat;
        private bool guess;

        public OverlayForm()//ControlForm control)
        {
            //this.control = control;
            InitializeComponent();

            this.ResizeRedraw = true;
            this.SetStyle(ControlStyles.DoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor, true);

            grid = new Piece[10, 10];
        }
        private void OverlayForm_Load(object sender, EventArgs args)
        {
            this.TransparencyKey = this.BackColor = Color.LightGray;
            Init();
        }
        private void Init()
        {
            Array.Clear(grid);

            spectate = false;
            state = 0;
            states.Clear();
            graveyard.Clear();

            select = null;
            combat = null;
            guess = false;

            for (int y = 4; y < 6; y++)
            {
                for (int x = 2; x < 4; x++)
                    grid[x, y] = new Block(x, y);
                for (int x = 6; x < 8; x++)
                    grid[x, y] = new Block(x, y);
            }

            for (int x = 0; x < 10; x++)
            {
                for (int y = 0; y < 4; y++)
                    grid[x, y] = new Enemy(x, y);
                for (int y = 6; y < 10; y++)
                    grid[x, y] = new Player(x, y);
            }

            Save();
            state--;
        }
        private void OverlayForm_Activated(object sender, EventArgs args)
        {
            //control.Focus();
            //this.Focus();
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            base.OnPaint(args);
            Graphics graphics = args.Graphics;
            graphics.Clear(this.TransparencyKey);

            float scale = Scale();
            float inset = scale * 2 / 3f;

            Color[] colors = [Color.SlateBlue, Color.PaleVioletRed];
            if (direction)
                Array.Reverse(colors);

            Point? dead = select is Enemy e && graveyard.ContainsKey(e.start) ? new Point(e.x, e.y) : null;
            Dictionary<Point, char?> starts = [];
            if (ModifierKeys == Keys.Control)
            {
                starts = grid.OfType<Enemy>().Where(e => e.known is not null).ToDictionary(e => e.start, e => e.known);
                foreach (var pair in graveyard)
                    starts.TryAdd(pair.Key, pair.Value.known);
            }

            using Font f = new(this.Font.FontFamily, scale / 6f, FontStyle.Bold);
            for (int x = 0; x < 10; x++)
                for (int y = 0; y < 10; y++)
                {
                    using Pen p1 = new(Color.White, scale / 20f);
                    RectangleF r = new(x * scale, y * scale, scale, scale);

                    Piece? p = grid[x, y];
                    Enemy? enemy = p as Enemy;

                    Color c;
                    bool underscore = dead?.X == x && dead?.Y == y;
                    if (p is Block)
                        c = Color.DarkGray;
                    else if (p is Enemy)
                        c = colors[0];
                    else if (p is Player)
                        c = colors[1];
                    else
                        c = Color.White;
                    if (p is not null && p == select)
                    {
                        c = Color.FromArgb(c.R / 2, c.G / 2, c.B / 2);
                        underscore |= guess;

                        //using Pen p3 = new(Color.White, scale / 10f); 
                        if (enemy is not null)
                            graphics.DrawLine(p1, r.Left + scale / 2, r.Top + scale / 2, enemy.start.X * scale + scale / 2, enemy.start.Y * scale + scale / 2);
                    }

                    if (p is Block)
                        graphics.FillRectangle(Brushes.White, RectangleF.Inflate(r, -.5f, -.5f));

                    using Brush b = new SolidBrush(c);
                    graphics.FillEllipse(b, RectangleF.Inflate(r, -inset, -inset));

                    string? display = enemy?.Display;
                    if (p is Player player)
                        if (spectate)
                        {
                            if (player.spectate.HasValue)
                                display = player.spectate?.ToString();
                        }
                        else if (player.known)
                            graphics.DrawString("V", f, Brushes.White, r.Right - f.Size * 2.5f, r.Bottom - f.Size * 2.5f);
                    if (p?.moved == true)
                        graphics.DrawString("M", f, Brushes.White, r.Right - f.Size * 2.5f, r.Top);
                    if (display is not null)
                        graphics.DrawString(display.ToUpper(), f, Brushes.White, r.Left, r.Bottom - f.Size * 2.5f);
                    string? knownStart = starts.GetValueOrDefault(new Point(x, y))?.ToString().ToUpper();
                    if (knownStart is not null)
                        graphics.DrawString(knownStart, f, Brushes.LightSlateGray, r.Left, r.Top);

                    if (underscore)
                        graphics.DrawLine(p1, r.Left, r.Bottom - p1.Width, r.Left + f.Size, r.Bottom - p1.Width);
                    graphics.DrawRectangle(Pens.White, r);
                }

            if (combat is not null)
            {
                using Pen p2 = new(Color.SlateGray, scale / 10f);
                Piece att = combat.Item1;
                Piece def = combat.Item2;
                graphics.DrawLine(p2, att.x * scale + scale / 2, att.y * scale + scale / 2, def.x * scale + scale / 2, def.y * scale + scale / 2);
            }
        }

        private float Scale()
        {
            return Math.Min(ClientRectangle.Width / 10f, ClientRectangle.Height / 10f) - .1f;
        }

        private void OverlayForm_KeyPress(object sender, KeyPressEventArgs args)
        {
            char c = Char.ToLower(args.KeyChar);
            if (combat is not null && !"wasd".Contains(c))
            {
                Piece att = combat.Item1;
                Piece def = combat.Item2;
                Enemy enemy = att as Enemy ?? (Enemy)def;
                grid[att.x, att.y] = null;

                bool myAtt = att is Player;
                bool myWin = c == '+' || c == '=';
                bool myLoss = c == '-' || c == '_';
                Piece? win = !myWin && !myLoss ? null : myAtt == myWin ? att : def;
                bool scout = Math.Abs(att.x - def.x) + Math.Abs(att.y - def.y) > 1 && (att is Enemy || win is null);
                grid[def.x, def.y] = select = win;

                win?.Moved(def.x, def.y, false);
                if (win is Player p && (!spectate || p.spectate.HasValue))
                    p.Known();
                if (win is not Enemy)
                    AddGraveyard([enemy]);
                if (scout)
                    enemy.Known('2');
                select = enemy.known.HasValue ? null : enemy;

                ClearFlags();
                Save();
            }
            else
            {
                Enemy? enemy = select as Enemy;
                Player? player = select as Player;
                if (guess && enemy is not null)
                {
                    enemy.guess += c;
                    Save();
                }
                else
                {
                    if (c == 'n' && Confirm("Start new?", "Confirmation"))
                        Init();
                    else if (c == 'f')
                        Flip();
                    else if (c == 'x' && Confirm("Start new Spectate mode?", "Spectate"))
                        Spectate();
                    else if (c == 'u')
                        Undo();
                    else if (c == 'r')
                        Redo();
                    else if (enemy is not null || (spectate && player is not null))
                    {
                        if (((c >= '0' && c <= '9') || c == 'b'))
                        {
                            enemy?.Known(c);
                            player?.spectate = c;
                            select = null;
                            Save();
                        }
                        else if (enemy is not null && c == 'g')
                        {
                            guess = enemy.known is null;
                            Invalidate();
                        }
                    }
                }
            }

            static bool Confirm(string text, string caption)
            {
                return MessageBox.Show(text, caption, MessageBoxButtons.YesNo) == DialogResult.Yes;
            }
        }

        private void OverlayForm_KeyDown(object sender, KeyEventArgs args)
        {
            if ((args.KeyData & Keys.ControlKey) == Keys.ControlKey)
                Invalidate();
        }

        private void OverlayForm_KeyUp(object sender, KeyEventArgs args)
        {
            bool backspace = args.KeyCode == Keys.Back;
            if (backspace || args.KeyCode == Keys.Escape || args.KeyCode == Keys.Delete)
            {
                if (combat is null && select is Enemy enemy)
                {
                    enemy.Clear(backspace);
                    Save();
                }
            }
            else if (select is not null)
            {
                if ((args.KeyCode == Keys.Up || args.KeyCode == Keys.W) && select.y > 0)
                    MovePiece(select, select.x, select.y - 1);
                else if ((args.KeyCode == Keys.Down || args.KeyCode == Keys.S) && select.y < 9)
                    MovePiece(select, select.x, select.y + 1);
                else if ((args.KeyCode == Keys.Left || args.KeyCode == Keys.A) && select.x > 0)
                    MovePiece(select, select.x - 1, select.y);
                else if ((args.KeyCode == Keys.Right || args.KeyCode == Keys.D) && select.x < 9)
                    MovePiece(select, select.x + 1, select.y);
            }

            //if ((e.KeyData & Keys.ControlKey) == Keys.ControlKey)
            //    Invalidate();
        }
        private void OverlayForm_MouseClick(object sender, MouseEventArgs args)
        {
            ClearFlags();

            if (args.Button == MouseButtons.Left)
            {
                float scale = Scale();
                int x = (int)(args.X / scale);
                int y = (int)(args.Y / scale);
                if (select is not null && select != grid[x, y])
                    MovePiece(select, x, y);
                //        && )
                //    ;
                //else
                select = grid[x, y];
                Debug.WriteLine("MouseUp: ({0}, {1})", x, y);
            }
            else
            {
                select = null;
            }
            Invalidate();
        }

        private bool MovePiece(Piece from, int toX, int toY)
        {
            ClearFlags();

            Piece? to = grid[toX, toY];
            if (to is null || (from is not Block && to is not Block && (from is Player) != (to is Player)))
            {
                int dist = Math.Abs(from.x - toX) + Math.Abs(from.y - toY);
                bool scout = (dist > 1 && (from.x == toX || from.y == toY));
                scout &= ModifierKeys == Keys.Shift || ModifierKeys == Keys.Control || ModifierKeys == Keys.Alt;
                if (scout || dist == 1)
                {
                    if (to is null)
                    {
                        grid[from.x, from.y] = null;
                        grid[toX, toY] = from;
                        from.Moved(toX, toY, scout);
                        //select = null;
                        Save();
                    }
                    else
                        Attack(from, to);//, scout);
                    Invalidate();
                    return true;
                }
            }
            return false;
        }
        private void Attack(Piece from, Piece to)//, bool scout)
        {
            combat = new(from, to);
        }

        private void AddGraveyard(IEnumerable<Enemy> value)
        {
            foreach (Enemy e1 in value)
            {
                Point p = e1.start;
                graveyard.TryGetValue(p, out Enemy? e2);
                if (e2?.known is null)
                    graveyard[p] = e1;
                else
                    ;
            }
        }

        private void ClearFlags()
        {
            combat = null;
            guess = false;
        }
        private void Spectate()
        {
            Init();
            spectate = true;
        }

        private void Flip()
        {
            direction = !direction;
            Invalidate();
        }
        private void Undo()
        {
            state--;
            if (state < 0)
                state = 0;
            Clone(states[state], grid, graveyards[state], graveyard);
            Invalidate();
        }
        private void Redo()
        {
            state++;
            if (state == states.Count)
                state--;
            Clone(states[state], grid, graveyards[state], graveyard);
            Invalidate();
        }
        private void Save()
        {
            while (state < states.Count - 1)
                states.RemoveAt(states.Count - 1);
            state++;
            states.Add(Clone(grid, new Piece?[10, 10]));
            graveyards.Add(Clone(graveyard, []));
            Invalidate();
        }
        private static Piece?[,] Clone(Piece?[,] from, Piece?[,] to, Dictionary<Point, Enemy>? fromG = null, Dictionary<Point, Enemy>? toG = null)
        {
            //if (apply)
            //{
            //    //undo/redo still loses graveyard guess sometimes
            //    var enemies = from.OfType<Enemy>().ToDictionary(e => e.start, e => e);
            //    var before = enemies.Keys.ToHashSet();
            //    var after = to.OfType<Enemy>().Select(e => e.start).ToHashSet();
            //    before.ExceptWith(after);
            //    graveyard.RemoveAll(e => after.Contains(e.start));
            //    graveyard.AddRange(before.Select(p => enemies[p]));
            //}
            if (fromG is not null && toG is not null)
                Clone(fromG, toG);
            for (int x = 0; x < 10; x++)
                for (int y = 0; y < 10; y++)
                    to[x, y] = Piece.CloneNull(from[x, y]);
            return to;
        }
        private static Dictionary<Point, Enemy> Clone(Dictionary<Point, Enemy> fromG, Dictionary<Point, Enemy> toG)
        {
            toG.Clear();
            foreach (var pair in fromG)
                toG.Add(pair.Key, Piece.Clone(pair.Value));
            return toG;
        }

        private class Piece(int x, int y)
        {
            public int x = x, y = y;
            public bool moved;

            public Piece(Piece clone) : this(clone.x, clone.y)
            {
                this.moved = clone.moved;
            }

            internal virtual void Moved(int toX, int toY, bool scout)
            {
                this.x = toX;
                this.y = toY;
                moved = true;
            }

            public static T? CloneNull<T>(T? piece) where T : Piece
            {
                if (piece is null)
                    return null;
                return Clone(piece);
            }
            public static T Clone<T>(T piece) where T : Piece
            {
                if (piece is Enemy e)
                    return (T)(Piece)new Enemy(e);
                if (piece is Player p)
                    return (T)(Piece)new Player(p);
                if (piece is Block)
                    return piece;
                throw new Exception();
            }
        }
        private class Enemy : Piece
        {
            public readonly Point start;
            public char? known;
            public string? guess;

            public string? Display => known is not null ? (known == '0' ? "10" : known.ToString()) : guess;

            public Enemy(int x, int y) : base(x, y)
            {
                this.start = new(x, y);
            }
            public Enemy(Enemy clone) : base(clone)
            {
                this.start = clone.start;
                this.known = clone.known;
                this.guess = clone.guess;
            }

            internal override void Moved(int toX, int toY, bool scout)
            {
                Scout(scout);
                base.Moved(toX, toY, scout);
            }

            internal void Scout(bool scout)
            {
                if (scout)
                    Known('2');
            }
            internal void Known(char c)
            {
                known = c;
            }
            internal void Clear(bool backspace)
            {
                known = null;
                if (backspace && guess is not null && guess.Length > 2)
                    guess = guess[0..^2];
                else
                    guess = null;
            }
        }
        private class Player : Piece
        {
            public bool known;
            public char? spectate;
            public Player(int x, int y) : base(x, y) { }
            public Player(Player clone) : base(clone)
            {
                this.known = clone.known;
            }

            internal override void Moved(int toX, int toY, bool scout)
            {
                if (scout)
                    Known();
                base.Moved(toX, toY, scout);
            }

            internal void Known()
            {
                known = true;
            }
        }
        private class Block(int x, int y) : Piece(x, y)
        {
        }
    }
}
