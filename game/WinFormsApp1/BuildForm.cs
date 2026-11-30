using ClassLibrary1;
using ClassLibrary1.Pieces;
using ClassLibrary1.Pieces.Behavior;
using ClassLibrary1.Pieces.Behavior.Combat;
using ClassLibrary1.Pieces.Players;
using ClassLibrary1.Pieces.Terrain;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AttackType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.AttackType;
using DefenseType = ClassLibrary1.Pieces.Behavior.Combat.CombatTypes.DefenseType;
using Tile = ClassLibrary1.Map.Map.Tile;

namespace WinFormsApp1
{
    public partial class BuildForm : DgvForm
    {
        private List<BuildRow> rows;
        private Tile selected;
        private Piece result;

        public BuildForm()
        {
            InitializeComponent();
            dataGridView1.CellContentClick += DataGridView1_CellClick;
        }

        public static bool CanBuild(Tile selected)
        {
            if (selected != null)
            {
                IBuilder.IBuildMech buildMech = GetBuilder<IBuilder.IBuildMech>(selected);
                IBuilder.IBuildConstructor buildConstructor = GetBuilder<IBuilder.IBuildConstructor>(selected);
                IBuilder.IBuildDrone buildDrone = GetBuilder<IBuilder.IBuildDrone>(selected);
                IBuilder.IBuildExtractor buildExtractor = GetBuilder<IBuilder.IBuildExtractor>(selected);
                IBuilder.IBuildOutpost buildOutpost = GetBuilder<IBuilder.IBuildOutpost>(selected);
                IBuilder.IBuildFactory buildFactory = GetBuilder<IBuilder.IBuildFactory>(selected);
                IBuilder.IBuildTurret buildTurret = GetBuilder<IBuilder.IBuildTurret>(selected);
                IBuilder.IBuildGenerator buildGenerator = GetBuilder<IBuilder.IBuildGenerator>(selected);
                Piece piece = selected.Piece;
                if (piece == null)
                {
                    if (buildMech != null)
                        return true;
                    if (buildConstructor != null)
                        return true;
                    if (buildDrone != null)
                        return true;
                }
                else if (piece is Resource)// || piece is IBuilder.IReplacer<Extractor>)
                {
                    if (buildExtractor != null)
                        return true;
                }
                //else if (piece is Outpost)
                //{
                //    if (buildFactory != null)
                //        return true;
                //    if (buildTurret != null)
                //        return true;
                //}
                else if (piece is Foundation)
                {
                    if (buildOutpost != null)
                        return true;
                    if (buildFactory != null)
                        return true;
                    if (buildTurret != null)
                        return true;
                    if (buildGenerator != null)
                        return true;
                }
            }
            return false;
        }
        public void BuilderDialogMech()
        {
            this.selected = null;
            dataGridView1.Hide();
            rows = [];
            result = null;
            GetBlueprints(Program.Game.Player.Core.GetBehavior<IBuilder.IBuildMech>());
            Display();
            //dataGridView1.Columns["Name"].Visible = false;
            //dataGridView1.Columns["Upgraded"].Visible = false;
            dataGridView1.Columns["Build"].Visible = false;
            //dataGridView1.Columns["Notify"].Visible = false;
            ShowDialog();
            //return result;
        }
        public Piece BuilderDialog(Tile selected)
        {
            dataGridView1.Hide();

            result = null;
            SetBuilderRows(selected);

            Display();

            if (rows.All(r => r.Blueprint == null))
            {
                if (rows.All(r => r.Turret == null))
                {
                    dataGridView1.Columns["Research"].Visible = false;
                    dataGridView1.Columns["Vision"].Visible = false;
                    dataGridView1.Columns["Attack"].Visible = false;
                    dataGridView1.Columns["Defense"].Visible = false;
                }
                dataGridView1.Columns["Blueprint"].Visible = false;
                dataGridView1.Columns["Movement"].Visible = false;
            }

            ShowDialog();
            return result;
        }
        private void SetBuilderRows(Tile selected)
        {
            this.selected = selected;
            rows = [];

            IBuilder.IBuildMech buildMech = GetBuilder<IBuilder.IBuildMech>(selected);
            IBuilder.IBuildConstructor buildConstructor = GetBuilder<IBuilder.IBuildConstructor>(selected);
            IBuilder.IBuildDrone buildDrone = GetBuilder<IBuilder.IBuildDrone>(selected);
            IBuilder.IBuildExtractor buildExtractor = GetBuilder<IBuilder.IBuildExtractor>(selected);
            IBuilder.IBuildOutpost buildOutpost = GetBuilder<IBuilder.IBuildOutpost>(selected);
            IBuilder.IBuildFactory buildFactory = GetBuilder<IBuilder.IBuildFactory>(selected);
            IBuilder.IBuildTurret buildTurret = GetBuilder<IBuilder.IBuildTurret>(selected);
            IBuilder.IBuildGenerator buildGenerator = GetBuilder<IBuilder.IBuildGenerator>(selected);

            if (buildConstructor != null && selected.Piece == null)
            {
                Constructor.Cost(Program.Game, out int energy, out int mass);
                BuildRow row = new(buildConstructor, selected, "Constructor", energy, mass, Constructor.Resilience);
                rows.Add(row);
            }
            if (buildDrone != null && selected.Piece == null)
            {
                Drone.Cost(Program.Game, out int energy, out int mass);
                BuildRow row = new(buildDrone, selected, "Drone", energy, mass, Drone.Resilience);
                rows.Add(row);
            }
            if (buildMech != null && selected.Piece == null)
            {
                GetBlueprints(buildMech);
            }
            if (buildExtractor != null && selected.Piece is Resource resource)
            {
                Extractor.Cost(resource, out int energy, out int mass);
                BuildRow row = new(buildExtractor, selected, "Extractor", energy, mass, resource.Resilience);
                rows.Add(row);
            }
            Foundation foundation = selected.Piece as Foundation;
            if (buildOutpost != null && foundation != null)
            {
                Outpost.Cost(Program.Game, out int energy, out int mass);
                BuildRow row = new(buildOutpost, selected, "Outpost", energy, mass, Outpost.Resilience);
                rows.Add(row);
            }
            if (buildFactory != null && foundation != null)
            {
                Factory.Cost(Program.Game, out int energy, out int mass);
                BuildRow row = new(buildFactory, selected, "Factory", energy, mass, Factory.Resilience);
                rows.Add(row);
            }
            if (buildTurret != null && foundation != null)
            {
                foreach (var bp in Turret.GetBlueprints(Program.Game))
                {
                    BuildRow row = new(buildTurret, bp);
                    rows.Add(row);
                }
            }
            if (buildGenerator != null && foundation != null)
            {
                Generator.Cost(Program.Game, out int energy, out int mass);
                BuildRow row = new(buildGenerator, selected, "Generator", energy, mass, Generator.Resilience);
                rows.Add(row);
            }
        }

