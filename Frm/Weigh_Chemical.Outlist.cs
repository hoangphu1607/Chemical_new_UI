using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Weigh_Chemical
    {
        private bool _isExtraWeighMode;
        private bool _isExtraQtyDialogOpen;
        private ExtraWeighing _extraWeighing;
        private SimpleButton btn_che_do_can;

        private void ApplyOutlistModeVisuals(bool extraMode)
        {
            btn_che_do_can.Text=extraMode?"Chế độ: Cân thêm":"Chế độ: Hệ thống";
            if(_isModernUi)
            {
                if(extraMode)
                    UiTheme.StyleModernButton(btn_che_do_can,UiTheme.AmberBg,UiTheme.AmberFg,UiTheme.AmberBorder);
                else
                    UiTheme.StyleModernButton(btn_che_do_can,UiTheme.SystemPillBg,UiTheme.SystemPillFg);

                SyncModernOutlistVisuals(extraMode);
                return;
            }

            btn_che_do_can.LookAndFeel.UseDefaultLookAndFeel=false;
            btn_che_do_can.LookAndFeel.Style=DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
            btn_che_do_can.Appearance.BackColor=extraMode?Color.FromArgb(255,224,130):Color.FromArgb(220,245,220);
            btn_che_do_can.Appearance.Options.UseBackColor=true;
            btn_che_do_can.Appearance.ForeColor=extraMode?Color.DarkRed:Color.DarkGreen;
            btn_che_do_can.Appearance.Options.UseForeColor=true;
            if(extraMode)
            {
                Color extraBg=Color.FromArgb(220,245,220);
                gridView1.Appearance.Empty.BackColor=extraBg;
                gridView1.Appearance.Empty.Options.UseBackColor=true;
                gridView1.Appearance.Row.BackColor=extraBg;
                gridView1.Appearance.Row.Options.UseBackColor=true;
            }
            else
            {
                gridView1.Appearance.Empty.BackColor=Color.Empty;
                gridView1.Appearance.Empty.Options.UseBackColor=false;
                gridView1.Appearance.Row.BackColor=Color.Empty;
                gridView1.Appearance.Row.Options.UseBackColor=false;
            }
        }

        private void InitializeOutlistUi()
        {
            btn_che_do_can=new SimpleButton {Name="btn_che_do_can",Text="Chế độ: Hệ thống",Location=new Point(1128,4),Size=new Size(205,38),TabStop=false};
            btn_che_do_can.Appearance.Font=new Font("Segoe UI",12F,FontStyle.Bold);
            ApplyOutlistModeVisuals(false);
            btn_che_do_can.Click+=btn_che_do_can_Click;
            cbb_thoigian.Parent.Controls.Add(btn_che_do_can);btn_che_do_can.BringToFront();
            gridView1.CustomColumnDisplayText+=(sender,e)=>
            {
                if(_isExtraWeighMode&&e.Column.FieldName=="Total_DinhMuc"&&e.ListSourceRowIndex>=0)
                {
                    object known=gridView1.GetListSourceRowCellValue(e.ListSourceRowIndex,"TargetKnown");
                    if(known!=null&&known!=DBNull.Value&&!Convert.ToBoolean(known)){e.DisplayText="—";return;}
                    if(e.Value!=null&&e.Value!=DBNull.Value&&decimal.TryParse(Convert.ToString(e.Value),out decimal val))
                    {
                        e.DisplayText=val>0m&&val<0.001m
                            ?val.ToString("0.######")
                            :Math.Round(val,3,MidpointRounding.AwayFromZero).ToString("0.###");
                    }
                }
            };
            gridView1.PopupMenuShowing+=(sender,e)=>
            {
                if(!_isExtraWeighMode||e.MenuType!=DevExpress.XtraGrid.Views.Grid.GridMenuType.Row||e.HitInfo==null||e.HitInfo.RowHandle<0)return;
                int rowHandle=e.HitInfo.RowHandle;
                string id=Convert.ToString(gridView1.GetRowCellValue(rowHandle,"ChemicalID"));
                object batchObj=gridView1.GetRowCellValue(rowHandle,"BatchNo");
                if(batchObj==null||batchObj==DBNull.Value)return;
                int batch=Convert.ToInt32(batchObj);
                if(_extraWeighing==null||!_extraWeighing.KnownTarget(id,batch))return;
                object daCanDuObj=gridView1.GetRowCellValue(rowHandle,"Da_Can_Du");
                int daCanDu=(daCanDuObj!=null&&daCanDuObj!=DBNull.Value)?Convert.ToInt32(daCanDuObj):0;
                if(daCanDu!=0)return;
                object weighed=gridView1.GetRowCellValue(rowHandle,"Total_Weight");
                if(weighed!=null&&weighed!=DBNull.Value&&Convert.ToDecimal(weighed)>0m)return;
                if(e.Menu==null)e.Menu=new DevExpress.XtraGrid.Menu.GridViewMenu(gridView1);
                var cancelItem=new DevExpress.Utils.Menu.DXMenuItem("Xóa hợp chất Cân thêm chưa cân",new EventHandler(async(s,a)=>await CancelExtraCompoundAsync(id,batch)));
                e.Menu.Items.Add(cancelItem);
            };
        }
        private bool OutlistBusy()
        {return !string.IsNullOrWhiteSpace(lbl_qrc_ma_thung.Text)||_saving||_ChoCan||!string.IsNullOrWhiteSpace(_can_xong)||!_activeSaveTask.IsCompleted||!_activeScanTask.IsCompleted||_reportLoads.IsBusy||_loadingTimes||_isExtraQtyDialogOpen;}
        private async void btn_che_do_can_Click(object sender,EventArgs e)
        {
            if(OutlistBusy()) { _Thong_Bao_Can(false,"Đang xử lý hoặc cân dở; chưa thể chuyển chế độ.");return; }
            if(!string.IsNullOrWhiteSpace(_SplitBatchKey)&&Database.DataLocal.Instant.GetPartialCount(_SplitBatchKey)>0)
            { _Thong_Bao_Can(false,"Còn tua cân tạm; hãy hoàn tất hoặc hủy lượt trước khi đổi chế độ.");return; }
            bool next=!_isExtraWeighMode;
            btn_che_do_can.Enabled=false;
            try
            {
                if(next)
                {
                    var probe=new ClsExecuteSQL{ExtraMode=true};
                    try{await probe.EnsureExtraSupportedAsync();}finally{probe.con.Dispose();}
                }
                _isExtraWeighMode=next;ClsExecuteSQL.ExtraMode=next;
                Cls.Info.LockScanner=new System.Collections.Generic.List<Cls.InfoScanner>();
                cbb_thoigian2.SelectedIndexChanged-=cbb_thoigian2_SelectedIndexChanged;
                try{cbb_thoigian2.SelectedIndex=0;}finally{cbb_thoigian2.SelectedIndexChanged+=cbb_thoigian2_SelectedIndexChanged;}
                cbb_thoigian2.Enabled=!next&&cbb_thoigian.Enabled;_mergedTimes=null;_extraWeighing=null;
                _ChemicalID=null;_ChemicalIDs=null;_TargetBatchNo=1;_SplitBatchKey=null;
                ResetWeighingSelection();ResetScaleRotationState();_ToMauCan_Ban_Dau();
                ApplyOutlistModeVisuals(next);
                await TimKiemAsync();
                bool missingSharedPlan=next&&_extraWeighing!=null&&!_extraWeighing.IsSharedPlanStoreActive
                    &&_extraWeighing.Summary!=null&&_extraWeighing.Summary.Rows.Cast<DataRow>().Any(r=>r["TargetKnown"]!=DBNull.Value&&!Convert.ToBoolean(r["TargetKnown"]));
                _Thong_Bao_Can(!missingSharedPlan,
                    missingSharedPlan
                        ?"Lưu ý: CSDL chưa có bảng Weigh_Chemical_ExtraPlan nên không lấy được định mức (—) từ máy khác. Liên hệ IT chạy script migration."
                        :(next?"Cân thêm: scan mã hợp chất, nhập định mức rồi quét mã thùng và cân các đơn chất.":"Đã trở lại chế độ Hệ thống."),
                    missingSharedPlan?"WC-OUTLIST-MISSING-EXTRAPLAN":null);
            }
            catch(Exception ex){_Thong_Bao_Can(false,ex.Message);}
            finally{btn_che_do_can.Enabled=true;}
        }
        private static bool ShouldCreateExtraPlan(string code,bool inCurrentDetail,string currentCompound,bool rowCompleted,bool hasParsedName)
        {
            if(hasParsedName||!code.StartsWith("W",StringComparison.OrdinalIgnoreCase))return false;
            return !inCurrentDetail||(rowCompleted&&code.Equals(currentCompound,StringComparison.OrdinalIgnoreCase));
        }
        private static bool CanSelectExtraCompound(string current,string next,bool incomplete)
        {return !incomplete||string.Equals(current,next,StringComparison.OrdinalIgnoreCase);}
        private bool IsCodeInCurrentExtraDetail(string raw)
        {
            var dt=gridControl3.DataSource as DataTable;
            return dt!=null&&dt.Columns.Contains("ChemicalIDs")&&dt.Rows.Cast<DataRow>().Any(r=>string.Equals(Convert.ToString(r["ChemicalIDs"]).Trim(),raw.Trim(),StringComparison.OrdinalIgnoreCase));
        }
        private static bool TryParseExtraQtyDm(string raw,out decimal qty)
        {
            return decimal.TryParse((raw??"").Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out qty)
                &&qty>0m&&qty==Math.Round(qty,6,MidpointRounding.AwayFromZero);
        }
        private bool TryShowExtraQtyDialog(string id,string name,string quantityLabel,out decimal qty)
        {
            qty=0m;if(_isExtraQtyDialogOpen)return false;_isExtraQtyDialogOpen=true;
            try
            {
                if(_isModernUi||UiPreferenceStore.Load()==UiMode.Modern)
                {
                    return TryShowModernExtraQtyDialog(id,name,quantityLabel,out qty);
                }

                using(var dlg=new Form{Text="Nhập Khối Lượng Định Mức - Cân Thêm",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(560,240),KeyPreview=true})
                {
                    var lblCode=new Label{Text="Mã hợp chất: "+id,Location=new Point(20,14),Size=new Size(520,28),Font=new Font("Segoe UI",12F,FontStyle.Bold),ForeColor=Color.DarkRed};
                    var lblName=new Label{Text="Tên Keo: "+name,Location=new Point(20,44),Size=new Size(520,46),Font=new Font("Segoe UI",12.5F,FontStyle.Bold),ForeColor=Color.DarkBlue};
                    var unit=new Label{Text=quantityLabel,Location=new Point(20,104),AutoSize=true,Font=new Font("Segoe UI",11.5F,FontStyle.Bold)};
                    var value=new TextBox{Location=new Point(245,98),Size=new Size(295,34),Font=new Font("Segoe UI",14F,FontStyle.Bold)};
                    var warning=new Label{Location=new Point(20,142),Size=new Size(520,28),Font=new Font("Segoe UI",10F,FontStyle.Bold),ForeColor=Color.Red};
                    var ok=new Button{Text="Xác nhận (Enter)",Location=new Point(275,180),Size=new Size(150,40),Font=new Font("Segoe UI",11F,FontStyle.Bold),BackColor=Color.FromArgb(255,224,130)};
                    var cancel=new Button{Text="Hủy (Esc)",DialogResult=DialogResult.Cancel,Location=new Point(435,180),Size=new Size(105,40),Font=new Font("Segoe UI",11F,FontStyle.Bold)};
                    decimal result=0m;
                    ok.Click+=(s,e)=>{if(!TryParseExtraQtyDm(value.Text,out result)){warning.Text="Nhập số kg lớn hơn 0, tối đa 6 số lẻ.";return;}dlg.DialogResult=DialogResult.OK;};
                    dlg.Controls.AddRange(new Control[]{lblCode,lblName,unit,value,warning,ok,cancel});dlg.AcceptButton=ok;dlg.CancelButton=cancel;
                    if(dlg.ShowDialog(this)!=DialogResult.OK)return false;qty=result;return true;
                }
            }
            finally{_isExtraQtyDialogOpen=false;}
        }

        private bool TryShowModernExtraQtyDialog(string id,string name,string quantityLabel,out decimal qty)
        {
            qty=0m;
            using(var dlg=new Form
            {
                Text="Nhập Khối Lượng Định Mức - Cân Thêm",
                StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,
                MinimizeBox=false,
                ClientSize=new Size(540,316),
                BackColor=UiTheme.CardBg,
                KeyPreview=true
            })
            {
                var accentTop=new Panel{Dock=DockStyle.Top,Height=4,BackColor=UiTheme.AmberBorder};
                var headerBar=new Panel{Dock=DockStyle.Top,Height=42,BackColor=UiTheme.HeaderNavy,Padding=new Padding(16,0,16,0)};
                var lblHeader=new Label
                {
                    Dock=DockStyle.Fill,
                    Text="Nhập Khối Lượng Định Mức - Cân Thêm",
                    ForeColor=Color.White,
                    Font=UiTheme.CreateUiFont(11F,FontStyle.Bold),
                    TextAlign=ContentAlignment.MiddleLeft
                };
                headerBar.Controls.Add(lblHeader);

                var body=new Panel{Dock=DockStyle.Fill,BackColor=UiTheme.CardBg};
                var pillFont=UiTheme.CreateUiFont(10F,FontStyle.Bold);
                string codeText=string.IsNullOrWhiteSpace(id)?"—":id.Trim();
                int pillWidth=Math.Max(130,Math.Min(500,TextRenderer.MeasureText(codeText,pillFont).Width+28));
                var lblCodePill=new Label
                {
                    Text=codeText,
                    Location=new Point(20,14),
                    Size=new Size(pillWidth,26),
                    BackColor=Color.FromArgb(241,245,249),
                    ForeColor=UiTheme.HeaderNavy,
                    Font=pillFont,
                    BorderStyle=BorderStyle.FixedSingle,
                    TextAlign=ContentAlignment.MiddleCenter
                };
                var lblName=new Label
                {
                    Text=name??string.Empty,
                    Location=new Point(20,48),
                    Size=new Size(500,46),
                    ForeColor=UiTheme.TextPrimary,
                    Font=UiTheme.CreateUiFont(13.5F,FontStyle.Bold),
                    AutoEllipsis=true
                };
                var unit=new Label
                {
                    Text=string.IsNullOrWhiteSpace(quantityLabel)?"Định mức tổng (kg)":quantityLabel,
                    Location=new Point(20,100),
                    Size=new Size(500,22),
                    ForeColor=UiTheme.TextMuted,
                    Font=UiTheme.CreateUiFont(9.5F,FontStyle.Bold)
                };
                var value=new TextBox
                {
                    Location=new Point(20,126),
                    Size=new Size(500,40),
                    Font=UiTheme.CreateUiFont(18F,FontStyle.Bold),
                    ForeColor=UiTheme.HeaderNavy,
                    BackColor=Color.White,
                    BorderStyle=BorderStyle.FixedSingle,
                    TextAlign=HorizontalAlignment.Right
                };
                var warning=new Label
                {
                    Location=new Point(20,174),
                    Size=new Size(500,24),
                    Font=UiTheme.CreateUiFont(9F,FontStyle.Regular),
                    ForeColor=UiTheme.TextMuted,
                    Text="Nhập khối lượng định mức cần cân thêm"
                };
                body.Controls.AddRange(new Control[]{lblCodePill,lblName,unit,value,warning});

                var footer=new Panel{Dock=DockStyle.Bottom,Height=62,BackColor=Color.FromArgb(248,250,252)};
                var divider=new Panel{Dock=DockStyle.Top,Height=1,BackColor=UiTheme.CardBorder};
                var footerFlow=new FlowLayoutPanel
                {
                    Dock=DockStyle.Fill,
                    FlowDirection=FlowDirection.RightToLeft,
                    WrapContents=false,
                    Padding=new Padding(16,12,16,12),
                    BackColor=Color.Transparent
                };
                var ok=new SimpleButton
                {
                    Text="Xác nhận (Enter)",
                    Size=new Size(164,38),
                    Margin=new Padding(10,0,0,0)
                };
                ok.Appearance.Font=UiTheme.CreateUiFont(10.5F,FontStyle.Bold);
                UiTheme.StyleModernButton(ok,UiTheme.HeaderNavy,Color.White,UiTheme.AmberBorder);

                var cancel=new SimpleButton
                {
                    Text="Hủy (Esc)",
                    DialogResult=DialogResult.Cancel,
                    Size=new Size(110,38),
                    Margin=new Padding(0)
                };
                cancel.Appearance.Font=UiTheme.CreateUiFont(10.5F,FontStyle.Bold);
                UiTheme.StyleModernButton(cancel,UiTheme.CardBg,UiTheme.TextPrimary,UiTheme.CardBorder);

                decimal result=0m;
                ok.Click+=(s,e)=>
                {
                    if(!TryParseExtraQtyDm(value.Text,out result))
                    {
                        warning.ForeColor=UiTheme.MaxBoxFg;
                        warning.Font=UiTheme.CreateUiFont(9.5F,FontStyle.Bold);
                        warning.Text="Nhập số kg lớn hơn 0, tối đa 6 số lẻ.";
                        value.Focus();
                        value.SelectAll();
                        return;
                    }
                    dlg.DialogResult=DialogResult.OK;
                };

                // RightToLeft: first added control sits on far right
                footerFlow.Controls.Add(cancel);
                footerFlow.Controls.Add(ok);
                footer.Controls.Add(footerFlow);
                footer.Controls.Add(divider);

                dlg.Controls.Add(body);
                dlg.Controls.Add(footer);
                dlg.Controls.Add(headerBar);
                dlg.Controls.Add(accentTop);
                dlg.AcceptButton=ok;
                dlg.CancelButton=cancel;
                dlg.ActiveControl=value;

                if(dlg.ShowDialog(this)!=DialogResult.OK)return false;
                qty=result;
                return true;
            }
        }
        private async Task PromptExtraCompoundAsync(string raw)
        {
            if(_extraWeighing==null||!_reportDataReady)throw new InvalidOperationException("Vui lòng tải lại danh sách Cân thêm trước.");
            var found=await _extraWeighing.FindAsync(raw);
            if(!CanSelectExtraCompound(Convert.ToString(gridView1.GetFocusedRowCellValue("ChemicalID")),found.Id,!string.IsNullOrWhiteSpace(_can_xong)))
                throw new InvalidOperationException("Hợp chất hiện tại chưa cân xong; hãy hoàn tất hoặc hủy lượt trước khi scan hợp chất khác.");
            int batch=_extraWeighing.PendingBatch(found.Id);
            if(batch==0)
            {
                decimal qty;if(!TryShowExtraQtyDialog(found.Id,found.Name,"Khối lượng định mức (kg):",out qty))return;
                batch=await _extraWeighing.CreateAsync(found.Id,found.Name,qty);
            }
            _ChemicalID=found.Id;_TargetBatchNo=batch;
            if(await TimKiemAsync())_Thong_Bao_Can(true,"Lượt "+batch+": scan đơn chất để cân như bình thường.");
        }
        private void RequireKnownExtraTarget()
        {
            if(_isExtraWeighMode&&(_extraWeighing==null||!_extraWeighing.KnownTarget(Convert.ToString(gridView1.GetFocusedRowCellValue("ChemicalID")),GetFocusedBatchNo())))
                throw new InvalidOperationException("Lượt này thiếu định mức gốc trên máy hiện tại; không thể cân tiếp bằng định mức suy đoán.");
        }
        private async Task CancelExtraCompoundAsync(string id,int batch)
        {
            if(_saving||_ChoCan||!_activeSaveTask.IsCompleted||!_activeScanTask.IsCompleted||_reportLoads.IsBusy||_loadingTimes||_isExtraQtyDialogOpen)
            {_Thong_Bao_Can(false,"Đang xử lý lượt cân; chưa thể xóa hợp chất Cân thêm.","WC-OUTLIST-CANCEL-BUSY");return;}
            if(!string.IsNullOrWhiteSpace(lbl_qrc_ma_thung.Text))
            {_Thong_Bao_Can(false,"Đang có mã thùng; hãy bấm \"Hủy Thao Tác\" trước khi xóa hợp chất.","WC-OUTLIST-CANCEL-BOX");return;}
            if(_extraWeighing==null)
            {_Thong_Bao_Can(false,"Chưa tải danh sách Cân thêm; vui lòng tải lại trước khi xóa.","WC-OUTLIST-CANCEL-NOTREADY");return;}
            int[] lotBatches=_extraWeighing.GetLotBatches(id,batch);
            bool activeIsSameLot=!string.IsNullOrWhiteSpace(_ChemicalID)
                &&string.Equals(_ChemicalID,id,StringComparison.OrdinalIgnoreCase)
                &&lotBatches.Contains(_TargetBatchNo);
            if(!string.IsNullOrWhiteSpace(_can_xong)||activeIsSameLot)
            {_Thong_Bao_Can(false,"Đang chọn hoặc thao tác hợp chất này; hãy bấm \"Hủy Thao Tác\" trước khi xóa.","WC-OUTLIST-CANCEL-ACTIVE");return;}
            string[] activeKeyParts=string.IsNullOrWhiteSpace(_SplitBatchKey)?new string[0]:_SplitBatchKey.Split('|');
            int activeKeyBatch;
            bool activePartialMatchesTarget=activeKeyParts.Length>=7
                &&string.Equals(activeKeyParts[3],id,StringComparison.OrdinalIgnoreCase)
                &&int.TryParse(activeKeyParts[5],out activeKeyBatch)&&lotBatches.Contains(activeKeyBatch)
                &&string.Equals(activeKeyParts[6],"EXTRA:1",StringComparison.OrdinalIgnoreCase);
            if((activePartialMatchesTarget&&Database.DataLocal.Instant.GetPartialCount(_SplitBatchKey)>0)
                ||Database.DataLocal.Instant.HasPartialWeightsForExtraLot(_extraWeighing.Date.ToString("yyyy-MM-dd"),_extraWeighing.Time,_extraWeighing.Factory,id,lotBatches))
            {_Thong_Bao_Can(false,"Hợp chất còn lượt cân tạm; hãy bấm \"Hủy Thao Tác\" trước khi xóa.","WC-OUTLIST-CANCEL-PARTIAL");return;}
            string lotNote=lotBatches.Length>1?" (gồm "+lotBatches.Length+" lượt cùng lần tạo)":"";
            var answer=Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(
                "Xóa hợp chất Cân thêm chưa cân " + id + lotNote + "? Định mức của lượt này sẽ bị xóa khỏi danh sách.",
                "Xác nhận xóa",MessageBoxButtons.YesNo,MessageBoxIcon.Question);
            if(answer!=DialogResult.Yes)return;
            try
            {
                await _extraWeighing.CancelUnweighedAsync(id,batch);
                await TimKiemAsync();
                _Thong_Bao_Can(true,"Đã xóa hợp chất Cân thêm chưa cân.","WC-OUTLIST-CANCEL-OK");
            }
            catch(Exception ex){_Thong_Bao_Can(false,ex.Message,"WC-OUTLIST-CANCEL-ERROR");}
        }
        private static DataTable EmptyExtraLines()
        {
            var dt=new DataTable();foreach(var name in new[]{"No","Line","Article","RY"})dt.Columns.Add(name,typeof(string));
            dt.Columns.Add("Qty_DinhMuc",typeof(decimal));dt.Columns.Add("Qty",typeof(decimal));return dt;
        }
    }
}
