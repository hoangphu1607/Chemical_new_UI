using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Weigh_Chemical_LVL.Cls;
namespace Weigh_Chemical_LVL.Frm
{
    public partial class Weigh_Chemical
    {
        private SaveAttempt _saveAttempt;
        private CommittedSave _pendingCommittedSave;
        private CommittedSave _saveReceiptCandidate;
        private sealed class CommittedSave
        {
            public DateTime Date;
            public string Time,Factory,Chemical,Component,ScaleName,Unit,PartialKey;
            public int Batch,Scale;
            public decimal Weight;
            public bool CanChangeBuilding;
            public DataTable Recipe;
            public SaveAttempt Attempt;
        }
        private Task<bool> _committedRefreshTask=Task.FromResult(true);
        private Task<bool> RefreshCommittedSaveAsync()
        {
            if(!_committedRefreshTask.IsCompleted)return _committedRefreshTask;
            _committedRefreshTask=RunCommittedRefreshAsync();return _committedRefreshTask;
        }
        private async Task<bool> RunCommittedRefreshAsync()
        {
            var saved=_pendingCommittedSave;
            if(saved==null)return true;
            bool clearEnabled=btn_clear.Enabled;btn_timkiem.Enabled=false;btn_clear.Enabled=false;
            _Thong_Bao_Can(true,WeighDiagnostics.Tag(Cls.Language.GroupENG?"SAVED to the system. Updating the display; please wait.":"ĐÃ LƯU lên hệ thống. Đang cập nhật màn hình, vui lòng chờ.","WC-SAVE-COMMIT",saved.Attempt.Id,"RunCommittedRefreshAsync",0));
            try
            {
                saved.Attempt.Phase="READ_COMMITTED";
                DataTable actual;
                if(_mergedTimes!=null)actual=_mergedTimes.CommittedActuals(saved.Chemical,saved.Batch);
                else
                {
                    var helper=new ClsExecuteSQL{ExtraMode=_isExtraWeighMode};
                    try{actual=await helper.ReadSavedActualsAsync(saved.Date,saved.Time,saved.Factory,saved.Chemical,saved.Batch);}
                    finally{helper.con.Dispose();}
                }
                if(IsDisposed||!IsHandleCreated||!ReferenceEquals(_pendingCommittedSave,saved))return false;
                decimal expected=saved.Unit.Equals("G",StringComparison.OrdinalIgnoreCase)?saved.Weight/1000m:saved.Weight;
                decimal confirmed=actual.Rows.Cast<DataRow>().Where(r=>string.Equals(Convert.ToString(r["ChemicalID_S"]).Trim(),saved.Component,StringComparison.OrdinalIgnoreCase)).Sum(SavedWeighingRefresh.Kg);
                if(confirmed!=expected)throw new InvalidOperationException("Kết quả đọc xác nhận khác lượt vừa lưu; vui lòng kiểm tra lịch sử trước khi cân tiếp.");
                saved.Attempt.Phase="PROJECT_DETAILS";
                var detail=SavedWeighingRefresh.Details(saved.Recipe,actual,IsRowSecondaryChemical);
                var summary=gridControl1.DataSource as DataTable;
                if(summary==null)throw new InvalidOperationException("Thiếu bảng tổng của lượt đang cân.");
                saved.Attempt.Phase="LOCAL_CLEANUP";
                if(!string.IsNullOrWhiteSpace(saved.PartialKey))Database.DataLocal.Instant.DeletePartialWeights(saved.PartialKey);
                saved.Attempt.Phase="APPLY_UI";
                gridView1.FocusedRowChanged-=gridView1_FocusedRowChanged;
                try
                {
                    SavedWeighingRefresh.Summary(summary,detail,actual,saved.Chemical,saved.Batch);
                    gridControl3.DataSource=detail;ConfigureDetailGridColumns();
                    SortSummaryByNo();gridView1.RefreshData();gridView3.RefreshData();
                    int selected=gridView3.LocateByValue("ChemicalIDs",saved.Component);if(selected>=0)gridView3.FocusedRowHandle=selected;
                    lbl_chat_da_can.Text=summary.Rows.Cast<DataRow>().Count(r=>Convert.ToInt32(r["Da_Can_Du"])==1)+"/"+summary.Rows.Count;
                }
                finally{gridView1.FocusedRowChanged+=gridView1_FocusedRowChanged;}
                _reportDataReady=_detailDataReady=true;
                saved.Attempt.Phase="COMPLETE_UI";bool complete=FinishCommittedSaveUi(saved);
                _pendingInsertedScanLocks.Clear();
                if(ReferenceEquals(_pendingCommittedSave,saved))_pendingCommittedSave=null;
                WeighDiagnostics.Record("WC-SAVE-OK",saved.Attempt.Id,"COMPLETED",saved.Attempt.Clock.ElapsedMilliseconds,saved.Factory+"|"+saved.Time+"|"+saved.Chemical+"|"+saved.Component+"|batch="+saved.Batch);
                if(complete)await ReloadAfterCompoundCompleteAsync(saved);
                return true;
            }
            catch(Exception ex)
            {
                if(!ReferenceEquals(_pendingCommittedSave,saved)){WeighDiagnostics.Record("WC-SAVE-STALE-READ",saved.Attempt.Id,"SUPERSEDED",saved.Attempt.Clock.ElapsedMilliseconds,ex.Message);return false;}
                if(IsDisposed||!IsHandleCreated){WeighDiagnostics.Record("WC-SAVE-REFRESH",saved.Attempt.Id,"FORM_CLOSED",saved.Attempt.Clock.ElapsedMilliseconds,ex.Message);return false;}
                StopAutomaticSaveAfterError();_reportDataReady=_detailDataReady=false;
                btn_timkiem.Enabled=true;
                string message=Cls.Language.GroupENG?"SAVED. Display refresh failed. Do not reweigh; click Search to confirm.":"ĐÃ LƯU. Không cân lại. Bấm Tìm Kiếm để cập nhật màn hình; gửi mã lỗi cho quản lý nếu vẫn lỗi.";
                _Thong_Bao_Can(false,message,"WC-SAVE-REFRESH-"+saved.Attempt.Phase);
                WeighDiagnostics.Record("WC-SAVE-REFRESH",saved.Attempt.Id,saved.Attempt.Phase,saved.Attempt.Clock.ElapsedMilliseconds,ex.Message);
                return false;
            }
            finally
            {
                if(!IsDisposed){btn_clear.Enabled=clearEnabled&&!_cancelWeighing;if(_pendingCommittedSave!=null)btn_timkiem.Enabled=true;}
            }
        }
        private void RequireCurrentRecipeRow(DataRow scanned)
        {
            RequirePendingMergedRow();
            var detail=gridControl3.DataSource as DataTable;
            string code=Convert.ToString(scanned["ChemicalIDs"]).Trim();
            var matches=detail?.Rows.Cast<DataRow>().Where(r=>string.Equals(Convert.ToString(r["ChemicalIDs"]).Trim(),code,StringComparison.OrdinalIgnoreCase)).ToArray();
            bool mismatch=matches==null||matches.Length!=1;
            if(!mismatch)
            {
                var cached=matches[0];
                if(scanned.Table.Columns.Contains("Per_DM"))mismatch=Convert.ToDecimal(cached["Per_DM"])!=Convert.ToDecimal(scanned["Per_DM"]);
                else
                {
                    int index=detail.Rows.IndexOf(cached);string key="PlannedRecipeQty_"+index;
                    decimal planned=Convert.ToDecimal(detail.ExtendedProperties.ContainsKey(key)?detail.ExtendedProperties[key]:cached["Qty_DM"]);
                    decimal tolerance=string.Equals(Convert.ToString(scanned["ChemicalID"]).Trim(),code,StringComparison.OrdinalIgnoreCase)?0.0005m:0.000001m;
                    mismatch=Math.Abs(planned-Convert.ToDecimal(scanned["Qty_DM"]))>tolerance;
                }
                if(scanned.Table.Columns.Contains("IsHardener"))mismatch|=IsRowSecondaryChemical(cached)!=IsRowSecondaryChemical(scanned);
            }
            if(mismatch)throw new InvalidOperationException("[WC-SCAN-RECIPE-CHANGED] Công thức/định mức vừa thay đổi hoặc chi tiết chưa khớp. Chưa bắt đầu cân; vui lòng tải lại dữ liệu trước khi scan tiếp.");
        }
        private string FocusedMergeHistoryTime
        {
            get
            {
                var row=gridView1.GetFocusedDataRow();
                return _mergedTimes!=null&&row!=null&&row.Table.Columns.Contains("MergeHistoryTime")&&!string.IsNullOrWhiteSpace(Convert.ToString(row["MergeHistoryTime"]))?Convert.ToString(row["MergeHistoryTime"]):null;
            }
        }
        private void RequirePendingMergedRow()
        {
            if(FocusedMergeHistoryTime!=null)throw new InvalidOperationException("[WC-MERGE-HISTORY] "+MergedHistoryNotice);
        }
        private const string MergedHistoryNotice="Khung giờ này đã cân và lưu. Dòng màu xanh chỉ để xem; vui lòng chọn dòng chưa cân màu đen để tiếp tục. Muốn cân lại giờ đã lưu, chọn Không gộp và đúng khung giờ đó.";
        private bool RejectMergedHistoryAction()
        {
            if(FocusedMergeHistoryTime==null)return false;
            _Thong_Bao_Can(false,MergedHistoryNotice,"WC-MERGE-HISTORY");return true;
        }
        private bool FinishCommittedSaveUi(CommittedSave saved)
        {
            bool complete=KiemTra_DaCanDu()==1;
            btn_timkiem.Enabled=gridControl1.Enabled=gridControl2.Enabled=cbb_thoigian.Enabled=dt_tungay.Enabled=complete;
            gridControl3.Enabled=true;cbb_thoigian2.Enabled=complete&&!_isExtraWeighMode;
            if(complete){lbl_qrc_ma_thung.Text=null;_can_xong=null;}else _can_xong="NO";
            _DaCoHoaChat=false;_Max_Mins=false;_ChoCan=false;
            _canh_lbl_chocan();lbl_cho_can.Visible=false;
            _LastSavedScaleId=saved.Scale;_LastSavedCompoundId=saved.Chemical;_LastSavedBatchNo=saved.Batch;_ActiveScaleId=0;
            _ToMauCan_Da_Can_Xong(saved.ScaleName,saved.Weight,saved.Unit);_lbl_Canluu(saved.ScaleName);
            btn_time.Enabled=true;cbb_Xuong.Enabled=saved.CanChangeBuilding;
            _Thong_Bao_Can(true,Cls.Language.GroupENG?"Saved "+saved.Component+". "+(complete?"Compound completed. Ready for the next chemical.":"Scan the next component of this compound."):"Đã lưu "+saved.Component+". "+(complete?"Hợp chất hoàn tất, có thể cân chất tiếp theo.":"Tiếp tục scan đơn chất còn lại của hợp chất này."),"WC-SAVE-OK");
            _ClearTTChoCan();
            try{cls_Audio._Audio_Save?.Play();}catch(Exception ex){WeighDiagnostics.Record("WC-AUDIO",saved.Attempt.Id,"AFTER_COMMIT",0,ex.Message);}
            if(_scanner!=null){_scanner.OnScanCompleted-=Weigh_Chemical_ProcessQRCode;_scanner.OnScanCompleted+=Weigh_Chemical_ProcessQRCode;}
            return complete;
        }
        internal static int FindNextUnweighedSummaryRowHandle(DevExpress.XtraGrid.Views.Grid.GridView view,int currentRowHandle)
        {
            if(view==null||view.DataRowCount<=0)return -1;
            int count=view.DataRowCount;
            int anchor=currentRowHandle<0?-1:Math.Min(currentRowHandle,count-1);
            foreach(int desiredStatus in new[]{0,2})
            {
                // 1) Next unweighed row immediately after the completed row
                for(int i=anchor+1;i<count;i++)
                {
                    if(i!=currentRowHandle&&IsUnweighedSummaryCandidate(view.GetDataRow(i),desiredStatus))
                        return i;
                }
                // 2) Nearest unweighed row prior to the completed row
                for(int i=Math.Min(anchor-1,count-1);i>=0;i--)
                {
                    if(i!=currentRowHandle&&IsUnweighedSummaryCandidate(view.GetDataRow(i),desiredStatus))
                        return i;
                }
            }
            return -1;
        }
        private static bool IsUnweighedSummaryCandidate(DataRow row,int desiredStatus)
        {
            if(row==null||row.RowState==DataRowState.Deleted)return false;
            if(row.Table.Columns.Contains("MergeHistoryTime")&&!string.IsNullOrWhiteSpace(Convert.ToString(row["MergeHistoryTime"])))return false;
            if(row.Table.Columns.Contains("TargetKnown")&&row["TargetKnown"]!=DBNull.Value&&!Convert.ToBoolean(row["TargetKnown"]))return false;
            int status=0;
            if(row.Table.Columns.Contains("Da_Can_Du")&&row["Da_Can_Du"]!=DBNull.Value)
                int.TryParse(Convert.ToString(row["Da_Can_Du"]),out status);
            return status==desiredStatus;
        }
        private sealed class PostCompleteSelectTarget
        {
            public string Chemical;
            public int Batch;
            public int FallbackHandle;
            public bool Applied;
        }
        private PostCompleteSelectTarget _postCompleteSelectTarget;
        private bool _suppressLoadReportErrorDialog;
        private async Task ReloadAfterCompoundCompleteAsync(CommittedSave saved)
        {
            if(IsDisposed||!IsHandleCreated)return;
            int prevHandle=FindSummaryRowHandle(saved.Chemical,saved.Batch);
            if(prevHandle<0)prevHandle=gridView1!=null?gridView1.FocusedRowHandle:-1;
            bool canFullReload=dt_tungay!=null&&dt_tungay.DateTime!=DateTime.MinValue
                &&cbb_Xuong!=null&&!string.IsNullOrWhiteSpace(cbb_Xuong.Text)
                &&cbb_thoigian!=null&&!string.IsNullOrWhiteSpace(cbb_thoigian.Text);
            if(!canFullReload)
            {
                AutoSelectNextUnweighedSummaryRow(saved.Chemical,saved.Batch,prevHandle);
                return;
            }
            var target=new PostCompleteSelectTarget{Chemical=saved.Chemical,Batch=saved.Batch,FallbackHandle=prevHandle};
            _postCompleteSelectTarget=target;
            _suppressLoadReportErrorDialog=true;
            try
            {
                bool reloaded=await TimKiemAsync();
                if(IsDisposed||!IsHandleCreated)return;
                if(!reloaded)
                {
                    _Thong_Bao_Can(false,
                        Cls.Language.GroupENG
                            ?"SAVED & COMPLETED "+saved.Chemical+", but failed to reload latest targets from database. Click Search to refresh."
                            :"ĐÃ LƯU & HOÀN TẤT "+saved.Chemical+", nhưng chưa tải lại được định mức mới nhất. Bấm Tìm Kiếm để cập nhật.",
                        "WC-POST-COMPLETE-RELOAD");
                    AutoSelectNextUnweighedSummaryRow(saved.Chemical,saved.Batch,prevHandle);
                }
                else if(!target.Applied)
                {
                    AutoSelectNextUnweighedSummaryRow(saved.Chemical,saved.Batch,prevHandle);
                }
            }
            catch(Exception ex)
            {
                WeighDiagnostics.Record("WC-POST-COMPLETE-RELOAD",saved.Attempt?.Id,"RELOAD_AFTER_COMPLETE",0,ex.Message);
                if(!IsDisposed&&IsHandleCreated)
                {
                    _Thong_Bao_Can(false,
                        Cls.Language.GroupENG
                            ?"SAVED & COMPLETED "+saved.Chemical+", but failed to reload latest targets from database. Click Search to refresh."
                            :"ĐÃ LƯU & HOÀN TẤT "+saved.Chemical+", nhưng chưa tải lại được định mức mới nhất. Bấm Tìm Kiếm để cập nhật.",
                        "WC-POST-COMPLETE-RELOAD");
                    AutoSelectNextUnweighedSummaryRow(saved.Chemical,saved.Batch,prevHandle);
                }
            }
            finally
            {
                _suppressLoadReportErrorDialog=false;
                if(ReferenceEquals(_postCompleteSelectTarget,target))_postCompleteSelectTarget=null;
            }
        }
        private int FindSummaryRowHandle(string chemicalId,int batchNo)
        {
            if(gridView1==null||gridView1.DataRowCount<=0||string.IsNullOrWhiteSpace(chemicalId))return -1;
            for(int i=0;i<gridView1.DataRowCount;i++)
            {
                var r=gridView1.GetDataRow(i);
                if(r==null)continue;
                string id=r.Table.Columns.Contains("ChemicalID")?Convert.ToString(r["ChemicalID"]).Trim():"";
                int batch=(r.Table.Columns.Contains("BatchNo")&&r["BatchNo"]!=DBNull.Value)?Convert.ToInt32(r["BatchNo"]):1;
                if(string.Equals(id,chemicalId.Trim(),StringComparison.OrdinalIgnoreCase)&&batch==batchNo)return i;
            }
            return -1;
        }
        private void AutoSelectNextUnweighedSummaryRow(string completedChemical,int completedBatch,int fallbackHandle=-1)
        {
            if(IsDisposed||!IsHandleCreated||gridView1==null||gridView1.DataRowCount<=0)return;
            int currentHandle=FindSummaryRowHandle(completedChemical,completedBatch);
            if(currentHandle<0)currentHandle=fallbackHandle>=0?fallbackHandle:gridView1.FocusedRowHandle;
            int nextHandle=FindNextUnweighedSummaryRowHandle(gridView1,currentHandle);
            if(nextHandle<0||nextHandle==gridView1.FocusedRowHandle)return;
            gridView1.FocusedRowHandle=nextHandle;
            gridView1.MakeRowVisible(nextHandle);
        }
    }
}