        internal void BuilderCost(Tile selected, out int energy, out int mass)
        {
            SetBuilderRows(selected);
            GetCost(out energy, out mass);
        }

        internal Piece ReplaceDialog(Piece builder, Tile selected)
        {
            dataGridView1.Hide();

            result = null;
            SetReplaceRows(builder, selected);

            Display();

            if (rows.All(r => r.Turret == null))
            {
                dataGridView1.Columns["Research"].Visible = false;
                dataGridView1.Columns["Vision"].Visible = false;
                dataGridView1.Columns["Attack"].Visible = false;
                dataGridView1.Columns["Defense"].Visible = false;
            }
            dataGridView1.Columns["Upgraded"].Visible = false;
            dataGridView1.Columns["Blueprint"].Visible = false;
            dataGridView1.Columns["Movement"].Visible = false;

            ShowDialog();
            return result;
        }
        private void SetReplaceRows(Piece builder, Tile selected)
        {
            this.selected = selected;
            rows = [];

            //if (builder.HasBehavior(out IBuilder.IBuildExtractor buildExtractor) && selected.Piece is Extractor extractor)
            //{
            //    buildExtractor.Replace(false, extractor, out int energy, out int mass, out bool couldReplace, out _);
            //    if (couldReplace)
            //        rows.Add(new(buildExtractor, "Extractor", energy, mass, Extractor.Resilience));
            //}
            //else
            if (selected.Piece is FoundationPiece foundationPiece && builder.HasBehavior<IBuilder>(out var b))
            {
                bool replaceable;
                int energy, mass;
                foundationPiece.ReplaceOutpost(false, out energy, out mass, out replaceable);
                if (replaceable)
                    rows.Add(new(b.GetBehavior<IBuilder.IBuildOutpost>(), selected, "Outpost", energy, mass, Outpost.Resilience, replace: true));
                foundationPiece.ReplaceFactory(false, out energy, out mass, out replaceable);
                if (replaceable)
                    rows.Add(new(b.GetBehavior<IBuilder.IBuildFactory>(), selected, "Factory", energy, mass, Factory.Resilience, replace: true));
                bool any = false;
                foreach (var bp in Turret.GetBlueprints(Program.Game))
                {
                    foundationPiece.ReplaceTurret(false, bp.Laser, out energy, out mass, out _, out replaceable);
                    if (replaceable)
                    {
                        rows.Add(new(b.GetBehavior<IBuilder.IBuildTurret>(), bp, energy, mass, replace: true));
                        any = true;
                    }
                }
                if (any && foundationPiece is Turret turret)
                    rows.Insert(0, new(turret.Version));
                foundationPiece.ReplaceGenerator(false, out energy, out mass, out replaceable);
                if (replaceable)
                    rows.Add(new(b.GetBehavior<IBuilder.IBuildGenerator>(), selected, "Generator", energy, mass, Generator.Resilience, replace: true));
            }
        }
        internal void ReplaceCost(Tile selected, Piece builder, out int energy, out int mass)
        {
            SetReplaceRows(builder, selected);
            GetCost(out energy, out mass);
        }
        private void GetCost(out int energy, out int mass)
        {
            energy = 0;
            mass = 0;
            int idx = -1;
            if (rows.Count == 1)
            {
                idx = 0;
            }
            else
            {
                rows = [.. rows.Where(r => r.Notify)];
                if (rows.Count == 1)
                    idx = 0;
            }
            if (idx == -1)
                idx = rows.Count - 1;
            if (idx >= 0)
            {
                energy = (int)rows[idx].Energy;
                mass = (int)rows[idx].Mass;
            }
        }

