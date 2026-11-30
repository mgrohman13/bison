using System;
using System.Data;
using System.Windows.Forms;

namespace WinFormsApp1
{
    public partial class DgvForm : Form
    {
        private readonly static DgvForm Singleton = new();

        public DgvForm()
        {
            InitializeComponent();
            dataGridView1.PreviewKeyDown += DataGridView1_PreviewKeyDown;
            button1.Click += Button1_Click;
            FormClosing += DgvForm_FormClosing;
        }

        private void DataGridView1_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            dataGridView1.EndEdit();
            if (e.KeyCode == Keys.Escape)
                this.Close();
        }

        private void Button1_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void DgvForm_FormClosing(object sender, EventArgs e)
        {
            dataGridView1.EndEdit();
        }

        private void DgvForm_AdjustWidth(object sender, EventArgs e)
        {
            this.Width = dataGridView1.PreferredSize.Width + 13;
            this.Height = dataGridView1.PreferredSize.Height + 26;
        }

        public static void ShowData(string name, DataTable data, string[] formats = null)
        {
            Singleton.Text = name;

            DataGridView dgv = Singleton.dataGridView1;
            dgv.DataSource = data;
            DataGridViewColumnCollection columns = dgv.Columns;
            for (int a = 1; a < columns.Count; a++)
            {
                columns[a].DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopRight;
                string format = formats?[a];
                if (format == null && (data.Columns[a].DataType == typeof(float) || data.Columns[a].DataType == typeof(double)))
                    format = "0.0";
                columns[a].DefaultCellStyle.Format = format ?? string.Empty;
            }
            Singleton.ShowDialog();
        }
    }
}
