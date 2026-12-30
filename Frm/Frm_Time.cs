using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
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
    public partial class Frm_Time : Form
    {
        public string IP;
        public string TG;
        private readonly bool _isModernUi;

        public Frm_Time()
        {
            InitializeComponent();
            _isModernUi = UiPreferenceStore.Load() == UiMode.Modern;
            if (_isModernUi)
            {
                ApplyModernTimeChrome();
            }
        }

        private string FormatTimeReadout(int seconds)
        {
            return Language.GroupENG ? $"{seconds}s" : $"{seconds} giây";
        }

        private void ApplyModernTimeChrome()
        {
            this.SuspendLayout();
            try
            {
                this.FormBorderStyle = FormBorderStyle.FixedDialog;
                this.BackColor = UiTheme.CardBg;
                this.Text = Language.GroupENG ? "Setting Time" : "Cài Đặt Thời Gian";
                this.ClientSize = new Size(440, 236);

                panelControl1.Visible = false;

                panelControl3.BorderStyle = BorderStyles.NoBorder;
                panelControl3.BackColor = UiTheme.CardBg;
                panelControl3.Dock = DockStyle.Top;
                panelControl3.Height = 84;
                panelControl3.Padding = new Padding(16, 12, 16, 0);

                lbl_tg.BackColor = UiTheme.CardBg;
                lbl_tg.ForeColor = UiTheme.TextPrimary;
                lbl_tg.Font = UiTheme.CreateUiFont(34f, FontStyle.Bold);
                lbl_tg.Text = FormatTimeReadout(3);

                panelControl2.BorderStyle = BorderStyles.NoBorder;
                panelControl2.BackColor = UiTheme.CardBg;
                panelControl2.Dock = DockStyle.Top;
                panelControl2.Height = 84;
                panelControl2.Padding = new Padding(22, 2, 22, 6);

                panelControl4.BorderStyle = BorderStyles.NoBorder;
                panelControl4.BackColor = Color.FromArgb(248, 250, 252);
                panelControl4.Dock = DockStyle.Fill;
                panelControl4.Padding = new Padding(20, 15, 20, 15);
                panelControl4.Paint -= PanelControl4_ModernPaint;
                panelControl4.Paint += PanelControl4_ModernPaint;

                // Ensure top-to-bottom Dock order: panelControl3 (readout), panelControl2 (trackbar), panelControl4 (footer)
                this.Controls.SetChildIndex(panelControl4, 0);
                this.Controls.SetChildIndex(panelControl2, 1);
                this.Controls.SetChildIndex(panelControl3, 2);

                labelControl1.Visible = false;

                lbl_ip.Dock = DockStyle.Left;
                lbl_ip.AutoSizeMode = LabelAutoSizeMode.None;
                lbl_ip.BorderStyle = BorderStyles.Simple;
                lbl_ip.Appearance.BackColor = Color.FromArgb(241, 245, 249);
                lbl_ip.Appearance.BorderColor = UiTheme.CardBorder;
                lbl_ip.Appearance.ForeColor = UiTheme.TextPrimary;
                lbl_ip.Appearance.Font = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);
                lbl_ip.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                lbl_ip.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                lbl_ip.Appearance.Options.UseBackColor = true;
                lbl_ip.Appearance.Options.UseBorderColor = true;
                lbl_ip.Appearance.Options.UseForeColor = true;
                lbl_ip.Appearance.Options.UseFont = true;
                lbl_ip.Appearance.Options.UseTextOptions = true;
                lbl_ip.Width = 164;

                btn_luu.Dock = DockStyle.Right;
                btn_luu.ImageOptions.Image = null;
                btn_luu.Text = Language.GroupENG ? "Save" : "Lưu";
                btn_luu.Width = 116;
                btn_luu.Appearance.Font = UiTheme.CreateUiFont(10f, FontStyle.Bold);
                btn_luu.Appearance.Options.UseFont = true;
                UiTheme.StyleModernButton(btn_luu, UiTheme.HeaderNavy, Color.White);
                this.AcceptButton = btn_luu;
            }
            finally
            {
                this.ResumeLayout(true);
            }
        }

        private void PanelControl4_ModernPaint(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
            {
                e.Graphics.DrawLine(pen, 0, 0, panelControl4.Width, 0);
            }
        }

        private void Frm_Time_Load(object sender, EventArgs e)
        {
            int _min = 3;
            int _max = 15;
            trackBarControl1.Properties.Minimum = _min;
            trackBarControl1.Properties.Maximum = _max;
            trackBarControl1.Properties.TickFrequency = 1;
            trackBarControl1.Properties.ShowValueToolTip = true;
            trackBarControl1.Value = 0;

            trackBarControl1.Properties.ShowLabels = true;
            trackBarControl1.Properties.LabelAppearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            trackBarControl1.Properties.Labels.Clear();

            if (_isModernUi)
            {
                trackBarControl1.Properties.LabelAppearance.Font = UiTheme.CreateUiFont(8.75f, FontStyle.Regular);
                trackBarControl1.Properties.LabelAppearance.ForeColor = UiTheme.TextMuted;
                trackBarControl1.Properties.AppearanceFocused.ForeColor = Color.FromArgb(37, 99, 235);
                for (int i = _min; i <= _max; i++)
                {
                    trackBarControl1.Properties.Labels.Add(
                        new DevExpress.XtraEditors.Repository.TrackBarLabel(i.ToString(), i)
                    );
                }

                int tgVal;
                if (!int.TryParse(TG, out tgVal))
                    tgVal = _min;
                if (tgVal < _min) tgVal = _min;
                if (tgVal > _max) tgVal = _max;

                trackBarControl1.Value = tgVal;
                lbl_tg.Text = FormatTimeReadout(tgVal);
                lbl_ip.Text = string.IsNullOrWhiteSpace(IP) ? "—" : IP;
                return;
            }

            trackBarControl1.Properties.LabelAppearance.Font = new Font("Times New Roman", 12, FontStyle.Bold);

            for (int i = 0; i <= _max; i++)
            {
                trackBarControl1.Properties.Labels.Add(
                    new DevExpress.XtraEditors.Repository.TrackBarLabel($"{i}s", i)
                );
            }
            trackBarControl1.Properties.LabelAppearance.ForeColor = Color.DarkBlue;
            trackBarControl1.Value = Convert.ToInt32(TG);
            lbl_tg.Text = $"{TG}s";
            lbl_ip.Text = IP;
            int labelWidth = 35;
            int totalLabels = trackBarControl1.Properties.Maximum - trackBarControl1.Properties.Minimum + 1;
            int trackWidth = totalLabels * labelWidth;
            trackBarControl1.Width = trackWidth;
            this.Width = trackWidth + 100;

            btn_luu.Left = (panelControl4.Width - btn_luu.Width) / 2;
            btn_luu.Top = (panelControl4.Height * 2 / 4);
        }

        private void trackBarControl1_EditValueChanged(object sender, EventArgs e)
        {
            int value = (int)trackBarControl1.Value;
            lbl_tg.Text = _isModernUi ? FormatTimeReadout(value) : $"{value}s";
        }

        private async void btn_luu_Click(object sender, EventArgs e)
        {
            try
            {
                string tgText = (lbl_tg.Text ?? string.Empty).Replace("giây", "").Replace("s", "").Trim();
                int tg = 0;
                if (int.TryParse(tgText, out tg))
                {
                    if (string.IsNullOrWhiteSpace(tg.ToString()) || string.IsNullOrWhiteSpace(IP))
                        throw new Exception("Không có IP hoặc thời gian!");
                    if (!await new Cls.ClsExecuteSQL()._Check_TG(IP))
                    {
                        if (!await new Cls.ClsExecuteSQL()._Insert_TG(IP, tg))
                            throw new Exception("Thêm thời gian thất bại!");
                    }
                    else
                    {
                        if (!await new Cls.ClsExecuteSQL()._Update_TG(IP, tg))
                            throw new Exception("Cập nhật thời gian thất bại!");

                    }
                }
                else
                {
                    throw new Exception("Lỗi: Giá trị thời gian không hợp lệ");
                }
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Lưu thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err:\n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

        }
    }
}