        internal Piece CombineDialog(Tile selected)
        {
            dataGridView1.Hide();

            result = null;
            SetCombineRows(selected);

            Display();
            dataGridView1.Columns["Energy"].Visible = false;
            dataGridView1.Columns["Mass"].Visible = false;
            dataGridView1.Columns["Ratio"].Visible = false;
            dataGridView1.Columns["Notify"].Visible = false;
            ShowDialog();

            return result;
        }
        private void SetCombineRows(Tile selected)
        {
            this.selected = selected;
            rows = [];

            Mech mech = (Mech)selected?.Piece;
            foreach (Mech combine in mech?.GetCombinations() ?? [])
                rows.Add(new(combine.Name, combine, mech.Blueprint.CombinesWith(combine.Blueprint)));
        }

        internal void UpgradeDialog(MechBlueprint blueprint, int energy, int mass)
        {
            this.selected = null;
            dataGridView1.Hide();

            rows = [];
            result = null;

            rows.Add(new(null, null, 0, 0, blueprint));//blueprint.Energy, blueprint.Mass
            MechBlueprint upgrade = blueprint.UpgradeTo;
            while (upgrade != null)
            {
                int e = 0, m = 0;
                if (upgrade.UpgradeTo == null)
                {
                    e = energy;
                    m = mass;
                }
                rows.Add(new(null, null, e, m, upgrade));
                upgrade = upgrade.UpgradeTo;
            }

            Display();
            dataGridView1.Columns["Name"].Visible = false;
            dataGridView1.Columns["Upgraded"].Visible = false;
            dataGridView1.Columns["Build"].Visible = false;
            dataGridView1.Columns["Notify"].Visible = false;
            ShowDialog();
        }
        private void Display()
        {
            if (rows.Any())
            {
                dataGridView1.DataSource = rows;

                dataGridView1.Columns["Energy"].Visible = true;
                dataGridView1.Columns["Mass"].Visible = true;
                dataGridView1.Columns["Ratio"].Visible = true;
                dataGridView1.Columns["Blueprint"].Visible = true;
                dataGridView1.Columns["Research"].Visible = true;
                dataGridView1.Columns["Vision"].Visible = true;
                dataGridView1.Columns["Movement"].Visible = true;
                dataGridView1.Columns["Attack"].Visible = true;
                dataGridView1.Columns["Defense"].Visible = true;
                dataGridView1.Columns["Name"].Visible = true;
                dataGridView1.Columns["Notify"].Visible = true;
                dataGridView1.Columns["Build"].Visible = true;

                bool generator = rows.Any(r => r.Builder is IBuilder.IBuildGenerator);
                dataGridView1.Columns["Value"].Visible = generator;
                dataGridView1.Columns["Efficiency"].Visible = generator;

                dataGridView1.Columns["Upgraded"].Visible = rows.Any(r => !string.IsNullOrWhiteSpace(r.Upgraded));
                dataGridView1.Columns["Resilience"].Visible = rows.Count > 1;
                dataGridView1.Columns["Weapons"].Visible = CheckStats(b => b.Attacker, a => a.Type != AttackType.Kinetic);
                dataGridView1.Columns["Range"].Visible = CheckStats(b => b.Attacker, a => a.Range > Attack.MELEE_RANGE);
                dataGridView1.Columns["Shield"].Visible = CheckStats(b => b.Killable, k => k.Type == DefenseType.Shield);
                dataGridView1.Columns["Armor"].Visible = CheckStats(b => b.Killable, k => k.Type == DefenseType.Armor);

                //dataGridView1.Columns["Builder"].Visible = false;
                dataGridView1.Columns["IBlueprint"].Visible = false;
                dataGridView1.Columns["Turret"].Visible = false;
                dataGridView1.Columns["Mech"].Visible = false;

                dataGridView1.Columns["Ratio"].DefaultCellStyle.Format = "P0";
                //dataGridView1.Columns["Efficiency"].DefaultCellStyle.Format = "P0";
                dataGridView1.Columns["Resilience"].DefaultCellStyle.Format = "P0";

                dataGridView1.Columns["Build"].HeaderText = "";
                dataGridView1.Columns["Build"].DefaultCellStyle.Font = new Font(dataGridView1.DefaultCellStyle.Font, FontStyle.Bold);

                bool CheckStats<T>(Func<IBlueprint, IEnumerable<T>> Get, Func<T, bool> Predicate) =>
                    rows.Any(r => r.IBlueprint != null && Get(r.IBlueprint).Any(Predicate));

                BuildRow.DataGridView1 = dataGridView1;
                dataGridView1.Show();
            }
        }
        public static T GetBuilder<T>(Tile selected) where T : class, IBuilder
        {
            //check blocks
            return Game.Rand.Iterate(Program.Game.Player.PiecesOfType<T>())
                .FirstOrDefault(b => selected.GetDistance(b.Piece.Tile) <= b.Range);
        }
        public void GetBlueprints(IBuilder.IBuildMech buildMech)
        {
            foreach (MechBlueprint blueprint in Program.Game.Player.Research.Blueprints)
            {
                BuildRow row = new(buildMech, "Mech", blueprint.Energy, blueprint.Mass, blueprint);
                rows.Add(row);
            }
        }

