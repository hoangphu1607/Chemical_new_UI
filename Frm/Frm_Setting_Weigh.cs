using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace Weigh_Chemical_LVL.Frm
{
    public partial class Frm_Setting_Weigh : Form
    {

        public Frm_Setting_Weigh()
        {
            InitializeComponent();
            txt_qrcode_macan.Clear();
            txt_IP.Clear();
            txt_UserID.Clear();
            lbl_MaCan.Text = "";
            lbl_no.Text = "";
            lbl_No2.Text = "";
        }
        public string UserIDS;
        private string TT;
        private string TT2;
        private string TT3;
        private void Frm_Setting_Weigh_Shown(object sender, EventArgs e)
        {
            txt_qrcode_macan.Focus();

        }

        private void btnsearch_Click(object sender, EventArgs e)
        {
            tim_ds();
            if (gridView1.RowCount > 0)
            {
                btnedit.Enabled = true;
                btnDelete.Enabled = true;
            }
            btnadd.Enabled = true;
        }
        private void Dinh_Dang_Grid(DevExpress.XtraGrid.Views.Grid.GridView gridView, DevExpress.XtraGrid.GridControl gridControl)
        {
            try
            {
                string _font = "Arial";
                gridView.PaintStyleName = "Web";
                gridView.OptionsView.ColumnHeaderAutoHeight = DevExpress.Utils.DefaultBoolean.True;
                gridView.ColumnPanelRowHeight = 40;
                gridView.Appearance.Row.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                gridView.Appearance.HeaderPanel.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                gridView.RowHeight = 40;

                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView.Columns)
                {
                    col.AppearanceHeader.Font = new Font(_font, 13F, FontStyle.Bold);
                    col.AppearanceHeader.ForeColor = Color.DarkCyan;
                    col.AppearanceHeader.Options.UseFont = true;

                    col.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceHeader.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceHeader.Options.UseTextOptions = true;

                    col.AppearanceCell.Font = new Font(_font, 13F, FontStyle.Regular);
                    col.AppearanceCell.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                    col.AppearanceCell.Options.UseFont = true;
                    col.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceCell.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceCell.ForeColor = Color.Black;
                    col.AppearanceCell.Options.UseTextOptions = true;
                    col.OptionsColumn.ReadOnly = true;
                }
            }

            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

        }
        private async void tim_ds()
        {
            try
            {
                gridControl1.DataSource = null;
                DataTable dt = await new Cls.ClsExecuteSQL().Ds_IP_Can(txt_IP.Text);
                gridControl1.DataSource = dt;

                Dinh_Dang_Grid(gridView1, gridControl1);
                gridView1.OptionsView.ColumnAutoWidth = false;
                gridView1.OptionsView.RowAutoHeight = true;
                gridView1.BestFitColumns();
                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView1.Columns)
                {
                    col.BestFit();
                }
                gridView1.LayoutChanged();
                gridView1.RefreshData();
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

        }
        private async void tim_user()
        {
            try
            {
                gridControl2.DataSource = null;
                DataTable dt = await new Cls.ClsExecuteSQL().Ds_Limit_User(txt_UserID.Text);
                gridControl2.DataSource = dt;

                Dinh_Dang_Grid(gridView2, gridControl2);
                gridView2.OptionsView.ColumnAutoWidth = false;
                gridView2.OptionsView.RowAutoHeight = true;
                gridView2.BestFitColumns();
                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView2.Columns)
                {
                    col.BestFit();
                }
                gridView2.LayoutChanged();
                gridView2.RefreshData();

            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

        }
        private async void tim_Ipdata()
        {
            try
            {
                gridControl3.DataSource = null;
                DataTable dt = await new Cls.ClsExecuteSQL().Ds_TimIPData(UserIDS);
                gridControl3.DataSource = dt;

                Dinh_Dang_Grid(gridView3, gridControl3);
                gridView3.OptionsView.ColumnAutoWidth = false;
                gridView3.OptionsView.RowAutoHeight = true;
                gridView3.BestFitColumns();
                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView3.Columns)
                {
                    col.BestFit();
                }
                gridView3.LayoutChanged();
                gridView3.RefreshData();

            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

        }
        private void btnsearch2_Click(object sender, EventArgs e)
        {
            tim_user();
            if (gridView2.RowCount > 0)
            {
                btnedit2.Enabled = true;
                btnDelete2.Enabled = true;
            }
            btnadd2.Enabled = true;
        }

        private void btnadd_Click(object sender, EventArgs e)
        {
            TT = "add";
            btnadd.Enabled = false;
            btnedit.Enabled = false;
            btnDelete.Enabled = false;
            btnSave.Enabled = true;
            btnCancel.Enabled = true;
            btnsearch.Enabled = false;
            cbb_tencan.Enabled = true;
            txt_qrcode_macan.Clear();
            txt_IP.Clear();
            txt_IP.Enabled = true;
            cbb_tencan.SelectedIndex = 0;
            lbl_MaCan.Text = "";
            lbl_no.Text = "";
            txt_qrcode_macan.Enabled = true;
            this.gridView1.FocusedRowChanged -= gridView1_FocusedRowChanged;
            panelControl4.Enabled = false;
        }

        private void btnedit_Click(object sender, EventArgs e)
        {
            TT = "edit";
            btnadd.Enabled = false;
            btnedit.Enabled = false;
            btnDelete.Enabled = false;
            btnSave.Enabled = true;
            btnCancel.Enabled = true;
            txt_IP.Enabled = true;
            btnsearch.Enabled = false;
            cbb_tencan.Enabled = true;
            txt_qrcode_macan.Enabled = true;
            this.gridView1.FocusedRowChanged -= gridView1_FocusedRowChanged;
            panelControl4.Enabled = false;
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            TT = "delete";
            btnadd.Enabled = false;
            btnedit.Enabled = false;
            btnDelete.Enabled = false;
            btnSave.Enabled = true;
            btnCancel.Enabled = true;
            btnsearch.Enabled = false;
            lbl_MaCan.ForeColor = Color.Red;
            txt_IP.ForeColor = Color.Red;
            lbl_no.ForeColor = Color.Red;
            panelControl4.Enabled = false;
            this.gridView1.FocusedRowChanged -= gridView1_FocusedRowChanged;
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            TT = "";
            if (gridView1.RowCount > 0)
            {
                btnedit.Enabled = true;
                btnDelete.Enabled = true;
            }
            cbb_tencan.Enabled = false;
            btnadd.Enabled = true;
            btnCancel.Enabled = false;
            btnSave.Enabled = false;
            txt_IP.Enabled = false;
            txt_qrcode_macan.Clear();
            txt_qrcode_macan.Enabled = false;
            txt_IP.Clear();
            btnsearch.Enabled = true;
            lbl_MaCan.ForeColor = Color.Black;
            txt_IP.ForeColor = Color.Black;
            lbl_no.ForeColor = Color.Black;
            this.gridView1.FocusedRowChanged += gridView1_FocusedRowChanged;
            btnsearch.PerformClick();
            panelControl4.Enabled = true;
        }

        private void gridView1_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            if (gridView1.RowCount > 0)
            {
                string IP = gridView1.GetFocusedRowCellValue("IP")?.ToString();
                string Assets = gridView1.GetFocusedRowCellValue("Assets")?.ToString();
                string Name_Weigh = gridView1.GetFocusedRowCellValue("Name_Weigh")?.ToString();
                string No = gridView1.GetFocusedRowCellValue("No")?.ToString();

                txt_IP.Text = IP;
                cbb_tencan.Text = Name_Weigh;
                lbl_MaCan.Text = Assets;
                lbl_no.Text = No;
            }
            else
            {
                txt_IP.Clear();
                lbl_MaCan.Text = "";
                lbl_no.Text = "";
            }
        }

        private async void btnSave_Click(object sender, EventArgs e)
        {
            try
            {
                if (TT == "add")
                {
                    if (string.IsNullOrWhiteSpace(txt_IP.Text) || string.IsNullOrWhiteSpace(lbl_MaCan.Text))
                        throw new Exception($"IP hoạc mã cân rỗng!");
                    await new Cls.ClsExecuteSQL()._Insert_IP_Can(txt_IP.Text.Trim(), lbl_MaCan.Text, cbb_tencan.Text, UserIDS);
                }
                else if (TT == "edit")
                {
                    if (string.IsNullOrWhiteSpace(txt_IP.Text) || string.IsNullOrWhiteSpace(lbl_MaCan.Text) || string.IsNullOrWhiteSpace(lbl_no.Text))
                        throw new Exception($"IP và mã cân hoặc No rỗng!");
                    await new Cls.ClsExecuteSQL()._Update_IP_Can(txt_IP.Text.Trim(), lbl_MaCan.Text, cbb_tencan.Text, UserIDS, lbl_no.Text);
                }
                else if (TT == "delete")
                {
                    if (string.IsNullOrWhiteSpace(lbl_no.Text))
                        throw new Exception($"No. rỗng!");
                    await new Cls.ClsExecuteSQL()._Delete_IP_Can(lbl_no.Text);
                }
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Lưu thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            btnCancel.PerformClick();
        }

        private void txt_qrcode_macan_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar != (char)Keys.Enter)
                return;
            try
            {
                if (e.KeyChar == Convert.ToChar(Keys.Enter))
                {
                    lbl_MaCan.Text = txt_qrcode_macan.Text.Trim();
                    txt_qrcode_macan.Clear();
                }
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }

        private void gridView2_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            if (gridView2.RowCount > 0)
            {
                chk_admin.Checked = Convert.ToBoolean(gridView2.GetFocusedRowCellValue("Admin") ?? false);
                string user = gridView2.GetFocusedRowCellValue("UserID")?.ToString();
                string No = gridView2.GetFocusedRowCellValue("No")?.ToString();
                string Fac = gridView2.GetFocusedRowCellValue("Factory")?.ToString();
                txt_UserID.Text = user;
                lbl_No2.Text = No;

               

                if (!string.IsNullOrEmpty(Fac) && cbb_Fac.Items.Count > 0)
                {
                    int selectedIndex = -1;

                    for (int i = 0; i < cbb_Fac.Items.Count; i++)
                    {
                        if (cbb_Fac.Items[i].ToString().Equals(Fac, StringComparison.OrdinalIgnoreCase))
                        {
                            selectedIndex = i;
                            break;
                        }
                    }

                    cbb_Fac.SelectedIndex = (selectedIndex >= 0) ? selectedIndex : 0;
                }
            }
            else
            {
                txt_UserID.Clear();
                lbl_No2.Text = "";
            }
        }

        private void btnadd2_Click(object sender, EventArgs e)
        {
            TT2 = "add";
            btnadd2.Enabled = false;
            btnedit2.Enabled = false;
            btnDelete2.Enabled = false;
            btnSave2.Enabled = true;
            btnCancel2.Enabled = true;
            btnsearch2.Enabled = false;
            chk_admin.Checked = false;
            txt_UserID.Clear();
            this.gridView2.FocusedRowChanged -= gridView2_FocusedRowChanged;
            panelControl2.Enabled = false;
        }

        private async void btnSave2_Click(object sender, EventArgs e)
        {
            try
            {
                if (TT2 == "add")
                {
                    if (string.IsNullOrWhiteSpace(txt_UserID.Text))
                        throw new Exception($"user rỗng!");
                    await new Cls.ClsExecuteSQL()._Insert_User(txt_UserID.Text, chk_admin.Checked, cbb_Fac.Text);
                }
                else if (TT2 == "edit")
                {
                    if (string.IsNullOrWhiteSpace(txt_UserID.Text) || string.IsNullOrWhiteSpace(lbl_No2.Text))
                        throw new Exception($"user hoặc No. rỗng!");
                    await new Cls.ClsExecuteSQL()._Update_User_Can(txt_UserID.Text, lbl_No2.Text, chk_admin.Checked, cbb_Fac.Text);
                }
                else if (TT2 == "delete")
                {
                    if (string.IsNullOrWhiteSpace(lbl_No2.Text))
                        throw new Exception($"No. rỗng!");
                    await new Cls.ClsExecuteSQL()._Delete_User_Can(lbl_No2.Text);
                }
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Lưu thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                btnCancel2.PerformClick();
            }
           
        }

        private void btnCancel2_Click(object sender, EventArgs e)
        {
            TT2 = "";
            if (gridView2.RowCount > 0)
            {
                btnedit2.Enabled = true;
                btnDelete2.Enabled = true;
            }

            btnadd2.Enabled = true;
            btnCancel2.Enabled = false;
            btnSave2.Enabled = false;
            btnsearch2.Enabled = true;
            txt_UserID.ForeColor = Color.Black;
            this.gridView2.FocusedRowChanged += gridView2_FocusedRowChanged;
            chk_admin.Checked = false;
            panelControl2.Enabled = true;
            btnsearch2.PerformClick();
        }

        private void btnedit2_Click(object sender, EventArgs e)
        {

            TT2 = "edit";
            btnadd2.Enabled = false;
            btnedit2.Enabled = false;
            btnDelete2.Enabled = false;
            btnSave2.Enabled = true;
            btnCancel2.Enabled = true;
            btnsearch2.Enabled = false;
            this.gridView2.FocusedRowChanged -= gridView2_FocusedRowChanged;
            panelControl2.Enabled = false;
        }

        private void btnDelete2_Click(object sender, EventArgs e)
        {
            TT2 = "delete";
            btnadd2.Enabled = false;
            btnedit2.Enabled = false;
            btnDelete2.Enabled = false;
            btnSave2.Enabled = true;
            btnCancel2.Enabled = true;
            btnsearch2.Enabled = false;
            txt_UserID.ForeColor = Color.Red;
            lbl_No2.ForeColor = Color.Red;
            panelControl2.Enabled = false;
            this.gridView2.FocusedRowChanged -= gridView2_FocusedRowChanged;
        }

        private async void Frm_Setting_Weigh_Load(object sender, EventArgs e)
        {
            cbb_Fac.Items.Clear();
            DataTable dt = await new Cls.ClsExecuteSQL().Ds_Factory();
            if (dt.Rows.Count > 0)
            {
                foreach (DataRow row in dt.Rows)
                {
                    cbb_Fac.Items.Add(row[0].ToString());
                }
                
            }
        }

        private void btnadd3_Click(object sender, EventArgs e)
        {
            txt_ipdata.Clear();
            txt_data.Clear();
            TT3 = "add";
            btnadd3.Enabled = false;
            btnedit3.Enabled = false;
            btnDelete3.Enabled = false;
            btnSave3.Enabled = true;
            btnCancel3.Enabled = true;
            btnsearch3.Enabled = false;
            txt_ipdata.Enabled = true;
            txt_data.Enabled = true;
            this.gridView3.FocusedRowChanged -= gridView3_FocusedRowChanged;
            panelControl2.Enabled = false;
        }

        private void gridView3_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            if (gridView3.RowCount > 0)
            {
                txt_ipdata.Text = gridView3.GetFocusedRowCellValue("IP_Local_Machine")?.ToString();
                txt_data.Text = gridView3.GetFocusedRowCellValue("Data_Received")?.ToString();             
            }
            else
            {
                txt_ipdata.Clear();
                txt_data.Clear();
            }
        }

        private void btnedit3_Click(object sender, EventArgs e)
        {
            TT3 = "edit";
            btnadd3.Enabled = false;
            btnedit3.Enabled = false;
            btnDelete3.Enabled = false;
            btnSave3.Enabled = true;
            btnCancel3.Enabled = true;
            btnsearch3.Enabled = false;
            txt_ipdata.Enabled = true;
            txt_data.Enabled = true;
            this.gridView3.FocusedRowChanged -= gridView3_FocusedRowChanged;
            panelControl3.Enabled = false;
        }

        private void btnDelete3_Click(object sender, EventArgs e)
        {
            TT3 = "delete";
            btnadd3.Enabled = false;
            btnedit3.Enabled = false;
            btnDelete3.Enabled = false;
            btnSave3.Enabled = true;
            btnCancel3.Enabled = true;
            btnsearch3.Enabled = false;
            txt_ipdata.ForeColor = Color.Red;
            txt_data.ForeColor = Color.Red;
            panelControl3.Enabled = false;

            this.gridView3.FocusedRowChanged -= gridView3_FocusedRowChanged;
        }

        private void btnCancel3_Click(object sender, EventArgs e)
        {
            TT3 = "";
            if (gridView3.RowCount > 0)
            {
                btnedit3.Enabled = true;
                btnDelete3.Enabled = true;
            }

            btnadd3.Enabled = true;
            btnCancel3.Enabled = false;
            btnSave3.Enabled = false;
            btnsearch3.Enabled = true;
            txt_data.ForeColor = Color.Black;
            txt_ipdata.ForeColor = Color.Black;
            this.gridView3.FocusedRowChanged += gridView3_FocusedRowChanged;
            panelControl3.Enabled = true;
            txt_ipdata.Clear();
            txt_data.Clear();
            btnsearch3.PerformClick();
            txt_ipdata.Enabled = false;
            txt_data.Enabled = false;
        }

        private async void btnSave3_Click(object sender, EventArgs e)
        {
            try
            {
                if (TT3 == "add")
                {
                    if (string.IsNullOrWhiteSpace(txt_ipdata.Text) || string.IsNullOrWhiteSpace(txt_data.Text))
                        throw new Exception($"ip hoặc data rỗng!");
                    await new Cls.ClsExecuteSQL()._Insert_Ipdata(txt_ipdata.Text, txt_data.Text, UserIDS);
                }
                else if (TT3 == "edit")
                {
                    if (string.IsNullOrWhiteSpace(txt_ipdata.Text) || string.IsNullOrWhiteSpace(txt_data.Text) || gridView3.RowCount <= 0)
                        throw new Exception($"ip hoặc data rỗng!");
                    await new Cls.ClsExecuteSQL()._Update_Ip_data(txt_ipdata.Text,txt_data.Text, gridView3.GetFocusedRowCellValue("No")?.ToString(), UserIDS);
                }
                else if (TT3 == "delete")
                {
                    if (string.IsNullOrWhiteSpace(txt_ipdata.Text) || string.IsNullOrWhiteSpace(txt_data.Text) || gridView3.RowCount<=0)
                        throw new Exception($"ip hoặc data rỗng!");
                    await new Cls.ClsExecuteSQL()._Delete_IPdata(gridView3.GetFocusedRowCellValue("No")?.ToString());
                }
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Lưu thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err " + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                txt_ipdata.Clear();
                txt_data.Clear();
                btnCancel3.PerformClick();
            }
            
        }

        private void btnsearch3_Click(object sender, EventArgs e)
        {
            tim_Ipdata();
            if (gridView3.RowCount > 0)
            {
                btnedit3.Enabled = true;
                btnDelete3.Enabled = true;
            }
            btnadd3.Enabled = true;
        }
    }
}
