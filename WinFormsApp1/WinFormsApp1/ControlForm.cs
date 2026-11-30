using System.Diagnostics;

namespace WinFormsApp1
{
    public partial class ControlForm : Form
    {
        private readonly OverlayForm overlay;

        public ControlForm()
        {
            InitializeComponent();
            this.SetStyle(ControlStyles.DoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor, true);
            this.TransparencyKey = this.BackColor = Color.Fuchsia;

            overlay = new();// this);
        }

        private void ControlForm_Shown(object sender, EventArgs e)
        {
            this.TransparencyKey = this.BackColor = Color.Fuchsia;

            this.Height = (Screen.GetBounds(this).Height * 43) / 52 + 3;
            this.Width = ClientRectangle.Height + 22;

            overlay.Show();
            ControlForm_Changed(sender, e);
        }

        private void ControlForm_Changed(object sender, EventArgs e)
        {
            overlay?.Bounds = this.RectangleToScreen(this.ClientRectangle);
        }

        private void ControlForm_Activated(object sender, EventArgs e)
        {
            Debug.WriteLine("ControlForm_Activated'");
            overlay.Focus();
            this.Focus();
        }
    }
}