        private void DataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            var senderGrid = (DataGridView)sender;
            if (selected != null
                && e.ColumnIndex >= 0 && e.ColumnIndex < senderGrid.Columns.Count
                && e.RowIndex >= 0 && e.RowIndex < rows.Count
                && senderGrid.Columns[e.ColumnIndex].Name == "Build")
            {
                BuildRow row = (BuildRow)rows[e.RowIndex];
                IBuilder builder = row.Builder;

                if (builder == null && selected.Piece is Mech mech)
                {
                    this.result = mech.Combine(row.Mech) ? mech : null;
                }
                else
                {
                    bool laser = row.Laser;

                    if (builder is IBuilder.IBuildMech buildMech)
                        this.result = buildMech.Build(selected, row.Blueprint);
                    if (builder is IBuilder.IBuildConstructor buildConstructor)
                        this.result = buildConstructor.Build(selected);
                    if (builder is IBuilder.IBuildDrone buildDrone)
                        this.result = buildDrone.Build(selected);

                    //if (selected.Piece is Extractor extractor && builder is IBuilder.IReplacer<Extractor> replaceExtractor)
                    //    this.result = replaceExtractor.Replace(true, extractor, out _, out _, out _, out _); 
                    else if (builder is IBuilder.IBuildExtractor buildExtractor)
                        this.result = buildExtractor.Build(selected.Piece as Resource);

                    if (selected.Piece is FoundationPiece foundationPiece)
                    {
                        if (row.Name == "Outpost")
                            this.result = foundationPiece.ReplaceOutpost(true, out _, out _, out _);
                        if (row.Name == "Factory")
                            this.result = foundationPiece.ReplaceFactory(true, out _, out _, out _);
                        if (row.Name.EndsWith("Turret"))
                            this.result = foundationPiece.ReplaceTurret(true, laser, out _, out _, out _, out _);
                        if (row.Name == "Generator")
                            this.result = foundationPiece.ReplaceGenerator(true, out _, out _, out _);
                    }
                    else
                    {
                        if (builder is IBuilder.IBuildOutpost buildOutpost)
                            this.result = buildOutpost.Build(selected.Piece as Foundation);
                        if (builder is IBuilder.IBuildFactory buildFactory)
                            this.result = buildFactory.Build(selected.Piece as Foundation);
                        if (builder is IBuilder.IBuildTurret buildTurret)
                            this.result = buildTurret.Build(selected.Piece as Foundation, laser);
                        if (builder is IBuilder.IBuildGenerator buildGenerator)
                            this.result = buildGenerator.Build(selected.Piece as Foundation);
                    }
                }

                if (result != null)
                    this.Close();
            }
        }

