using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class frm_Dialogchoice : Form
    {
        private readonly bool _isModernUi;
        private Panel _modernFooterPanel;

        public int SelectedColor { get; private set; }

        public frm_Dialogchoice(decimal Qty_DM)
        {
            InitializeComponent();
            _isModernUi = UiPreferenceStore.Load() == UiMode.Modern;

            try
            {
                var max = Qty_DM + 1;
                var showmax = (int)max;

                if (_isModernUi)
                {
                    int safeMax = Math.Max(trackBar1.Minimum, showmax);
                    trackBar1.Maximum = safeMax;
                    label4.Text = Convert.ToString(safeMax);
                    SelectedColor = trackBar1.Value;
                    label2.Text = FormatBatchCount(trackBar1.Value);
                    ApplyModernDialogChrome();
                    trackBar1.ValueChanged += (s, e) =>
                    {
                        label2.Text = FormatBatchCount(trackBar1.Value);
                        SelectedColor = trackBar1.Value;
                    };
                    trackBar1.Focus();
                    return;
                }

                label2.Text = trackBar1.Value.ToString();
                
                SelectedColor = trackBar1.Value;

                label4.Text = Convert.ToString(showmax);

                trackBar1.Maximum = showmax;

                trackBar1.Focus();
            }
            catch (Exception xx)
            {
                throw xx;
                
            }
        }

        private string FormatBatchCount(int count)
        {
            return Language.GroupENG ? $"{count} kg/load" : $"{count} kg/tua";
        }

        private void ApplyModernDialogChrome()
        {
            this.SuspendLayout();
            try
            {
                this.FormBorderStyle = FormBorderStyle.FixedDialog;
                this.MaximizeBox = false;
                this.MinimizeBox = false;
                this.StartPosition = FormStartPosition.CenterParent;
                this.Text = Language.GroupENG ? "Split Batch" : "Chia Mẻ";
                this.BackColor = UiTheme.CardBg;
                this.ClientSize = new Size(420, 236);
                this.AcceptButton = button1;

                label1.Visible = false;

                tableLayoutPanel1.Controls.Clear();
                tableLayoutPanel1.ColumnCount = 3;
                tableLayoutPanel1.ColumnStyles.Clear();
                tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14f));
                tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72f));
                tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14f));

                tableLayoutPanel1.RowCount = 3;
                tableLayoutPanel1.RowStyles.Clear();
                tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 84f));
                tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Absolute, 66f));

                label2.Dock = DockStyle.Fill;
                label2.Font = UiTheme.CreateUiFont(34f, FontStyle.Bold);
                label2.ForeColor = UiTheme.TextPrimary;
                label2.BackColor = UiTheme.CardBg;
                label2.TextAlign = ContentAlignment.MiddleCenter;
                label2.Margin = new Padding(0, 8, 0, 0);
                tableLayoutPanel1.Controls.Add(label2, 0, 0);
                tableLayoutPanel1.SetColumnSpan(label2, 3);

                label3.Dock = DockStyle.Fill;
                label3.Font = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);
                label3.ForeColor = UiTheme.TextMuted;
                label3.TextAlign = ContentAlignment.MiddleRight;
                tableLayoutPanel1.Controls.Add(label3, 0, 1);

                trackBar1.Dock = DockStyle.Fill;
                trackBar1.TickStyle = TickStyle.BottomRight;
                trackBar1.BackColor = UiTheme.CardBg;
                trackBar1.Margin = new Padding(4, 14, 4, 0);
                tableLayoutPanel1.Controls.Add(trackBar1, 1, 1);

                label4.Dock = DockStyle.Fill;
                label4.Font = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);
                label4.ForeColor = UiTheme.TextMuted;
                label4.TextAlign = ContentAlignment.MiddleLeft;
                tableLayoutPanel1.Controls.Add(label4, 2, 1);

                _modernFooterPanel = new Panel
                {
                    Dock = DockStyle.Fill,
                    Size = new Size(this.ClientSize.Width, 66),
                    BackColor = Color.FromArgb(248, 250, 252),
                    Padding = new Padding(16, 15, 20, 15),
                    Margin = new Padding(0)
                };
                _modernFooterPanel.Paint += (s, e) =>
                {
                    using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
                        e.Graphics.DrawLine(pen, 0, 0, _modernFooterPanel.Width, 0);
                };

                button1.Dock = DockStyle.Right;
                button1.FlatStyle = FlatStyle.Flat;
                button1.FlatAppearance.BorderSize = 0;
                button1.BackColor = UiTheme.HeaderNavy;
                button1.ForeColor = Color.White;
                button1.Font = UiTheme.CreateUiFont(10f, FontStyle.Bold);
                button1.Text = Language.GroupENG ? "Confirm" : "Xác nhận";
                button1.Width = 124;
                button1.UseVisualStyleBackColor = false;
                button1.Cursor = Cursors.Hand;

                _modernFooterPanel.Controls.Add(button1);
                tableLayoutPanel1.Controls.Add(_modernFooterPanel, 0, 2);
                tableLayoutPanel1.SetColumnSpan(_modernFooterPanel, 3);
            }
            finally
            {
                this.ResumeLayout(true);
            }
        }

        private void trackBar1_Scroll(object sender, EventArgs e)
        {
            label2.Text = _isModernUi ? FormatBatchCount(trackBar1.Value) : trackBar1.Value.ToString();
            SelectedColor = trackBar1.Value;
        }

        private void button1_Click(object sender, EventArgs e)
        {

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
