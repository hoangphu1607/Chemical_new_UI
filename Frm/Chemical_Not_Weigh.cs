using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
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
    public partial class Chemical_Not_Weigh : Form
    {
        private readonly bool _isModernUi;
        private Panel _modernSpacerPanel;

        public string _UserID { get; set; }
        public Chemical_Not_Weigh()
        {
            InitializeComponent();
            Height = 720;
            Width = 910;
            gridView1.ViewCaption = "DANH SÁCH HỢP CHẤT";
            gridView2.ViewCaption = "DANH SÁCH HỢP CHẤT KHÔNG CÂN";

            _isModernUi = UiPreferenceStore.Load() == UiMode.Modern;
            if (_isModernUi)
            {
                ApplyModernChemicalNotWeighChrome();
            }
        }

        private void ApplyModernChemicalNotWeighChrome()
        {
            this.SuspendLayout();
            try
            {
                this.BackColor = UiTheme.CanvasBg;
                this.Size = new Size(980, 740);
                this.Padding = new Padding(12);
                this.Text = Language.GroupENG ? "Chemical Not Weigh" : "Hóa Chất Không Cân";

                // Hide legacy middle banner panel; place btn_add cleanly inside top toolbar
                panelControl2.Visible = false;

                _modernSpacerPanel = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 10,
                    BackColor = UiTheme.CanvasBg
                };
                this.Controls.Add(_modernSpacerPanel);
                this.Controls.SetChildIndex(panelControl5, 0);
                this.Controls.SetChildIndex(_modernSpacerPanel, 1);
                this.Controls.SetChildIndex(panelControl1, 2);

                StyleModernCardContainer(panelControl1);
                StyleModernCardContainer(panelControl5);

                panelControl4.BorderStyle = BorderStyles.NoBorder;
                panelControl4.BackColor = UiTheme.CardBg;
                panelControl4.Padding = new Padding(4, 0, 4, 4);

                panelControl7.BorderStyle = BorderStyles.NoBorder;
                panelControl7.BackColor = UiTheme.CardBg;
                panelControl7.Padding = new Padding(4, 0, 4, 4);

                StyleModernToolbar(panelControl3, labelControl2, txt_ma, labelControl1, txt_ten, btn_tim_kiem, includeAddButton: true);
                StyleModernToolbar(panelControl6, labelControl3, txt_ma2, labelControl4, txt_ten2, btn_timkiem2, includeAddButton: false);

                UiTheme.StyleModernGrid(gridView1, gridControl1);
                UiTheme.StyleModernGrid(gridView2, gridControl2);
                StyleModernViewCaption(gridView1);
                StyleModernViewCaption(gridView2);

                this.SizeChanged += (s, e) => LayoutModernSplitAndToolbars();
                panelControl3.SizeChanged += (s, e) => LayoutToolbarRow(panelControl3, labelControl2, txt_ma, labelControl1, txt_ten, btn_tim_kiem, btn_add);
                panelControl6.SizeChanged += (s, e) => LayoutToolbarRow(panelControl6, labelControl3, txt_ma2, labelControl4, txt_ten2, btn_timkiem2, null);

                LayoutModernSplitAndToolbars();
            }
            finally
            {
                this.ResumeLayout(true);
            }
        }

        private static void StyleModernCardContainer(DevExpress.XtraEditors.PanelControl panel)
        {
            panel.BorderStyle = BorderStyles.Simple;
            panel.Appearance.BorderColor = UiTheme.CardBorder;
            panel.Appearance.BackColor = UiTheme.CardBg;
            panel.Appearance.Options.UseBorderColor = true;
            panel.Appearance.Options.UseBackColor = true;
            panel.BackColor = UiTheme.CardBg;
        }

        private void StyleModernToolbar(
            DevExpress.XtraEditors.PanelControl toolbar,
            DevExpress.XtraEditors.LabelControl lblCode,
            TextBox txtCode,
            DevExpress.XtraEditors.LabelControl lblName,
            TextBox txtName,
            DevExpress.XtraEditors.SimpleButton btnSearch,
            bool includeAddButton)
        {
            toolbar.BorderStyle = BorderStyles.NoBorder;
            toolbar.BackColor = UiTheme.CardBg;
            toolbar.Height = 48;

            lblCode.Text = "Mã HC";
            lblName.Text = "Tên HC";

            Font lblFont = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);
            Font txtFont = UiTheme.CreateUiFont(10.5f, FontStyle.Regular);
            Font btnFont = UiTheme.CreateUiFont(9.5f, FontStyle.Bold);

            foreach (var lbl in new[] { lblCode, lblName })
            {
                lbl.Appearance.Font = lblFont;
                lbl.Appearance.ForeColor = UiTheme.TextPrimary;
                lbl.Appearance.Options.UseFont = true;
                lbl.Appearance.Options.UseForeColor = true;
            }

            foreach (var txt in new[] { txtCode, txtName })
            {
                txt.Font = txtFont;
                txt.ForeColor = UiTheme.TextPrimary;
                txt.BackColor = Color.White;
                txt.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            }

            btnSearch.Dock = DockStyle.None;
            btnSearch.ImageOptions.Image = null;
            btnSearch.Text = "Tìm kiếm";
            btnSearch.Appearance.Font = btnFont;
            btnSearch.Appearance.Options.UseFont = true;
            UiTheme.StyleModernButton(btnSearch, UiTheme.HeaderNavy, Color.White);

            if (includeAddButton)
            {
                toolbar.Controls.Add(btn_add);
                btn_add.Dock = DockStyle.None;
                btn_add.ImageOptions.Image = null;
                btn_add.Text = "Thêm vào DS không cân";
                btn_add.Appearance.Font = btnFont;
                btn_add.Appearance.Options.UseFont = true;
                UiTheme.StyleModernButton(btn_add, Color.FromArgb(21, 128, 61), Color.White);
            }
        }

        private void LayoutModernSplitAndToolbars()
        {
            if (!_isModernUi) return;

            int available = Math.Max(300, this.ClientSize.Height - this.Padding.Vertical - (_modernSpacerPanel != null ? _modernSpacerPanel.Height : 10));
            panelControl1.Height = available / 2;
            LayoutToolbarRow(panelControl3, labelControl2, txt_ma, labelControl1, txt_ten, btn_tim_kiem, btn_add);
            LayoutToolbarRow(panelControl6, labelControl3, txt_ma2, labelControl4, txt_ten2, btn_timkiem2, null);
        }

        private static void LayoutToolbarRow(
            DevExpress.XtraEditors.PanelControl toolbar,
            DevExpress.XtraEditors.LabelControl lblCode,
            TextBox txtCode,
            DevExpress.XtraEditors.LabelControl lblName,
            TextBox txtName,
            DevExpress.XtraEditors.SimpleButton btnSearch,
            DevExpress.XtraEditors.SimpleButton btnAdd)
        {
            int w = toolbar.ClientSize.Width;
            if (w <= 0) return;

            int rightX = w - 12;
            if (btnAdd != null)
            {
                btnAdd.Size = new Size(192, 32);
                btnAdd.Location = new Point(rightX - btnAdd.Width, 8);
                rightX = btnAdd.Left - 8;
            }

            btnSearch.Size = new Size(104, 32);
            btnSearch.Location = new Point(rightX - btnSearch.Width, 8);
            rightX = btnSearch.Left - 12;

            lblCode.Location = new Point(12, 15);
            int codeLeft = lblCode.Right + 8;
            int codeWidth = 148;
            txtCode.Location = new Point(codeLeft, 10);
            txtCode.Size = new Size(codeWidth, 28);

            lblName.Location = new Point(txtCode.Right + 14, 15);
            int nameLeft = lblName.Right + 8;
            int nameWidth = Math.Max(120, rightX - nameLeft);
            txtName.Location = new Point(nameLeft, 10);
            txtName.Size = new Size(nameWidth, 28);
        }

        private static void StyleModernViewCaption(GridView view)
        {
            view.Appearance.ViewCaption.Font = UiTheme.CreateUiFont(10.5f, FontStyle.Bold);
            view.Appearance.ViewCaption.ForeColor = UiTheme.HeaderNavy;
            view.Appearance.ViewCaption.BackColor = UiTheme.CardBg;
            view.Appearance.ViewCaption.Options.UseFont = true;
            view.Appearance.ViewCaption.Options.UseForeColor = true;
            view.Appearance.ViewCaption.Options.UseBackColor = true;
        }

        private void ApplyModernGridRefresh(GridView view, GridControl grid, string idField, string nameField)
        {
            UiTheme.StyleModernGrid(view, grid);
            StyleModernViewCaption(view);

            view.BeginUpdate();
            try
            {
                view.OptionsView.ColumnAutoWidth = true;

                GridColumn chkCol = view.Columns["cheks"];
                if (chkCol != null)
                {
                    chkCol.MinWidth = 60;
                    chkCol.MaxWidth = 80;
                    chkCol.Width = 68;
                    chkCol.OptionsColumn.AllowEdit = true;
                    chkCol.OptionsColumn.ReadOnly = false;
                }

                GridColumn idCol = view.Columns[idField];
                if (idCol != null)
                {
                    idCol.MinWidth = 130;
                    idCol.MaxWidth = 220;
                    idCol.Width = 160;
                    idCol.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                }

                GridColumn nameCol = view.Columns[nameField];
                if (nameCol != null)
                {
                    nameCol.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
                }
            }
            finally
            {
                view.EndUpdate();
            }
        }

        private async void btn_tim_kiem_Click(object sender, EventArgs e)
        {
            try
            {
                gridControl1.DataSource = null;
                DataTable _bangTam = await new ClsExecuteSQL().tim_hoachat(txt_ma.Text, txt_ten.Text);
                gridControl1.DataSource = _bangTam;

                canh_grid();
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message}", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        private void canh_grid()
        {
            try
            {
                gridView1.OptionsView.ColumnAutoWidth = false;
                gridView1.OptionsView.RowAutoHeight = true;
                //tăng chiều cao của cell
                RepositoryItemMemoEdit memoEdit = new RepositoryItemMemoEdit();
                gridControl1.RepositoryItems.Add(memoEdit);

                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView1.Columns)
                {
                    col.ColumnEdit = memoEdit;
                }
                ///
                gridView1.OptionsView.ColumnHeaderAutoHeight = DevExpress.Utils.DefaultBoolean.True;
                gridView1.Appearance.HeaderPanel.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

                gridView1.Appearance.Row.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

                gridView1.BestFitColumns();

                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView1.Columns)
                {


                    col.AppearanceHeader.Font = new Font("Arial", 14, FontStyle.Bold);
                    col.AppearanceHeader.ForeColor = Color.DarkCyan;
                    col.AppearanceHeader.Options.UseFont = true;

                    col.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceHeader.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceHeader.Options.UseTextOptions = true;
                    // ==================== CELL ====================
                    col.AppearanceCell.Font = new Font("Arial", 12, FontStyle.Regular);
                    col.AppearanceCell.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                    col.AppearanceCell.Options.UseFont = true;
                    col.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceCell.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceCell.ForeColor = Color.Black;
                    col.AppearanceCell.Options.UseTextOptions = true;

                    // khóa tất cả cột
                    col.OptionsColumn.AllowEdit = false;
                    ////
                    col.BestFit();

                }
                RepositoryItemCheckEdit chk = new RepositoryItemCheckEdit();
                gridControl1.RepositoryItems.Add(chk);
                gridView1.Columns["cheks"].ColumnEdit = chk;

                //// mở riêng checkbox
                gridView1.Columns["cheks"].OptionsColumn.AllowEdit = true;
                gridView1.Columns["cheks"].OptionsColumn.ReadOnly = false;
                gridView1.Columns["cheks"].Caption = "Chọn";
                gridView1.Columns["cldh"].Caption = "Mã Hóa Chất";
                gridView1.Columns["ywpm"].Caption = "Tên Hóa Chất";

                gridView1.Columns["cheks"].SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Count;

                gridView1.OptionsView.ShowFooter = true;
                gridView1.Appearance.FooterPanel.Font = new Font("Arial", 10, FontStyle.Bold);

                if (_isModernUi)
                {
                    ApplyModernGridRefresh(gridView1, gridControl1, "cldh", "ywpm");
                }
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
        }

        private async void btn_timkiem2_Click(object sender, EventArgs e)
        {
            try
            {
                gridControl2.DataSource = null;
                DataTable _bangTam = await new ClsExecuteSQL().tim_hoa_chat_khong_can(txt_ma2.Text, txt_ten2.Text);
                gridControl2.DataSource = _bangTam;

                canh_grid2();
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message}", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        private void canh_grid2()
        {
            try
            {
                gridView2.OptionsView.ColumnAutoWidth = false;
                gridView2.OptionsView.RowAutoHeight = true;
                //tăng chiều cao của cell
                RepositoryItemMemoEdit memoEdit = new RepositoryItemMemoEdit();
                gridControl2.RepositoryItems.Add(memoEdit);

                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView2.Columns)
                {
                    col.ColumnEdit = memoEdit;
                }
                ///
                gridView2.OptionsView.ColumnHeaderAutoHeight = DevExpress.Utils.DefaultBoolean.True;
                gridView2.Appearance.HeaderPanel.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

                gridView2.Appearance.Row.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

                gridView2.BestFitColumns();

                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView2.Columns)
                {


                    col.AppearanceHeader.Font = new Font("Arial", 14, FontStyle.Bold);
                    col.AppearanceHeader.ForeColor = Color.DarkCyan;
                    col.AppearanceHeader.Options.UseFont = true;

                    col.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceHeader.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceHeader.Options.UseTextOptions = true;
                    // ==================== CELL ====================
                    col.AppearanceCell.Font = new Font("Arial", 12, FontStyle.Regular);
                    col.AppearanceCell.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                    col.AppearanceCell.Options.UseFont = true;
                    col.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceCell.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceCell.ForeColor = Color.Black;
                    col.AppearanceCell.Options.UseTextOptions = true;

                    // khóa tất cả cột
                    col.OptionsColumn.AllowEdit = false;
                    ////
                    col.BestFit();

                }
                RepositoryItemCheckEdit chk = new RepositoryItemCheckEdit();
                gridControl2.RepositoryItems.Add(chk);
                gridView2.Columns["cheks"].ColumnEdit = chk;

                //// mở riêng checkbox
                gridView2.Columns["cheks"].OptionsColumn.AllowEdit = true;
                gridView2.Columns["cheks"].OptionsColumn.ReadOnly = false;
                gridView2.Columns["cheks"].Caption = "Chọn";
                gridView2.Columns["ChemicalID"].Caption = "Mã Hóa Chất";
                gridView2.Columns["ChemicalName"].Caption = "Tên Hóa Chất";

                gridView2.Columns["cheks"].SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Count;

                gridView2.OptionsView.ShowFooter = true;
                gridView2.Appearance.FooterPanel.Font = new Font("Arial", 10, FontStyle.Bold);

                if (_isModernUi)
                {
                    ApplyModernGridRefresh(gridView2, gridControl2, "ChemicalID", "ChemicalName");
                }
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
        }

        private async void btn_add_Click(object sender, EventArgs e)
        {
            try
            {
                int dem = 0;

                for (int i = 0; i < gridView1.RowCount; i++)
                {
                    bool check1 = gridView1.GetRowCellValue(i, "cheks") is bool b && b;
                    var ChemicalID = gridView1.GetRowCellValue(i, "cldh").ToString();
                    var ChemicalName = gridView1.GetRowCellValue(i, "ywpm").ToString();
                    if ((check1) && (!string.IsNullOrWhiteSpace(ChemicalID)))
                    {
                        if(await new ClsExecuteSQL()._Check_Exists_Not_Chemical(ChemicalID))
                        {
                            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Hóa chất {ChemicalID}\n{ChemicalName.Trim()}\nđã thêm", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        else
                        {
                            if (await new ClsExecuteSQL()._Insert_Not_Chemical(ChemicalID, ChemicalName.Trim(), _UserID))
                            {
                                dem++;
                            }
                        }                       
                    }
                }
                if (dem == 0)
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chưa có dòng nào được chọn", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
              
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Thêm thành công tổng {dem} chất", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message}", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally
            {
                btn_tim_kiem.PerformClick();
                btn_timkiem2.PerformClick();
            }

            
        }

        private async void btn_xoa_Click(object sender, EventArgs e)
        {
            try
            {
                int dem = 0;

                for (int i = 0; i < gridView2.RowCount; i++)
                {
                    bool check1 = gridView2.GetRowCellValue(i, "cheks") is bool b && b;
                    var ChemicalID = gridView2.GetRowCellValue(i, "ChemicalID").ToString();
                   
                    if ((check1) && (!string.IsNullOrWhiteSpace(ChemicalID)))
                    {
                        if (await new ClsExecuteSQL()._Delete_Not_Chemical(ChemicalID))
                        {
                            dem++;
                        }

                    }
                }
                if (dem == 0)
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chưa có dòng nào được chọn", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }              
                btn_timkiem2.PerformClick();
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Xóa thành công tổng {dem} chất", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message}", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
    }
}