        public class BuildRow(IBuilder builder, Tile t, string name, double energy, double mass, double resilience, bool replace = false)
        {
            public readonly IBuilder Builder = builder;
            private readonly Tile tile = t;
            private readonly bool replace = replace;

            public BuildRow(string name, Mech mech, MechBlueprint blueprint)
                : this(null, name, 0, 0, blueprint)
            {
                this.Mech = mech;
            }
            public BuildRow(IBuilder builder, string name, double energy, double mass, MechBlueprint blueprint)
                : this(builder, null, name, energy, mass, blueprint?.Resilience ?? 0)
            {
                this.Blueprint = blueprint;
            }

            public BuildRow(Turret.Blueprint turret)
                : this(null, turret)
            { }
            public BuildRow(IBuilder builder, Turret.Blueprint turret)
                : this(builder, turret, turret.Energy, turret.Mass, false)
            { }
            public BuildRow(IBuilder builder, Turret.Blueprint turret, int energy, int mass, bool replace)
                : this(builder, null, turret.Name, energy, mass, turret.Resilience, replace)
            {
                this.Turret = turret;
            }

            internal bool Laser => Name.StartsWith("Laser");

            public static DataGridView DataGridView1 { private get; set; }

            public string Name { get; } = name;
            public double Energy { get; } = energy;
            public double Mass { get; } = mass;
            public double Ratio => Mass == 0 ? Energy : Energy / (double)Mass;
            public bool Notify
            {
                get
                {
                    if (Turret != null && Builder == null)
                        return false;
                    if (IBlueprint != null && !replace)
                        return Program.GetNotify(IBlueprint);
                    return Program.GetNotify(Builder, replace, Laser, Turret?.Version);
                }
                set
                {
                    if (IBlueprint != null && !replace)
                        Program.SetNotify(IBlueprint, value);
                    Program.SetNotify(Builder, value, replace, Laser, Turret?.Version);
                }
            }

            public Mech Mech { get; }
            public Turret.Blueprint Turret { get; }
            public MechBlueprint Blueprint { get; }
            public IBlueprint IBlueprint => (IBlueprint)Blueprint ?? Turret;

            public string Value
            {
                get
                {
                    if (Builder is IBuilder.IBuildGenerator && tile != null)
                    {
                        Generator.PlacementEfficiency(tile, out double value, out _);
                        return value.ToString("0.0");
                    }
                    return "";
                }
            }
            public string Efficiency
            {
                get
                {
                    if (Builder is IBuilder.IBuildGenerator && tile != null)
                    {
                        Generator.PlacementEfficiency(tile, out _, out double efficiency);
                        return efficiency.ToString("P0");
                    }
                    return "";
                }
            }

            public string Upgraded => Blueprint?.UpgradeFrom?.ToString() ?? string.Join(" + ", Blueprint?.ComboFrom ?? []);
            public int? Research => IBlueprint?.ResearchLevel;
            public double Resilience => resilience;
            public string Vision => Info.FormatDown(IBlueprint?.Vision);
            public string Movement => Blueprint == null ? null : string.Format("{1} / {2} +{0:0.0}",
                Blueprint.Movable.MoveInc, Blueprint.Movable.MoveMax, Blueprint.Movable.MoveLimit);
            public string Weapons => FormatAtt(a => a.Type.ToString());
            public string Range => FormatAtt(a => a.Range > ClassLibrary1.Pieces.Behavior.Combat.Attack.MELEE_RANGE ? a.Range.ToString("0.0") : "M");
            public string Attack => FormatAtt(a => a.Attack.ToString() + (a.Reload > 1 ? $"(+{a.Reload})" : ""));
            public int? Defense => FormatDef(DefenseType.Hits);
            public int? Shield => FormatDef(DefenseType.Shield);
            public int? Armor => FormatDef(DefenseType.Armor);

            public string Build
            {
                get => Mech != null ? "COMBINE"
                    : Program.Game.Player.Has(Energy, Mass)
                        && !Value.StartsWith('-')
                        && !(Turret != null && Builder == null)
                    ? "BUILD" : "";
                set => DataGridView1.Invalidate();
            }

            private int? FormatDef(DefenseType type)
            {
                var kill = IBlueprint?.Killable?.Where(k => k.Type == type).SingleOrDefault();
                return kill?.Defense;
            }
            private string FormatAtt(Func<IAttacker.Values, string> Get)
            {
                var data = IBlueprint?.Attacker?.Select(Get);
                if (data == null)
                    return null;
                if (data.All("0".Equals))
                    return "0";
                return string.Join(" , ", data);
            }
        }
    }
}
