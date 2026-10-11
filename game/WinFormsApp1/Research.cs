using ClassLibrary1;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Type = ClassLibrary1.Research.Type;

namespace WinFormsApp1
{
    public partial class ResearchForm : Form
    {
        private static ResearchForm Form;

        public ResearchForm()
        {
            InitializeComponent();

            ColumnHeader header = new()
            {
                Text = "col1",
                Name = "col1",
            };
            lvwAlso.HeaderStyle = ColumnHeaderStyle.None;
            lvwAlso.Scrollable = true;
            lvwAlso.View = View.Details;
            lvwAlso.Columns.Add(header);
            lvwAlso.Enabled = true;
            lvwAlso.AutoResizeColumns(ColumnHeaderAutoResizeStyle.HeaderSize);
        }

        public static bool ShowForm()
        {
            Form ??= new ResearchForm();

            if (Form.ShowDialog() == DialogResult.OK && Form.GetSelected().HasValue)
            {
                Type selected = Form.GetSelected().Value;
                Research research = Program.Game.Player.Research;
                if (research.Available.Contains(selected))
                    research.Researching = selected;
                Program.ViewedResearch = true;
                return true;
            }
            return false;
        }

        public override void Refresh()
        {
            Research research = Program.Game.Player.Research;
            this.lblTotal.Text = research.ResearchCur.ToString();

            this.lblUpgInf.Hide();

            Type? sel = GetSelected();
            Type? s = sel ?? GetSelected(lbxDone);
            if (s.HasValue)
            {
                Type selected = s.Value;

                this.lblName.Text = selected.ToString();
                this.lblLast.Text = research.GetLast(selected).ToString();
                this.lblProgress.Text = research.GetProgress(selected).ToString();

                if (research.Available.Contains(selected))
                {
                    this.lblCost.Text = research.GetCost(selected).ToString();
                    this.lblCost.Show();
                    this.label6.Show();
                }
                else
                {
                    this.lblCost.Hide();
                    this.label6.Hide();
                }

                if (sel.HasValue)
                {
                    this.lblUpgInf.Text = research.GetUpgInfo(sel.Value);
                    this.lblUpgInf.Show();
                }

                IEnumerable<Type> unlocks = cbxAll.Checked ? Research.GetAllUnlocks(selected) : Research.GetUnlocks(selected);
                if (cbxFilter.Checked)
                    unlocks = FilterDone(unlocks);
                if (unlocks.Any())
                {
                    bool done = research.Done.Contains(selected);
                    this.label3.Text = done ? "Unlocked" : "Unlocks";
                    this.label3.Font = new Font(this.label3.Font, done ? FontStyle.Italic : FontStyle.Regular);
                    this.lbxUnlocks.DataSource = unlocks.OrderBy(t => (int)t).ToArray();
                    this.label3.Show();
                    this.lbxUnlocks.Show();
                    this.cbxAll.Show();
                    this.cbxFilter.Show();
                }
                else
                {
                    this.lbxUnlocks.Hide();
                    this.label3.Hide();
                    this.lvwAlso.Hide();
                    this.label8.Hide();
                    this.cbxAll.Hide();
                    this.cbxFilter.Hide();
                }

                this.lblName.Show();
                this.lblLast.Show();
                this.lblProgress.Show();
                this.label4.Show();
                this.label5.Show();
            }
            else
            {
                this.lblName.Hide();
                this.lblLast.Hide();
                this.lblProgress.Hide();
                this.lblCost.Hide();
                this.label4.Hide();
                this.label5.Hide();
                this.label6.Hide();
            }

            base.Refresh();
        }

        public void RefreshLB()
        {
            Research research = Program.Game.Player.Research;
            Type[] available = [.. research.Available
                .OrderBy(t => research.GetCost(t) - research.GetProgress(t))
                .ThenByDescending(t => (int)t)];
            this.lbxAvailable.DataSource = available;
            this.lbxDone.DataSource = research.Done.OrderByDescending(research.GetLast).ToArray();

            this.lbxAvailable.SetSelected(Array.IndexOf(available, research.Researching), true);

            this.Refresh();
        }

        private void Research_Shown(object sender, EventArgs e)
        {
            this.RefreshLB();
        }
        private void LB_SelectedValueChanged(object sender, EventArgs e)
        {
            if (((ListBox)sender).SelectedValue != null)
                if (sender == lbxAvailable)
                    this.lbxDone.ClearSelected();
                else
                    this.lbxAvailable.ClearSelected();

            this.Refresh();
        }

        private Type? GetSelected()
        {
            return GetSelected(lbxAvailable);
        }
        private static Type? GetSelected(ListBox box)
        {
            return box.SelectedValue == null ? null : (Type)box.SelectedValue;
        }

        private void LbAvailable_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void LbxUnlocks_SelectedValueChanged(object sender, EventArgs e)
        {
            Type? main = GetSelected() ?? GetSelected(lbxDone);
            Type? selected = GetSelected(lbxUnlocks);

            this.lvwAlso.Hide();
            this.label8.Hide();
            if (selected.HasValue)
            {
                IEnumerable<Type> types = cbxAll.Checked ? Research.GetAllDependencies(selected.Value) : Research.GetDependencies(selected.Value);
                if (cbxFilter.Checked)
                    types = FilterDone(types);
                if (main.HasValue)
                    types = [.. types.Where(t => t != main.Value)];
                if (types.Any())
                {
                    this.lvwAlso.Items.Clear();
                    int idx = 0;
                    foreach (Type type in types.OrderBy(t => (int)t))
                    {
                        this.lvwAlso.Items.Add(type.ToString());
                        if (Program.Game.Player.Research.Done.Contains(type))
                            this.lvwAlso.Items[idx].Font = new Font(lvwAlso.Font, FontStyle.Italic);
                        idx++;
                    }
                    this.lvwAlso.Show();
                    this.label8.Show();
                    //if (this.Width < 610)
                    //    this.Width = 610;
                }
            }
        }
        private static IEnumerable<Type> FilterDone(IEnumerable<Type> types)
        {
            return types.Where(t => !Program.Game.Player.Research.Done.Contains(t));
        }

        private void CBX_CheckedChanged(object sender, EventArgs e)
        {
            this.Refresh();
        }
    }
}
