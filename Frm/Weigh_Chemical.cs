using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid.Views.Grid;
using RSNetDevice.Data;
using RSNetDevice.Model;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Weigh_Chemical_LVL.Cls;
using Weigh_Chemical_LVL.DataModels;

//AI Edit: SPLIT WEIGHING
//AI Edit: PARTIAL SQLITE SAVE
//AI Edit: SQL SERVER FINAL SAVE
//AI Edit: PARTIAL WEIGHT MIN MAX
//AI Edit: CLEAR PARTIAL WEIGHING
namespace Weigh_Chemical_LVL.Frm
{
    public partial class Weigh_Chemical : Form
    {
        private QrScannerHelper _scanner;
        public string _UserID { get; set; }
        public string _Version { get; set; }
        public string _Fac { get; set; }
        public string _Version_New { get; set; }

        bool is_add_weight = false;
        decimal temp_weight = 0;

        [Flags]
        private enum EXECUTION_STATE : uint
        {
            ES_CONTINUOUS = 0x80000000,
            ES_DISPLAY_REQUIRED = 0x00000002,
            // ES_SYSTEM_REQUIRED   = 0x00000001,  // Chỉ thêm nếu cần ngăn sleep hoàn toàn (ít dùng)
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern EXECUTION_STATE SetThreadExecutionState(EXECUTION_STATE esFlags);

        private bool _isKeepingAwake = false;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_CHAR = 0x0102;
        private const int VK_RETURN = 0x0D;
        public Weigh_Chemical()
        {
            InitializeComponent();
            InitializeOutlistUi();
            InitializeReportUi();
            gridView3.CustomColumnDisplayText += DetailWeightDisplayText;
            gridView3.CustomUnboundColumnData += DetailWeightUnitData;
            Translate();
            _scanner = new QrScannerHelper(this);
            _scanner.OnScanCompleted += this.Weigh_Chemical_ProcessQRCode;
            //this.TopMost = true;
            this.KeyPreview = true;
            KeepAwake(true);
            Cls_Connect_Weigh.serialPort1 = this.serialPort1;
            Cls_Connect_Weigh.serialPort2 = this.serialPort2;
            _SelectPort[serialPort1] = 1;
            _SelectPort[serialPort2] = 2;
            //qrTimer.Interval = 500; // chờ Enter cuối cùng
            //qrTimer.Tick += QrTimer_Tick;
            SetFormToScreenSize();
            ToMauPal(pal_thong_tin);
            Center_lbl_thongbao();
            _canh_cac_lbl_tt();
            _canh_lbl_chocan();
          
            BoTronLabel(lbl_ma_hc);
          
            //pal_min.Visible = false;
            //pal_dm.Visible = false;
            //pal_max.Visible = false;
            cbb_ti_le.Visible = true;
            lbl_hien_thi_phan_tram.Visible = false;
            InitializeModernUiShell();
            var switchToModernCmd = new Janus.Windows.Ribbon.DropDownCommand
            {
                Key = "btn_switch_modern_ui",
                Name = "btn_switch_modern_ui",
                Text = Cls.Language.GroupENG ? "Switch to Modern UI" : "Chuyển sang Giao diện Mới",
                Visible = !_isModernUi
            };
            switchToModernCmd.Click += async (s, e) => await RequestSwitchUiModeAsync(Cls.UiMode.Modern);
            ribbonContextMenu1.Commands.Add(switchToModernCmd);
            //txt_qrcode.Width = txt_qrcode.Width + cbb_ti_le.Width + lbl_hien_thi_phan_tram.Width;

           // this._Version = GetAppVersion();
        }
        Cls.ClsExecuteSQL ClsExecuteSQL = new Cls.ClsExecuteSQL();
        Cls.Cls_Connect_Weigh Cls_Connect_Weigh = new Cls.Cls_Connect_Weigh();
        Cls.Cls_Audio cls_Audio = new Cls.Cls_Audio();
        //private bool ctrlDown = false;
        //private bool uDown = false;
        public SerialPort serialPort1 = new SerialPort();
        public SerialPort serialPort2 = new SerialPort();
        //    private delegate void SetTextCallback(string text);
        private Dictionary<SerialPort, int> _SelectPort = new Dictionary<SerialPort, int>();
        //private Dictionary<int, DateTime> _lastProcessTime = new Dictionary<int, DateTime>();
        //private Dictionary<int, bool> _isProcessing = new Dictionary<int, bool>();
        string _ipServer = null;
        string _ipLocal_machine = null;
        string _User_Can = null;
        public string display_Can1;
        public string display_Can2;
        public string display_Unit1;
        public string display_Unit2;
        private string COM_Name1 = null;
        private string COM_Name2 = null;
        /*new code*/
        private decimal _Qty_DM = 0;
        private  decimal SplitWeighStandard = 15m;
        private string _SplitBatchKey;
        // AI Edit: Sau mỗi mẻ tạm, chờ cân gần 0 ổn định trước khi nhận mẻ kế tiếp.
        private const decimal SplitWeighZeroThresholdKg = 0.02m;
        private static readonly TimeSpan SplitWeighZeroStableDuration = TimeSpan.FromSeconds(1);
        private readonly bool[] _AwaitingSplitUnload = new bool[3];
        private readonly DateTime[] _SplitZeroSince = new DateTime[3];
        private readonly int[] _SplitZeroReadCount = new int[3];
        /*end new code*/
        private bool _Max_Mins;
        private string Ma_Hop_Chat = null;
        private int _TGC = 0;
        public int _W = 0;
        public int _H = 0;
        bool _Da_Can_Roi = false;
        bool _DaCoHoaChat = false;
        bool _ChoCan = false;
        //bool _So_Can_Hop_Le = false;
        string _can_xong = null;
        private bool _isProcessing = false;

        //bool _Can_Don_Chat = false;
        private List<string> List_DataReceived = new List<string>();

        // trạng thái tô màu cho từng scale: true = đang ở trạng thái OK (màu xanh), false = lỗi (màu đỏ)
        private Dictionary<int, bool> _IsScaleOk = new Dictionary<int, bool>();
        private Dictionary<int, bool> _IsScaleOk2 = new Dictionary<int, bool>();
        private readonly bool[] _ScaleHasSavedValue = new bool[3];
        private readonly string[] _ScaleSavedValue = new string[3];
        private readonly string[] _ScaleSavedUnit = new string[3];
        private int _LastSavedScaleId = 0;
        private int _ActiveScaleId = 0;
        private string _LastSavedCompoundId = null;
        private int _LastSavedBatchNo = 1;

        private static readonly Color ScaleColorGreen = Color.FromArgb(0, 176, 80);
        private static readonly Color ScaleColorRed = Color.FromArgb(255, 102, 102);
        private static readonly Color ScaleColorGray = Color.FromArgb(130, 130, 130);


        private decimal[] lastWeight = new decimal[3]; // [1] cho cân 1, [2] cho cân 2
        private DateTime[] lastChangeTime = new DateTime[3];
        private const int PreCountdownStableMs = 1000;
        private int _countdownScaleId = 0;
        private decimal _countdownAnchorWeightKg = 0m;

        private static decimal GetStabilityToleranceKg(string unit)
        {
            return 0.001m; // The same agreed 1g threshold for native G and KG readings.
        }

        private bool TryGetLiveScaleWeightKg(int scaleId, out decimal weightKg, out decimal stabilityTolKg)
        {
            weightKg = 0m;
            stabilityTolKg = 0.001m;
            string rawText = scaleId == 1 ? display_Can1 : (scaleId == 2 ? display_Can2 : null);
            string rawUnit = scaleId == 1 ? display_Unit1 : (scaleId == 2 ? display_Unit2 : null);

            if (string.IsNullOrWhiteSpace(rawText) || !decimal.TryParse(rawText, out decimal rawVal))
                return false;

            stabilityTolKg = GetStabilityToleranceKg(rawUnit);
            bool grams = !string.IsNullOrWhiteSpace(rawUnit) && rawUnit.Equals("G", StringComparison.OrdinalIgnoreCase);
            weightKg = Math.Round(rawVal, grams ? 1 : 3, MidpointRounding.AwayFromZero) / (grams ? 1000m : 1m);
            return true;
        }

        //private bool[] isStable = new bool[3];
        //private const decimal weightTolerance = 0.001m; // ngưỡng dao động cho phép 1 gram
        //private const int stableTimeMs = 3000; // cần giữ yên ít nhất 3s mới coi là ổn định
        //private bool[] Check_Stable = new bool[3];



        string _ChemicalID;
        string _ChemicalIDs;
        private int _CurrentBatchNo = 1;
        private int _TargetBatchNo = 1;

        private int GetFocusedBatchNo()
        {
            object val = gridView1.GetFocusedRowCellValue("BatchNo");
            if (val != null && val != DBNull.Value && int.TryParse(val.ToString(), out int b) && b > 0)
                return b;
            return 1;
        }

        bool _saving = false;
        //AI modified: Theo dõi yêu cầu hủy và tác vụ quét/lưu đang chạy.
        private bool _cancelWeighing;
        private Task _activeScanTask = Task.CompletedTask;
        private Task _activeSaveTask = Task.CompletedTask;
        ToolTip toolTip1 = new ToolTip();


        public string GetAppVersion()
        {
            string dllPath = System.Reflection.Assembly.GetExecutingAssembly().Location;

            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(dllPath);

            return info.ProductVersion;
        }
        public async Task<string> _version_new()
        {
            return await ClsExecuteSQL._vsr_new();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _scanner?.RegisterRawInput(this.Handle);
        }

        protected override void WndProc(ref Message m)
        {
            //_scanner?.ProcessWndProc(ref m);
            //base.WndProc(ref m);
            if ((m.Msg == WM_KEYDOWN || m.Msg == WM_CHAR) && m.WParam.ToInt32() == VK_RETURN)
            {
                if (gridControl1.FocusedView == gridView1)
                    return;
            }

            if (m.Msg == QrScannerHelper.WM_INPUT)
            {
                _scanner?.ProcessWndProc(ref m);
                return;
            }

            base.WndProc(ref m);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter)
            {
                if (gridControl1.FocusedView == gridView1)
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        private void KeepAwake(bool enable)
        {
            if (enable)
            {
                // Bật: Giữ display không tắt + liên tục (ngăn lock màn hình)
                SetThreadExecutionState(
                    EXECUTION_STATE.ES_CONTINUOUS |
                    EXECUTION_STATE.ES_DISPLAY_REQUIRED
                );

                _isKeepingAwake = true;
                // Optional: Hiển thị thông báo hoặc log
                // Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Đã bật chế độ giữ máy awake (không lock màn hình).");
            }
            else
            {
                // Tắt: Reset về bình thường
                SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                _isKeepingAwake = false;
                // Optional: Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Đã tắt giữ awake - máy sẽ lock bình thường.");
            }
        }
        private string _activeChemicalScanName;

        private static string NormalizeChemicalScanName(string name)
        {
            // Match the existing name lookup's punctuation/spacing normalization.
            return Regex.Replace(name ?? string.Empty, @"[\s%\-_/()]", string.Empty).ToUpperInvariant();
        }

        private void CheckScanWhileWeighing(string qr)
        {
            if (string.IsNullOrWhiteSpace(qr)) return;
            string name = GetChemicalName(qr);
            bool sameChemical;
            if (!string.IsNullOrWhiteSpace(name))
            {
                string normalized = NormalizeChemicalScanName(name);
                sameChemical = normalized.Length > 0 &&
                    (normalized == NormalizeChemicalScanName(_activeChemicalScanName) ||
                     normalized == NormalizeChemicalScanName(lbl_ten_hc.Text));
            }
            else
            {
                sameChemical = !string.IsNullOrWhiteSpace(lbl_ma_hc.Text) &&
                    string.Equals(qr.Trim(), lbl_ma_hc.Text.Trim(), StringComparison.OrdinalIgnoreCase);
            }
            if (sameChemical) return;

            _Thong_Bao_Can(false, Cls.Language.GroupENG
                ? $"Currently weighing {lbl_ten_hc.Text} ({lbl_ma_hc.Text}). Finish this chemical before scanning another."
                : $"Đang cân {lbl_ten_hc.Text} ({lbl_ma_hc.Text}). Vui lòng cân xong chất này trước khi quét chất khác!");
        }

        private async void Weigh_Chemical_ProcessQRCode(string qr)
        {
            //AI modified: Chặn lượt quét trùng hoặc lượt quét mới trong lúc hủy.
            if (_cancelWeighing) return;
            if (!_activeScanTask.IsCompleted)
            {
                _Thong_Bao_Can(false, ScanRemark("Mã quét trước đang xử lý tại " + (_scanAttempt?.Phase ?? "CHECK_INPUT") + ". Chưa nhận mã mới; chờ xử lý xong rồi quét lại.", "WC-SCAN-BUSY"));
                return;
            }
            if (_reportLoads.IsBusy || _loadingTimes || !_reportDataReady || (!_isExtraWeighMode && !_detailDataReady))
            {
                _Thong_Bao_Can(false, "Dữ liệu chưa sẵn sàng để scan. Chờ tải xong; nếu lượt trước đã lưu thì bấm Tìm Kiếm để đọc xác nhận, không cân lại.", "WC-SCAN-NOT-READY");
                return;
            }
            if (_ChoCan)
            {
                CheckScanWhileWeighing(qr);
                return;
            }
            _activeScanTask = ProcessTrackedScanAsync(qr);
            await _activeScanTask;
        }

        private readonly List<Cls.InfoScanner> _pendingInsertedScanLocks = new List<Cls.InfoScanner>();

        private async Task ReleasePendingScanLocksAsync(bool clearBoxLabel)
        {
            if (_isExtraWeighMode || !string.IsNullOrWhiteSpace(_can_xong) || _pendingInsertedScanLocks.Count == 0)
                return;
            var toDelete = _pendingInsertedScanLocks.ToList();
            _pendingInsertedScanLocks.Clear();
            try
            {
                await ClsExecuteSQL._Delete_ScanLock(toDelete);
            }
            catch (Exception ex)
            {
                WeighDiagnostics.Record("WC-SCANLOCK-DELETE-ERROR", null, "RELEASE_PENDING", 0, ex.Message);
                throw;
            }
            finally
            {
                if (clearBoxLabel && !IsDisposed && IsHandleCreated)
                    lbl_qrc_ma_thung.Text = null;
            }
        }

        //AI modified: Trả tác vụ thực tế để hàm hủy chờ quét xong trước khi reset.
        private async Task ProcessQRCodeAsync(string qr)
        {
            try
            {
                Center_progressPanel1();
                progressPanel1.Visible = true;
                progressPanel1.BringToFront();
                //Application.DoEvents();
                if (!_Checks(!_isExtraWeighMode))
                    return;
                string QRCode = qr;
                if (!string.IsNullOrWhiteSpace(QRCode))
                {
                    string _MaThungs = _Tim_Ma_Thung(QRCode);

                    

                    if (!string.IsNullOrWhiteSpace(_MaThungs))
                    {
                        string _MaThung = _MaThungs.ToUpper();
                        if (!string.IsNullOrWhiteSpace(_can_xong))
                        {
                            _Thong_Bao_Can(false, $"Chưa cân xong không được đổi mã thùng khác!, ({_MaThung})");
                            return;
                        }
                        SetScanPhase("CHECK_BOX");
                        if (!await ClsExecuteSQL._Check_Qrcode_Box(_MaThung, cbb_Xuong.Text))
                        {
                            _Thong_Bao_Can(false, $"Mã thùng không đúng của xưởng {cbb_Xuong.Text}!, ({_MaThung})");
                            return;
                        }
                        else
                        {
                            if (!_isExtraWeighMode)
                            {
                                SetScanPhase("LOCK_REPORT");
                                await ClsExecuteSQL._Insert_ScanLock();
                                if (ClsExecuteSQL.LastInsertedScanLocks != null && ClsExecuteSQL.LastInsertedScanLocks.Count > 0)
                                    _pendingInsertedScanLocks.AddRange(ClsExecuteSQL.LastInsertedScanLocks);
                            }
                            lbl_qrc_ma_thung.Text = _MaThung;
                            _Thong_Bao_Can(true, $"{_MaThung}");
                            return;
                        }
                    }
                    if (_isExtraWeighMode && string.IsNullOrWhiteSpace(_can_xong))
                    {
                        string code = QRCode.Trim();
                        if (ShouldCreateExtraPlan(code, IsCodeInCurrentExtraDetail(code), Convert.ToString(gridView1.GetFocusedRowCellValue("ChemicalID")),
                            Convert.ToString(gridView1.GetFocusedRowCellValue("Da_Can_Du")) == "1", !string.IsNullOrWhiteSpace(GetChemicalName(code))))
                        { SetScanPhase("USER_INPUT"); await PromptExtraCompoundAsync(code); return; }
                    }
                    if (string.IsNullOrWhiteSpace(lbl_qrc_ma_thung.Text))
                    {
                        _Thong_Bao_Can(false, $"Scan mã thùng trước!");
                        return;
                    }
                    RequirePendingMergedRow();
                    if (_isExtraWeighMode)
                    {
                        if (gridControl3.DataSource == null) { _Thong_Bao_Can(false, "Scan mã hợp chất hoặc mã hóa chất trước để tạo lượt cân thêm."); return; }
                        RequireKnownExtraTarget();
                    }
                    //bool success = false;
                    string TenHoaChat = GetChemicalName(QRCode);
                    ////Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Tên hóa chất: {TenHoaChat}");
                    string[] keywords = { "W", "w" };
                    if (!string.IsNullOrWhiteSpace(TenHoaChat))
                    {
                        if (await _TimTenHoaChatTheoTen(TenHoaChat))
                            _activeChemicalScanName = TenHoaChat;
                        //success = true;
                    }
                    else
                    {
                        if (keywords.Any(x => QRCode.Contains(x)))
                        {
                            string qrcodes = QRCode.Trim().ToUpperInvariant();
                            if (await _TimTenHoaChatTheoMa(qrcodes))
                                _activeChemicalScanName = null;
                            //success = true;
                        }
                        else
                        {
                            WeighDiagnostics.Record(
                                "WC-SCAN-UNRECOGNIZED",
                                _scanAttempt?.Id,
                                _scanAttempt?.Phase ?? "CHECK_INPUT",
                                _scanAttempt?.Clock.ElapsedMilliseconds ?? 0,
                                $"len={QRCode.Trim().Length}|hasName=0|hasW=0|extra={(_isExtraWeighMode ? 1 : 0)}");
                            _Thong_Bao_Can(
                                false,
                                ScanRemark("Mã quét không đúng định dạng mã thùng, mã hóa chất (W...) hoặc nhãn 'Chemical Name:'. Chưa bắt đầu cân.", "WC-SCAN-UNRECOGNIZED"));
                        }
                    }
                    //// kiem tra dang cho can
                    //if (success)
                    //{
                    //    string MaHoaChat = lbl_ma_hc.Text;
                    //    string Fac = cbb_Xuong.Text;

                    //}

                    return;
                }
                else
                {
                    _Thong_Bao_Can(false, $"Err: ({QRCode})");
                    return;
                }

            }
            catch (Exception ex)
            {
                ReportScanFailure(ex, "ProcessQRCodeAsync");
                return;
            }
            finally
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        progressPanel1.Visible = false;
                    }));
                }
            }
        }

        private async Task<bool> ClistName_COM()
        {
            try
            {
                await Task.Delay(1000);
                string[] freePorts = await Cls_Connect_Weigh.Check_PortName();
                if (freePorts == null )
                {
                    // throw new Exception("Không có cổng COM nào, không đủ 2 cổng, hoặc 2 cân đang mở!");
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("COM PORT is null ");
                    return false;
                }
                else if (freePorts.Length == 1)
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"{freePorts[0]} Chỉ có một Port nay hoạt động ");
                    return false; 
                }


                COM_Name1 = freePorts[0];
                COM_Name2 = freePorts[1];
                //COM_Name1 = freePorts[5];
                //COM_Name2 = freePorts[6];
                lbl_COM1.Text = COM_Name1;
                lbl_COM2.Text = COM_Name2;
                Cls_Connect_Weigh._PortName1 = COM_Name1;
                Cls_Connect_Weigh._PortName2 = COM_Name2;

                if (string.IsNullOrWhiteSpace(COM_Name1) || string.IsNullOrWhiteSpace(COM_Name2))
                {
                    throw new Exception("Chưa kết nổi đủ 2 cổng COM!");
                }
                if (!await Cls_Connect_Weigh.ConnectCom1())
                {
                    throw new Exception($"Không thể mở cổng COM! {COM_Name1}  ");
                }
                else
                {
                    serialPort1.DataReceived += SerialPort_DataReceived;
                }
                if (!await Cls_Connect_Weigh.ConnectCom2())
                {
                   // throw new Exception($"Không thể mở cổng COM!  {COM_Name2}");
                }
                else
                {
                    serialPort2.DataReceived += SerialPort_DataReceived;
                }

                return true;
            }
            catch (Exception ex)
            {
               
                throw new Exception($"Err ClistName_COM: {ex.Message}");
            }

        }

        private void _Tomaulbl_ten_can(bool err, int scaleId)
        {

            if (!_IsScaleOk.ContainsKey(scaleId))
                _IsScaleOk[scaleId] = false;

            // nếu trạng thái không đổi -> không làm gì (tránh tô lại)
            if (_IsScaleOk[scaleId] == err) return;
            _IsScaleOk[scaleId] = err;
            this.BeginInvoke(new Action(() =>
            {
                if (err)
                {
                    Color xanh_Dat = Color.FromArgb(0, 176, 80);
                    if (scaleId == 1)
                        lbl_ten_can1.ForeColor = xanh_Dat;
                    else
                        lbl_ten_can2.ForeColor = xanh_Dat;
                }
                else
                {
                    if (scaleId == 1)
                        lbl_ten_can1.ForeColor = Color.Red;
                    else
                        lbl_ten_can2.ForeColor = Color.Red;
                }
                SyncModernScaleStatus(scaleId, err);
            }));
        }
        private void _Check_OnDinh(bool err, int scaleId)
        {

            if (!_IsScaleOk2.ContainsKey(scaleId))
                _IsScaleOk2[scaleId] = false;

            // nếu trạng thái không đổi -> không làm gì (tránh tô lại)
            if (_IsScaleOk2[scaleId] == err) return;
            _IsScaleOk2[scaleId] = err;

            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() => _Check_OnDinh(err, scaleId)));
                return;
            }

            //if (err)
            //{
            //    if (scaleId == 1)
            //        lbl_ondinh1.ForeColor = Color.ForestGreen;
            //    else
            //        lbl_ondinh2.ForeColor = Color.ForestGreen;
            //}
            //else
            //{
            //    if (scaleId == 1)
            //        lbl_ondinh1.ForeColor = Color.OrangeRed;
            //    else
            //        lbl_ondinh2.ForeColor = Color.OrangeRed;
            //}
        }

        private async void SerialPort_DataReceived(object sender, System.IO.Ports.SerialDataReceivedEventArgs e)
        {
            int scaleId = 0;
            string data = null;
            try
            {
                var sp = sender as SerialPort;
                if (sp == null || !sp.IsOpen) return;
                if (!_SelectPort.ContainsKey(sp)) return;
                scaleId = _SelectPort[sp];


                if (Cls_Connect_Weigh.Serial_DataReceived())
                {
                    data = sp.ReadLine(); // cân thật
                }
                else
                {
                    data = sp.ReadExisting();  // cân giả lập
                }


                if (string.IsNullOrWhiteSpace(data))
                {
                    _Tomaulbl_ten_can(false, scaleId);
                    return;
                }

                if (!List_DataReceived.Any(x => data.Contains(x)))
                    return;

                //if (_isProcessing.ContainsKey(scaleId) && _isProcessing[scaleId])
                //    return;
                //_isProcessing[scaleId] = true;
                //if (_lastProcessTime.ContainsKey(scaleId))
                //{
                //    if ((DateTime.Now - _lastProcessTime[scaleId]).TotalMilliseconds < 1000)
                //    {

                //        return;
                //    }
                //}
                //_lastProcessTime[scaleId] = DateTime.Now;


                if (!await Recvd(data, scaleId))
                    return;
                else
                {
                    _Tomaulbl_ten_can(true, scaleId);

                }
                return;
            }
            catch (IOException io)
            {
                // lỗi thiết bị mất kết nối                
                _Tomaulbl_ten_can(false, scaleId);
                this.BeginInvoke(new Action(() =>
                {
                    _HuyNhanCan(scaleId);
                    try
                    {
                        if (scaleId == 1)
                        {
                            if (serialPort1 != null && serialPort1.IsOpen)
                                serialPort1.Close();
                        }
                        else
                        {
                            if (serialPort2 != null && serialPort2.IsOpen)
                                serialPort2.Close();
                        }

                    }
                    catch { }
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Lỗi thiết bị mất kết nối {scaleId} \nĐã ngừng nhận dữ liệu từ cân: \n{io.Message} \n{data}", "Thông báo",
                                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }));
                return;
            }
            catch (Exception ex)
            {

                _Tomaulbl_ten_can(false, scaleId);
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        _HuyNhanCan(scaleId);
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Lỗi cân : {scaleId} \n{data} \nĐã ngừng nhận dữ liệu từ cân: \n{ex.Message} ", "Thông báo",
                                         MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
            finally
            {
                //_isProcessing[scaleId] = false;
            }
        }

        private void _HuyNhanCan(int scaleId)
        {
            if (scaleId == 1)
            {
                this.serialPort1.DataReceived -= SerialPort_DataReceived;
                _can1("0.0000");
                _Unit1(null);
            }
            else if (scaleId == 2)
            {
                this.serialPort2.DataReceived -= SerialPort_DataReceived;
                _can2("0.0000");
                _Unit2(null);
            }

        }
        private async Task<bool> Recvd(string text, int scaleId)
        {
            try
            {

                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action<string, int>(async (t, id) => await Recvd(t, id)), text.Trim(), scaleId);
                    return true;
                }

                //if (this.InvokeRequired)
                //{
                //    await Task.Factory.FromAsync(
                //        this.BeginInvoke(new Action<string, int>(async (t, id) => await Recvd(t, id)), text.Trim(), scaleId),
                //        this.EndInvoke
                //    );
                //    return;
                //}


                //decimal DaChuyen = await Task.Run(() => Cls_Connect_Weigh.Chuyen_Doi1(text));
                // if (_Check_On_Dinh)
                decimal DaChuyen = await Cls_Connect_Weigh.Chuyen_Doi1Async(text);
                //CheckStable(scaleId, DaChuyen);
                string value = DaChuyen.ToString();
                string input = text.Trim();
                string unit = input.ToLower().EndsWith("kg") ? "KG" :
                              input.ToLower().EndsWith("g") ? "G" : "";
                if (string.IsNullOrWhiteSpace(unit))
                {
                    _Tomaulbl_ten_can(false, scaleId);
                    this.BeginInvoke(new Action(() =>
                    {
                        _HuyNhanCan(scaleId);
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Lỗi không có đơn vị tính ở cân {scaleId}. \nĐã ngừng nhận dữ liệu từ cân.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Error);

                    }));
                    return false;
                }
                if (!_DaCoHoaChat)
                {
                    // _ToMauCan_Ban_Dau();
                    return true;
                }

                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        // Gọi hàm xử lý hiển thị cho từng cân                      
                        bool ok = UpdateScaleUI(scaleId, DaChuyen, value, unit);

                        if (!ok)
                        {
                            _HuyNhanCan(scaleId);
                            _Tomaulbl_ten_can(false, scaleId);
                            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Lỗi cập nhật hiển thị cân {scaleId} \nĐã ngừng nhận dữ liệu từ cân.",
                                     "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Error);

                            return;
                        }

                    }));
                }

                return true;
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        _HuyNhanCan(scaleId);

                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err Recvd {scaleId}: \nĐã ngừng nhận dữ liệu từ cân: \n{ex.Message}", "Thông báo",
                                         MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                _Tomaulbl_ten_can(false, scaleId);
                return false;
            }
        }

        /// <summary>
        /// Hàm xử lý hiển thị cho cân 1 hoặc cân 2
        /// </summary>


        /*new code*/
        private string BuildSplitBatchKey(string reportDate, string reportTime, string factory, string chemicalId, string chemicalIdS, int batchNo = 1)
        {
            return string.Join("|", reportDate ?? "", reportTime ?? "", factory ?? "", chemicalId ?? "", chemicalIdS ?? "", batchNo.ToString())
                + (_isExtraWeighMode ? "|EXTRA:1" : "")
                + (SecondReportTime == null ? "" : "|MERGE:RANGE:" + string.Join(">", Cls.MergedTimeWeighing.SelectRange(
                    cbb_thoigian.Items.Cast<object>().Select(v => v.ToString()), cbb_thoigian.Text, SecondReportTime)));
        }

        private static bool ShouldPromptSplitWeighStandard(decimal qty, string unit)
        {
            return qty > 15m && string.Equals(unit?.Trim(), "kg", StringComparison.OrdinalIgnoreCase);
        }

        private void ConfigureSplitWeighStandard(decimal qty, string unit)
        {
            SplitWeighStandard = 15m;
            if(!string.IsNullOrWhiteSpace(_SplitBatchKey))
            {
                var partials=Database.DataLocal.Instant.GetPartialWeights(_SplitBatchKey);
                if(partials.Count>0)
                {
                    if(partials.Any(p=>p.QtyDM<=0m||p.QtyDM!=qty))
                        throw new InvalidOperationException("Định mức đã thay đổi hoặc thiếu định mức gốc của tua tạm. Đã giữ dữ liệu; vui lòng báo quản lý kiểm tra trước khi cân tiếp.");
                    string box=(lbl_qrc_ma_thung.Text??"").Trim();
                    if(partials.Any(p=>!string.Equals((p.QrCodeBox??"").Trim(),box,StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Mã thùng khác với tua đã cân. Đã giữ dữ liệu tạm; hãy kiểm tra và dùng đúng thùng trước khi tiếp tục.");
                    if(partials.Any(p=>!string.Equals(p.Unit,"KG",StringComparison.OrdinalIgnoreCase)&&!string.Equals(p.Unit,"G",StringComparison.OrdinalIgnoreCase))||partials[0].TargetWeight<=0m)
                        throw new InvalidOperationException("Thông tin đơn vị hoặc định mức tua tạm không hợp lệ. Đã giữ dữ liệu; vui lòng báo quản lý kiểm tra.");
                    SplitWeighStandard=partials[0].TargetWeight;
                    return;
                }
            }
            if (!ShouldPromptSplitWeighStandard(qty, unit))
                return;


            if(qty>15 )
            {
                try
                {

                    var max = qty + 1;

                    var frm_select = new frm_Dialogchoice(max);

                    if (frm_select.ShowDialog() == DialogResult.OK)
                    {
                        // xoa data
                        SplitWeighStandard = decimal.Parse(frm_select.SelectedColor.ToString());

                        SplitWeighStandard = SplitWeighStandard > qty ? qty : SplitWeighStandard;

                    }
                    return;
                }
                catch (Exception xx)
                {

                    throw;
                }
               
            }
           

        }

        private decimal GetSplitTargetWeight(decimal qty, out decimal savedTotal, out int completedBatches)
        {
            savedTotal = 0m;
            completedBatches = 0;
            if (qty < SplitWeighStandard || string.IsNullOrWhiteSpace(_SplitBatchKey))
                return qty;

            var partials = Database.DataLocal.Instant.GetPartialWeights(_SplitBatchKey);
            savedTotal = partials.Sum(item => item.Weight);
            completedBatches = partials.Count;
            decimal remaining = qty - savedTotal;
            int plannedBatches = (int)Math.Ceiling(qty / SplitWeighStandard);
            // The last planned load compensates actual prior weights, even if it exceeds the chosen standard.
            bool isFinalBatch = completedBatches >= plannedBatches - 1;
            return remaining > 0m ? (isFinalBatch ? remaining : Math.Min(SplitWeighStandard, remaining)) : 0m;
        }

        private const decimal WeightToleranceKg = 0.010m;
        private Dictionary<string, (decimal Percentage, int Dcm)> _percentageConfigMap =
            new Dictionary<string, (decimal Percentage, int Dcm)>(StringComparer.OrdinalIgnoreCase);
        private bool _IsCurrentChemicalHardener;
        private decimal _CurrentTareWeightKg = 0m;

        private (decimal Percentage, int Dcm) GetToleranceByType(string chemicalType)
        {
            if (_percentageConfigMap != null &&
                !string.IsNullOrWhiteSpace(chemicalType) &&
                _percentageConfigMap.TryGetValue(chemicalType.Trim(), out var cfg))
            {
                return cfg;
            }

            switch (chemicalType?.Trim().ToUpperInvariant())
            {
                case "MAIN":
                    return (10m, 3);
                case "B":
                    return (0.02m, 3);
                case "HARD":
                    return (0.05m, 3);
                case "PROCESSING":
                default:
                    return (3m, 3);
            }
        }

        private (decimal Percentage, int Dcm) GetToleranceConfigForChemical(string chemicalIdS, string chemicalName, bool isHardener)
        {
            if (IsBotBChemical(chemicalName))
                return GetToleranceByType("B");
            if (isHardener)
                return GetToleranceByType("Hard");
            if (IsMainChemicalInCurrentCompound(chemicalIdS))
                return GetToleranceByType("Main");
            return GetToleranceByType("Processing");
        }

        private int GetCurrentToleranceDcm()
        {
            return GetToleranceConfigForChemical(lbl_ma_hc.Text, Cls.Info.ChemicalName, _IsCurrentChemicalHardener).Dcm;
        }

        private decimal GetCurrentUnitBasisKg(decimal fallbackQty)
        {
            var details = gridControl3.DataSource as DataTable;
            if (details != null && details.Columns.Contains("ChemicalIDs") && details.Columns.Contains("Qty_DM"))
                foreach (DataRow row in details.Rows)
                    if (string.Equals(Convert.ToString(row["ChemicalIDs"]).Trim(), lbl_ma_hc.Text.Trim(), StringComparison.OrdinalIgnoreCase) && row["Qty_DM"] != DBNull.Value)
                        return Convert.ToDecimal(row["Qty_DM"]);
            return fallbackQty;
        }

        private decimal GetPartialUnitBasisKg(decimal qty, decimal target)
        {
            return qty>=SplitWeighStandard&&target>0m&&DetailUsesGrams(target)
                ? target : GetCurrentUnitBasisKg(qty);
        }
        private static decimal RoundWeighKg(decimal valueKg, bool grams)
        {
            return grams
                ? Math.Round(valueKg * 1000m, 1, MidpointRounding.AwayFromZero) / 1000m
                : Math.Round(valueKg, 3, MidpointRounding.AwayFromZero);
        }

        private decimal GetSecondaryRatioTolerancePercent(bool isHardener, bool isBotB)
        {
            if (isBotB) return GetToleranceByType("B").Percentage;
            if (isHardener) return GetToleranceByType("Hard").Percentage;
            return 0m;
        }

        private bool IsBotBChemical(string chemicalName)
        {
            return !string.IsNullOrEmpty(chemicalName) &&
                   chemicalName.IndexOf("Bot B", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool IsRowSecondaryChemical(DataRow row)
        {
            if (row == null) return false;
            if (row.Table.Columns.Contains("IsHardener") && row["IsHardener"] != DBNull.Value)
            {
                if (int.TryParse(row["IsHardener"].ToString(), out int flag) && flag == 1)
                    return true;
            }
            string name = row.Table.Columns.Contains("ChemicalName") ? row["ChemicalName"]?.ToString() : string.Empty;
            return IsBotBChemical(name);
        }

        private bool IsMainChemicalInCurrentCompound(string chemicalIdS)
        {
            if (string.IsNullOrWhiteSpace(chemicalIdS))
                return false;

            DataTable dt = gridControl3?.DataSource as DataTable;
            if (dt == null || dt.Rows.Count == 0 || !dt.Columns.Contains("ChemicalIDs"))
                return false;

            if (dt.Rows.Count == 1)
                return true;

            decimal maxPerDm = -1m;
            foreach (DataRow row in dt.Rows)
            {
                if (IsRowSecondaryChemical(row))
                    continue;

                decimal perDm = 0m;
                if (dt.Columns.Contains("Per_DM") && row["Per_DM"] != DBNull.Value)
                    decimal.TryParse(row["Per_DM"].ToString(), out perDm);

                if (perDm > maxPerDm)
                    maxPerDm = perDm;
            }

            if (maxPerDm <= 0m)
                return false;

            string targetId = chemicalIdS.Trim();
            foreach (DataRow row in dt.Rows)
            {
                if (IsRowSecondaryChemical(row))
                    continue;

                string rowId = row["ChemicalIDs"]?.ToString()?.Trim() ?? string.Empty;
                if (!string.Equals(rowId, targetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                decimal perDm = 0m;
                if (dt.Columns.Contains("Per_DM") && row["Per_DM"] != DBNull.Value)
                    decimal.TryParse(row["Per_DM"].ToString(), out perDm);

                return perDm >= maxPerDm;
            }

            return false;
        }

        private bool TryGetDynamicSecondaryWeighInfo(
            string chemicalIdS,
            decimal ratioTolerancePercent,
            out decimal targetKg,
            out decimal minKg,
            out decimal maxKg,
            out decimal toleranceGram)
        {
            targetKg = 0m;
            minKg = 0m;
            maxKg = 0m;
            toleranceGram = 0m;

            if (string.IsNullOrWhiteSpace(chemicalIdS))
                return false;

            DataTable dt = gridControl3?.DataSource as DataTable;
            if (dt == null || dt.Rows.Count <= 1 || !dt.Columns.Contains("ChemicalIDs") || !dt.Columns.Contains("Per_DM"))
                return false;

            string targetId = chemicalIdS.Trim();
            decimal secondaryPercent = 0m;
            decimal weighedSumKg = 0m;
            decimal weighedPercentSum = 0m;
            bool foundTarget = false;

            foreach (DataRow row in dt.Rows)
            {
                string rowId = row["ChemicalIDs"]?.ToString()?.Trim() ?? string.Empty;
                decimal rowPerDm = 0m;
                decimal.TryParse(row["Per_DM"]?.ToString(), out rowPerDm);

                if (string.Equals(rowId, targetId, StringComparison.OrdinalIgnoreCase))
                {
                    secondaryPercent = rowPerDm;
                    foundTarget = true;
                    continue;
                }

                decimal rowWeight = 0m;
                if (dt.Columns.Contains("Weight") && row["Weight"] != DBNull.Value)
                {
                    decimal.TryParse(row["Weight"].ToString(), out rowWeight);
                }

                if (rowWeight > 0m && rowPerDm > 0m)
                {
                    weighedSumKg += rowWeight;
                    weighedPercentSum += rowPerDm;
                }
            }

            if (!foundTarget || secondaryPercent <= 0m || weighedSumKg <= 0m || weighedPercentSum <= 0m)
                return false;

            decimal rawTargetKg = weighedSumKg * secondaryPercent / weighedPercentSum;
            decimal netTargetKg = rawTargetKg;
            decimal netMinKg;
            decimal netMaxKg;

            if (ratioTolerancePercent > 0m)
            {
                decimal minRatio = Math.Max(0m, secondaryPercent - ratioTolerancePercent);
                decimal maxRatio = secondaryPercent + ratioTolerancePercent;
                netMinKg = weighedSumKg * minRatio / weighedPercentSum;
                netMaxKg = weighedSumKg * maxRatio / weighedPercentSum;
                toleranceGram = Math.Round(weighedSumKg * ratioTolerancePercent / weighedPercentSum * 1000m, 1);
            }
            else
            {
                netMinKg = netTargetKg;
                netMaxKg = netTargetKg;
                toleranceGram = 0m;
            }

            targetKg = netTargetKg + _CurrentTareWeightKg;
            minKg = netMinKg + _CurrentTareWeightKg;
            maxKg = netMaxKg + _CurrentTareWeightKg;
            return true;
        }

        private bool ValidateWeighingOrder(string scannedIdS, bool isSecondaryChemical, out string errorMessage)
        {
            errorMessage = null;
            if (string.IsNullOrWhiteSpace(scannedIdS))
                return true;

            DataTable dt = gridControl3?.DataSource as DataTable;
            if (dt == null || dt.Rows.Count <= 1 || !dt.Columns.Contains("ChemicalIDs") || !dt.Columns.Contains("Per_DM"))
                return true;

            string targetId = scannedIdS.Trim();
            DataRow scannedRow = null;
            foreach (DataRow row in dt.Rows)
            {
                string rowId = row["ChemicalIDs"]?.ToString()?.Trim() ?? string.Empty;
                if (string.Equals(rowId, targetId, StringComparison.OrdinalIgnoreCase))
                {
                    scannedRow = row;
                    break;
                }
            }

            if (scannedRow == null)
                return true;

            decimal scannedPerDm = 0m;
            decimal.TryParse(scannedRow["Per_DM"]?.ToString(), out scannedPerDm);
            bool scannedIsSecondary = isSecondaryChemical || IsRowSecondaryChemical(scannedRow);

            foreach (DataRow row in dt.Rows)
            {
                string rowId = row["ChemicalIDs"]?.ToString()?.Trim() ?? string.Empty;
                if (string.Equals(rowId, targetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                decimal rowWeight = 0m;
                if (dt.Columns.Contains("Weight") && row["Weight"] != DBNull.Value)
                {
                    decimal.TryParse(row["Weight"].ToString(), out rowWeight);
                }

                if (rowWeight > 0m)
                    continue;

                string otherName = row.Table.Columns.Contains("ChemicalName")
                    ? row["ChemicalName"]?.ToString()?.Trim()
                    : rowId;
                decimal otherPerDm = 0m;
                decimal.TryParse(row["Per_DM"]?.ToString(), out otherPerDm);
                bool otherIsSecondary = IsRowSecondaryChemical(row);

                if (scannedIsSecondary && !otherIsSecondary)
                {
                    errorMessage = Cls.Language.GroupENG
                        ? $"Chemical {lbl_ten_hc.Text} must be weighed last! Please weigh {otherName} ({rowId}) first!"
                        : $"Chất {lbl_ten_hc.Text} phải cân cuối cùng! Vui lòng cân chất {otherName} ({rowId}) trước!";
                    return false;
                }

                if (!otherIsSecondary && otherPerDm > scannedPerDm)
                {
                    errorMessage = Cls.Language.GroupENG
                        ? $"Must weigh higher ratio chemical first! Please weigh {otherName} ({otherPerDm:0.###}%) first!"
                        : $"Phải cân chất có tỉ lệ lớn trước! Vui lòng cân chất {otherName} ({otherPerDm:0.###}%) trước!";
                    return false;
                }

                if (scannedIsSecondary && otherIsSecondary && otherPerDm > scannedPerDm)
                {
                    errorMessage = Cls.Language.GroupENG
                        ? $"Must weigh higher ratio chemical first! Please weigh {otherName} ({otherPerDm:0.###}%) first!"
                        : $"Phải cân chất có tỉ lệ lớn trước! Vui lòng cân chất {otherName} ({otherPerDm:0.###}%) trước!";
                    return false;
                }
            }

            return true;
        }

        private decimal GetSelectedPercentage()
        {
            string strPer = cbb_ti_le.Text?.Trim();
            if (string.IsNullOrEmpty(strPer))
                return 0m;

            strPer = strPer.TrimEnd('%').Trim();
            if (!decimal.TryParse(strPer, out decimal per))
                throw new Exception($"Tỷ lệ cbb_ti_le không hợp lệ: [{cbb_ti_le.Text}]");

            return per;
        }

        private void GetCurrentWeighLimits(decimal qty, decimal per, out decimal target, out decimal min, out decimal max, out decimal savedTotal)
        {
            int completedBatches;
            target = GetSplitTargetWeight(qty, out savedTotal, out completedBatches);
            bool isFinalBatch = qty <= SplitWeighStandard ||
                completedBatches >= (int)Math.Ceiling(qty / SplitWeighStandard) - 1;
            bool isBotB = IsBotBChemical(Cls.Info.ChemicalName);
            bool cdc = _IsCurrentChemicalHardener;

            if ((cdc || isBotB) &&
                TryGetDynamicSecondaryWeighInfo(lbl_ma_hc.Text, GetSecondaryRatioTolerancePercent(cdc, isBotB), out decimal dynTargetKg, out decimal dynMinKg, out decimal dynMaxKg, out _))
            {
                if (qty < SplitWeighStandard)
                {
                    target = dynTargetKg;
                    min = dynMinKg;
                    max = dynMaxKg;
                }
                else
                {
                    decimal tareForBatch = isFinalBatch ? Math.Min(_CurrentTareWeightKg, target) : 0m;
                    decimal netTarget = Math.Max(0m, target - tareForBatch);
                    decimal fullNetTarget = Math.Max(0m, dynTargetKg - _CurrentTareWeightKg);
                    decimal share = fullNetTarget > 0m ? netTarget / fullNetTarget : 0m;
                    // Apply the existing ratio-based tolerance to every load, scaled to its actual target.
                    min = Math.Max(0m, target - (dynTargetKg - dynMinKg) * share);
                    max = target + (dynMaxKg - dynTargetKg) * share;
                }
            }
            else
            {
                decimal tareForBatch = isFinalBatch ? Math.Min(_CurrentTareWeightKg, target) : 0m;
                decimal netTarget = Math.Max(0m, target - tareForBatch);
                decimal deviation = netTarget * per / 100m;
                min = Math.Max(0m, netTarget - deviation) + tareForBatch;
                max = netTarget + deviation + tareForBatch;
            }

            bool grams = DetailUsesGrams(GetPartialUnitBasisKg(qty, target));
            target = RoundWeighKg(target, grams);
            min = RoundWeighKg(min, grams);
            max = RoundWeighKg(max, grams);
        }
        // AI Edit: Chỉ nhả khóa khi nhiều lần đọc liên tiếp đều gần 0 đủ thời gian.
        private bool ShouldWaitForSplitUnload(int scaleId, decimal weight)
        {
            if (scaleId <= 0 || scaleId >= _AwaitingSplitUnload.Length || !_AwaitingSplitUnload[scaleId])
                return false;

            if (Math.Abs(weight) >= SplitWeighZeroThresholdKg)
            {
                _SplitZeroSince[scaleId] = DateTime.MinValue;
                _SplitZeroReadCount[scaleId] = 0;
                return true;
            }

            DateTime now = DateTime.Now;
            if (_SplitZeroSince[scaleId] == DateTime.MinValue)
            {
                _SplitZeroSince[scaleId] = now;
                _SplitZeroReadCount[scaleId] = 1;
            }
            else
            {
                _SplitZeroReadCount[scaleId]++;
            }

            if (_SplitZeroReadCount[scaleId] < 3 || now - _SplitZeroSince[scaleId] < SplitWeighZeroStableDuration)
                return true;

            _AwaitingSplitUnload[scaleId] = false;
            _SplitZeroSince[scaleId] = DateTime.MinValue;
            _SplitZeroReadCount[scaleId] = 0;
            _Thong_Bao_Can(true, $"Cân {scaleId} đã về 0 ổn định, có thể cân mẻ tiếp theo.");
            return false;
        }
        /*end new code*/

        bool? _pass = false;
        private bool UpdateScaleUI(int scaleId, decimal weight, string value, string unit)
        {
            try
            {
                if (!_DaCoHoaChat)
                    return true;

                Label lblCan = scaleId == 1 ? lbl_Can1 : lbl_Can2;
                Label lblUnit = scaleId == 1 ? lbl_Unit1 : lbl_Unit2;

                decimal qty = _Qty_DM;


                // Lấy tỷ lệ
                decimal per = GetSelectedPercentage();
                /*new code*/
                decimal targetQty;
                decimal savedTotal;
                decimal min;
                decimal max;
                GetCurrentWeighLimits(qty, per, out targetQty, out min, out max, out savedTotal);
                /*end new code*/

                /* //---code cũ cần được thay thế---
                decimal min = Math.Round(qty * (1 - (per / 100)), 3);
                decimal max = Math.Round(qty * (1 + (per / 100)), 3);
                //---Kết thúc--- */

                bool gramScale = unit.Equals("G", StringComparison.OrdinalIgnoreCase);
                decimal roundedReading = Math.Round(weight, gramScale ? 1 : 3, MidpointRounding.AwayFromZero);
                value = roundedReading.ToString(gramScale ? "0.0" : "0.000");
                weight = gramScale ? roundedReading / 1000m : roundedReading;

                // Không khóa cân nào cả; nếu cân đang giữ số xanh từ chất trước và chưa đặt hàng mới (weight <= 0) thì giữ nguyên hiển thị xanh.
                if (scaleId > 0 && scaleId < _ScaleHasSavedValue.Length && _ScaleHasSavedValue[scaleId])
                {
                    if (weight <= 0m)
                        return true;

                    _ScaleHasSavedValue[scaleId] = false;
                    _ScaleSavedValue[scaleId] = null;
                    _ScaleSavedUnit[scaleId] = null;
                }

                // Khi cân nhỏ (G) đã OK và đang đếm ngược lưu, nếu dao động trong ngưỡng ±0.2g thì giữ nguyên hiển thị số OK ban đầu (không nhấp nháy số dao động)
                if (_saving && scaleId == _countdownScaleId &&
                    unit.Equals("G", StringComparison.OrdinalIgnoreCase) &&
                    _countdownAnchorWeightKg > 0m && weight > 0m && weight >= min && weight <= max &&
                    Math.Abs(weight - _countdownAnchorWeightKg) <= 0.0002m)
                {
                    // Freeze only the painted value, not the latest reading used for stability/save.
                    if (scaleId == 1) { display_Can1 = value; display_Unit1 = unit; }
                    else { display_Can2 = value; display_Unit2 = unit; }
                    return true;
                }

                // AI Edit: Cập nhật màn hình liên tục nhưng khóa lưu khi chờ lấy mẻ xuống.
                bool waitingForSplitUnload = ShouldWaitForSplitUnload(scaleId, weight);

                // min = isChatDongCung ? min : (min - 0.01m);
                // max = isChatDongCung ? max : (max + 0.01m);
                // Giới hạn chung chỉ cho phép lệch 10 g ở lần cân đầu.

                this.Invoke(new Action(() =>
                {
                    Color xanh_Dat = Color.FromArgb(0, 176, 80);
                    Color do_KhongDat = Color.FromArgb(255, 102, 102);


                    lblCan.BackColor = waitingForSplitUnload ? Color.Goldenrod : (weight <= 0 || weight < min || weight > max) ? do_KhongDat : xanh_Dat;
                    

                    lblCan.ForeColor = Color.Black;

                    lblUnit.BackColor = lblCan.BackColor;
                    lblUnit.ForeColor = lblCan.ForeColor;

                    if (scaleId == 1)
                    {
                        _can1(value);
                        _Unit1(unit);
                    }
                    else
                    {
                        _can2(value);//Install - Package System.Data.SQLite.Core
                        _Unit2(unit);
                    }
                    SyncModernScaleGauges();
                }));

                //AI modified: Chỉ bắt đầu đếm ngược lưu khi trọng lượng nằm trong min/max và dao động trong khoảng nhỏ đủ lâu.
                if (waitingForSplitUnload || weight <= 0 || weight < min || weight > max)
                {
                    if (scaleId > 0 && scaleId < lastWeight.Length)
                    {
                        lastWeight[scaleId] = weight;
                        lastChangeTime[scaleId] = DateTime.MinValue;
                    }
                    return true;
                }

                if (scaleId > 0 && scaleId < lastWeight.Length)
                {
                    decimal stabilityTolKg = GetStabilityToleranceKg(unit);
                    if (lastChangeTime[scaleId] == DateTime.MinValue || Math.Abs(weight - lastWeight[scaleId]) > stabilityTolKg)
                    {
                        lastWeight[scaleId] = weight;
                        lastChangeTime[scaleId] = DateTime.Now;
                        return true;
                    }

                    if ((DateTime.Now - lastChangeTime[scaleId]).TotalMilliseconds < PreCountdownStableMs)
                    {
                        return true;
                    }
                }

                /*new code*/
                if (weight > 0 && weight >= min && weight <= max && !_saving)
                {
                    if (scaleId == 1)
                        _Save(1);
                    else
                        _Save(2);
                }
                /*end new code*/

                /* //---code cũ cần được thay thế---
                if (qty > 30)
                {
                }
                else
                    if (weight > 0 && weight >= min && weight <= max)
                    {
                        if (scaleId == 1)
                        {
                            if (!_saving)
                                _Save(1);
                        }
                        else
                        {
                            if (!_saving)
                                _Save(2);
                        }
                    }
                //---Kết thúc--- */

                return true;
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        _HuyNhanCan(scaleId);

                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(
                            $"Lỗi UpdateScaleUI:\n" +
                            $"value: {value}\n" +
                            $"unit: {unit}\n" +
                            $"weight: {weight}\n" +
                            $"cân: {scaleId}\n" +
                            $"qty: {_Qty_DM}\n" +
                            $"tỷ lệ: {cbb_ti_le.Text}\n" +
                            $"Đã ngừng nhận dữ liệu từ cân:\n" +
                            $"{ex.Message}",
                            "Thông báo",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }));
                }

                _Tomaulbl_ten_can(false, scaleId);
                return false;
            }
        }
        private bool UpdateScaleUI2(int scaleId, decimal weight, string value, string unit)
        {
            try
            {
                Label lblCan = scaleId == 1 ? lbl_Can1 : lbl_Can2;
                Label lblUnit = scaleId == 1 ? lbl_Unit1 : lbl_Unit2;
                decimal qty = _Qty_DM;

                if (qty == 0)
                    _Qty_DM = 0;
                qty = _Qty_DM;

                decimal per = Convert.ToDecimal(cbb_ti_le.Text ?? "0");
                decimal min = Math.Round(qty * (1 - (per / 100)), 3);
                decimal max = Math.Round(qty * (1 + (per / 100)), 3);




                if (unit.Equals("G", StringComparison.OrdinalIgnoreCase))
                {
                    weight = weight / 1000;
                }
                this.Invoke(new Action(() =>
                {
                    Color xanhDat = Color.FromArgb(0, 176, 80);   // #00B050
                    Color doKhongDat = Color.FromArgb(255, 102, 102); // đỏ nhạt đẹp hơn LightCoral

                    //if (!_Can_Don_Chat)
                    //{
                    //    //lblCan.BackColor = (weight <= 0 || weight < min || weight > max) ? doKhongDat : xanhDat;
                    //    lblCan.BackColor = (weight == qty) ? xanhDat : doKhongDat;
                    //    lblCan.ForeColor = Color.Black;
                    //    lblUnit.BackColor = lblCan.BackColor;
                    //    lblUnit.ForeColor = lblCan.ForeColor;
                    //}
                    //else
                    //{
                    //    lblCan.BackColor = (weight <= 0) ? doKhongDat : xanhDat;
                    //    lblUnit.BackColor = lblCan.BackColor;
                    //    lblCan.ForeColor = Color.Black;
                    //    lblUnit.ForeColor = lblCan.ForeColor;
                    //}

                    lblCan.BackColor = (weight <= 0 || weight < min || weight > max) ? doKhongDat : xanhDat;
                    //  lblCan.BackColor = (weight == qty) ? xanhDat : doKhongDat;
                    lblCan.ForeColor = Color.Black;
                    lblUnit.BackColor = lblCan.BackColor;
                    lblUnit.ForeColor = lblCan.ForeColor;

                    if (scaleId == 1)
                    {
                        _can1(value);
                        _Unit1(unit);
                    }
                    else
                    {
                        _can2(value);
                        _Unit2(unit);
                    }


                }));
                if (weight > 0 && weight >= min && weight <= max)
                {
                    //_So_Can_Hop_Le = true;
                    if (scaleId == 1)
                    {
                        if (!_saving)
                        {

                            _Save(1);
                        }

                    }
                    else
                    {
                        if (!_saving)
                        {

                            _Save(2);
                        }

                    }
                }
                //else
                //{
                //    _So_Can_Hop_Le = false;
                //}
                return true;
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        _HuyNhanCan(scaleId);
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Lỗi  UpdateScaleUI: \n{value} \n{unit}  \n{weight}\n cân:{scaleId} \nĐã ngừng nhận dữ liệu từ cân: \n{ex.Message}", "Thông báo",
                                         MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                _Tomaulbl_ten_can(false, scaleId);
                return false;
            }
            finally
            {

            }
        }


        //private void CheckStable(int scaleId, decimal currentWeight)
        //{
        //    //if (!_DaCoHoaChat)
        //    //{
        //    //    return;
        //    //}
        //    if (Math.Abs(currentWeight - lastWeight[scaleId]) > weightTolerance)
        //    {
        //        // Cân thay đổi giá trị → chưa ổn định
        //        lastWeight[scaleId] = currentWeight;
        //        lastChangeTime[scaleId] = DateTime.Now;
        //        if (isStable[scaleId])
        //        {
        //            isStable[scaleId] = false;
        //            Check_Stable[scaleId] = false;
        //            _Check_OnDinh(false, scaleId);
        //        }
        //    }
        //    else
        //    {
        //        // Nếu không thay đổi quá time → coi là ổn định
        //        if (!isStable[scaleId] && (DateTime.Now - lastChangeTime[scaleId]).TotalMilliseconds >= stableTimeMs)
        //        {
        //            isStable[scaleId] = true;
        //            Check_Stable[scaleId] = true;
        //            _Check_OnDinh(true, scaleId);
        //        }
        //    }
        //}

        private void _Unit1(string result)
        {
            if (lbl_Unit1.InvokeRequired)
            {
                lbl_Unit1.Invoke(new Action<string>(_Unit1), result);
            }
            else
            {
                lbl_Unit1.Text = result;
                display_Unit1 = result; // tính toán lưu gì đó là lấy  
            }
        }
        private void _Unit2(string result)
        {
            if (lbl_Unit2.InvokeRequired)
            {
                lbl_Unit2.Invoke(new Action<string>(_Unit2), result);
            }
            else
            {
                lbl_Unit2.Text = result;
                display_Unit2 = result; // tính toán lưu gì đó là lấy  
            }
        }
        private void _can2(string result)
        {
            if (lbl_Can2.InvokeRequired)
            {
                lbl_Can2.Invoke(new Action<string>(_can2), result);
            }
            else
            {
                lbl_Can2.Text = result;
                display_Can2 = result; // tính toán lưu gì đó là lấy display_Can1 
            }
        }
        private void _can1(string result)
        {
            if (lbl_Can1.InvokeRequired)
            {
                lbl_Can1.Invoke(new Action<string>(_can1), result);
            }
            else
            {
                lbl_Can1.Text = result;
                display_Can1 = result; // tính toán lưu gì đó là lấy display_Can1 
            }
        }
        private void _Create_Font_lbl_Can(int _W, int _H)
        {
            new Cls.Cls_Check_Font()._Check_Font_lbl_Can(lbl_Can1, _W, _H);
            new Cls.Cls_Check_Font()._Check_Font_lbl_Can(lbl_Can2, _W, _H);
        }
        void Translate()
        {
            
            if(Cls.Language.GroupENG)
            {
                labelControl1.Text = "Date:";
                labelControl2.Text = "Time:";
                labelControl3.Text = "Building:";
                btn_timkiem.Text = "Search";
                btn_Humidity.Text = "Humidity";
                label1.Text = "Total";
                lbl_hien_thi_ma_HC.Text = "Chemical ID:";
                lbl_hien_thi_ten_hc.Text = "Chemical Name:";
                lbl_cho_can.Text = "Waiting...";
                lbl_hien_thi_da_luu.Text = "Saved";
                lbl_ma_thung.Text = "Code Box";
                lbl_ten_can1.Text = "Scale 1";
                lbl_ten_can2.Text = "Scale 2";
               



            }
        }
        private void SetFormToScreenSize()
        {
            try
            {
                CenterForm();
                new Cls.Cls_Screen().GetScreenSize(out _W, out _H);
                if (_W <= 1366 || _H <= 768)
                {
                    throw new Exception("Tỉ lệnh màn hình nhỏ không hiển thị hết thông tin vui lòng đổi màn hình lớn hơn");
                }
              
                {
                    pal_grid_1_2.Height = 400;
                    pal_grid_2.Width = 660;
                    pal_thong_tin.Height = 98;
                    pal_grid_3.Height = 120;
                    pal_can.Height = 120;
                    pal_thong_bao.Height = 50;
                    pal_can1.Width = 416;
                    pal_can2.Width = 416;
                    pal_tencan1.Width = 124;
                    pal_tencan2.Width = 124;
                    lbl_Can1.Width = 331;
                    lbl_Can2.Width = 331;
                    pal_min.Width = 225;
                    pal_dm.Width = 160;
                    pal_max.Width = 225;
                    Center_pal_can_2();
                    pal_min2.Width = 140;
                    pal_max2.Width = 140;
                    pal_min.Width = 140;
                    pal_max.Width = 140;
                    //tạo size gridview
                    Cls.CLs_Size.Size_ViewCaption = 18;
                    Cls.CLs_Size.Size_FocusedRow = 16;
                    Cls.CLs_Size.Size_Header = 17;
                    Cls.CLs_Size.Size_Cell = 17;
                    Cls.CLs_Size.Size_Footer = 13;

                    //tạo size thông tin
                    int size_thong_tin = 26;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_ma_HC, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_ten_hc, size_thong_tin);
                    //Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_ma_hc, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_can_luu, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ma_thung, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_qrc_ma_thung, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_da_luu, size_thong_tin);

                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_phan_tram, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ten_hc, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ma_hc, size_thong_tin);
               



                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_cham_ma_HC, size_thong_tin);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_cham_ten_hc, size_thong_tin);
                    //Cls.CLs_Size._Set_Size_Thong_Tin(lbl_cham_ma_hc, size_thong_tin);

                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_thongbao, 24);

                    int size_lbl_can_duoi = 22;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_times, size_lbl_can_duoi);
                    //Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ten_hc_duoi_can1, size_lbl_can_duoi);
                    //Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ten_hc_duoi_can2, size_lbl_can_duoi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(llb_do_am, size_lbl_can_duoi);
                   


                    int size_ten_can = 30;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ten_can1, 20);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ten_can2, 20);
                    //Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ondinh1, 25);
                    //Cls.CLs_Size._Set_Size_Thong_Tin(lbl_ondinh2, 25);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_Unit1, size_ten_can);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_Unit2, size_ten_can);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_DinhMuc, 24);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_DinhMuc2, 24);

                    int size_max_min = 18;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_max, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_min, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_max2, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_min2, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_dinh_muc, 15);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_dinh_muc2, 15);

                    int size_max_minhienthi = 19;

                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_min, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_min2, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_max, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_max2, size_max_minhienthi);

                    int size_max_miHe = 30; //25
                    lbl_hien_thi_min.Height = size_max_miHe;
                    lbl_hien_thi_min2.Height = size_max_miHe;
                    lbl_hien_thi_max.Height = size_max_miHe;
                    lbl_hien_thi_max2.Height = size_max_miHe;


                    lbl_hien_thi_dinh_muc2.Height = 57;
                    lbl_hien_thi_dinh_muc.Height = 57;
                    lbl_hien_thi_dinh_muc2.Text = Cls.Language.GroupENG ?"Level\n(kg)": "Định Mức\n(kg)";
                    lbl_hien_thi_dinh_muc.Text = Cls.Language.GroupENG ?"Level\n(kg)": "Định Mức\n(kg)";
                    lbl_hien_thi_dinh_muc.ForeColor = Color.Navy;
                    lbl_hien_thi_dinh_muc2.ForeColor = Color.Navy;

                }
                _Create_Font_lbl_Can(_W, _H);


            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err: SetFormToScreenSize \n{ex.Message}", "thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.Close();
            }

        }
        private void CenterForm()
        {
            Screen screen = Screen.FromControl(this);
            Rectangle area = screen.WorkingArea;
            this.Left = (area.Width - this.Width) / 2;
            this.Top = (area.Height - this.Height) / 2;
        }
        private void _ClearTTChoCan()
        {//AI Edit: Khi bắt đầu đợt cân mới, kiểm tra dữ liệu cân dở dang trong SQLite.
//AI Edit: Không xóa dữ liệu tạm chỉ vì giao diện được clear.
//AI Edit: Chỉ xóa sau khi đã lưu thành công lên SQL Server,
//AI Edit: hoặc khi người dùng xác nhận hủy đợt cân.
            _lbl_Tenhoachat(null);
            _lbl_Mahoachat(null);
         
            _lbl_Dinhmuc(null);
            //_lbl_Dinhmuc2(null);
            _lbl_Max(null);
            _lbl_Max2(null);
            _lbl_Min(null);
            _lbl_Min2(null);
            _Qty_DM = 0;
            _CurrentTareWeightKg = 0m;
            Array.Clear(lastWeight, 0, lastWeight.Length);
            Array.Clear(lastChangeTime, 0, lastChangeTime.Length);
            SyncModernToleranceDisplay();
            SyncModernActiveJobStrip();
            //_lbl_Tenchatcanduoi2(null);
            //_lbl_Tenchatcanduoi1(null);
        }
        private void ResetScaleRotationState()
        {
            Array.Clear(_ScaleHasSavedValue, 0, _ScaleHasSavedValue.Length);
            Array.Clear(_ScaleSavedValue, 0, _ScaleSavedValue.Length);
            Array.Clear(_ScaleSavedUnit, 0, _ScaleSavedUnit.Length);
            _LastSavedScaleId = 0;
            _ActiveScaleId = 0;
            _LastSavedCompoundId = null;
            _LastSavedBatchNo = 1;
        }

        private string FormatScaleDisplayWeight(decimal weightValue, string unit)
        {
            if (!string.IsNullOrWhiteSpace(unit) && unit.Equals("G", StringComparison.OrdinalIgnoreCase))
                return Math.Round(weightValue, 1, MidpointRounding.AwayFromZero).ToString("0.0");
            return Math.Round(weightValue, 3, MidpointRounding.AwayFromZero).ToString("0.000");
        }

        private void ApplySingleScaleDisplay(int scaleId, string valueText, string unitText, Color backColor)
        {
            if (IsDisposed) return;

            Action updateAction = () =>
            {
                if (scaleId == 1)
                {
                    lbl_Can1.BackColor = backColor;
                    lbl_Can1.ForeColor = Color.Black;
                    lbl_Unit1.BackColor = backColor;
                    lbl_Unit1.ForeColor = Color.Black;
                    lbl_Can1.Text = valueText;
                    display_Can1 = valueText;
                    lbl_Unit1.Text = unitText;
                    display_Unit1 = unitText;
                }
                else if (scaleId == 2)
                {
                    lbl_Can2.BackColor = backColor;
                    lbl_Can2.ForeColor = Color.Black;
                    lbl_Unit2.BackColor = backColor;
                    lbl_Unit2.ForeColor = Color.Black;
                    lbl_Can2.Text = valueText;
                    display_Can2 = valueText;
                    lbl_Unit2.Text = unitText;
                    display_Unit2 = unitText;
                }
                SyncModernScaleGauges();
            };

            if (this.IsHandleCreated && this.InvokeRequired)
                this.Invoke(updateAction);
            else
                updateAction();
        }

        private void RestoreSavedScaleDisplay(int scaleId)
        {
            if (scaleId != 1 && scaleId != 2) return;

            if (_ScaleHasSavedValue[scaleId])
            {
                ApplySingleScaleDisplay(scaleId, _ScaleSavedValue[scaleId], _ScaleSavedUnit[scaleId], ScaleColorGreen);
            }
            else
            {
                ApplySingleScaleDisplay(scaleId, "0.000", null, ScaleColorGray);
            }
        }

        private bool HasAnyWeighedChemicalInCurrentCompound()
        {
            if (gridControl3?.DataSource is DataTable dt && dt.Columns.Contains("Weight"))
            {
                foreach (DataRow row in dt.Rows)
                {
                    if (decimal.TryParse(Convert.ToString(row["Weight"]), out decimal weight) && weight > 0m)
                        return true;
                }
            }
            return false;
        }

        private void PrepareScaleRotationForNewScan()
        {
            int currentBatchNo = GetFocusedBatchNo();
            if (!string.Equals(_LastSavedCompoundId, Ma_Hop_Chat, StringComparison.OrdinalIgnoreCase) ||
                _LastSavedBatchNo != currentBatchNo ||
                !HasAnyWeighedChemicalInCurrentCompound())
            {
                ResetScaleRotationState();
            }

            _ActiveScaleId = 0;
            if (_LastSavedScaleId == 1 || _LastSavedScaleId == 2)
            {
                int savedScaleId = _LastSavedScaleId;
                int otherScaleId = savedScaleId == 1 ? 2 : 1;

                RestoreSavedScaleDisplay(savedScaleId);

                _ScaleHasSavedValue[otherScaleId] = false;
                _ScaleSavedValue[otherScaleId] = null;
                _ScaleSavedUnit[otherScaleId] = null;
                ApplySingleScaleDisplay(otherScaleId, "0.000", null, ScaleColorRed);
            }
            else
            {
                ApplySingleScaleDisplay(1, "0.000", null, ScaleColorRed);
                ApplySingleScaleDisplay(2, "0.000", null, ScaleColorRed);
            }
        }

        private void _ToMauCan_Ban_Dau()
        {
            ApplySingleScaleDisplay(1, "0.000", null, ScaleColorGray);
            ApplySingleScaleDisplay(2, "0.000", null, ScaleColorGray);
        }

        private void _SetScaleWaitingColor(int scaleId = 0)
        {
            if (scaleId == 1 || scaleId == 2)
            {
                int otherScaleId = scaleId == 1 ? 2 : 1;
                ApplySingleScaleDisplay(scaleId, "0.000", null, ScaleColorGray);
                if (_ScaleHasSavedValue[otherScaleId])
                    RestoreSavedScaleDisplay(otherScaleId);
                return;
            }

            ApplySingleScaleDisplay(1, "0.000", null, ScaleColorGray);
            ApplySingleScaleDisplay(2, "0.000", null, ScaleColorGray);
        }

        private void _Clear_TT()
        {
            try
            {
                _ClearTTChoCan();
                _lbl_thongbao(null);
                _ToMauCan_Ban_Dau();
                _lbl_Canluu(null);
                lbl_ten_can1.ForeColor = Color.Red;
                lbl_ten_can2.ForeColor = Color.Red;
                lbl_fac.Text = "";
                lbl_Screen.Text = "";
                lbl_COM1.Text = "";
                lbl_COM2.Text = "";
                _lbl_Chatdacan("0/0");
                _lbl_Times(null);
                lbl_qrc_ma_thung.Text = "             ";
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: _Clear_TT \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.Close();
            }
        }

        private void _lbl_Canluu(string result)
        {
            var scale = "";
            if (Cls.Language.GroupENG)
            {
                scale = result == "CÂN 1" ? "Scale 1" : "Scale 2";
            }
            else scale = result;
            

            if (lbl_can_luu.InvokeRequired)
            {
                lbl_can_luu.Invoke(new Action<string>(_lbl_Canluu), scale);
            }
            else
            {
                lbl_can_luu.Text = scale;

            }
        }
        private void _lbl_Times(string result)
        {
            if (lbl_times.InvokeRequired)
            {
                lbl_times.Invoke(new Action<string>(_lbl_Times), result);
            }
            else
            {
                lbl_times.Text = result;

            }
        }
        //private void _lbl_Max(string result)
        //{
        //    if (lbl_max.InvokeRequired)
        //    {
        //        lbl_max.Invoke(new Action<string>(_lbl_Max), result);
        //    }
        //    else
        //    {
        //        lbl_max.Text = result;

        //    }
        //}
        //private void _lbl_Max2(string result)
        //{
        //    if (lbl_max2.InvokeRequired)
        //    {
        //        lbl_max2.Invoke(new Action<string>(_lbl_Max2), result);
        //    }
        //    else
        //    {
        //        lbl_max2.Text = result;

        //    }
        //}
        private void _lbl_Max2(string result)
        {
            if (lbl_max2.InvokeRequired)
            {
                lbl_max2.Invoke(new Action<string>(_lbl_Max2), result);
            }
            else lbl_max2.Text = !string.IsNullOrEmpty(result) ? result : "Nothing"; ;
        }
        private void _lbl_Max(string result)
        {
            if (lbl_max.InvokeRequired)
                lbl_max.Invoke(new Action<string>(_lbl_Max), result);
            else
                lbl_max.Text = !string.IsNullOrEmpty(result)? result: "Nothing";
        }
        private void _lbl_Min(string result)
        {
            if (lbl_min.InvokeRequired)
            {
                lbl_min.Invoke(new Action<string>(_lbl_Min), result);
            }
            else
            {
                lbl_min.Text = !string.IsNullOrEmpty(result) ? result : "Nothing"; ;

            }
        }
        private void _lbl_Min2(string result)
        {
            if (lbl_min2.InvokeRequired)
            {
                lbl_min2.Invoke(new Action<string>(_lbl_Min2), result);
            }
            else
            {
                lbl_min2.Text = !string.IsNullOrEmpty(result) ? result : "Nothing"; ;

            }
        }

        private void _lbl_Mahoachat(string result)
        {
            if (lbl_ma_hc.InvokeRequired)
            {
                lbl_ma_hc.Invoke(new Action<string>(_lbl_Mahoachat), result);
            }
            else
            {
                lbl_ma_hc.Text = result;

            }
        }
        private void _lbl_Tenhoachat(string result)
        {
            if (lbl_ten_hc.InvokeRequired)
            {
                lbl_ten_hc.Invoke(new Action<string>(_lbl_Tenhoachat), result);
            }
            else
            {
                lbl_ten_hc.Text = result;

            }
        }
        private void _lbl_Dinhmuc(string result)
        {
            if (lbl_DinhMuc.InvokeRequired)
            {
                lbl_DinhMuc.Invoke(new Action<string>(_lbl_Dinhmuc), result);
            }
            else
            {
                lbl_DinhMuc.Text = result;

            }
            if (lbl_DinhMuc2.InvokeRequired)
            {
                lbl_DinhMuc2.Invoke(new Action<string>(_lbl_Dinhmuc), result);
            }
            else
            {
                lbl_DinhMuc2.Text = result;

            }
        }
        private void Show_Temp_Hum(string result)
        {
            if (llb_do_am.InvokeRequired)
            {
                llb_do_am.BeginInvoke(new Action<string>(Show_Temp_Hum), result);
            }
            else
            {
                llb_do_am.Text = result;
                SyncModernFooter();
            }
        }
        //private void _lbl_Dinhmuc2(string result)
        //{
        //    if (lbl_DinhMuc2.InvokeRequired)
        //    {
        //        lbl_DinhMuc2.Invoke(new Action<string>(_lbl_Dinhmuc2), result);
        //    }
        //    else
        //    {
        //        lbl_DinhMuc2.Text = result;

        //    }
        //}
        private void _lbl_Chatdacan(string result)
        {
            if (lbl_chat_da_can.InvokeRequired)
            {
                lbl_chat_da_can.Invoke(new Action<string>(_lbl_Chatdacan), result);
            }
            else
            {
                lbl_chat_da_can.Text = result;

            }
        }
        private async void _Grid()
        {
            try
            {
                await _Grid1();
                await _Grid2();
                await _Grid3();
            }
            catch (Exception ex)
            {
                throw new Exception("Err _Grid: \n" + ex.Message + "");

            }


        }
        private void Center_pal_can_2()
        {
            pal_can_2.Width = pal_can.Width / 2;
            pal_can_2.Left = (pal_can.Width - pal_can_2.Width) / 2;
        }

        private void ToMauPal(PanelControl panelControl)
        {
            panelControl.LookAndFeel.UseDefaultLookAndFeel = false;
            panelControl.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
            panelControl.Appearance.BackColor = Color.FromArgb(230, 255, 230);
            panelControl.Appearance.Options.UseBackColor = true;
        }
      


        private async Task Add_cbb_Factory(string User)
        {
            bool admin = false;
            if (await ClsExecuteSQL._Check_Admin(_User_Can))
            {
                admin = true;
            }

            cbb_Xuong.Items.Clear();
            DataTable dt = await ClsExecuteSQL.Ds_Factory();
            if (dt.Rows.Count > 0)
            {
                DataTable dtF = await ClsExecuteSQL.Factory_User(User);

                this.Invoke(new Action(() =>
                {
                    // Nếu dtF >= 2 dòng: chỉ add các factory từ dtF
                    if (dtF.Rows.Count >= 2)
                    {
                        foreach (DataRow row in dtF.Rows)
                        {
                            cbb_Xuong.Items.Add(row[0].ToString());
                        }

                        if (cbb_Xuong.Items.Count > 0)
                        {
                            cbb_Xuong.SelectedIndex = 0;
                        }
                        cbb_Xuong.Enabled = true;
                        _Thong_Bao_Can(false, $"Chọn xưởng trước khi cân, vì {User} cân cho nhiều xưởng");
                    }
                    // Ngược lại: add toàn bộ từ dt, chọn theo dtF (nếu có), disable combobox
                    else
                    {
                        foreach (DataRow row in dt.Rows)
                        {
                            cbb_Xuong.Items.Add(row[0].ToString());
                        }

                        if (cbb_Xuong.Items.Count > 0)
                        {
                            int selectedIndex = -1; // Mặc định chọn đầu tiên
                                                    // Nếu dtF có dữ liệu (1 dòng), tìm và chọn giá trị tương ứng
                            if (dtF.Rows.Count > 0)
                            {
                                string factoryUser = dtF.Rows[0][0].ToString();
                                for (int i = 0; i < cbb_Xuong.Items.Count; i++)
                                {
                                    if (cbb_Xuong.Items[i].ToString() == factoryUser)
                                    {
                                        selectedIndex = i;
                                        break;
                                    }
                                }
                            }

                            if (selectedIndex < 0)
                                cbb_Xuong.SelectedIndex = 0;
                            else
                                cbb_Xuong.SelectedIndex = selectedIndex;

                            if (admin)
                            {
                                cbb_Xuong.Enabled = true;

                            }
                            else
                            {
                                cbb_Xuong.Enabled = false;

                            }
                        }
                    }
                }));
            }
            return;
        }
        private async Task Add_cbb_Time()
        {
            int request = System.Threading.Interlocked.Increment(ref _timeLoadVersion);
            _loadingTimes = true;
            _reportDataReady = false;
            _reportLoads.Invalidate();
            System.Threading.Interlocked.Increment(ref _loadDetailSeq);
            DateTime selectedDate = dt_tungay.DateTime;
            string selectedBuilding = cbb_Xuong.Text;
            try
            {

                //cbb_thoigian.Items.Clear();
                //DataTable dt = await ClsExecuteSQL.Ds_Time(dt_tungay.DateTime);
                //if (dt.Rows.Count > 0)
                //{
                //    foreach (DataRow row in dt.Rows)
                //    {

                //        cbb_thoigian.Items.Add(row[0].ToString());
                //    }
                //    this.Invoke(new Action(() =>
                //    {
                //        if (cbb_thoigian.Items.Count > 0)
                //            cbb_thoigian.SelectedIndex = 0;
                //    }));

                //}
                List<string> _Times = new List<string>();
                DateTime currentTime = DateTime.Now;
                //currentTime = new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, 11, 0, 0);
                DataTable dt = await new Cls.ClsExecuteSQL().Ds_Time(selectedDate, selectedBuilding);
                if (request != _timeLoadVersion || IsDisposed || !IsHandleCreated) return;
                cbb_thoigian.SelectedIndexChanged -= cbb_thoigian_SelectedIndexChanged;
                try
                {
                    cbb_thoigian.Items.Clear();

                    if (dt.Rows.Count > 0)
                    {
                        foreach (DataRow row in dt.Rows)
                        {
                            string timeRange = row[0].ToString();
                            _Times.Add(timeRange);
                            cbb_thoigian.Items.Add(timeRange);
                        }

                        this.Invoke(new Action(() =>
                        {
                            if (cbb_thoigian.Items.Count > 0)
                            {
                                int y = cbb_thoigian.Items.Count - 1;
                                int selectedIndex = -1;
                                int currentTotalMinutes = currentTime.Hour * 60 + currentTime.Minute;
                                int minDifference = int.MaxValue;
                                for (int i = 0; i < _Times.Count; i++)
                                {
                                    var match = Regex.Match(_Times[i], @"^(\d+)h(\d+)-(\d+)h(\d+)", RegexOptions.None, TimeSpan.FromSeconds(2));
                                    if (match.Success)
                                    {
                                        if (!int.TryParse(match.Groups[1].Value, out int startHour) || !int.TryParse(match.Groups[2].Value, out int startMinute))
                                            continue;
                                        int startTotalMinutes = startHour * 60 + startMinute;

                                        // Tìm khoảng có thời gian bắt đầu >= giờ hiện tại và gần nhất
                                        if (startTotalMinutes >= currentTotalMinutes)
                                        {
                                            int difference = startTotalMinutes - currentTotalMinutes;
                                            if (difference < minDifference)
                                            {
                                                minDifference = difference;
                                                selectedIndex = i;
                                                break;
                                            }
                                        }
                                        if (i == y)
                                        {
                                            selectedIndex = i;
                                            break;
                                        }

                                    }
                                }
                                if (selectedIndex >= 0)
                                    cbb_thoigian.SelectedIndex = selectedIndex;
                                else
                                    cbb_thoigian.SelectedIndex = 0;
                            }


                        }));
                    }
                }
                finally
                {
                    cbb_thoigian.SelectedIndexChanged += cbb_thoigian_SelectedIndexChanged;
                }
                RebuildSecondTimes();
                await TimKiemAsync();
                return;
            }
            catch (Exception ex)
            {
                if (request == _timeLoadVersion) throw new Exception(ex.Message);
            }
            finally
            {
                if (request == _timeLoadVersion) _loadingTimes = false;
            }

        }
        private async Task Add_cbb_Ti_Le()
        {
            try
            {
                var loadedMap = await ClsExecuteSQL.GetChemicalPercentageConfigAsync();
                if (loadedMap != null && loadedMap.Count > 0)
                    _percentageConfigMap = loadedMap;

                var tolCfg = GetToleranceConfigForChemical(Cls.Info.ChemicalID, Cls.Info.ChemicalName, _IsCurrentChemicalHardener);
                string percent = $"{tolCfg.Percentage:0.####}%";

                Action updateCombo = () =>
                {
                    cbb_ti_le.Items.Clear();
                    cbb_ti_le.Items.Add(percent);
                    cbb_ti_le.SelectedIndex = 0;
                    SyncModernToleranceDisplay();
                    SyncModernActiveJobStrip();
                };

                if (InvokeRequired)
                    this.Invoke(updateCombo);
                else
                    updateCombo();
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }

        }
        // bo tròn nút
        //private void BoTronButton(DevExpress.XtraEditors.SimpleButton btn, int radius = 10, string tennut = "")
        //{
        //    if (btn == null || btn.Width <= 0 || btn.Height <= 0)
        //        return;

        //    btn.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.UltraFlat;
        //    if (tennut == "canlai")
        //    {
        //        btn.Appearance.BackColor = Color.FromArgb(230, 255, 230);
        //        btn.Appearance.ForeColor = Color.DarkOrchid;
        //    }

        //    btn.Appearance.Options.UseBackColor = true;
        //    btn.Appearance.Options.UseForeColor = true;
        //    btn.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
        //    btn.LookAndFeel.UseDefaultLookAndFeel = false;

        //    btn.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;



        //    // (Nếu bạn không muốn đổi màu khi hover/nhấn)
        //    btn.AppearanceHovered.BackColor = btn.Appearance.BackColor;
        //    btn.AppearancePressed.BackColor = btn.Appearance.BackColor;
        //    using (System.Drawing.Drawing2D.GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath())
        //    {
        //        path.AddArc(0, 0, radius, radius, 180, 90);
        //        path.AddArc(btn.Width - radius, 0, radius, radius, 270, 90);
        //        path.AddArc(btn.Width - radius, btn.Height - radius, radius, radius, 0, 90);
        //        path.AddArc(0, btn.Height - radius, radius, radius, 90, 90);
        //        path.CloseAllFigures();

        //        btn.Region = new Region(path);
        //    }
        //}
        private void BoTronLabel(DevExpress.XtraEditors.LabelControl lbl, int radius = 15)
        {
            if (lbl == null || lbl.Width <= 0 || lbl.Height <= 0)
                return;
            using (System.Drawing.Drawing2D.GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                path.AddArc(0, 0, radius, radius, 180, 90);
                path.AddArc(lbl.Width - radius, 0, radius, radius, 270, 90);
                path.AddArc(lbl.Width - radius, lbl.Height - radius, radius, radius, 0, 90);
                path.AddArc(0, lbl.Height - radius, radius, radius, 90, 90);
                path.CloseAllFigures();

                lbl.Region = new Region(path);
            }
        }

        private async void Weigh_Chemical_Shown(object sender, EventArgs e)
        {
            this.Opacity = 0;  // Ẩn 
            await Task.Delay(1000);
            this.Opacity = 1;
            //BoTronButton(btn_can_lai, 20,"canlai");

        }
        private bool IsInEditingMode()
        {
            // Kiểm tra các control nhập liệu thông thường
            if (this.ActiveControl is TextBoxBase || this.ActiveControl is DevExpress.XtraEditors.BaseEdit || this.ActiveControl is Janus.Windows.GridEX.EditControls.EditBox)   // JANUS EDITBOX
                return true;
            if (this.ActiveControl is RepositoryItem)
                return true;
            if (gridView1 != null && gridView1.IsEditing)          // Đang edit ô trong grid
                return true;
            if (gridView2 != null && gridView2.IsEditing)
                return true;
            if (gridView3 != null && gridView3.IsEditing)
                return true;

            if (gridView1 != null && gridView1.FocusedColumn != null && gridView1.ActiveEditor != null)                    // ActiveEditor != null → đang edit
                return true;
            if (gridView2 != null && gridView2.FocusedColumn != null && gridView2.ActiveEditor != null)
                return true;
            if (gridView3 != null && gridView3.FocusedColumn != null && gridView3.ActiveEditor != null)
                return true;

            if (this.ActiveControl is DevExpress.XtraEditors.DateEdit dateEdit && dateEdit.IsPopupOpen)
                return true;


            //// kiểm tra bất kỳ control nào có con là EditBox
            //if (this.ActiveControl != null && this.ActiveControl.GetType().FullName.Contains("Janus.Windows.GridEX"))
            //    return true;

            //if (this.ActiveControl != null && this.ActiveControl.GetType().FullName.Contains("DevExpress"))
            //    return true;
            return false;
        }

        private async void Weigh_Chemical_KeyDown(object sender, KeyEventArgs e)
        {

           
        }

        private void Center_lbl_thongbao()
        {
            lbl_thongbao.Left = Math.Max(0,(pal_thong_bao.Width - lbl_thongbao.Width) / 2);
            lbl_thongbao.Top = (pal_thong_bao.Height - lbl_thongbao.Height) / 2;
        }

        private void Center_progressPanel1()
        {
            progressPanel1.Height = pal_thong_tin.Height;
            progressPanel1.Width = pal_thong_tin.Width;
            progressPanel1.Left = (pal_thong_tin.Width - progressPanel1.Width) / 2;
            progressPanel1.Top = (pal_thong_tin.Height - progressPanel1.Height) / 2;
        }
        private async Task Times_Cho_Can()
        {
            try
            {
                DataTable dt = await ClsExecuteSQL._Thoi_Gian(_ipLocal_machine).ConfigureAwait(false);
                if (dt.Rows.Count > 0)
                {
                    _TGC = Convert.ToInt32(dt.Rows[0][0].ToString());
                }
                else
                {
                    _TGC = 3;

                }
                _lbl_Times(_TGC.ToString() + "s");
            }
            catch (Exception ex)
            {
                throw new Exception("Err Times_Can: \n" + ex.Message + " ");
            }
        }
        private void LoadListFromDataTable(DataTable dt)
        {
            List_DataReceived = dt.AsEnumerable()
                                  .Select(r => r["Data_Received"].ToString())
                                  .ToList();
        }
        private void _canh_lbl_chocan()
        {
            lbl_ma_hc.Location = new Point(
            lbl_cham_ma_HC.Right + 10,
            lbl_cham_ma_HC.Top + (lbl_cham_ma_HC.Height - lbl_ma_hc.Height) / 2);
            ///
            lbl_ten_hc.Location = new Point(
            lbl_cham_ten_hc.Right + 10,
            lbl_cham_ten_hc.Top + (lbl_cham_ten_hc.Height - lbl_ten_hc.Height) / 2);
            ///
            lbl_cho_can.Location = new Point(
            lbl_ten_hc.Right + 10,
            lbl_ten_hc.Top + (lbl_ten_hc.Height - lbl_cho_can.Height) / 2);
        }
        private void _canh_cac_lbl_tt()
        {
            lbl_cham_ma_HC.Location = new Point(
            lbl_hien_thi_ma_HC.Right + 10,
            lbl_hien_thi_ma_HC.Top + (lbl_hien_thi_ma_HC.Height - lbl_cham_ma_HC.Height) / 2);
            //
            lbl_ma_hc.Location = new Point(
            lbl_cham_ma_HC.Right + 10,
            lbl_cham_ma_HC.Top + (lbl_cham_ma_HC.Height - lbl_ma_hc.Height) / 2);
            //
            cbb_ti_le.Location = new Point(
            lbl_ma_hc.Right + 10,
            lbl_ma_hc.Top + (lbl_ma_hc.Height - cbb_ti_le.Height) / 2);
            //
            lbl_hien_thi_phan_tram.Location = new Point(
            cbb_ti_le.Right + 10,
            cbb_ti_le.Top + (cbb_ti_le.Height - lbl_hien_thi_phan_tram.Height) / 2);
            //
            btn_time.Location = new Point(
            lbl_hien_thi_phan_tram.Right + 10,
            lbl_hien_thi_phan_tram.Top + (lbl_hien_thi_phan_tram.Height - btn_time.Height) / 2);
            //

            lbl_times.Location = new Point(
            btn_time.Right + 10,
            btn_time.Top + (btn_time.Height - lbl_times.Height) / 2);
            //

            lbl_hien_thi_da_luu.Location = new Point(
            lbl_times.Right + 10,
            lbl_times.Top + (lbl_times.Height - lbl_hien_thi_da_luu.Height) / 2);

            lbl_can_luu.Location = new Point(
            lbl_hien_thi_da_luu.Right + 10,
            lbl_hien_thi_da_luu.Top + (lbl_hien_thi_da_luu.Height - lbl_can_luu.Height) / 2);
           
        
            lbl_ma_thung.Location = new Point(
            lbl_can_luu.Right + 10,
            lbl_can_luu.Top + (lbl_can_luu.Height - lbl_ma_thung.Height) / 2);
            ///
            lbl_qrc_ma_thung.Location = new Point(
            lbl_ma_thung.Right + 10,
            lbl_ma_thung.Top + (lbl_ma_thung.Height - lbl_qrc_ma_thung.Height) / 2);
          
            lbl_cham_ten_hc.Location = new Point(
            lbl_hien_thi_ten_hc.Right + 10,
            lbl_hien_thi_ten_hc.Top + (lbl_hien_thi_ten_hc.Height - lbl_cham_ten_hc.Height) / 2);
            ///



        }


        Timer timer_updateTemp;

        private async void UpdateTemp_Tick(object sender, EventArgs e)
        {
            //await Data_Temp(Cls.Info.Building);
        }

        private async Task Data_Temp(string Fac)
        {


            DataTable dt = await Task.Run(() =>
            {
                return new Cls.ClsExecuteSQL().Ds_Temp_Humidity(Fac);
            });

            if (dt != null && dt.Rows.Count > 0)
            {
                if (Cls.Language.GroupENG)

                    Show_Temp_Hum($"Temperature: {dt.Rows[0]["Temp"].ToString()}°C. Humidity: {dt.Rows[0]["Humidity"].ToString()}%\n        At: {dt.Rows[0]["Position"].ToString()}. At: {dt.Rows[0]["Hours"].ToString()}");

                else
                    Show_Temp_Hum($"Nhiệt Độ: {dt.Rows[0]["Temp"].ToString()}°C. Độ Ẩm: {dt.Rows[0]["Humidity"].ToString()}%\n        Tại: {dt.Rows[0]["Position"].ToString()}. Lúc: {dt.Rows[0]["Hours"].ToString()}");
            }
            else
            {
                if (Cls.Language.GroupENG)
                    Show_Temp_Hum($"Temperature: 0°C Humidity: 0%");
                else
                    Show_Temp_Hum($"Nhiệt Độ: 0°C Độ Ẩm: 0%");
            }

        }
        Timer clock;
        private static DeviceService _sharedDevice247;
        private static string _sharedDeviceIp;
        private DeviceService _device247;
        private async void Weigh_Chemical_Load(object sender, EventArgs e)
        {
            clock= new Timer();

            timer_updateTemp = new Timer();

            timer_updateTemp.Interval = 1800; // after 30min get humidity and temperature

            timer_updateTemp.Tick += UpdateTemp_Tick;

            timer_updateTemp.Start();

            clock.Interval = 1000;

            clock.Tick += Clock_Tick;

            clock.Start();
            try
            {
                Database.DataLocal.Instant.CreateTable();
                KeepAwake(true);
                _Clear_TT();
                _Grid();
                _User_Can = _UserID ?? "";
                if (string.IsNullOrWhiteSpace(_User_Can))
                {
                    if(Cls.Language.GroupENG)
                        throw new Exception("No ID person Card");
                    else
                        throw new Exception("Lỗi không có số thẻ người cân");
                }
                if (await ClsExecuteSQL._Check_Admin(_User_Can))
                {
                    cbb_Xuong.Enabled = true;
                    // dt_tungay.Enabled = true;
                   
                }
                else
                {
                    cbb_Xuong.Enabled = false;
                    // dt_tungay.Enabled = false;
                    
                }
                _ipServer = await ClsExecuteSQL.KN();
                _ipLocal_machine = await Task.Run(() => ClsExecuteSQL.IP_PC(_ipServer));
                if (string.IsNullOrWhiteSpace(_ipLocal_machine))
                    throw new Exception("No IP. IP:" + _ipLocal_machine + "");


                label_ver.Text = $"Server: {_ipServer}. Factory: { _Fac}. Local machine: {_ipLocal_machine}. Copyright © LHG_LVL 2025-2026. Ver: {Application.ProductVersion}";

                await ClsExecuteSQL._Check_Limit_Weigh(_User_Can);
                await ClsExecuteSQL._Check_Limit_IP(_ipLocal_machine);
                LoadListFromDataTable(await ClsExecuteSQL._Data_Received(_ipLocal_machine));
                if (!List_DataReceived.Any())
                {
                    throw new Exception("IP:" + _ipLocal_machine + ", is not found (DataReceived).");
                }
                //  StartComWatcher();

                await Add_cbb_Factory(_User_Can);
                await Add_cbb_Ti_Le();
                dt_tungay.DateTime = DateTime.Now;// DateTime.Now.AddDays(-1);
                await Add_cbb_Time();
                cbb_ti_le.Enabled = false;

                await Times_Cho_Can();

                cls_Audio._PlayAudio();

                await ClistName_COM();

                //await Data_Temp(cbb_Xuong.Text);
               // this._Version_New = await _version_new();
                lbl_userid.Text = "UserID: " + _User_Can + "";
                this.Text =Cls.Language.GroupENG? "Chemical Weighing System":"Hệ Thống Cân Hóa Chất";
                lbl_ip.Text = "Server: " + _ipServer + ". Local machine: " + _ipLocal_machine + ". Copyright © LHG 2025.";
                //  lbl2.Text = "Ctrl F2: Setup Weigh.";
                lbl_Screen.Text = "Screen: " + _W.ToString() + "x" + _H.ToString();
                lbl_ver.Text = "Current Version: " + _Version;
                lbl_ver_new.Text = "New Version: " + _Version_New;
                lbl_fac.Text = "Factory: " + _Fac;

                //timer1.Start();

                bool needStartDevice = _sharedDevice247 == null || !string.Equals(_sharedDeviceIp, _ipLocal_machine, StringComparison.OrdinalIgnoreCase);
                if (needStartDevice)
                {
                    _sharedDevice247?.Stop();
                    _sharedDevice247 = new DeviceService(_ipLocal_machine, 8230, nodeId: 1);
                    _sharedDeviceIp = _ipLocal_machine;
                }

                _device247 = _sharedDevice247;
                _device247.LoginReceived += Device_LoginReceived;
                _device247.TimingAckReceived += Device_TimingAckReceived;
                _device247.NodeDataReceived += Device_NodeDataReceived;

                if (needStartDevice)
                    _sharedDevice247.Start();

                ApplyModernUiAfterLoad();

                return;
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated)
                {
                    //this.BeginInvoke(new Action(() =>
                    //{
                    //    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err Weigh_Chemical_Load:\n" + ex.Message + "", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    //    this.Close();
                    //}));
                }
                return;
            }

        }

        private void Device_NodeDataReceived(NodeData ndata)
        {
            RunOnUI(() =>
            {
                

                if (Cls.Language.GroupENG)
                    Show_Temp_Hum($"Temperature: {ndata.Tem.ToString()}°C. Humidity: {ndata.Hum.ToString()}%");
                else
                    Show_Temp_Hum($"Nhiệt độ: {ndata.Tem.ToString()}°C. Độ ẩm: {ndata.Hum.ToString()}%");

                Cls.Info.Temp = ndata.Tem.ToString();
                Cls.Info.Hum= ndata.Hum.ToString();
            });
        }

        private void Device_TimingAckReceived(TimmingAck obj)
        {
            RunOnUI(() =>
            {
                // xử lý ack
            });
        }

        private void Device_LoginReceived(LoginData obj)
        {
            RunOnUI(() =>
            {
                // xử lý khi thiết bị login
            });
        }
        private void RunOnUI(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;

            if (InvokeRequired)
                BeginInvoke(action);
            else
                action();
        }
        string login_HH = DateTime.Now.Hour < 10 ? $"0{DateTime.Now.Hour}" : DateTime.Now.Hour.ToString();
        string login_mm = DateTime.Now.Minute < 10 ? $"0{DateTime.Now.Minute}" : DateTime.Now.Minute.ToString();
        
        private void Clock_Tick(object sender, EventArgs e)
        {
            var ngay = DateTime.Now.Day < 10 ? $"0{DateTime.Now.Day}" : DateTime.Now.Day.ToString(); 
            var thang = DateTime.Now.Month < 10 ? $"0{DateTime.Now.Month}" : DateTime.Now.Month.ToString();
            
            
            var HH= DateTime.Now.Hour < 10 ? $"0{DateTime.Now.Hour}" : DateTime.Now.Hour.ToString();
            var mm= DateTime.Now.Minute < 10 ? $"0{DateTime.Now.Minute}" : DateTime.Now.Minute.ToString();
            var ss= DateTime.Now.Second < 10 ? $"0{DateTime.Now.Second}" : DateTime.Now.Second.ToString();
            
            label_description.Text = string.Format("User: {0} - ({1}/{2}/{3} {4}:{5}:{6}) - Last: {7}:{8}", Cls.Info.User, ngay, thang, DateTime.Now.Year, HH, mm, ss, login_HH,login_mm);
            SyncModernFooter();
        }

        private void Weigh_Chemical_KeyUp(object sender, KeyEventArgs e)
        {
            //if (e.KeyCode == Keys.ControlKey) ctrlDown = false;
            //if (e.KeyCode == Keys.U) uDown = false;
        }
        //AI modified: Giữ hàm gọi từ các sự kiện; luồng lưu dùng tác vụ có thể await bên dưới.
        private async void timkiem()
        {
            await TimKiemAsync();
        }

        //AI modified: Chờ tải xong cả bảng tổng và chi tiết trước khi kiểm tra cân đủ.
        private readonly Cls.LatestLoadQueue _reportLoads = new Cls.LatestLoadQueue();
        private int _timeLoadVersion;
        private bool _loadingTimes;
        private bool _reportDataReady;
        private bool _detailDataReady;

        private Cls.MergedTimeWeighing _mergedTimes;
        private string SecondReportTime { get { return cbb_thoigian2.SelectedIndex > 0 ? cbb_thoigian2.Text : null; } }

        private void RebuildSecondTimes()
        {
            cbb_thoigian2.SelectedIndexChanged -= cbb_thoigian2_SelectedIndexChanged;
            try
            {
                cbb_thoigian2.Items.Clear(); cbb_thoigian2.Items.Add("Không gộp");
                int nextIndex = cbb_thoigian.SelectedIndex + 1;
                if (cbb_thoigian.SelectedIndex >= 0)
                    for (; nextIndex < cbb_thoigian.Items.Count; nextIndex++)
                        cbb_thoigian2.Items.Add(cbb_thoigian.Items[nextIndex].ToString());
                cbb_thoigian2.SelectedIndex = 0;
                cbb_thoigian2.Enabled = cbb_thoigian.Enabled && !_isExtraWeighMode;
                _mergedTimes = null;
            }
            finally { cbb_thoigian2.SelectedIndexChanged += cbb_thoigian2_SelectedIndexChanged; }
        }

        private async void cbb_thoigian2_SelectedIndexChanged(object sender, EventArgs e)
        {
            _mergedTimes = null;
            await TimKiemAsync();
        }

        private Task<bool> TimKiemAsync()
        {
            _reportDataReady = false;
            System.Threading.Interlocked.Increment(ref _loadDetailSeq);
            return _reportLoads.RunAsync(LoadReportAsync);
        }

        private async Task<bool> LoadReportAsync(int request)
        {
            var loadClock=System.Diagnostics.Stopwatch.StartNew();string loadId=Guid.NewGuid().ToString("N").Substring(0,8);
            if (!IsHandleCreated || IsDisposed || !_reportLoads.IsCurrent(request)) return false;
            //AI modified: Tránh sự kiện đổi dòng tự tải chi tiết song song trong lúc làm mới.
            gridView1.FocusedRowChanged -= gridView1_FocusedRowChanged;
            try
            {
                Center_progressPanel1();
                progressPanel1.Visible = true;
                string _Xuong = cbb_Xuong.Text;
                DateTime dateTime = dt_tungay.DateTime;
                string _Time = cbb_thoigian.Text;
                gridView1.OptionsView.RowAutoHeight = true;
                gridView1.Appearance.Row.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                Cls.MergedTimeWeighing merged = null;
                Cls.ExtraWeighing extra=null;
                DataTable dt;
                if(_isExtraWeighMode)
                {
                    extra=new Cls.ExtraWeighing(_Xuong,dateTime,_Time);
                    await extra.LoadAsync();dt=extra.Summary;
                }
                else if (SecondReportTime == null)
                    dt = await new Cls.ClsExecuteSQL()._Tong_Hoa_Chat(_Xuong, dateTime, _Time);
                else
                {
                    var selectedRange = Cls.MergedTimeWeighing.SelectRange(cbb_thoigian.Items.Cast<object>().Select(v => v.ToString()), _Time, SecondReportTime);
                    merged = new Cls.MergedTimeWeighing(_Xuong, dateTime, selectedRange);
                    await merged.LoadAsync(_mergedTimes, (chemical, component) =>
                        merged.Times.Any(time => Database.DataLocal.Instant.GetPartialCount(
                            string.Join("|", dateTime.ToString("yyyy-MM-dd"), time, _Xuong, chemical, component, "1")) > 0));
                    dt = merged.Summary;
                } //AI modified: Tiếp tục trên UI thread để cập nhật grid an toàn.

                // Lam tron 2 so
                //foreach (System.Data.DataRow row in dt.Rows) 
                //{
                //  row["Total_DinhMuc"] =  Math.Round(decimal.Parse(row["Total_DinhMuc"].ToString()), 2);
                //}

                if (!IsHandleCreated || IsDisposed || !_reportLoads.IsCurrent(request)) return false;
                _mergedTimes = merged;
                _extraWeighing = extra;
                this.Invoke(new Action(() =>
                {
                    gridControl1.DataSource = null;
                    gridControl2.DataSource = null;
                    gridControl3.DataSource = null;
                }));
                gridControl1.DataSource = null;
                if (dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        string name = row["Name"]?.ToString().Trim() ?? "";
                        string xfl = row["XFL"]?.ToString().Trim() ?? "";
                        name = name.Replace("\r", "").Replace("\n", "");
                        xfl = xfl.Replace("\r", "").Replace("\n", "");
                        string combined = $"{name}\u00A0({xfl})";
                        row["ChemicalName"] = combined;


                        //if (decimal.Parse(row["Total_DinhMuc"].ToString()) <= 0.004m)
                        //    row["Total_DinhMuc"] = Math.Round(decimal.Parse(row["Total_DinhMuc"].ToString()), 3);
                        //else row["Total_DinhMuc"] = Math.Round(decimal.Parse(row["Total_DinhMuc"].ToString()), 2);

                        //if (decimal.Parse(row["Total_Weight"].ToString()) <= 0.004m)
                        //    row["Total_Weight"] = Math.Round(decimal.Parse(row["Total_Weight"].ToString()), 3);
                        //else row["Total_Weight"] = Math.Round(decimal.Parse(row["Total_Weight"].ToString()), 2);
                        decimal value = decimal.Parse(row["Total_Dinhmuc"].ToString());
                        decimal value2 = decimal.Parse(row["Total_Weight"].ToString());

                        row["Total_DinhMuc"] = _isExtraWeighMode ? value : Math.Round(value, 3);
                        row["Total_Weight"] = Math.Round(value2, 3);
                    }

                    if (!IsHandleCreated || IsDisposed || !_reportLoads.IsCurrent(request)) return false;
                    this.Invoke(new Action(() =>
                    {



                        gridControl1.DataSource = dt;
                        SortSummaryByNo();
                        gridView1.RowHeight = 40;
                        gridView1.BestFitColumns();

                        int dacan = dt.AsEnumerable().Count(r => Convert.ToInt32(r["Da_Can_Du"]) == 1);
                        int tong = dt.Rows.Count;
                        lbl_chat_da_can.Text = $"{dacan}/{tong}";

                        gridView1.LayoutChanged();
                        gridView1.RefreshData();
                        if (!string.IsNullOrWhiteSpace(_ChemicalID))
                        {
                            int rowHandles = DevExpress.XtraGrid.GridControl.InvalidRowHandle;
                            for (int i = 0; i < gridView1.RowCount; i++)
                            {
                                string rowChem = gridView1.GetRowCellValue(i, "ChemicalID")?.ToString();
                                object bObj = gridView1.GetRowCellValue(i, "BatchNo");
                                int rowBatch = (bObj != null && bObj != DBNull.Value && int.TryParse(bObj.ToString(), out int bVal) && bVal > 0) ? bVal : 1;
                                if (string.Equals(rowChem, _ChemicalID, StringComparison.OrdinalIgnoreCase) && rowBatch == _TargetBatchNo)
                                {
                                    rowHandles = i;
                                    break;
                                }
                            }
                            if (rowHandles < 0)
                                rowHandles = gridView1.LocateByValue("ChemicalID", _ChemicalID);
                            if (rowHandles >= 0)
                            {
                                gridView1.FocusedRowHandle = rowHandles;
                                gridView1.SelectRow(rowHandles);
                            }
                            _ChemicalID = null;
                            _TargetBatchNo = 1;
                        }
                        else if (_postCompleteSelectTarget != null && !_postCompleteSelectTarget.Applied)
                        {
                            int anchor = FindSummaryRowHandle(_postCompleteSelectTarget.Chemical, _postCompleteSelectTarget.Batch);
                            if (anchor < 0) anchor = _postCompleteSelectTarget.FallbackHandle;
                            int nextHandle = FindNextUnweighedSummaryRowHandle(gridView1, anchor);
                            if (nextHandle >= 0)
                            {
                                gridView1.FocusedRowHandle = nextHandle;
                                gridView1.SelectRow(nextHandle);
                                gridView1.MakeRowVisible(nextHandle);
                            }
                            _postCompleteSelectTarget.Applied = true;
                        }



                    }));


                }
                else
                {
                    lbl_chat_da_can.Text = "0/0";
                }
                //AI modified: Chủ động chờ nạp chi tiết của dòng đã khôi phục, không chờ bằng Delay.
                if (!_reportLoads.IsCurrent(request)) return false;
                if (!await LoadFocusedChemicalAsync()) return false;
                _reportDataReady = _reportLoads.IsCurrent(request);
                //txt_qrcode.Focus();
                WeighDiagnostics.Record("WC-LOAD-OK",loadId,"REPORT_READY",loadClock.ElapsedMilliseconds,_Xuong+"|"+_Time+"|rows="+dt.Rows.Count);
                return _reportDataReady;
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !IsDisposed && _reportLoads.IsCurrent(request))
                {
                    WeighDiagnostics.Record("WC-LOAD-REPORT",loadId,"READ_REPORT",loadClock.ElapsedMilliseconds,ex.Message);
                    if (!_suppressLoadReportErrorDialog)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(WeighDiagnostics.Tag("Không tải được kế hoạch/chi tiết. Đây là lỗi ĐỌC dữ liệu; không tự cân lại lượt trước. Kiểm tra kết nối rồi tải lại.\n"+ex.Message,"WC-LOAD-REPORT",loadId,"LoadReportAsync",0), "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }));
                    }
                }
                return false;
            }
            finally
            {
                //AI modified: Khôi phục sự kiện chọn dòng sau khi hoàn tất làm mới.
                gridView1.FocusedRowChanged += gridView1_FocusedRowChanged;
                //if (IsHandleCreated && !IsDisposed)
                //    this.BeginInvoke(new Action(() => txt_qrcode.Focus()));
                if (IsHandleCreated && !IsDisposed)
                    progressPanel1.Visible = false;
            }


        }
        private void Dinh_Dang_Grid(DevExpress.XtraGrid.Views.Grid.GridView gridView, DevExpress.XtraGrid.GridControl gridControl)
        {
            try
            {
                string _font = "Arial";
                if (new Cls.Cls_Check_Font()._Check_Font(_font))
                    _font = "Arial";
                else
                    _font = "Times New Roman";
                gridView.PaintStyleName = "Web";
                gridView.OptionsView.ShowGroupPanel = false;
                gridView.OptionsView.ShowIndicator = false;
                gridView.OptionsView.ShowViewCaption = true;
                gridView.OptionsSelection.EnableAppearanceFocusedRow = true;
                gridView.OptionsView.ColumnAutoWidth = false;
                gridView.OptionsView.RowAutoHeight = true;

                //// k kẻ quanh ô chọn hoạc celll
                gridView.OptionsSelection.EnableAppearanceFocusedCell = false;
                gridControl.LookAndFeel.UseDefaultLookAndFeel = false;
                gridView.Appearance.HeaderPanel.Options.UseFont = true;
                gridView.Appearance.Row.Options.UseFont = true;

                gridView.Appearance.ViewCaption.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                gridView.Appearance.ViewCaption.Options.UseTextOptions = true;

                gridView.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
                gridControl.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
                gridView.Appearance.ViewCaption.BorderColor = Color.Transparent;
                gridView.Appearance.ViewCaption.ForeColor = Color.Green;
                gridView.OptionsView.ShowHorizontalLines = DevExpress.Utils.DefaultBoolean.False;
                gridView.OptionsView.ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False;
                gridView.Appearance.ViewCaption.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;

                gridView.Appearance.ViewCaption.Font = new Font(_font, Cls.CLs_Size.Size_ViewCaption, FontStyle.Bold);
                gridView.OptionsView.EnableAppearanceEvenRow = false;
                gridView.OptionsView.EnableAppearanceOddRow = false;

                // vẽ ô toàn cell chọn
                gridView.FocusRectStyle = DevExpress.XtraGrid.Views.Grid.DrawFocusRectStyle.RowFocus;
                gridView.Appearance.FocusedRow.Font = new Font(_font, Cls.CLs_Size.Size_FocusedRow, FontStyle.Bold);
                gridView.Appearance.FocusedRow.BackColor = Color.PowderBlue;// Color.FromArgb(221, 230, 237);
                gridView.Appearance.FocusedRow.BackColor2 = Color.PowderBlue;//Color.FromArgb(221, 230, 237);  //  xám xanh nhạt
                gridView.Appearance.FocusedRow.ForeColor = Color.FromArgb(0, 0, 100);
                //
                //gridView.ColumnPanelRowHeight = 30;
                // đinh đạnh cột và cell 
                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView.Columns)
                {
                    // ==================== HEADER ====================
                    col.AppearanceHeader.Font = new Font(_font, Cls.CLs_Size.Size_Header, FontStyle.Bold);
                    col.AppearanceHeader.ForeColor = Color.DarkCyan;
                    col.AppearanceHeader.Options.UseFont = true;

                    col.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceHeader.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceHeader.Options.UseTextOptions = true;
                    // ==================== CELL ====================
                    col.AppearanceCell.Font = new Font(_font, Cls.CLs_Size.Size_Cell, FontStyle.Regular);
                    col.AppearanceCell.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                    col.AppearanceCell.Options.UseFont = true;
                    col.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    col.AppearanceCell.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    col.AppearanceCell.ForeColor = Color.Black;
                    col.AppearanceCell.Options.UseTextOptions = true;



                    col.OptionsColumn.AllowEdit = false;
                    col.OptionsColumn.ReadOnly = true;
                }
                // ==================== FOOTER  ====================
                gridView.Appearance.FooterPanel.Font = new Font(_font, Cls.CLs_Size.Size_Footer, FontStyle.Bold);
                gridView.Appearance.FooterPanel.ForeColor = Color.Black;
                gridView.Appearance.FooterPanel.Options.UseFont = true;
                gridView.Appearance.FooterPanel.Options.UseForeColor = true;
                gridView.Appearance.FooterPanel.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                gridView.Appearance.FooterPanel.Options.UseTextOptions = true;
                return;
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }

        }

        private static int CompareReportNo(object left,object right)
        {
            string a=Convert.ToString(left).Trim(),b=Convert.ToString(right).Trim();
            var first=a.Split('-', '.').Select(part=>long.TryParse(part,out long number)?number:long.MaxValue).ToArray();
            var second=b.Split('-', '.').Select(part=>long.TryParse(part,out long number)?number:long.MaxValue).ToArray();
            for(int i=0;i<Math.Min(first.Length,second.Length);i++){int result=first[i].CompareTo(second[i]);if(result!=0)return result;}
            int length=first.Length.CompareTo(second.Length);
            return length!=0?length:StringComparer.OrdinalIgnoreCase.Compare(a,b);
        }
        private void SummaryNoColumnSort(object sender,DevExpress.XtraGrid.Views.Base.CustomColumnSortEventArgs e)
        {
            if(e.Column.FieldName!="No")return;
            e.Result=CompareReportNo(e.Value1,e.Value2);e.Handled=true;
        }
        private void SortSummaryByNo()
        {
            var column=gridView1.Columns["No"];if(column==null)return;
            gridView1.CustomColumnSort-=SummaryNoColumnSort;gridView1.CustomColumnSort+=SummaryNoColumnSort;
            column.SortMode=DevExpress.XtraGrid.ColumnSortMode.Custom;
            gridView1.SortInfo.ClearAndAddRange(new[]{new DevExpress.XtraGrid.Columns.GridColumnSortInfo(column,DevExpress.Data.ColumnSortOrder.Ascending)});
        }
        private async Task _Grid1()
        {
            try
            {
                Dinh_Dang_Grid(gridView1, gridControl1);
                SortSummaryByNo();
                gridView1.ViewCaption = Cls.Language.GroupENG? "DAILY CHEMICAL RECOMMENDATION TABLE FOR ADHESIVE MIXING" : "BẢNG TỔNG HÓA CHẤT PHA KEO HÀNG NGÀY";
                gridView1.Appearance.HeaderPanel.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                gridView1.OptionsView.ColumnHeaderAutoHeight = DevExpress.Utils.DefaultBoolean.True;
                gridView1.Columns["No"].Caption = "No.";
                gridView1.Columns["ReportTime"].Caption = Cls.Language.GroupENG ?"Time": "Thời Gian";
                gridView1.Columns["ChemicalID"].Caption = Cls.Language.GroupENG ? "ChemicalID":"Mã Hóa Chất";
                gridView1.Columns["ChemicalName"].Caption = Cls.Language.GroupENG ?"Chemical name": "Tên Hóa Chất";
                gridView1.Columns["Stage"].Caption = Cls.Language.GroupENG ? "Stage" : "Công\nĐoạn";
                gridView1.Columns["Factory"].Caption = Cls.Language.GroupENG ?"Building": "Xưởng";
                gridView1.Columns["Total_DinhMuc"].Caption = Cls.Language.GroupENG ? "Level\n(kg)":"Định Mức\n(kg)";
                gridView1.Columns["Total_Weight"].Caption = Cls.Language.GroupENG ?"Total\n(kg)": "Tổng Cân\n(kg)";
                gridView1.Columns["Total_Weight"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                gridView1.Columns["Total_Weight"].DisplayFormat.FormatString = "F3";
                if(gridView1.Columns["TargetKnown"]!=null)gridView1.Columns["TargetKnown"].Visible=false;
                if(gridView1.Columns["MergeHistoryTime"]!=null)gridView1.Columns["MergeHistoryTime"].Visible=false;
                if(gridView1.Columns["MergeSourceTimes"]!=null)
                {
                    gridView1.Columns["MergeSourceTimes"].Caption=Cls.Language.GroupENG?"Source time":"Khung giờ";
                    gridView1.Columns["MergeSourceTimes"].VisibleIndex=gridView1.Columns["ChemicalName"].VisibleIndex+1;
                }
                gridView1.Columns["Total_Percentage"].Caption = Cls.Language.GroupENG ? "Deviation(%)" : "Độ lệch\n(%)";
                gridView1.Columns["UserDate"].Caption = Cls.Language.GroupENG ?"Date": "Ngày Cân";
                gridView1.Columns["UserDate"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                gridView1.Columns["UserDate"].DisplayFormat.FormatString = "yyyy-MM-dd HH:mm:ss";
                gridView1.Columns["ChemicalID"].OptionsColumn.AllowEdit = true;
                gridView1.Columns["QrCode_Box"].Caption = Cls.Language.GroupENG ?"ID Box": "Mã Thùng";
                gridView1.Columns["Temp"].Caption = Cls.Language.GroupENG ? "Temperature\n°C" : "Nhiệt Độ\n°C";
                gridView1.Columns["Humidity"].Caption = Cls.Language.GroupENG ?"Humidity": "Đổ Ẩm\n%";
                if (gridView1.Columns["BatchNo"] != null)
                    gridView1.Columns["BatchNo"].Visible = false;
                if (gridView1.Columns["IsFullBatch"] != null)
                    gridView1.Columns["IsFullBatch"].Visible = false;
                if (gridView1.Columns["BatchLabel"] != null)
                {
                    gridView1.Columns["BatchLabel"].Caption = Cls.Language.GroupENG ? "Batch" : "Mẻ";
                    if (gridView1.Columns["ChemicalID"] != null)
                        gridView1.Columns["BatchLabel"].VisibleIndex = gridView1.Columns["ChemicalID"].VisibleIndex + 1;
                }

                await Task.Run(() =>
                {
                    this.Invoke(new Action(() =>
                    {
                        gridView1.BestFitColumns();
                        foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView1.Columns)
                        {
                            col.BestFit();
                        }
                        SyncModernGridStyles();
                    }));


                });
                return;
            }
            catch (Exception ex)
            {
                throw new Exception("Err _Grid1: \n" + ex.Message + "");
            }


            //gridView1.Columns["Qty"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            //gridView1.Columns["Qty"].DisplayFormat.FormatString = "F2";
            //gridView1.Columns["Qty"].AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            //gridView1.Columns["Qty"].SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Sum;
            //gridView1.Columns["Qty"].SummaryItem.DisplayFormat = "Tổng SL: {0:F2}";

            //gridView1.Appearance.HeaderPanel.BackColor = Color.FromArgb(28, 37, 56);
            //gridView1.Appearance.HeaderPanel.BorderColor = Color.FromArgb(28, 37, 56);

        }
        private async void btn_timkiem_Click(object sender, EventArgs e)
        {
            if(_pendingCommittedSave!=null){await RefreshCommittedSaveAsync();return;}
            try { await ReleasePendingScanLocksAsync(true); } catch { }
            ResetScaleRotationState();
            _ToMauCan_Ban_Dau();
            timkiem();
        }
        private async Task _Grid2()
        {
            try
            {
                Dinh_Dang_Grid(gridView2, gridControl2);

                gridView2.ViewCaption = Cls.Language.GroupENG ?"LEAN DETAILS": "BẢNG CHI TIẾT THEO CHUYỀN";
                gridView2.Appearance.HeaderPanel.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                gridView2.OptionsView.ColumnHeaderAutoHeight = DevExpress.Utils.DefaultBoolean.True;
                // gridView2.Columns["No"].Caption = "No.";
                gridView2.Columns["Line"].Caption = Cls.Language.GroupENG ?"Lean": "Chuyền\n(Line)";

                gridView2.Columns["RY"].Caption = Cls.Language.GroupENG ?"RY": "Lệnh\n(RY)";


                gridView2.Columns["Article"].Caption = "Article";


                gridView2.Columns["Qty"].Caption = Cls.Language.GroupENG ?"Qty": "Sản Lượng\n(đôi)";
                gridView2.Columns["Qty"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                gridView2.Columns["Qty"].DisplayFormat.FormatString = "F2";
                gridView2.Columns["Qty"].AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                gridView2.Columns["Qty"].SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Sum;
                gridView2.Columns["Qty"].SummaryItem.DisplayFormat = "{0:F2}";

                gridView2.Columns["Qty_DinhMuc"].Caption = Cls.Language.GroupENG ?"Level\n(kg)": "Định Mức\n(kg)";
                gridView2.Columns["Qty_DinhMuc"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                gridView2.Columns["Qty_DinhMuc"].DisplayFormat.FormatString = "F3";
                gridView2.Columns["Qty_DinhMuc"].AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                gridView2.Columns["Qty_DinhMuc"].SummaryItem.SummaryType = DevExpress.Data.SummaryItemType.Sum;
                gridView2.Columns["Qty_DinhMuc"].SummaryItem.DisplayFormat = "{0:F3}";

                gridView2.OptionsView.ShowFooter = true;
                await Task.Run(() =>
                {
                    this.Invoke(new Action(() =>
                    {
                        gridView2.BestFitColumns();
                        foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView2.Columns)
                        {
                            col.BestFit();
                        }
                        SyncModernGridStyles();
                    }));
                });
                return;
            }
            catch (Exception ex)
            {
                throw new Exception("Err _Grid2: \n" + ex.Message + "");
            }
        }
        /// <summary>
        /// add column gridview
        /// private void AddColumnIfNotExists(string fieldName, string caption)
        //private void AddColumnIfNotExists(string fieldName, string caption)
        //{
        //    if (gridView3.Columns[fieldName] != null) return; // đã có → bỏ qua

        //    var col = gridView3.Columns.AddVisible(fieldName);
        //    col.FieldName = fieldName;
        //    col.Caption = caption;
        ////    col.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        ////    col.AppearanceHeader.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        ////    col.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        //}

        //// 
        //AddColumnIfNotExists("Weight", "Tổng Cân\n(kg)");
        //AddColumnIfNotExists("Qty", "Số lượng\n(Hủ)");
        //AddColumnIfNotExists("name", "Tên hóa chất");
        //AddColumnIfNotExists("UserID", "Người cân");
        /// </summary>
        /// <returns></returns>
        private const string DetailTargetUnitField = "DetailTargetUnit";

        private static bool DetailUsesGrams(object targetKg)
        {
            return targetKg != null && targetKg != DBNull.Value && Math.Abs(Convert.ToDecimal(targetKg)) <= 3m;
        }

        private static string FormatDetailWeight(object valueKg, object targetKg)
        {
            if (valueKg == null || valueKg == DBNull.Value) return string.Empty;
            decimal value = Convert.ToDecimal(valueKg);
            return DetailUsesGrams(targetKg)
                ? Math.Round(value * 1000m, 1, MidpointRounding.AwayFromZero).ToString("0.0", System.Globalization.CultureInfo.CurrentCulture)
                : Math.Round(value, 3, MidpointRounding.AwayFromZero).ToString("0.000", System.Globalization.CultureInfo.CurrentCulture);
        }

        private static string FormatDetailTargetWeight(object valueKg, object targetKg)
        {
            if (valueKg == null || valueKg == DBNull.Value) return string.Empty;
            if (!DetailUsesGrams(targetKg)) return FormatDetailWeight(valueKg, targetKg);
            decimal grams = Convert.ToDecimal(valueKg) * 1000m;
            return Math.Round(grams, 1, MidpointRounding.AwayFromZero)
                .ToString("0.0", System.Globalization.CultureInfo.CurrentCulture);
        }

        private void DetailWeightDisplayText(object sender, DevExpress.XtraGrid.Views.Base.CustomColumnDisplayTextEventArgs e)
        {
            if ((e.Column.FieldName != "Qty_DM" && e.Column.FieldName != "Weight") || e.ListSourceRowIndex < 0) return;
            object target = gridView3.GetListSourceRowCellValue(e.ListSourceRowIndex, "Qty_DM");
            e.DisplayText = e.Column.FieldName == "Qty_DM"
                ? FormatDetailTargetWeight(e.Value, target) : FormatDetailWeight(e.Value, target);
        }

        private void DetailWeightUnitData(object sender, DevExpress.XtraGrid.Views.Base.CustomColumnDataEventArgs e)
        {
            if (!e.IsGetData || e.Column.FieldName != DetailTargetUnitField) return;
            object target = gridView3.GetListSourceRowCellValue(e.ListSourceRowIndex, "Qty_DM");
            e.Value = target == null || target == DBNull.Value ? string.Empty : DetailUsesGrams(target) ? "g" : "kg";
        }

        private void ConfigureDetailGridColumns()
        {
            gridView3.BeginUpdate();
            try
            {
                var redundantUnit = gridView3.Columns["DetailActualUnit"];
                if (redundantUnit != null) gridView3.Columns.Remove(redundantUnit);
                {
                    const string field = DetailTargetUnitField;
                    var column = gridView3.Columns[field] ?? gridView3.Columns.AddField(field);
                    column.UnboundType = DevExpress.Data.UnboundColumnType.String;
                    column.Caption = Cls.Language.GroupENG ? "Unit" : "ĐVT";
                    column.OptionsColumn.AllowEdit = false;
                    column.OptionsColumn.ReadOnly = true;
                    column.OptionsColumn.AllowSort = DevExpress.Utils.DefaultBoolean.False;
                    column.OptionsFilter.AllowFilter = false;
                    // These columns are added after Dinh_Dang_Grid has styled the bound columns.
                    var weightColumn = gridView3.Columns["Qty_DM"];
                    if (weightColumn != null)
                    {
                        column.AppearanceHeader.Assign(weightColumn.AppearanceHeader);
                        column.AppearanceCell.Assign(weightColumn.AppearanceCell);
                    }
                    column.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    column.AppearanceHeader.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    column.AppearanceHeader.Options.UseTextOptions = true;
                    column.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    column.AppearanceCell.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    column.AppearanceCell.Options.UseTextOptions = true;
                    // A dedicated string editor prevents default text-editor alignment taking precedence.
                    var unitEditor = column.ColumnEdit as RepositoryItemTextEdit;
                    if (unitEditor == null)
                    {
                        unitEditor = new RepositoryItemTextEdit();
                        gridControl3.RepositoryItems.Add(unitEditor);
                        column.ColumnEdit = unitEditor;
                    }
                    unitEditor.ReadOnly = true;
                    unitEditor.AutoHeight = false;
                    unitEditor.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    unitEditor.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    unitEditor.Appearance.Options.UseTextOptions = true;
                    int unitWidth = Math.Max(60, TextRenderer.MeasureText(column.Caption, column.AppearanceHeader.Font).Width + 16);
                    column.MinWidth = column.MaxWidth = column.Width = unitWidth;
                    column.Visible = true;
                }
                foreach (string field in new[] { "Qty_DM", "Weight" })
                {
                    var column = gridView3.Columns[field];
                    if (column == null) continue;
                    column.Caption = field == "Qty_DM"
                        ? (Cls.Language.GroupENG ? "Level" : "Định Mức")
                        : (Cls.Language.GroupENG ? "Total" : "Tổng Cân");
                    column.Summary.Clear();
                }
                foreach (string field in new[] { "do_chech_G", "Humidity", "Temp" })
                {
                    var column = gridView3.Columns[field] ?? gridView3.Columns.AddField(field);
                    var template = gridView3.Columns["Qty_DM"];
                    if (template != null)
                    {
                        column.AppearanceHeader.Assign(template.AppearanceHeader);
                        column.AppearanceCell.Assign(template.AppearanceCell);
                    }
                    column.OptionsColumn.AllowEdit = false;
                    column.OptionsColumn.ReadOnly = true;
                    column.AppearanceHeader.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    column.AppearanceHeader.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    column.AppearanceHeader.Options.UseTextOptions = true;
                    column.AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                    column.AppearanceCell.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                    column.AppearanceCell.Options.UseTextOptions = true;
                    column.Caption = field == "do_chech_G"
                        ? (Cls.Language.GroupENG ? "Deviation\n(g)" : "Chênh Lệch\n(g)")
                        : field == "Humidity"
                            ? (Cls.Language.GroupENG ? "Humidity\n(%)" : "Độ ẩm\n(%)")
                            : (Cls.Language.GroupENG ? "Temp\n(C)" : "Nhiệt độ\n(C)");
                    if (field == "do_chech_G")
                    {
                        column.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                        column.DisplayFormat.FormatString = "0.#";
                        column.Summary.Clear();
                        column.Summary.Add(DevExpress.Data.SummaryItemType.Sum, field, "{0:0.#}");
                    }
                }
                if (gridView3.Columns["IsHardener"] != null)
                    gridView3.Columns["IsHardener"].Visible = false;
                // One shared unit precedes target and actual weights, which use the same display unit.
                // Legacy refresh code assigns indices 7..11; inserting only units lets Weight drift right.
                string[] detailOrder = { "No", "ChemicalID", "ChemicalIDs", "ChemicalName",
                    DetailTargetUnitField, "Qty_DM", "Per_DM", "Weight",
                    "do_chech_G", "Humidity", "Temp", "UserID", "UserDate" };
                int visibleIndex = 0;
                foreach (string field in detailOrder)
                {
                    var column = gridView3.Columns[field];
                    if (column == null) continue;
                    column.Visible = true;
                    column.VisibleIndex = visibleIndex++;
                }
                var actualWeight = gridView3.Columns["Weight"];
                if (actualWeight != null)
                {
                    actualWeight.OptionsColumn.AllowEdit = false;
                    actualWeight.OptionsColumn.ReadOnly = true;
                    actualWeight.MinWidth = Math.Max(100,
                        TextRenderer.MeasureText(actualWeight.Caption, actualWeight.AppearanceHeader.Font).Width + 20);
                }
            }
            finally { gridView3.EndUpdate(); }
            SyncModernGridStyles();
        }

        private async Task _Grid3()
        {
            try
            {
                Dinh_Dang_Grid(gridView3, gridControl3);

                gridView3.ViewCaption = Cls.Language.GroupENG ? "TABLE OF COMPOUNDS AND ELEMENTS" : "BẢNG CHI TIẾT HỢP CHẤT - ĐƠN CHẤT";
                gridView3.Appearance.HeaderPanel.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                gridView3.OptionsView.ColumnHeaderAutoHeight = DevExpress.Utils.DefaultBoolean.True;
                gridView3.Columns["No"].Caption = "No.";
                gridView3.Columns["ChemicalID"].Caption = Cls.Language.GroupENG ? "Compound":"Mã Hợp Chất";
                gridView3.Columns["ChemicalIDs"].Caption = Cls.Language.GroupENG ? "Substance" : "Mã Đơn Chất";
                gridView3.Columns["ChemicalName"].Caption = Cls.Language.GroupENG ?"Substance name": "Tên Đơn Chất";
                gridView3.Columns["Qty_DM"].Caption = Cls.Language.GroupENG ?"Level\n(kg)": "Định Mức\n(kg)";
                gridView3.Columns["Per_DM"].Caption = Cls.Language.GroupENG ?"Rate\n(%)": "Tỉ Lệ\n(%)";
                gridView3.Columns["Per_DM"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                gridView3.Columns["Per_DM"].DisplayFormat.FormatString = "0.##";
                gridView3.Columns["Percentage"].Caption = Cls.Language.GroupENG ? "Deviation\n(%)" : "Độ Lệch\n(%)";
                gridView3.Columns["Weight"].Caption = Cls.Language.GroupENG ? "Total\n(kg)":"Tổng Cân\n(kg)";
                gridView3.Columns["UserID"].Caption = Cls.Language.GroupENG ? "Staff":"Người Cân";
                gridView3.Columns["UserDate"].Caption = Cls.Language.GroupENG ? "Date":"Ngày Cân";
                gridView3.Columns["UserDate"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                gridView3.Columns["UserDate"].DisplayFormat.FormatString = "yyyy-MM-dd HH:mm:ss";

                gridView3.Columns["Qty_DM"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                gridView3.Columns["Qty_DM"].DisplayFormat.FormatString = "F3";
                gridView3.Columns["Qty_DM"].AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                gridView3.Columns["Qty_DM"].Summary.Clear();

                gridView3.Columns["Weight"].DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                gridView3.Columns["Weight"].DisplayFormat.FormatString = "F3";
                gridView3.Columns["Weight"].AppearanceCell.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                gridView3.Columns["Weight"].Summary.Clear();
                gridView3.Columns["ChemicalID"].OptionsColumn.AllowEdit = true;
                gridView3.Columns["ChemicalIDs"].OptionsColumn.AllowEdit = true;
                gridView3.OptionsView.ShowFooter = true;


                ConfigureDetailGridColumns();
                gridView3.BestFitColumns();
                SyncModernGridStyles();
                return;
            }
            catch (Exception ex)
            {
                throw new Exception("Err _Grid3: \n" + ex.Message + "");
            }
        }



        private async void gridView1_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            //AI modified: Dùng chung tác vụ tải chi tiết để luồng lưu có thể chờ hoàn tất.
            await LoadFocusedChemicalAsync();

            
        }

        private int _loadDetailSeq = 0;

        //AI modified: Tách tác vụ tải chi tiết khỏi sự kiện async void.
        private async Task<bool> LoadFocusedChemicalAsync()
        {
            int loadSeq = System.Threading.Interlocked.Increment(ref _loadDetailSeq);
            _detailDataReady = false;
            try
            {

                if (gridView1.RowCount > 0 && gridView1.FocusedRowHandle >= 0)
                {
                    object reportDateObj = gridView1.GetFocusedRowCellValue("ReportDate");
                    if (reportDateObj == null || reportDateObj == DBNull.Value)
                        return false;
                    string ReportDate = Convert.ToDateTime(reportDateObj).ToString("yyyy-MM-dd");
                    string ReportTime = gridView1.GetFocusedRowCellValue("ReportTime")?.ToString();
                    string Factory = gridView1.GetFocusedRowCellValue("Factory")?.ToString();
                    string ChemicalID = gridView1.GetFocusedRowCellValue("ChemicalID")?.ToString();
                    object qtyDmObj = gridView1.GetFocusedRowCellValue("Total_DinhMuc");
                    decimal Qty_DM = (qtyDmObj != null && qtyDmObj != DBNull.Value && decimal.TryParse(qtyDmObj.ToString(), out decimal parsedDm)) ? parsedDm : 0m;
                    _CurrentBatchNo = GetFocusedBatchNo();
                    string historyTime=FocusedMergeHistoryTime;

                    if (!_saving && !string.IsNullOrEmpty(_LastSavedCompoundId) &&
                        (!string.Equals(ChemicalID, _LastSavedCompoundId, StringComparison.OrdinalIgnoreCase) ||
                         _CurrentBatchNo != _LastSavedBatchNo))
                    {
                        ResetScaleRotationState();
                        _ToMauCan_Ban_Dau();
                    }

                    if (!_saving && !_isExtraWeighMode && string.IsNullOrWhiteSpace(_can_xong) && _pendingInsertedScanLocks.Count > 0)
                    {
                        try { await ReleasePendingScanLocksAsync(true); } catch { }
                    }

                    Cls.Info.WorkTime = ReportTime;
                    Cls.Info.ImportDate = ReportDate;

                    await Task.WhenAll(
                        _DS2(ReportDate, ReportTime, Factory, ChemicalID, loadSeq,historyTime),
                        _DS3(ReportDate, ReportTime, Factory, ChemicalID, Qty_DM, _CurrentBatchNo, loadSeq,historyTime));

                    //if (KT_Can_Du_Chua())
                    //{
                    //    lbl_can_xong.Visible = true;
                    //}
                    //else
                    //{
                    //    lbl_can_xong.Visible = false;
                    //}

                }
                if (loadSeq != _loadDetailSeq) return false;
                _detailDataReady = true;
                return true;
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed && loadSeq == _loadDetailSeq)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err:gridView1_FocusedRowChanged \n" + ex.Message + " ", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }));
                }
                return false;
            }
            finally
            {

            }



        }
        //private async Task _DS2(string ReportDate, string ReportTime, string Factory, string ChemicalID)
        //{
        //    try
        //    {
        //        gridControl2.DataSource = null;
        //        DataTable dt = await ClsExecuteSQL._ChiTiet(ReportDate, ReportTime, Factory, ChemicalID).ConfigureAwait(false);
        //        this.Invoke(new Action(() =>
        //        {
        //            gridControl2.DataSource = dt;

        //            if (dt.Rows.Count > 0)
        //            {
        //                gridView2.RowHeight = 40;
        //                gridView2.BestFitColumns();
        //                foreach (DevExpress.XtraGrid.Columns.GridColumn col in gridView2.Columns)
        //                {
        //                    col.BestFit();
        //                }
        //                gridView2.LayoutChanged();
        //                gridView2.RefreshData();
        //            }
        //        }));
        //        return;
        //    }
        //    catch (Exception ex)
        //    {
        //        if (this.IsHandleCreated && !this.IsDisposed)
        //        {
        //            this.BeginInvoke(new Action(() =>
        //            {
        //                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err:_DS2 \n" + ex.Message, "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //            }));
        //        }
        //        return;
        //    }
        //}

        private async Task _DS2(string ReportDate, string ReportTime, string Factory, string ChemicalID, int loadSeq = 0,string historyTime=null)
        {
            try
            {
                gridControl2.DataSource = null;

                var scanners = new List<Cls.InfoScanner>();


                DataTable dt = _isExtraWeighMode ? EmptyExtraLines() : _mergedTimes!=null&&historyTime!=null
                    ? await _mergedTimes.HistoryLinesAsync(ChemicalID) : _mergedTimes == null
                    ? await new Cls.ClsExecuteSQL()._ChiTiet(ReportDate, historyTime??ReportTime, Factory, ChemicalID)
                    : await _mergedTimes.LinesAsync(ReportDate, ReportTime, Factory, ChemicalID);

                if (dt == null || (loadSeq > 0 && loadSeq != System.Threading.Volatile.Read(ref _loadDetailSeq)))
                {
                    return;
                }

                // Replace | thành xuống dòng 
                foreach (DataRow row in dt.Rows)
                {
                    string ryText = row["RY"] != DBNull.Value ? row["RY"].ToString() : string.Empty;
                    string lineText = row["Line"] != DBNull.Value ? row["Line"].ToString() : string.Empty;
                    string[] arrRy = ryText.Split('|');
                    if (arrRy.Length > 1)
                    {
                        for (int i = 0; i < arrRy.Length; i++)
                        {
                            scanners.Add(new Cls.InfoScanner
                            {
                                ImportDate = ReportDate,
                                WorkTime = row.Table.Columns.Contains("SourceReportTime") ? Convert.ToString(row["SourceReportTime"]) : ReportTime,
                                Lean = lineText,
                                RY = arrRy[i]
                            });
                        }
                    }
                    else
                    {
                        scanners.Add(new Cls.InfoScanner
                        {
                            ImportDate = ReportDate,
                            WorkTime = row.Table.Columns.Contains("SourceReportTime") ? Convert.ToString(row["SourceReportTime"]) : ReportTime,
                            Lean = lineText,
                            RY = ryText
                        });
                    }

                    if (row["Article"] != DBNull.Value && row["Article"].ToString().Contains("|"))
                        row["Article"] = row["Article"].ToString().Replace("|", "\r\n");

                    if (row["RY"] != DBNull.Value && row["RY"].ToString().Contains("|"))
                        row["RY"] = row["RY"].ToString().Replace("|", "\r\n");
                }

                this.Invoke(new Action(() =>
                {
                    if (IsDisposed || (loadSeq > 0 && loadSeq != _loadDetailSeq)) return;
                    Cls.Info.LockScanner = scanners;
                    var memoArticle = new RepositoryItemMemoEdit
                    {
                        WordWrap = true,
                        AutoHeight = true,
                        ReadOnly = true
                        //Appearance.TextOptions.HAlignment = HorzAlignment.Center
                    };

                    // Repository cho RY
                    var memoRY = new RepositoryItemMemoEdit
                    {
                        WordWrap = true,
                        AutoHeight = true,
                        ReadOnly = true
                        // Appearance.TextOptions.HAlignment = HorzAlignment.Center
                    };

                    gridControl2.RepositoryItems.Add(memoArticle);
                    gridControl2.RepositoryItems.Add(memoRY);

                    // Gán chỉ cho 2 cột cần multiline
                    var colArticle = gridView2.Columns["Article"];
                    if (colArticle != null)
                    {
                        colArticle.ColumnEdit = memoArticle;
                        colArticle.Width = 120;          // đủ cho mã Article ngắn
                        colArticle.MinWidth = 100;
                        colArticle.AppearanceCell.TextOptions.VAlignment = VertAlignment.Top;
                        colArticle.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
                    }

                    var colRY = gridView2.Columns["RY"];
                    if (colRY != null)
                    {
                        colRY.ColumnEdit = memoRY;
                        colRY.Width = 200;               // cho lệnh RY dài hơn
                        colRY.MinWidth = 160;
                        colRY.AppearanceCell.TextOptions.VAlignment = VertAlignment.Top;
                        colRY.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
                    }

                    // Các thiết lập chung (không ảnh hưởng cột khác)
                    gridView2.OptionsView.RowAutoHeight = true;
                    gridView2.OptionsView.ColumnAutoWidth = false; // giữ width cố định


                    foreach (System.Data.DataRow row in dt.Rows)
                    {
                        if (decimal.TryParse(row["Qty_DinhMuc"].ToString(), out decimal qty))
                        {
                            row["Qty_DinhMuc"] = Math.Round(qty, 3);
                        }
                    }
                    // Bind data
                    gridControl2.DataSource = dt;

                    if (dt.Rows.Count > 0)
                    {
                        gridView2.BestFitColumns();     // (tuỳ chọn) tự fit các cột khác cho đẹp
                        gridView2.LayoutChanged();
                        gridView2.RefreshData();
                    }
                }));

            }
            catch (Exception ex)
            {
                throw new Exception("Err: _DS2: " + ex.Message, ex);
            }
        }

        private async Task _DS3(string ReportDate, string ReportTime, string Factory, string ChemicalID, decimal Qty_DM, int batchNo = 1, int loadSeq = 0,string historyTime=null)
        {

           
            try
            {
                gridControl3.DataSource = null;
                string selectedXuong = cbb_Xuong.Text;
                var tempHumTask = new Cls.ClsExecuteSQL().Ds_Temp_Humidity(selectedXuong);
                var detailTask = _mergedTimes!=null&&historyTime!=null ? _mergedTimes.HistoryDetailsAsync(ChemicalID,batchNo) : _mergedTimes == null
                    ? new Cls.ClsExecuteSQL { ExtraMode = _isExtraWeighMode }._Hop_Chat_Don_Chat(ReportDate, historyTime??ReportTime, Factory, ChemicalID, Qty_DM, batchNo)
                    : _mergedTimes.DetailsAsync(ChemicalID, Qty_DM, batchNo);
                await Task.WhenAll(detailTask, tempHumTask);
                DataTable dt = await detailTask;
                if (loadSeq > 0 && loadSeq != System.Threading.Volatile.Read(ref _loadDetailSeq))
                {
                    return;
                }

                if (!dt.Columns.Contains("do_chech_G"))
                {
                    dt.Columns.Add("do_chech_G", typeof(decimal));
                }

                for(int i=0;i<dt.Rows.Count;i++)dt.ExtendedProperties["PlannedRecipeQty_"+i]=dt.Rows[i]["Qty_DM"];

                // Tinh lai dinh muc cho chat dong cung / Bot B dua tren tong can cua cac chat chinh da can
                if (dt.Rows.Count > 1 && dt.Columns.Contains("Per_DM") && dt.Columns.Contains("Weight"))
                {
                    decimal weighedMainSumKg = 0m;
                    decimal weighedMainPercentSum = 0m;
                    bool allMainWeighed = true;

                    for (int i = 0; i < dt.Rows.Count; i++)
                    {
                        DataRow r = dt.Rows[i];
                        if (IsRowSecondaryChemical(r))
                            continue;

                        decimal w = 0m;
                        if (r["Weight"] != DBNull.Value)
                            decimal.TryParse(r["Weight"].ToString(), out w);

                        decimal p = 0m;
                        if (r["Per_DM"] != DBNull.Value)
                            decimal.TryParse(r["Per_DM"].ToString(), out p);

                        if (w > 0m && p > 0m)
                        {
                            weighedMainSumKg += w;
                            weighedMainPercentSum += p;
                        }
                        else
                        {
                            allMainWeighed = false;
                        }
                    }

                    if (allMainWeighed && weighedMainSumKg > 0m && weighedMainPercentSum > 0m)
                    {
                        for (int i = 0; i < dt.Rows.Count; i++)
                        {
                            DataRow r = dt.Rows[i];
                            if (!IsRowSecondaryChemical(r))
                                continue;

                            decimal secPerDm = 0m;
                            if (r["Per_DM"] != DBNull.Value)
                                decimal.TryParse(r["Per_DM"].ToString(), out secPerDm);

                            if (secPerDm > 0m)
                            {
                                decimal dynNetQty = weighedMainSumKg * secPerDm / weighedMainPercentSum;
                                dt.ExtendedProperties[$"Qty_Net_{i}"] = dynNetQty;
                                r["Qty_DM"] = dynNetQty;
                            }
                        }
                    }
                }

                // Keep target precision until unit conversion; deviation (g) = (actual - net target) * 1000.
                for (int i = 0; i < dt.Rows.Count; i++)
                {
                    System.Data.DataRow item = dt.Rows[i];
                    decimal netQtyDm = 0m;
                    string netKey = $"Qty_Net_{i}";
                    if (dt.ExtendedProperties.ContainsKey(netKey))
                    {
                        netQtyDm = Convert.ToDecimal(dt.ExtendedProperties[netKey]);
                    }
                    else if (decimal.TryParse(item["Qty_DM"]?.ToString(), out decimal rawQtyDm))
                    {
                        netQtyDm = rawQtyDm;
                    }

                    // Keep target kg precision. FormatDetailWeight converts <=3 kg to grams
                    // before rounding the displayed number, so 0.0004 kg remains 0.4 g.

                    decimal weight = 0m;
                    if (dt.Columns.Contains("Weight") && item["Weight"] != DBNull.Value)
                    {
                        decimal.TryParse(item["Weight"].ToString(), out weight);
                        weight = RoundWeighKg(weight, DetailUsesGrams(netQtyDm));
                    }

                    item["do_chech_G"] = weight > 0m ? Math.Round((weight - netQtyDm) * 1000m, 1) : 0m;
                }
                DataTable dataTable = await tempHumTask;
                if (loadSeq > 0 && loadSeq != System.Threading.Volatile.Read(ref _loadDetailSeq))
                {
                    return;
                }
                string Temp = string.Empty;
                string Humidity = string.Empty;
                if (dataTable != null && dataTable.Rows.Count > 0)
                {
                    Temp = dataTable.Rows[0]["Temp"] == DBNull.Value ? "0" : dataTable.Rows[0]["Temp"].ToString();
                    Humidity = dataTable.Rows[0]["Humidity"] == DBNull.Value ? "0" : dataTable.Rows[0]["Humidity"].ToString();
                }





                foreach (System.Data.DataRow r in dt.Rows)
                {

                    r["Humidity"] = Humidity;
                    r["Temp"] = Temp;
                }
               
                this.Invoke(new Action( () =>
                {
                    if (IsDisposed || (loadSeq > 0 && loadSeq != _loadDetailSeq)) return;
                    gridControl3.DataSource = dt;


                   

                   



                    ConfigureDetailGridColumns();

                    if (dt.Rows.Count > 0)
                    {
                        gridView3.BestFitColumns();
                        gridView3.LayoutChanged();
                        gridView3.RefreshData();
                    }
                    // lấy vị trí mog muốn
                    if (!string.IsNullOrWhiteSpace(_ChemicalIDs))
                    {
                        int rowHandle = gridView3.LocateByValue("ChemicalIDs", _ChemicalIDs);
                        if (rowHandle >= 0)
                        {
                            gridView3.FocusedRowHandle = rowHandle;
                            gridView3.SelectRow(rowHandle);
                        }
                        _ChemicalIDs = null;
                    }


                }));
                return;
            }
            catch (Exception ex)
            {
                throw new Exception("Err: _DS3: " + ex.Message, ex);
            }
        }

        private async void cbb_Xuong_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(cbb_Xuong.Text))
                {

                    cbb_thoigian.Enabled = true;
                    cbb_thoigian2.Enabled = !_isExtraWeighMode;

                    Cls.Info.Building = cbb_Xuong.Text;
                }
                await Add_cbb_Time();
                //await Data_Temp(cbb_Xuong.Text);
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err: {ex.Message}", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            //txt_qrcode.Focus();
            //Application.DoEvents();
        }


        private async void dt_tungay_EditValueChanged(object sender, EventArgs e)
        {
            await Add_cbb_Time();
            //txt_qrcode.Focus();
            //Application.DoEvents();
        }
        private void gridView1_RowCellStyle(object sender, RowCellStyleEventArgs e)
        {
            GridView View = sender as GridView;
            if (View == null || e.RowHandle < 0 || View.DataSource == null)
                return;

            DataRow currRow = View.GetDataRow(e.RowHandle);
            if (currRow != null)
            {
                try
                {
                    if (View.Name == "gridView1")
                    {
                        int daCanDu = 0;
                        if (currRow.Table.Columns.Contains("Da_Can_Du") && currRow["Da_Can_Du"] != DBNull.Value)
                        {
                            int.TryParse(currRow["Da_Can_Du"].ToString(), out daCanDu);
                        }

                        if (daCanDu == 1)
                        {
                            e.Appearance.ForeColor = Color.Blue;
                            e.Appearance.Options.UseForeColor = true;
                        }
                        else if (daCanDu == 2)
                        {
                            e.Appearance.ForeColor = Color.Orange;
                            e.Appearance.Options.UseForeColor = true;
                        }
                        else
                        {
                            e.Appearance.ForeColor = Color.Black;
                            e.Appearance.Options.UseForeColor = true;
                        }
                    }
                    else
                    {
                        if (currRow.Table.Columns.Contains("Weight") &&
                            decimal.TryParse(currRow["Weight"]?.ToString(), out decimal totalweight) &&
                            totalweight > 0)
                        {
                            e.Appearance.ForeColor = Color.Blue;
                            e.Appearance.Options.UseForeColor = true;
                        }
                        else
                        {
                            e.Appearance.ForeColor = Color.Black;
                            e.Appearance.Options.UseForeColor = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView1_RowCellStyle \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }));
                    }
                    return;
                }
            }


            //try
            //{
            //    if (View?.GridControl?.DataSource is DataTable dataTable)
            //    {
            //        var name = View.GridControl.Name;

            //        var TotalDM = name =="gridControl1"? dataTable.Rows[e.RowHandle]["Total_DinhMuc"].ToString(): dataTable.Rows[e.RowHandle]["QT_DM"].ToString();
            //        var TotalWeight = name == "gridControl1" ? dataTable.Rows[e.RowHandle]["Total_Weight"].ToString(): dataTable.Rows[e.RowHandle]["Weight"].ToString();

            //        decimal.TryParse(TotalDM?.ToString(), out decimal totaldm);
            //        decimal.TryParse(TotalWeight?.ToString(), out decimal totalweight);

            //        if (totaldm == totalweight || Math.Abs(totaldm - totalweight) == 0.0001m)
            //        {
            //            e.Appearance.ForeColor = Color.Blue;
            //            e.Appearance.Options.UseForeColor = true;
            //        }
            //    }
            //}
            //catch (Exception ex)
            //{
            //     if (this.IsHandleCreated && !this.IsDisposed)
            //    {
            //        this.BeginInvoke(new Action(() =>
            //        {
            //            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView1_RowCellStyle \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
            //        }));
            //    }
            //    return;
            //}

            //var data = gridControl3.DataSource as DataTable;
            //if (data == null || data.Rows.Count == 0 || !data.Columns.Contains("Da_Can_Du"))
            //    return 0;

            ////AI modified: Kiểm tra toàn bộ dữ liệu, kể cả những dòng bị ẩn bởi bộ lọc của grid.

            //foreach (DataRow row in data.Rows)
            //{

            //    if (decimal.TryParse(Convert.ToString(row["Weight"]), out var status))
            //    {
            //        if (status == 0m)
            //            return 0;
            //    }
            //}
            
            //try
            //{
            //    object Da_Can_Du = View.GetRowCellValue(e.RowHandle, "Da_Can_Du");
            //    if (decimal.TryParse(Da_Can_Du?.ToString(), out decimal value) && value > 0)
            //    {
            //        e.Appearance.ForeColor = Color.Blue;
            //        e.Appearance.Options.UseForeColor = true;
            //    }
            //    return;
            //}
            //catch (Exception ex)
            //{
            //    if (this.IsHandleCreated && !this.IsDisposed)
            //    {
            //        this.BeginInvoke(new Action(() =>
            //        {
            //            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView1_RowCellStyle \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
            //        }));
            //    }
            //    return;
            //}
        }

        //private void gridView3_RowCellStyle(object sender, RowCellStyleEventArgs e)
        //{
        //    GridView View = sender as GridView;
        //    if (View == null || e.RowHandle < 0 || View.DataSource == null)
        //        return;

        //    try
        //    {
        //        if (View?.GridControl?.DataSource is DataTable dataTable)
        //        {
        //            var TotalDM = dataTable.Rows[e.RowHandle]["Total_DinhMuc"].ToString();
        //            var TotalWeight = dataTable.Rows[e.RowHandle]["Total_Weight"].ToString();

        //            decimal.TryParse(TotalDM?.ToString(), out decimal totaldm);
        //            decimal.TryParse(TotalWeight?.ToString(), out decimal totalweight);

        //            if (totaldm == totalweight || Math.Abs(totaldm - totalweight) == 0.0001m)
        //            {
        //                e.Appearance.ForeColor = Color.Blue;
        //                e.Appearance.Options.UseForeColor = true;
        //            }
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        if (this.IsHandleCreated && !this.IsDisposed)
        //        {
        //            this.BeginInvoke(new Action(() =>
        //            {
        //                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView1_RowCellStyle \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //            }));
        //        }
        //        return;
        //    }




        //    GridView View = sender as GridView;
        //    if (View == null || e.RowHandle < 0 || View.DataSource == null)
        //        return;
        //    try
        //    {
        //        object Da_Can_Du = gridView3.GetRowCellValue(e.RowHandle, "Da_Can_Du");
        //        if (decimal.TryParse(Da_Can_Du?.ToString(), out decimal value) && value > 0)
        //        {
        //            e.Appearance.ForeColor = Color.Blue;
        //            e.Appearance.Options.UseForeColor = true;
        //        }
        //        return;
        //    }
        //    catch (Exception ex)
        //    {
        //        if (this.IsHandleCreated && !this.IsDisposed)
        //        {
        //            this.BeginInvoke(new Action(() =>
        //            {
        //                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView3_RowCellStyle \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //            }));
        //        }
        //        return;
        //    }
        //}

        private void gridView3_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            try
            {
                //_Max_Mins = false;
                //_Max_Min(Convert.ToDecimal(gridView3.GetFocusedRowCellValue("Qty_DM")));
                //object objQty = gridView3.GetFocusedRowCellValue("Qty_DM");
                //decimal.TryParse(Convert.ToString(objQty), out _Qty_DM);
                //if (gridView3.RowCount == 1)
                //{
                //    _Can_Don_Chat = true;
                //}
                //else
                //{
                //    _Can_Don_Chat = false;
                //}
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        _Qty_DM = 0;
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView3_FocusedRowChanged \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }

        }

        private void ShowWeighLimitDisplay(decimal targetKg, decimal minKg, decimal maxKg, decimal unitBasisKg)
        {
            bool grams = DetailUsesGrams(unitBasisKg);
            decimal factor = grams ? 1000m : 1m;
            decimal target = targetKg * factor, min = minKg * factor, max = maxKg * factor;
            int decimals = grams ? 1 : 3;
            string format = "0." + new string('0', decimals);
            string unit = grams ? "g" : "kg";
            string targetText = Math.Round(target, decimals, MidpointRounding.AwayFromZero).ToString(format);
            string minText = Math.Round(min, decimals, MidpointRounding.AwayFromZero).ToString(format) + $" ({unit})";
            string maxText = Math.Round(max, decimals, MidpointRounding.AwayFromZero).ToString(format) + $" ({unit})";
            this.Invoke(new Action(() =>
            {
                string heading = Cls.Language.GroupENG ? "Level" : "Định Mức";
                string tare = _CurrentTareWeightKg > 0m ? " Trừ Bì" : string.Empty;
                lbl_hien_thi_dinh_muc.Text = lbl_hien_thi_dinh_muc2.Text = $"{heading}\n({unit}){tare}";
                _lbl_Dinhmuc(targetText);
                _lbl_Min(minText); _lbl_Min2(minText);
                _lbl_Max(maxText); _lbl_Max2(maxText);
                SyncModernScaleGauges();
            }));
        }

        private void _Max_Min(decimal? Qty_DM)
        {
            try
            {
                if (!_DaCoHoaChat)
                {
                    return;
                }
//AI Edit: Nếu Qty_DM > 30 thì tính số lần cân = Math.Ceiling(Qty_DM / 30).
//AI Edit: Tính QtyMoiLan = Qty_DM / SoLanCan.
//AI Edit: Min/Max phải tính trên QtyMoiLan, không tính trực tiếp trên Qty_DM.
//AI Edit: Cần xử lý lần cuối để tổng các lần cân chính xác bằng Qty_DM.
                /*new code*/
                this.Invoke(new Action(() => { cbb_ti_le.Enabled = true; }));
                decimal qtyNew = Qty_DM ?? 0m;
                decimal perNew = GetSelectedPercentage();
                decimal targetNew;
                decimal savedTotalNew;
                decimal minNew;
                decimal maxNew;
                GetCurrentWeighLimits(qtyNew, perNew, out targetNew, out minNew, out maxNew, out savedTotalNew);
               
                decimal toleranceGramNew = Math.Round(Math.Max(targetNew - minNew, maxNew - targetNew) * 1000m, 1);
                _Thong_Bao_Can(true, "Chênh lệnh ± " + toleranceGramNew + " (g)");



                ShowWeighLimitDisplay(targetNew, minNew, maxNew, GetPartialUnitBasisKg(qtyNew, targetNew));
                /*end new code*/

                /* //---code cũ cần được thay thế---
                if (!_Max_Mins)
                {

                    this.Invoke(new Action(() => { cbb_ti_le.Enabled = true; }));
                    decimal qty = Qty_DM ?? 0m;
                    decimal per = decimal.TryParse(cbb_ti_le.Text, out decimal result) ? result : 0m;// decimal per = Convert.ToDecimal(cbb_ti_le.Text ?? "0");

                    //Xac dinh Qty_DM co lon hon 30kg khong? neu lon hon thi chi ra so lan can

                    if (qty > 30)
                    {



                    }
                    else
                    {

                        decimal min = qty * (1 - (per / 100));
                        decimal max = qty * (1 + (per / 100));

                        decimal do_chech_g = (qty * per / 100) * 1000.0m;
                        decimal min_g = min * 1000.0m;
                        decimal max_g = max * 1000.0m;
                        min = Math.Round(min, 3);
                        max = Math.Round(max, 3);
                        min_g = Math.Round(min_g, 1);
                        max_g = Math.Round(max_g, 1);
                        do_chech_g = Math.Round(do_chech_g, 1);
                        _Thong_Bao_Can(true, "Chênh lệnh ± " + do_chech_g.ToString() + " (g)");

                        //this.Invoke(new Action(() =>
                        //{
                        //    _lbl_Max($"{max.ToString()} (kg)\n{max_g.ToString()} (g)");
                        //    _lbl_Max2($"{max.ToString()} (kg)\n{max_g.ToString()} (g)");
                        //    _lbl_Min($"{min.ToString()} (kg)\n{min_g.ToString()} (g)");
                        //    _lbl_Min2($"{min.ToString()} (kg)\n{min_g.ToString()} (g)");
                        //}));
                        _lbl_Max($"{max} (kg)\n{max_g} (g)");
                        _lbl_Max2($"{max} (kg)\n{max_g} (g)");
                        _lbl_Min($"{min} (kg)\n{min_g} (g)");
                        _lbl_Min2($"{min} (kg)\n{min_g} (g)");

                    }
                }
                else
                {
                    this.Invoke(new Action(() => { cbb_ti_le.Enabled = true; }));
                    decimal qty = Qty_DM ?? 0m;// ;
                    decimal per = decimal.TryParse(cbb_ti_le.Text, out decimal result) ? result : 0m;  //decimal per = Convert.ToDecimal(cbb_ti_le.Text ?? "0");



                    decimal min = qty * (1 - (per / 100));
                    decimal max = qty * (1 + (per / 100));

                    decimal min_g = min * 1000.0m;
                    decimal max_g = max * 1000.0m;
                    min = Math.Round(min, 3);
                    max = Math.Round(max, 3);
                    min_g = Math.Round(min_g, 1);
                    max_g = Math.Round(max_g, 1);
                    //this.Invoke(new Action(() =>
                    //{

                    //    _lbl_Max($"{max.ToString()} (kg)\n{max_g.ToString()} (g)");
                    //    _lbl_Max2($"{max.ToString()} (kg)\n{max_g.ToString()} (g)");
                    //    _lbl_Min($"{min.ToString()} (kg)\n{min_g.ToString()} (g)");
                    //    _lbl_Min2($"{min.ToString()} (kg)\n{min_g.ToString()} (g)");
                    //}));
                    _lbl_Max($"{max.ToString()} (kg)\n{max_g.ToString()} (g)");
                    _lbl_Max2($"{max.ToString()} (kg)\n{max_g.ToString()} (g)");
                    _lbl_Min($"{min.ToString()} (kg)\n{min_g.ToString()} (g)");
                    _lbl_Min2($"{min.ToString()} (kg)\n{min_g.ToString()} (g)");
                }
                //---Kết thúc--- */

                int len_maxmin = lbl_max.Text.Length;
                if (len_maxmin < 24)
                {
                    int size_max_min = 18;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_max, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_min, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_max2, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_min2, size_max_min);

                    int size_max_minhienthi = 19;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_min, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_min2, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_max, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_max2, size_max_minhienthi);

                    int size_max_miHe = 30;
                    lbl_hien_thi_min.Height = size_max_miHe;
                    lbl_hien_thi_min2.Height = size_max_miHe;
                    lbl_hien_thi_max.Height = size_max_miHe;
                    lbl_hien_thi_max2.Height = size_max_miHe;
                }
                else if (len_maxmin >= 24)
                {
                    int size_max_min = 17;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_max, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_min, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_max2, size_max_min);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_min2, size_max_min);

                    int size_max_minhienthi = 16;
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_min, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_min2, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_max, size_max_minhienthi);
                    Cls.CLs_Size._Set_Size_Thong_Tin(lbl_hien_thi_max2, size_max_minhienthi);

                    int size_max_miHe = 25;
                    lbl_hien_thi_min.Height = size_max_miHe;
                    lbl_hien_thi_min2.Height = size_max_miHe;
                    lbl_hien_thi_max.Height = size_max_miHe;
                    lbl_hien_thi_max2.Height = size_max_miHe;
                }


                return;
            }
            catch (Exception ex)
            {
                throw new Exception("Err: _Max_Min \n" + ex.Message + "");
            }
            finally
            {
               
            }

        }
        private void cbb_ti_le_SelectedIndexChanged(object sender, EventArgs e)
        {
            try
            {
                if (!_DaCoHoaChat)
                {
                    return;
                }
                _Max_Mins = false;
                _Max_Min(_Qty_DM);
                SyncModernToleranceDisplay();
                SyncModernActiveJobStrip();
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: cbb_ti_le_SelectedIndexChanged \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }

        }
        private string GetChemicalName(string qrText)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(qrText))
                    return null;

                //var match = Regex.Match(qrText, @"Chemical Name:\s*(.+)");
                //return match.Success ? match.Groups[1].Value.Trim() : null;
                string pattern = @"Chemical\s*Name\s*[:\u003A]\s*(.+?)(?:\r?\n|$)";
                var match = Regex.Match(qrText, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(2));
                if (match.Success)
                    return match.Groups[1].Value.Trim();
                return null;
            }
            catch (Exception ex)
            {
                throw new Exception("Err GetChemicalName: \n" + ex.Message + "");
            }

        }

        private string _Tim_Ma_Thung(string qrText)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(qrText))
                    return null;

                string pattern = @"\bPK[A-Z]\d{11}\b";

                var match = Regex.Match(qrText, pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));

                return match.Success ? match.Value.Trim() : null;
            }
            catch (Exception ex)
            {
                throw new Exception("Err _Tim_Ma_Thung: \n" + ex.Message);
            }
        }

        public void _Thong_Bao_Can(bool isSuccess, string tb, string remark=null, [System.Runtime.CompilerServices.CallerMemberName]string source="", [System.Runtime.CompilerServices.CallerLineNumber]int line=0, [System.Runtime.CompilerServices.CallerFilePath]string file="")
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => _Thong_Bao_Can(isSuccess, tb, remark, source, line, file)));
                return;
            }
            tb=WeighDiagnostics.Tag(tb,remark,_saveAttempt?.Id,string.IsNullOrEmpty(file)?source:Path.GetFileNameWithoutExtension(file),line);
            lbl_thongbao.ForeColor = isSuccess ? Color.Lime : Color.Red;

            if (!string.IsNullOrWhiteSpace(tb))
                _lbl_thongbao($"{tb} ({DateTime.Now:dd-MM-yyyy HH:mm})");
            else
                _lbl_thongbao(tb);

            //this.BeginInvoke(new Action(() =>
            //{
            //    Center_lbl_thongbao();
            //}));
            Center_lbl_thongbao();
            SyncModernStatusBanner(isSuccess, lbl_thongbao.Text);
        }
        private void _lbl_thongbao(string result)
        {
            if (lbl_thongbao.InvokeRequired)
            {
                lbl_thongbao.Invoke(new Action<string>(_lbl_thongbao), result);
            }
            else
            {
                lbl_thongbao.Text = result;
            }
        }

        private void _TimThanhCong(string ChemicalName)
        {
            btn_timkiem.Enabled = false;
            gridControl1.Enabled = false;
            gridControl2.Enabled = false;
            gridControl3.Enabled = false;
            _Da_Can_Roi = false;
            _canh_lbl_chocan();
            lbl_cho_can.Visible = true;
            cbb_ti_le.Enabled = true;
            btn_time.Enabled = false;
            _lbl_Canluu("    ");
            cbb_thoigian.Enabled = false;
            cbb_thoigian2.Enabled = false;
            dt_tungay.Enabled = false;
            cbb_Xuong.Enabled = false;
            _ChoCan = true;
            cls_Audio._Audio_Success?.Play();
            _Thong_Bao_Can(true, ScanRemark("Hóa chất " + ChemicalName + "!", "WC-SCAN-READY"));
            _scanner.OnScanCompleted -= this.Weigh_Chemical_ProcessQRCode;
            _scanner.OnScanCompleted += this.Weigh_Chemical_ProcessQRCode;
        }

        private async Task<bool> _TimTenHoaChatTheoTen(string _TenHoaChat)
        {

            try
           
                {
                RequirePendingMergedRow();
                var tenhoachat = _TenHoaChat.Replace("-", "");
                string ReportDate = Convert.ToDateTime(gridView1.GetFocusedRowCellValue("ReportDate")).ToString("yyyy-MM-dd");
                string ReportTime = gridView1.GetFocusedRowCellValue("ReportTime")?.ToString();
                string Factory = gridView1.GetFocusedRowCellValue("Factory")?.ToString();
                string ChemicalID = gridView1.GetFocusedRowCellValue("ChemicalID")?.ToString();
                string Stage = gridView1.GetFocusedRowCellValue("Stage")?.ToString();
                decimal Qty_DM = Convert.ToDecimal(gridView1.GetFocusedRowCellValue("Total_DinhMuc"));
                int batchNo = GetFocusedBatchNo();
                _CurrentBatchNo = batchNo;



                SetScanPhase("READ_RECIPE_NAME");
                DataTable dt_HoaChat = await Task.Run(() => ClsExecuteSQL._Tim_Hoa_Chat_TheoTen(ReportDate, _mergedTimes == null ? ReportTime : _mergedTimes.SourceTime(ChemicalID), Factory, ChemicalID, tenhoachat, Qty_DM, batchNo));

                if (_mergedTimes != null) _mergedTimes.ApplyWeights(dt_HoaChat, ChemicalID, batchNo);
                if (dt_HoaChat.Rows.Count > 0)
                {
                    SetScanPhase("CHECK_RECIPE");
                    RequireCurrentRecipeRow(dt_HoaChat.Rows[0]);
                    if (_mergedTimes != null)
                    {
                        SetScanPhase("CHECK_MERGE_PLAN");
                        await _mergedTimes.ValidatePlanAsync(ChemicalID);
                    }
                    _ClearTTChoCan();
                    SetScanPhase("READ_TARE");
                    var trubi = await ClsExecuteSQL.Weigh_Chemical_Tru_Bi(dt_HoaChat);
                    _CurrentTareWeightKg = dt_HoaChat.ExtendedProperties.ContainsKey("Tare_Weight")
                        ? Convert.ToDecimal(dt_HoaChat.ExtendedProperties["Tare_Weight"])
                        : 0m;

                    this.Invoke(new Action(() =>
                    {
                        Cls.Info.ChemicalName = lbl_ten_hc.Text = dt_HoaChat.Rows[0]["ChemicalName"].ToString();
                        Cls.Info.ChemicalID = lbl_ma_hc.Text = dt_HoaChat.Rows[0]["ChemicalIDs"].ToString();
                        //_lbl_Dinhmuc( dt_HoaChat.Rows[0]["Qty_DM"].ToString());
                       // _lbl_Dinhmuc2( lbl_DinhMuc.Text);
                        Ma_Hop_Chat = dt_HoaChat.Rows[0]["ChemicalID"].ToString();
                        var showdm = Cls.Language.GroupENG ? "Level\n(kg)" : "Định Mức\n(kg)";
                        lbl_hien_thi_dinh_muc2.Text = lbl_hien_thi_dinh_muc.Text = trubi.Item1 > 0 ? lbl_hien_thi_dinh_muc.Text + " " + "Trừ Bì" : showdm;
                    }));
                    SetScanPhase("READ_HARDENER");
                    _IsCurrentChemicalHardener = await ClsExecuteSQL.isChatDongCung();
                    bool isBotB = IsBotBChemical(Cls.Info.ChemicalName);
                    SetScanPhase("READ_TOLERANCE");
                    await Add_cbb_Ti_Le();
                    if (gridView3.RowCount > 0)
                    {
                        int rowHandle = gridView3.LocateByValue("ChemicalIDs", lbl_ma_hc.Text);
                        if (rowHandle >= 0)
                        {
                            gridView3.FocusedRowHandle = rowHandle;
                            gridView3.SelectRow(rowHandle);
                        }
                    }
                    object objQty = dt_HoaChat.Rows[0]["Qty_DM"].ToString();
                    decimal.TryParse(Convert.ToString(objQty), out _Qty_DM);
                    if ((_IsCurrentChemicalHardener || isBotB) &&
                        TryGetDynamicSecondaryWeighInfo(lbl_ma_hc.Text, GetSecondaryRatioTolerancePercent(_IsCurrentChemicalHardener, isBotB), out decimal dynTargetKg, out _, out _, out _))
                    {
                        _Qty_DM = dynTargetKg;
                    }
                    _SplitBatchKey = BuildSplitBatchKey(ReportDate, ReportTime, Factory, ChemicalID, lbl_ma_hc.Text, batchNo);
                    SetScanPhase("USER_INPUT");
                    ConfigureSplitWeighStandard(_Qty_DM, DetailUsesGrams(_Qty_DM) ? "g" : "kg");
                    SetScanPhase("ARM_WEIGHING");
                    // decimal qtys = Convert.ToDecimal(objQty);
                    if (Convert.ToDecimal(dt_HoaChat.Rows[0]["Weight"]) > 0)
                    {
                        _Da_Can_Roi = true;
                        _ClearTTChoCan();
                        _Thong_Bao_Can(true, $"Hóa chất {tenhoachat} đã cân rồi!");
                        return false;
                    }
                    if (!ValidateWeighingOrder(lbl_ma_hc.Text, _IsCurrentChemicalHardener || isBotB, out string orderErr))
                    {
                        _ChoCan = false;
                        _DaCoHoaChat = false;
                        _ClearTTChoCan();
                        _Thong_Bao_Can(false, orderErr);
                        return false;
                    }
                    PrepareScaleRotationForNewScan();
                    _DaCoHoaChat = true;
                    _Max_Mins = true;
                    await Task.Delay(100);
                    _Max_Min(_Qty_DM);
                    _TimThanhCong(dt_HoaChat.Rows[0]["ChemicalName"].ToString());
                    return true;
                }
                else
                {
                    _ChoCan = false;
                    _DaCoHoaChat = false;
                    _Thong_Bao_Can(false, ScanRemark($"Không tìm thấy hóa chất này trong hợp chất đang chọn. Kiểm tra nhãn và hợp chất trước khi quét lại. ({tenhoachat})", "WC-SCAN-NOT-FOUND"));
                    return false;
                }
            }
            catch (Exception ex)
            {
                ReportScanFailure(ex, "_TimTenHoaChatTheoTen");
                return false;
            }


        }
        private async Task<bool> _TimTenHoaChatTheoMa(string _MaHoaChat)
        {
            try
            {
                RequirePendingMergedRow();
                if (string.IsNullOrWhiteSpace(_MaHoaChat) || !_MaHoaChat.StartsWith("W"))
                {
                    _Thong_Bao_Can(false, $"Qrcode không đúng, chưa có hóa chất! ({_MaHoaChat})");
                    return false;
                }


                string ReportDate = Convert.ToDateTime(gridView1.GetFocusedRowCellValue("ReportDate")).ToString("yyyy-MM-dd");
                string ReportTime = gridView1.GetFocusedRowCellValue("ReportTime")?.ToString();
                string Factory = gridView1.GetFocusedRowCellValue("Factory")?.ToString();
                string ChemicalID = gridView1.GetFocusedRowCellValue("ChemicalID")?.ToString();
                string Stage = gridView1.GetFocusedRowCellValue("Stage")?.ToString();
                decimal Qty_DM = Convert.ToDecimal(gridView1.GetFocusedRowCellValue("Total_DinhMuc"));
                int batchNo = GetFocusedBatchNo();
                _CurrentBatchNo = batchNo;
                RequireKnownExtraTarget();

                SetScanPhase("READ_RECIPE_CODE");
                DataTable dt_HoaChat = await Task.Run(() => ClsExecuteSQL._Tim_HC_TheoMa(ReportDate, _mergedTimes == null ? ReportTime : _mergedTimes.SourceTime(ChemicalID), Factory, ChemicalID, _MaHoaChat, Qty_DM, batchNo));
                if (_mergedTimes != null) _mergedTimes.ApplyWeights(dt_HoaChat, ChemicalID, batchNo);
                if (dt_HoaChat.Rows.Count > 0)
                {
                    SetScanPhase("CHECK_RECIPE");
                    RequireCurrentRecipeRow(dt_HoaChat.Rows[0]);
                    if (_mergedTimes != null)
                    {
                        SetScanPhase("CHECK_MERGE_PLAN");
                        await _mergedTimes.ValidatePlanAsync(ChemicalID);
                    }
                    SetScanPhase("READ_TARE");
                    var trubi = await ClsExecuteSQL.Weigh_Chemical_Tru_Bi(dt_HoaChat);

                    _ClearTTChoCan();
                    _CurrentTareWeightKg = dt_HoaChat.ExtendedProperties.ContainsKey("Tare_Weight")
                        ? Convert.ToDecimal(dt_HoaChat.ExtendedProperties["Tare_Weight"])
                        : 0m;
                    this.Invoke(new Action(() =>
                    {
                        Cls.Info.ChemicalName = lbl_ten_hc.Text = dt_HoaChat.Rows[0]["ChemicalName"].ToString();
                        Cls.Info.ChemicalID = lbl_ma_hc.Text = dt_HoaChat.Rows[0]["ChemicalIDs"].ToString();

                        //_lbl_Dinhmuc(dt_HoaChat.Rows[0]["Qty_DM"].ToString());
                       //_lbl_Dinhmuc2(dt_HoaChat.Rows[0]["Qty_DM"].ToString());
                        Ma_Hop_Chat = dt_HoaChat.Rows[0]["ChemicalID"].ToString();
                        var showdm = Cls.Language.GroupENG ? "Level\n(kg)" : "Định Mức\n(kg)";
                        lbl_hien_thi_dinh_muc2.Text = lbl_hien_thi_dinh_muc.Text = trubi.Item1 > 0 ? lbl_hien_thi_dinh_muc.Text + " " + "Trừ Bì" : showdm;

                    }));
                    SetScanPhase("READ_HARDENER");
                    _IsCurrentChemicalHardener = await ClsExecuteSQL.isChatDongCung();
                    bool isBotB = IsBotBChemical(Cls.Info.ChemicalName);
                    SetScanPhase("READ_TOLERANCE");
                    await Add_cbb_Ti_Le();
                    if (gridView3.RowCount > 0)
                    {
                        int rowHandle = gridView3.LocateByValue("ChemicalIDs", lbl_ma_hc.Text);
                        if (rowHandle >= 0)
                        {
                            gridView3.FocusedRowHandle = rowHandle;
                            gridView3.SelectRow(rowHandle);
                        }
                    }
                    object objQty = dt_HoaChat.Rows[0]["Qty_DM"].ToString();
                    decimal.TryParse(Convert.ToString(objQty), out _Qty_DM);
                    if ((_IsCurrentChemicalHardener || isBotB) &&
                        TryGetDynamicSecondaryWeighInfo(lbl_ma_hc.Text, GetSecondaryRatioTolerancePercent(_IsCurrentChemicalHardener, isBotB), out decimal dynTargetKg, out _, out _, out _))
                    {
                        _Qty_DM = dynTargetKg;
                    }
                    _SplitBatchKey = BuildSplitBatchKey(ReportDate, ReportTime, Factory, ChemicalID, lbl_ma_hc.Text, batchNo);
                    SetScanPhase("USER_INPUT");
                    ConfigureSplitWeighStandard(_Qty_DM, DetailUsesGrams(_Qty_DM) ? "g" : "kg");
                    SetScanPhase("ARM_WEIGHING");
                    // decimal qtys = Convert.ToDecimal(objQty);

                    if (Convert.ToDecimal(dt_HoaChat.Rows[0]["Weight"]) > 0)
                    {
                        _Da_Can_Roi = true;
                        _ClearTTChoCan();
                        _Thong_Bao_Can(true, $"Hóa chất {dt_HoaChat.Rows[0]["ChemicalName"].ToString()} đã cân rồi!");
                        return false;
                    }
                    if (!ValidateWeighingOrder(lbl_ma_hc.Text, _IsCurrentChemicalHardener || isBotB, out string orderErr))
                    {
                        _ChoCan = false;
                        _DaCoHoaChat = false;
                        _ClearTTChoCan();
                        _Thong_Bao_Can(false, orderErr);
                        return false;
                    }
                    PrepareScaleRotationForNewScan();
                    _DaCoHoaChat = true;
                    _Max_Mins = true;
                    await Task.Delay(100);
                    _Max_Min(_Qty_DM);
                    _TimThanhCong(dt_HoaChat.Rows[0]["ChemicalName"].ToString());
                    return true;
                }
                else
                {
                    _ChoCan = false;
                    _DaCoHoaChat = false;
                    _Thong_Bao_Can(false, ScanRemark($"Mã {_MaHoaChat} không thuộc hợp chất đang chọn. Kiểm tra mã trên nhãn; chưa bắt đầu cân.", "WC-SCAN-NOT-FOUND"));
                    return false;
                }
            }
            catch (Exception ex)
            {
                ReportScanFailure(ex, "_TimTenHoaChatTheoMa");
                return false;
            }


        }
        private bool _Checks(bool requireDetails=true)
        {
            string So_The_Can = _User_Can;
            if (string.IsNullOrWhiteSpace(So_The_Can))
            {
                _Thong_Bao_Can(false, "Chưa có số thẻ người cân!");
                return false;
            }
            if (requireDetails && ((gridView1 == null) || (gridView1.DataSource == null) || (gridView3 == null) || (gridView3.DataSource == null)))
            {
                _Thong_Bao_Can(false, "Chưa có dữ liệu hóa chất cần cân!");
                return false;
            }
            if (_ChoCan) { _Thong_Bao_Can(false, $"Cân hóa chất {lbl_ten_hc.Text} trước!"); return false; }

            return true;
        }

        // AI Edit: Thoát trạng thái chờ khi phát hiện hóa chất đã được cân trên SQL Server.
        private void ResetWeighingSelection()
        {
            _DaCoHoaChat = false;
            _Da_Can_Roi = false;
            _ChoCan = false;
            lbl_cho_can.Visible = false;
            gridControl3.Enabled = true;
            cbb_ti_le.Enabled = false;
            btn_time.Enabled = true;
            _ClearTTChoCan();

            _scanner.OnScanCompleted -= this.Weigh_Chemical_ProcessQRCode;
            _scanner.OnScanCompleted += this.Weigh_Chemical_ProcessQRCode;
        }


        private void QrTimer_Tick(object sender, EventArgs e)
        {
            
        }

        private async void _Save(int _Can)
        {
            //AI modified: Theo dõi lượt lưu hiện tại và không khởi động lưu trong lúc hủy.
            if (_cancelWeighing || !_activeSaveTask.IsCompleted || _reportLoads.IsBusy || _loadingTimes || !_reportDataReady || !_detailDataReady) return;
            if (!_DaCoHoaChat) return;
            //AI modified: Chặn mọi đường gọi lưu khi chưa lấy mẻ trước xuống cân.
            if (_Can <= 0 || _Can >= _AwaitingSplitUnload.Length || _AwaitingSplitUnload[_Can]) return;
            _activeSaveTask = SaveWeighingAsync(_Can);
            await _activeSaveTask;
        }

        //AI modified: Trả tác vụ thực tế để hàm hủy chờ lưu xong trước khi reset.
        private async Task SaveWeighingAsync(int _Can)
        {
            _saveAttempt=new SaveAttempt{IsCancellationRequested=()=>_cancelWeighing};_saveReceiptCandidate=null;
            try
            {
                RequirePendingMergedRow();
                _saving = true;
                cbb_ti_le.Enabled = false;
                Center_progressPanel1();
                progressPanel1.Visible = true;

                if ((gridView1 == null) || (gridView1.DataSource == null) || (gridView3 == null) || (gridView3.DataSource == null))
                {
                    if (Cls.Info.CurrentFactory ==Cls.Info.Factory.LYY)
                    {
                        
                        _Thong_Bao_Can(false, "No data yet!");
                    }
                    else
                        _Thong_Bao_Can(false, "Chưa có dữ liệu hóa chất cần cân!");
                    return;
                }
                if (string.IsNullOrWhiteSpace(lbl_ma_hc.Text) || string.IsNullOrWhiteSpace(lbl_ten_hc.Text))
                {
                    if(Cls.Language.GroupENG)
                        _Thong_Bao_Can(false, "Chemical's name is null!");
                    else
                        _Thong_Bao_Can(false, "Chưa có tên hoặc mã hóa chất!");
                    return;
                }
                if (_Da_Can_Roi)
                {
                    if (Cls.Language.GroupENG)
                    {
                        _Thong_Bao_Can(true, "Already weighed!");
                        
                    }
                    else _Thong_Bao_Can(true, "Hóa chất này đã cân rồi!");
                    return;
                }
                string _CanLuu = null;
                DataTable dt_can = await Task.Run(() => ClsExecuteSQL._TenCan(_ipLocal_machine, _Can.ToString()));
                if (dt_can.Rows.Count > 0)
                {
                    _CanLuu = dt_can.Rows[0]["Name_Weigh"].ToString();
                }
                else
                {
                    if (Cls.Language.GroupENG)
                    {
                        _Thong_Bao_Can(false, "Not found ID Scale");
                        
                    }
                    else _Thong_Bao_Can(false, "Mã cân sai, hoặc Chưa thêm mã cân.!");
                    return;
                }
                if (string.IsNullOrWhiteSpace(_CanLuu))
                {
                    if (Cls.Language.GroupENG)
                    {
                        
                        _Thong_Bao_Can(false, "ID Scale is not exist!");
                    }
                    else _Thong_Bao_Can(false, "Chưa có cân lưu, hoặc mã cân chưa thêm cho máy!");
                    return;
                }
                string ReportDate = Convert.ToDateTime(gridView1.GetFocusedRowCellValue("ReportDate")).ToString("yyyy-MM-dd");
                string ReportTime = gridView1.GetFocusedRowCellValue("ReportTime")?.ToString();
                string Factory = gridView1.GetFocusedRowCellValue("Factory")?.ToString();
                string ChemicalID = gridView1.GetFocusedRowCellValue("ChemicalID")?.ToString();
                string Stage = gridView1.GetFocusedRowCellValue("Stage")?.ToString();
                int batchNo = GetFocusedBatchNo();

                _saveAttempt.Phase="CHECK_ALREADY_SAVED";
                if (!await ClsExecuteSQL._Check_Weight(ReportDate, ReportTime, Factory, lbl_ma_hc.Text, Ma_Hop_Chat, batchNo))
                {
                    StopAutomaticSaveAfterError();btn_timkiem.Enabled=true;
                    if (Cls.Language.GroupENG)
                    {
                        
                        _Thong_Bao_Can(true, "This component already has saved data. Stop weighing and check its history.","WC-SAVE-EXISTS");
                    }
                    else 
                    _Thong_Bao_Can(true, "Đơn chất/mẻ đã có dữ liệu lưu. Dừng cân và kiểm tra lịch sử.","WC-SAVE-EXISTS");
                   // ResetWeighingSelection();
                    return;
                }
                decimal qty_snapshot = _Qty_DM;
                decimal per_snapshot = GetSelectedPercentage();
                GetCurrentWeighLimits(qty_snapshot, per_snapshot, out _, out decimal preMin, out decimal preMax, out _);
                TryGetLiveScaleWeightKg(_Can, out decimal initialWeightKg, out decimal initialTolKg);
                _countdownScaleId = _Can;
                _countdownAnchorWeightKg = initialWeightKg;

                _saveAttempt.Phase="STABILITY";
                if (!await _Cho_On_Dinh(_TGC, _Can, initialWeightKg, initialTolKg, preMin, preMax))
                    return;
                //AI modified: Dừng lưu khi nhận yêu cầu hủy trong lúc chờ ổn định.
                if (_cancelWeighing) return;
                decimal So_Can_Raw = 0;
                string Unit = null;

                if (_CanLuu == "CÂN 1")
                {
                    if (!decimal.TryParse(display_Can1, out So_Can_Raw))
                    {
                        if (Cls.Info.CurrentFactory ==Cls.Info.Factory.LYY)
                        {
                            
                            _Thong_Bao_Can(false, "Invalid Data at Scale 1 !");
                        }
                        else _Thong_Bao_Can(false, "Dữ liệu cân 1 không hợp lệ!");
                        return;
                    }
                    Unit = display_Unit1;

                    if (Cls.Info.CurrentFactory ==Cls.Info.Factory.LYY)
                    {

                        _Thong_Bao_Can(true, $"Saving Scale 1...!");
                    }
                    else 
                    _Thong_Bao_Can(true, $"Đang chuẩn bị lưu cân 1...!","WC-SAVE-WAIT");


                }
                else if (_CanLuu == "CÂN 2")
                {
                    if (!decimal.TryParse(display_Can2, out So_Can_Raw))
                    {
                        if (Cls.Language.GroupENG)
                        {

                            _Thong_Bao_Can(false, "Invalid Data at Scale 2 !");
                        }
                        else _Thong_Bao_Can(false, "Dữ liệu cân 2 không hợp lệ!");
                        return;
                    }
                    Unit = display_Unit2;

                    if (Cls.Language.GroupENG)
                    {

                        _Thong_Bao_Can(true, $"Saving Scale 2...!");
                    }
                    else
                        _Thong_Bao_Can(true, $"Đang chuẩn bị lưu cân 2...!","WC-SAVE-WAIT");
                }
                else
                {

                    if (Cls.Language.GroupENG)
                    {

                        
                        _Thong_Bao_Can(false, $"Scal's name is invalid: {_CanLuu}!");
                    }
                    else
                        _Thong_Bao_Can(false, $"Tên cân không hợp lệ: {_CanLuu}!");
                    return;
                }
                if (So_Can_Raw <= 0)
                {
                    if (Cls.Language.GroupENG)
                    {

                        
                        _Thong_Bao_Can(false, "No weight yet!");
                    }
                    else
                        _Thong_Bao_Can(false, "Chưa có trọng lượng!");
                    return;
                }
                if (string.IsNullOrWhiteSpace(Unit))
                {

                    if (Cls.Language.GroupENG)
                    {
                        
                        _Thong_Bao_Can(false, "No weigh unit!");
                    }
                    else
                        _Thong_Bao_Can(false, "Chưa có đơn vị tính!");
                    return;
                }

                /*new code*/
                decimal qty = qty_snapshot;
                decimal per = per_snapshot;
                decimal targetQty;
                decimal savedTotal;
                decimal min;
                decimal max;
                GetCurrentWeighLimits(qty, per, out targetQty, out min, out max, out savedTotal);

                if (qty >= SplitWeighStandard && targetQty <= 0m)
                {
                    if (Cls.Language.GroupENG)
                    {

                        
                        _Thong_Bao_Can(true, "This level is sufficient in SQLite; no further adjustments are needed.");
                    }
                    else
                        _Thong_Bao_Can(true, "Định mức này đã đủ trong SQLite, không cần cân thêm.");
                    return;
                }
                /*end new code*/

                /* //---code cũ cần được thay thế---
                decimal qty = qty_snapshot;
                decimal per = per_snapshot;
                decimal min = Math.Round(qty * (1 - (per / 100)), 3);
                decimal max = Math.Round(qty * (1 + (per / 100)), 3);
                //---Kết thúc--- */



                // So_Can_Luu: giá trị gốc từ cân (đơn vị gốc G hoặc KG) để lưu vào DB
                decimal So_Can_Luu = Math.Round(So_Can_Raw, Unit.Equals("G", StringComparison.OrdinalIgnoreCase) ? 1 : 3, MidpointRounding.AwayFromZero);

                // So_Can: đã quy về KG để kiểm tra min/max (nếu cân đơn vị G thì giữ chính xác đến 0.1g = 0.0001 kg, không làm tròn mất số lẻ 0.1g)
                decimal So_Can = Unit.Equals("G", StringComparison.OrdinalIgnoreCase)
                    ? Math.Round(So_Can_Raw, 1, MidpointRounding.AwayFromZero) / 1000m
                    : Math.Round(So_Can_Raw, 3, MidpointRounding.AwayFromZero);

                // Giới hạn chung chỉ cho phép lệch 10 g ở lần cân đầu.

                // Kiểm tra lại min/max SAU khi chờ ổn định (bảo vệ lần 2)
                if (So_Can <= 0m || So_Can < min || So_Can > max) 
                {
                    if (Cls.Language.GroupENG)
                        _Thong_Bao_Can(false, $"The weight after stabilization ({So_Can}) is not within the [{min} - {max}] range!");
                    else
                        _Thong_Bao_Can(false, $"Số cân sau khi chờ ổn định ({So_Can} kg) không đúng định mức [{min} - {max}]!");
                    return;
                }

               

                if (So_Can >=min  && So_Can <=  max)                
                {
                    if (string.IsNullOrWhiteSpace(_ipLocal_machine))
                    {
                        if(Cls.Language.GroupENG)
                            _Thong_Bao_Can(false, "ipLocal machine is not exist!");
                        else
                            _Thong_Bao_Can(false, "Chưa có ipLocal machine!");
                        return;
                    }
                    _saveAttempt.Phase="READ_CLIMATE";
                    DataTable dataTable = await new Cls.ClsExecuteSQL().Ds_Temp_Humidity(cbb_Xuong.Text);
                    string Temp = string.Empty;
                    string Humidity = string.Empty;
                    if (dataTable != null && dataTable.Rows.Count > 0)
                    {
                        Temp = dataTable.Rows[0]["Temp"] == DBNull.Value ? "0" : dataTable.Rows[0]["Temp"].ToString();
                        Humidity = dataTable.Rows[0]["Humidity"] == DBNull.Value ? "0" : dataTable.Rows[0]["Humidity"].ToString();
                    }
                    //if (!_So_Can_Hop_Le)
                    //{
                    //    _Thong_Bao_Can(false, $"Số cân không đúng min: [{min} - max: {max}]!");
                    //    await Task.Delay(2000);
                    //    return;
                    //}


                    if (await new Cls.ClsExecuteSQL { ExtraMode = _isExtraWeighMode }._Check_Weigh_ChemicalID(ReportDate, ReportTime, ChemicalID, lbl_ma_hc.Text, Factory, batchNo))
                    {
                        if (Cls.Language.GroupENG)
                            _Thong_Bao_Can(true, $"{lbl_ma_hc.Text} is already weigh!");
                        else
                            _Thong_Bao_Can(true, $"Hóa chất {lbl_ma_hc.Text} đã cân rồi!");
                        ResetWeighingSelection();
                        return;
                    }

//AI Edit: Phân nhánh lưu cân theo _Qty_DM.
//AI Edit: _Qty_DM <= 30: lưu trực tiếp SQL Server.
//AI Edit: _Qty_DM > 30: lưu lần cân vào SQLite trước.
//AI Edit: Chỉ gọi _Insert_Can khi tổng các lần cân đạt _Qty_DM trong giới hạn cho phép.
//AI Edit: Sau khi SQL Server lưu thành công mới xóa dữ liệu tạm trong SQLite.
                    /*new code*/
                    if (qty >= SplitWeighStandard)
                    {
                        if (string.IsNullOrWhiteSpace(_SplitBatchKey))
                        {
                            _SplitBatchKey = BuildSplitBatchKey(ReportDate, ReportTime, Factory, ChemicalID, lbl_ma_hc.Text, batchNo);
                        }

                        var dataLocal = Database.DataLocal.Instant;
                        int partialCount = dataLocal.GetPartialCount(_SplitBatchKey);
                        decimal savedTotalBefore = dataLocal.GetPartialTotal(_SplitBatchKey);
                        // The accepted current-load bounds already include its configured tolerance.
                        // Translate them to cumulative bounds for the final SQL insert.
                        decimal minTotal = Math.Max(0m, savedTotalBefore + min);
                        decimal maxTotal = savedTotalBefore + max;
                        decimal totalAfter = savedTotalBefore + So_Can;
                        

                        if (totalAfter > maxTotal)
                        {
                            if(Cls.Language.GroupENG)
                                _Thong_Bao_Can(false, $"The total weight will exceed the limit: {totalAfter} / {qty} kg.");
                            else
                                _Thong_Bao_Can(false, $"Tổng cân sẽ vượt định mức: {totalAfter} / {qty} kg.");
                            return;
                        }

                        int totalBatches = (int)Math.Ceiling(qty / SplitWeighStandard);
                        var partialRecord = new TempSaveScale
                        {
                            BatchKey = _SplitBatchKey,
                            ReportDate = ReportDate,
                            ReportTime = ReportTime,
                            Factory = Factory,
                            Stage = Stage,
                            ChemicalID = ChemicalID,
                            ChemicalID_S = lbl_ma_hc.Text,
                            QtyDM = qty,
                            TargetWeight = targetQty,
                            Weight = So_Can,
                            Unit = Unit,
                            SoLanCan = totalBatches,
                            LanCanHienTai = partialCount + 1,
                            UserID = _User_Can,
                            Percentage = cbb_ti_le.Text,
                            IPLocalMachine = _ipLocal_machine,
                            QrCodeBox = lbl_qrc_ma_thung.Text,
                            Temp = Temp,
                            Humidity = Humidity,
                            CreatedAt = DateTime.Now
                        };
                        bool isLastPlannedBatch = partialCount + 1 >= totalBatches;
                        if (!isLastPlannedBatch && totalAfter < qty)
                        {
                            if(_cancelWeighing)return;
                            dataLocal.SavePartialWeight(partialRecord);
                            WeighDiagnostics.Record("WC-SAVE-PARTIAL",_saveAttempt.Id,"SQLITE",_saveAttempt.Clock.ElapsedMilliseconds,_SplitBatchKey);

                            // AI Edit: Khóa cân vừa lưu mẻ, chờ người cân lấy mẻ xuống.
                            _AwaitingSplitUnload[_Can] = true;
                            _SplitZeroSince[_Can] = DateTime.MinValue;
                            _SplitZeroReadCount[_Can] = 0;

                            /*new code*/
                            // Keep the live scale value; only show that the next batch is pending.
                            _SetScaleWaitingColor(_Can);
                            _Max_Min(_Qty_DM);
                            decimal remainingAfter = qty - totalAfter;
                            int nextBatch = (partialCount + 2) < totalBatches ? (partialCount + 2) : totalBatches;

                            if(Cls.Language.GroupENG)

                                _Thong_Bao_Can(
                                   true,
                                   $"Batches: {partialCount + 1}/{totalBatches}: {So_Can} kg. " +
                                   $"Sum: {totalAfter}/{qty} kg. " +
                                   $"Remain: {nextBatch}/{totalBatches}: {remainingAfter} kg.","WC-SAVE-PARTIAL");
                            else
                                _Thong_Bao_Can(
                                    true,
                                    $"Đã lưu mẻ {partialCount + 1}/{totalBatches}: {So_Can} kg. " +
                                    $"Tổng tạm: {totalAfter}/{qty} kg. " +
                                    $"Còn mẻ {nextBatch}/{totalBatches}: {remainingAfter} kg.","WC-SAVE-PARTIAL");
                            /*end new code*/

                            return;
                        }

                        So_Can = totalAfter;
                        So_Can_Luu = Unit.Equals("G", StringComparison.OrdinalIgnoreCase)
                            ? Math.Round(totalAfter * 1000m, 1, MidpointRounding.AwayFromZero)
                            : totalAfter;
                        min = minTotal;
                        max = maxTotal;
                    }

                    {
                        var oldQtyKg = await new Cls.ClsExecuteSQL().Weight_Chemical_Truoc_Tru_Bi(So_Can, lbl_ma_hc.Text, qty);

                        if (oldQtyKg > 0)
                        {
                            So_Can_Luu = Unit.Equals("G", StringComparison.OrdinalIgnoreCase)
                                ? Math.Round(oldQtyKg * 1000m, 1, MidpointRounding.AwayFromZero)
                                : Math.Round(oldQtyKg, 3);
                        }
                    }


                    //AI modified: Không bắt đầu ghi SQL khi đã yêu cầu hủy.
                    if (_cancelWeighing) return;
                    _saveAttempt.Phase="VALIDATE_PLAN";
                    if(_isExtraWeighMode)await _extraWeighing.ValidateAsync(ChemicalID,batchNo);
                    bool canChangeBuilding=await ClsExecuteSQL._Check_Admin(_User_Can);
                    if(_cancelWeighing)return;
                    var receipt=new CommittedSave{Date=DateTime.Parse(ReportDate),Time=ReportTime,Factory=Factory,Chemical=ChemicalID,Component=lbl_ma_hc.Text,
                        Scale=_CanLuu=="CÂN 1"?1:_CanLuu=="CÂN 2"?2:_Can,Batch=batchNo,ScaleName=_CanLuu,Weight=So_Can_Luu,Unit=Unit,CanChangeBuilding=canChangeBuilding,
                        PartialKey=qty>=SplitWeighStandard?_SplitBatchKey:null,Recipe=((DataTable)gridControl3.DataSource).Copy(),Attempt=_saveAttempt};
                    _saveReceiptCandidate=receipt;_saveAttempt.Phase="WRITE";
                    ClsExecuteSQL.ActiveSaveAttempt=_saveAttempt;if(_mergedTimes!=null)_mergedTimes.ActiveSaveAttempt=_saveAttempt;
                    WeighDiagnostics.Record("WC-SAVE-WRITE",_saveAttempt.Id,_saveAttempt.Phase,_saveAttempt.Clock.ElapsedMilliseconds,ReportDate+"|"+Factory+"|"+ReportTime+"|"+ChemicalID+"|"+lbl_ma_hc.Text+"|batch="+batchNo);
                    var Canxong = _mergedTimes == null
                        ? await ClsExecuteSQL._Insert_Can(ReportDate, ReportTime, Factory, Stage, ChemicalID, So_Can_Luu, Unit, _User_Can, lbl_ma_hc.Text, cbb_ti_le.Text, _ipLocal_machine, So_Can, max, min, lbl_qrc_ma_thung.Text, Temp, Humidity, batchNo)
                        : await _mergedTimes.SaveAsync(ChemicalID, lbl_ma_hc.Text, So_Can_Luu, Unit, _User_Can, cbb_ti_le.Text, _ipLocal_machine, lbl_qrc_ma_thung.Text, Temp, Humidity, batchNo, min, max);
                    if (!Canxong)
                    {
                        _saveAttempt.WriteStarted=false;StopAutomaticSaveAfterError();
                        if(Cls.Language.GroupENG)

                            _Thong_Bao_Can(false, "SQL did not write this weighing. Check the cause before weighing again.","WC-SAVE-NOT-SAVED");
                        else
                            _Thong_Bao_Can(false, "SQL không ghi lượt cân này. Kiểm tra nguyên nhân trước khi cân lại.","WC-SAVE-NOT-SAVED");
                        return;
                    }
                    
                       
                    _saveAttempt.Committed=true;_pendingCommittedSave=receipt;
                    _DaCoHoaChat=false;_Max_Mins=false;
                    WeighDiagnostics.Record("WC-SAVE-COMMIT",_saveAttempt.Id,"COMMITTED",_saveAttempt.Clock.ElapsedMilliseconds,Factory+"|"+ChemicalID+"|batch="+batchNo);
                    /*end new code*/

                    /* //---code cũ cần được thay thế---
                    if (!await ClsExecuteSQL._Insert_Can(ReportDate, ReportTime, Factory, Stage, ChemicalID, So_Can_Luu, Unit, _User_Can, lbl_ma_hc.Text, cbb_ti_le.Text, _ipLocal_machine, So_Can, max, min, lbl_qrc_ma_thung.Text, Temp, Humidity))
                    {
                        _Thong_Bao_Can(false, "SQL không ghi lượt cân này. Kiểm tra nguyên nhân trước khi cân lại.","WC-SAVE-NOT-SAVED");
                        return;
                    }
                    //---Kết thúc--- */



                }
                else
                {
                    if(Cls.Language.GroupENG)
                        _Thong_Bao_Can(false, "The weight does not match the limit.!");
                    else
                        _Thong_Bao_Can(false, "Số cân không đúng với định mức!");
                    return;
                }


                await RefreshCommittedSaveAsync();
                return;
            }
            catch (Exception ex)
            {
                StopAutomaticSaveAfterError();
                if(_saveAttempt.Committed&&_pendingCommittedSave==null&&_saveReceiptCandidate!=null)_pendingCommittedSave=_saveReceiptCandidate;
                if(_pendingCommittedSave!=null){await RefreshCommittedSaveAsync();return;}
                string failureCode=_saveAttempt.ErrorCode(ex);
                string failureText=failureCode=="WC-SAVE-REJECTED"?"SQL ĐÃ TỪ CHỐI lượt lưu (trùng mẻ/điều kiện/CSDL). Không tự cân lại; xem chi tiết và đối chiếu lịch sử trước.":_saveAttempt.Committed?"Đã lưu, nhưng bước xử lý tiếp theo lỗi. Không cân lại; bấm Tìm Kiếm để đọc xác nhận.":
                    _saveAttempt.WriteStarted?"CHƯA XÁC ĐỊNH được kết quả lưu do lỗi kết nối/SQL. Không cân lại hoặc hủy dữ liệu tạm; hãy kiểm tra lịch sử và gửi ảnh cho quản lý.":
                    "CHƯA GỬI LỆNH LƯU. Đã dừng tự lưu; kiểm tra nguyên nhân bên dưới trước khi cân tiếp.";
                if(Cls.Language.GroupENG)failureText=failureCode=="WC-SAVE-REJECTED"?"SQL REJECTED this save. Check the detail and weighing history; do not reweigh automatically.":_saveAttempt.WriteStarted?"SAVE RESULT UNKNOWN. Do not reweigh or discard partials; ask a manager to verify history.":"SAVE NOT SENT. Automatic saving stopped; resolve the cause before proceeding.";
                _Thong_Bao_Can(false,failureText,failureCode);
                WeighDiagnostics.Record(failureCode,_saveAttempt.Id,_saveAttempt.Phase,_saveAttempt.Clock.ElapsedMilliseconds,ex.Message);
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(WeighDiagnostics.Tag(failureText+"\n"+ex.Message,failureCode,_saveAttempt.Id,"SaveWeighingAsync",0), "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
            finally
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        progressPanel1.Visible = false;
                        _saving = false;
                        _countdownScaleId = 0;
                        _countdownAnchorWeightKg = 0m;
                        SyncModernStabilityProgress(_Can, 0.0, null);
                        SyncModernActiveJobStrip();
                        //_So_Can_Hop_Le = false;
                        //cbb_ti_le.Enabled = true;
                    }));

                }

            }
        }
        private void StopAutomaticSaveAfterError()
        {
            // Leave pending SQLite loads and the current target intact for explicit recovery.
            _DaCoHoaChat = false;
            _Max_Mins = false;
            _countdownScaleId = 0;
            _countdownAnchorWeightKg = 0m;
        }

        private void _ToMauCan_Da_Can_Xong(string _Can_Luu, Decimal _SoCan, string _Unit)
        {
            int savedScaleId = _Can_Luu == "CÂN 1" ? 1 : (_Can_Luu == "CÂN 2" ? 2 : 0);
            if (savedScaleId == 1 || savedScaleId == 2)
            {
                _ScaleHasSavedValue[savedScaleId] = true;
                _ScaleSavedValue[savedScaleId] = FormatScaleDisplayWeight(_SoCan, _Unit);
                _ScaleSavedUnit[savedScaleId] = _Unit;
                RestoreSavedScaleDisplay(1);
                RestoreSavedScaleDisplay(2);
                return;
            }

            string fallbackValue = FormatScaleDisplayWeight(_SoCan, _Unit);
            ApplySingleScaleDisplay(1, fallbackValue, _Unit, ScaleColorGreen);
            ApplySingleScaleDisplay(2, fallbackValue, _Unit, ScaleColorGreen);
        }
        private async Task<bool> _Cho_On_Dinh(int sogiay, int scaleId, decimal initialWeightKg, decimal stabilityTolKg, decimal minKg, decimal maxKg)
        {
            if(sogiay<0)throw new InvalidOperationException("[WC-CONFIG-STABILITY] Thời gian ổn định không được âm.");
            if(_cancelWeighing||!ValidateStableReading(scaleId,initialWeightKg,stabilityTolKg,minKg,maxKg))
            {
                SyncModernStabilityProgress(scaleId, 0.0, null);
                return false;
            }
            if (sogiay == 0)
            {
                SyncModernStabilityProgress(scaleId, 0.0, null);
                return true;
            }
            try
            {
                int totalSteps = sogiay * 5;
                int elapsedSteps = 0;
                for (int i = sogiay; i > 0; i--)
                {
                    //AI modified: Thoát chờ ổn định sớm khi người dùng hủy hoặc cân tiếp tục dao động mạnh / ra ngoài min-max.
                    if (_cancelWeighing)
                    {
                        SyncModernStabilityProgress(scaleId, 0.0, null);
                        return false;
                    }
                    await Task.Yield();
                    if (Cls.Language.GroupENG)
                        _Thong_Bao_Can(true, $"Waiting for the scale to stabilize {i} s... Please do not touch the scale!");
                    else
                        _Thong_Bao_Can(true, $"Đang chờ cân ổn định {i} s... Xin đừng chạm cân!");

                    for (int step = 0; step < 5; step++)
                    {
                        double progress = Math.Max(0.02, (double)elapsedSteps / totalSteps);
                        string countdownText = $"{(elapsedSteps * 0.2):0.0} / {sogiay:0.0}s";
                        SyncModernStabilityProgress(scaleId, progress, countdownText);

                        await Task.Delay(200);
                        elapsedSteps++;
                        if (_cancelWeighing)
                        {
                            SyncModernStabilityProgress(scaleId, 0.0, null);
                            return false;
                        }

                        if(!ValidateStableReading(scaleId,initialWeightKg,stabilityTolKg,minKg,maxKg))
                        {
                            SyncModernStabilityProgress(scaleId, 0.0, null);
                            return false;
                        }
                    }
                }
                SyncModernStabilityProgress(scaleId, 1.0, $"{sogiay:0.0} / {sogiay:0.0}s");
                return true;
            }
            finally
            {
                SyncModernStabilityProgress(scaleId, 0.0, null);
            }
        }
        private bool ValidateStableReading(int scaleId,decimal initialWeightKg,decimal stabilityTolKg,decimal minKg,decimal maxKg)
        {
            if(!TryGetLiveScaleWeightKg(scaleId,out decimal liveKg,out _))
            {
                _Thong_Bao_Can(false,Cls.Language.GroupENG?"Invalid scale reading. Waiting for valid data.":"Dữ liệu cân không hợp lệ. Đã dừng đếm; chờ dữ liệu cân hợp lệ.","WC-SCALE-INVALID");
                return false;
            }
            if(liveKg>0m&&liveKg>=minKg&&liveKg<=maxKg&&Math.Abs(liveKg-initialWeightKg)<=stabilityTolKg)return true;
            if(scaleId>0&&scaleId<lastWeight.Length){lastWeight[scaleId]=liveKg;lastChangeTime[scaleId]=DateTime.Now;}
            _Thong_Bao_Can(false,Cls.Language.GroupENG?"Scale changed or left Min-Max. Waiting to stabilize again.":"Cân đang dao động hoặc ngoài Min–Max. Đã dừng đếm, chờ ổn định lại.","WC-SCALE-UNSTABLE");
            return false;
        }
        private int KiemTra_DaCanDu()
        {


            //try
            //{
            //    if (gridControl3?.DataSource is DataTable dataTable)
            //    {
            //        var lst = dataTable.AsEnumerable().Where(r => r["ChemicalIDs"].ToString().Contains(Cls.Info.ChemicalID)).ToList();

            //        var TotalDM = lst[0]["Qty_DM"].ToString();
            //        var TotalWeight = lst[0]["Weight"].ToString();

            //        decimal.TryParse(TotalDM?.ToString(), out decimal totaldm);
            //        decimal.TryParse(TotalWeight?.ToString(), out decimal totalweight);
            //        return totalweight != 0m ? 1 : 0;
            //        if (totaldm == totalweight || Math.Abs(totaldm - totalweight) == 0.0001m)
            //        {
            //            return 1;
            //        }
            //    }
            //}
            //catch (Exception ex)
            //{
            //    if (this.IsHandleCreated && !this.IsDisposed)
            //    {
            //        this.BeginInvoke(new Action(() =>
            //        {
            //            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err: gridView1_RowCellStyle \n" + ex.Message + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
            //        }));
            //    }
            //}
            //return 0;

           

            //AI modified: Không mở khóa khi dữ liệu chưa tải, rỗng hoặc thiếu cột trạng thái.
            var data = gridControl3.DataSource as DataTable;
            if (data == null || data.Rows.Count == 0 || !data.Columns.Contains("Da_Can_Du"))
                return 0;

            //AI modified: Kiểm tra toàn bộ dữ liệu, kể cả những dòng bị ẩn bởi bộ lọc của grid.

            foreach (DataRow row in data.Rows)
            {
                
                if (decimal.TryParse(Convert.ToString(row["Weight"]), out var status))
                {
                    if (status == 0m) 
                        return 0;
                }
            }
            return 1;
        }
        private async void pal_thong_tin_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                Point screenPoint = pal_thong_tin.PointToScreen(e.Location);

                if (await ClsExecuteSQL._Check_Admin(_User_Can))
                {
                    btn_dongcongCOM.Visible = true;
                    btn_mocongCOM.Visible = true;
                    btn_kn_lai.Visible = true;
                }
                else
                {
                    btn_dongcongCOM.Visible = false;
                    btn_mocongCOM.Visible = false;
                    btn_kn_lai.Visible = false;
                }
                ribbonContextMenu1.Show(screenPoint);
            }
        }

        private async void btn_dongketnoi_Click(object sender, Janus.Windows.Ribbon.CommandEventArgs e)
        {
            try
            {
                bool _Close1 = false;
                bool _Close2 = false;
                if (serialPort1.IsOpen)
                {
                    await Task.Delay(2000);
                    this.serialPort1.DataReceived -= SerialPort_DataReceived;
                    await Task.Run(() =>
                    {
                        serialPort1.Close();
                        serialPort1.Dispose();
                        this.Invoke(new Action(() =>
                        {
                            lbl_COM1.Text = "";
                        }));
                    });
                    _Close1 = true;
                }
                if (serialPort2.IsOpen)
                {
                    await Task.Delay(2000);
                    this.serialPort2.DataReceived -= SerialPort_DataReceived;
                    await Task.Run(() =>
                    {
                        serialPort2.Close();
                        serialPort2.Dispose();
                        this.Invoke(new Action(() =>
                        {
                            lbl_COM2.Text = "";
                        }));

                    });
                    _Close2 = true;
                }
                if ((_Close1) && (_Close2))
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if(Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Closed COM port !", "Infomation!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            else
                            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Đóng kết nối cổng COM thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }));
                    }
                    _Tomaulbl_ten_can(false, 1);
                    _Tomaulbl_ten_can(false, 2);
                    return;
                }
                else
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if(Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Port is not closed yet!", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            else
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Có cổng chưa đóng", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }));
                    }
                    if (_Close1)
                        _Tomaulbl_ten_can(false, 1);
                    if (_Close2)
                        _Tomaulbl_ten_can(false, 2);
                    return;
                }

            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message} ", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
        }

        private async void btn_moketnoi_Click(object sender, Janus.Windows.Ribbon.CommandEventArgs e)
        {
            try
            {
                await Task.Delay(2000);
                if ((!serialPort1.IsOpen) && (!serialPort2.IsOpen))
                    await ClistName_COM();
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if(Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("COM is open successfully!", "Infomation!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            else
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Mở cổng COM thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }));
                    }
                }
                return;

            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message} ", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
        }
        private async void btn_time_Click(object sender, EventArgs e)
        {
            Frm_Time frm_Time = new Frm_Time();
            frm_Time.IP = _ipLocal_machine;
            frm_Time.TG = _TGC.ToString();
            frm_Time.ShowDialog(this);
            await Times_Cho_Can();
        }
        private bool IsEventHandlerRegistered(SerialPort port, string eventName, Delegate handler)
        {
            var eventField = typeof(SerialPort).GetField(eventName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            if (eventField == null) return false;

            var eventDelegate = eventField.GetValue(port) as MulticastDelegate;
            if (eventDelegate == null) return false;

            foreach (var existingHandler in eventDelegate.GetInvocationList())
            {
                if (existingHandler == handler) return true;
            }

            return false;
        }

        private async void btn_kn_lai_Click(object sender, Janus.Windows.Ribbon.CommandEventArgs e)
        {
            try
            {
                bool cong1 = false;
                bool cong2 = false;

                if (!IsEventHandlerRegistered(serialPort1, "DataReceived", (SerialDataReceivedEventHandler)SerialPort_DataReceived))
                {
                    await Task.Delay(2000);
                    serialPort1.DataReceived += SerialPort_DataReceived;
                    cong1 = true;
                }
                if (!IsEventHandlerRegistered(serialPort2, "DataReceived", (SerialDataReceivedEventHandler)SerialPort_DataReceived))
                {
                    await Task.Delay(2000);
                    cong2 = true;
                    serialPort2.DataReceived += SerialPort_DataReceived;
                }
                if (cong1 && cong2)
                {
                    _Tomaulbl_ten_can(true, 1);
                    _Tomaulbl_ten_can(true, 2);
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if(Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Get 2 ports successful!", "Information!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            else
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Đăng ký lại 2 cổng thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }));
                    }

                }
                else
                {
                    if (cong1)
                    {
                        _Tomaulbl_ten_can(true, 1);
                        if (this.IsHandleCreated)
                        {
                            this.BeginInvoke(new Action(() =>
                            {
                                if (Cls.Language.GroupENG)
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Get 1 ports successful!", "Information!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                    
                                else
                                    
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Đăng ký lại 1 cổng thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }));
                        }
                    }

                    if (cong2)
                    {
                        _Tomaulbl_ten_can(true, 2);
                        if (this.IsHandleCreated)
                        {
                            this.BeginInvoke(new Action(() =>
                            {
                                if (Cls.Language.GroupENG)
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Get 2 ports successful!", "Information!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                else
                                    
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Đăng ký lại 2 cổng thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }));
                        }
                    }
                }

            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message}!", "Information!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
            }

        }

        private async void lbl_can_lai_Click(object sender, EventArgs e)
        {
            try
            {
                if(RejectMergedHistoryAction())return;
                if (gridView3.RowCount <= 0)
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if (Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"No data yet!", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            else
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chưa có dữ liệu!", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                

                        }));
                    }
                    return;
                }
                string ID = gridView3.GetFocusedRowCellValue("ID")?.ToString();
                if (string.IsNullOrWhiteSpace(ID))
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if (Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("No Weigh!", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                
                            else
                                
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chưa có cân!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }));
                    }
                    return;
                }
                string ChemicalName = gridView3.GetFocusedRowCellValue("ChemicalName")?.ToString();
                string ChemicalIDs = gridView3.GetFocusedRowCellValue("ChemicalIDs")?.ToString();
                string ChemicalID = gridView3.GetFocusedRowCellValue("ChemicalID")?.ToString();
                DialogResult result = DialogResult.No;
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.Invoke(new Action(() =>
                    {
                        if(Cls.Language.GroupENG)
                        result = Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Redo? \n" + ChemicalName + "",
                                                 "Question?",
                                                 MessageBoxButtons.YesNo,
                                                 MessageBoxIcon.Question);
                        else
                        result = Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Bạn muốn cân lại hóa chất \n" + ChemicalName + "",
                                                 "Câu hỏi?",
                                                 MessageBoxButtons.YesNo,
                                                 MessageBoxIcon.Question);
                    }));
                }

                if (result == DialogResult.Yes)
                {
                    if (await ClsExecuteSQL._Delete_Can(ID))
                    {
                        if (this.IsHandleCreated && !this.IsDisposed)
                        {
                            this.Invoke(new Action(() =>
                            {
                                if(Cls.Language.GroupENG)
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Weighing confirmed successful.!", "Information!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                else
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Xác nhận cân lại thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }));
                        }

                    }
                    ResetScaleRotationState();
                    _ToMauCan_Ban_Dau();
                    _Thong_Bao_Can(true, null);
                    _ChemicalID = ChemicalID;
                    _ChemicalIDs = ChemicalIDs;
                    timkiem();
                    await Task.Delay(1000);
                    return;
                }
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message} ", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
            finally
            {
                _ChemicalID = null;
                _ChemicalIDs = null;
            }
        }
        private void AddHoverEffect(DevExpress.XtraEditors.LabelControl lbl)
        {
            // Size originalSize = lbl.Size;
            lbl.MouseEnter += (s, e) =>
            {
                lbl.ForeColor = Color.Blue;
                lbl.BackColor = Color.FromArgb(255, 255, 192);

            };
            lbl.MouseLeave += (s, e) =>
            {
                lbl.ForeColor = Color.DarkOrchid;
                lbl.BackColor = Color.FromArgb(192, 255, 192);
            };
        }


        


        private void Weigh_Chemical_Resize(object sender, EventArgs e)
        {
            Center_pal_can_2();
            CenterForm();
            Center_lbl_thongbao();
            OnModernUiResize();
        }

        private void cbb_thoigian_SelectedIndexChanged(object sender, EventArgs e)
        {
            RebuildSecondTimes();
            timkiem();
        }

        private void cbb_ti_le_MouseHover(object sender, EventArgs e)
        {
            var cleanText = (cbb_ti_le.Text ?? string.Empty).Trim().TrimEnd('%').Trim();
            if (decimal.TryParse(cleanText, out decimal per))
            {
                decimal result = per / 100.0m;

                toolTip1.Show($"{per}% = {per} / 100 = {result}", cbb_ti_le, 30000);
            }
        }

        private void cbb_ti_le_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn phím lên/xuống (ngăn đổi item)
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn luôn phím trái/phải
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
        }

        private void cbb_ti_le_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab)
            {
                e.IsInputKey = true; // báo rằng TAB là phím input để KeyDown sẽ bắt được
            }
        }

        private void cbb_ti_le_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
        }


        private void gridView2_RowCellClick(object sender, RowCellClickEventArgs e)
        {
          
        }

        private void gridView2_DoubleClick(object sender, EventArgs e)
        {
          
        }

        private void cbb_thoigian_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn phím lên/xuống (ngăn đổi item)
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn luôn phím trái/phải
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
        }

        private void cbb_thoigian_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
        }

        private void cbb_thoigian_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab)
            {
                e.IsInputKey = true; // báo rằng TAB là phím input để KeyDown sẽ bắt được
            }
        }

        private void Weigh_Chemical_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (serialPort1 != null)
            {
                serialPort1.DataReceived -= SerialPort_DataReceived;
                if (serialPort1.IsOpen)
                    serialPort1.Close();
                serialPort1.Dispose();
                serialPort1 = null;
            }

            if (serialPort2 != null)
            {
                serialPort2.DataReceived -= SerialPort_DataReceived;
                if (serialPort2.IsOpen)
                    serialPort2.Close();
                serialPort2.Dispose();
                serialPort2 = null;
            }

            if (_scanner != null)
            {
                _scanner.OnScanCompleted -= Weigh_Chemical_ProcessQRCode;
                _scanner.Dispose();
                _scanner = null;
            }

            if (clock != null)
            {
                clock.Stop();
                clock.Tick -= Clock_Tick;
                clock.Dispose();
                clock = null;
            }

            if (timer_updateTemp != null)
            {
                timer_updateTemp.Stop();
                timer_updateTemp.Tick -= UpdateTemp_Tick;
                timer_updateTemp.Dispose();
                timer_updateTemp = null;
            }

            if (_device247 != null)
            {
                _device247.LoginReceived -= Device_LoginReceived;
                _device247.TimingAckReceived -= Device_TimingAckReceived;
                _device247.NodeDataReceived -= Device_NodeDataReceived;
                _device247 = null;
            }

            if (!SwitchUiModeRequested)
            {
                _sharedDevice247?.Stop();
                _sharedDevice247 = null;
                _sharedDeviceIp = null;
                Application.Exit();
            }
        }

        private void Weigh_Chemical_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_isExtraWeighMode && string.IsNullOrWhiteSpace(_can_xong) && _pendingInsertedScanLocks.Count > 0)
            {
                var toDelete = _pendingInsertedScanLocks.ToList();
                _pendingInsertedScanLocks.Clear();
                try
                {
                    Task.Run(() => ClsExecuteSQL._Delete_ScanLock(toDelete)).Wait(3000);
                }
                catch (Exception ex)
                {
                    WeighDiagnostics.Record("WC-SCANLOCK-DELETE-ERROR", null, "FORM_CLOSING", 0, ex.Message);
                }
            }
            _reportLoads.Invalidate();
            System.Threading.Interlocked.Increment(ref _timeLoadVersion);
            System.Threading.Interlocked.Increment(ref _loadDetailSeq);
            if (_isKeepingAwake)
                KeepAwake(false);
        }

        private void btn_time_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }



        private async void timer1_Tick(object sender, EventArgs e)
        {
            //if (_isProcessing)
            //    return;
            //try
            //{
            //    _isProcessing = true;
            //    await Data_Temp(cbb_Xuong.Text);
            //}
            //catch (Exception ex)
            //{
            //    _Thong_Bao_Can(false, ex.Message);
            //    timer1.Stop();
            //}
            //finally
            //{
            //    _isProcessing = false;
            //}
        }

        private async void btn_can_lai_Click(object sender, Janus.Windows.Ribbon.CommandEventArgs e)
        {
            try
            {
                if(RejectMergedHistoryAction())return;
                if (gridView3.RowCount <= 0)
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if(Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("No data yet!", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            
                            else
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chưa có dữ liệu!", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }));
                    }
                    return;
                }
                string ID = gridView3.GetFocusedRowCellValue("ID")?.ToString();
                if (string.IsNullOrWhiteSpace(ID))
                {
                    if (this.IsHandleCreated && !this.IsDisposed)
                    {
                        this.BeginInvoke(new Action(() =>
                        {
                            if(Cls.Language.GroupENG)
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Weigh is not found!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            
                            else
                                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chưa có cân!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }));
                    }
                    return;
                }
                string ChemicalName = gridView3.GetFocusedRowCellValue("ChemicalName")?.ToString();
                string ChemicalIDs = gridView3.GetFocusedRowCellValue("ChemicalIDs")?.ToString();
                string ChemicalID = gridView3.GetFocusedRowCellValue("ChemicalID")?.ToString();
                DialogResult result = DialogResult.No;
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.Invoke(new Action(() =>
                    {
                        if(Cls.Language.GroupENG)
                            result = Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Redo \n" + ChemicalName + "",
                                                 "Question?",
                                                 MessageBoxButtons.YesNo,
                                                 MessageBoxIcon.Question);
                        else
                            result = Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Bạn muốn cân lại hóa chất \n" + ChemicalName + "",
                                              "Câu hỏi?",
                                              MessageBoxButtons.YesNo,
                                              MessageBoxIcon.Question);
                    }));
                }

                if (result == DialogResult.Yes)
                {
                    if (await ClsExecuteSQL._Delete_Can(ID))
                    {
                        if (this.IsHandleCreated && !this.IsDisposed)
                        {
                            this.Invoke(new Action(() =>
                            {
                                if(Cls.Language.GroupENG)
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Weighing confirmed successful.!", "Information!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                else
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Xác nhận cân lại thành công!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }));
                        }

                    }
                    ResetScaleRotationState();
                    _ToMauCan_Ban_Dau();
                    _Thong_Bao_Can(true, null);
                    _ChemicalID = ChemicalID;
                    _ChemicalIDs = ChemicalIDs;
                    timkiem();
                    await Task.Delay(1000);
                    return;
                }
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message} ", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
            finally
            {
                _ChemicalID = null;
                _ChemicalIDs = null;
            }
        }

        private void cbb_Xuong_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn phím lên/xuống (ngăn đổi item)
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn luôn phím trái/phải
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
        }

        private void cbb_Xuong_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
        }

        private void cbb_Xuong_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab)
            {
                e.IsInputKey = true; // báo rằng TAB là phím input để KeyDown sẽ bắt được
            }
        }

        private void dt_tungay_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn phím lên/xuống (ngăn đổi item)
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            // Chặn luôn phím trái/phải
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
        }

        private void dt_tungay_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;
        }

        private void dt_tungay_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab)
            {
                e.IsInputKey = true; // báo rằng TAB là phím input để KeyDown sẽ bắt được
            }
        }

 
        


        private void gridControl1_Enter(object sender, EventArgs e)
        {
            gridControl3.Focus();
            //gridView3.Focus();
        }

 //AI modified: Hủy đợt cân hiện tại và đưa giao diện về trạng thái trước khi cân.
        private async Task CancelWeighingAsync()
        {
            if(_pendingCommittedSave!=null){await RefreshCommittedSaveAsync();return;}
            if(_saveAttempt!=null&&_saveAttempt.WriteStarted&&!_saveAttempt.Committed){_Thong_Bao_Can(false,"Kết quả lưu chưa xác định. Không hủy tua tạm; cần quản lý đối chiếu lịch sử trước.","WC-SAVE-UNKNOWN");return;}
            if (_cancelWeighing || IsDisposed || !IsHandleCreated)
                return;

            bool waitedForSave=!_activeSaveTask.IsCompleted;
            _cancelWeighing = true;
            btn_clear.Enabled = false;

            //AI modified: Ngừng nhận mã quét mới trong lúc hủy.
            if(_scanner!=null)_scanner.OnScanCompleted -= Weigh_Chemical_ProcessQRCode;

            try
            {
                //AI modified: Chờ các tác vụ cũ kết thúc trước khi xóa trạng thái.
                // Lệnh SQL đã gửi sẽ được chờ hoàn tất, không tự động hoàn tác.
                await _activeScanTask;
                await _activeSaveTask;
                if(_pendingCommittedSave!=null){await RefreshCommittedSaveAsync();return;}
                if(_saveAttempt!=null&&_saveAttempt.WriteStarted&&!_saveAttempt.Committed){_Thong_Bao_Can(false,"Kết quả lưu chưa xác định. Đã giữ tua tạm; cần quản lý đối chiếu lịch sử.","WC-SAVE-UNKNOWN");return;}

                if(waitedForSave&&_saveAttempt!=null&&_saveAttempt.Committed){_Thong_Bao_Can(true,"SQL đã lưu trong lúc chờ dừng. Nút Hủy không hoàn tác lượt đã lưu; kiểm tra trạng thái hiện tại trước khi cân tiếp.","WC-CANCEL-AFTER-SAVE");return;}
                if (IsDisposed || !IsHandleCreated)
                    return;

                //AI modified: Tác vụ cũ có thể đăng ký lại scanner khi kết thúc.
                if(_scanner!=null)_scanner.OnScanCompleted -= Weigh_Chemical_ProcessQRCode;

                //AI modified: Chỉ xóa các dòng QIP_Chemical_ScanLock mới vừa insert ở lượt này nếu chưa lưu đơn chất nào;
                // nếu đã lưu ít nhất 1 đơn chất (đang cân dở) thì giữ nguyên khóa.
                if (!_isExtraWeighMode && string.IsNullOrWhiteSpace(_can_xong) && _pendingInsertedScanLocks.Count > 0)
                {
                    var toDelete = _pendingInsertedScanLocks.ToList();
                    _pendingInsertedScanLocks.Clear();
                    await ClsExecuteSQL._Delete_ScanLock(toDelete);
                }
                else if (!string.IsNullOrWhiteSpace(_can_xong))
                {
                    _pendingInsertedScanLocks.Clear();
                }

                bool isAdmin = await ClsExecuteSQL._Check_Admin(_User_Can);

                if (IsDisposed || !IsHandleCreated)
                    return;

                //AI modified: Xóa các mẻ tạm của hóa chất đang hủy.
                // Không xóa các bản ghi đã lưu thành công lên SQL Server.
                if (!string.IsNullOrWhiteSpace(_SplitBatchKey))
                {
                    Database.DataLocal.Instant.DeletePartialWeights(_SplitBatchKey);
                }

                //AI modified: Reset trạng thái của đợt cân.
                _DaCoHoaChat = false;
                _Da_Can_Roi = false;
                _ChoCan = false;
                _Max_Mins = false;
                _pass = false;
                _saving = false;

                _can_xong = null;
                _SplitBatchKey = null;
                _ChemicalID = null;
                _ChemicalIDs = null;
                Ma_Hop_Chat = null;
                Cls.Info.ChemicalName = null;

                //AI modified: Xóa trạng thái chờ lấy mẻ xuống và theo dõi ổn định.
                Array.Clear(
                    _AwaitingSplitUnload, 0, _AwaitingSplitUnload.Length);

                Array.Clear(
                    _SplitZeroSince, 0, _SplitZeroSince.Length);

                Array.Clear(
                    _SplitZeroReadCount, 0, _SplitZeroReadCount.Length);

                Array.Clear(lastWeight, 0, lastWeight.Length);
                Array.Clear(lastChangeTime, 0, lastChangeTime.Length);

                _IsScaleOk.Clear();
                _IsScaleOk2.Clear();

                //AI modified: Xóa thông tin hóa chất và định mức trước khi đổi tỷ lệ.
                // _ClearTTChoCan() cũng đặt _Qty_DM về 0.
                ResetScaleRotationState();
                _ClearTTChoCan();
                _ToMauCan_Ban_Dau();

                lbl_can_luu.Text = string.Empty;
                lbl_qrc_ma_thung.Text = string.Empty;
                lbl_cho_can.Visible = false;

                _canh_lbl_chocan();

                cbb_ti_le.SelectedIndex =
                    cbb_ti_le.Items.Count > 0 ? 0 : -1;

                //AI modified: Mở lại các điều khiển để chọn đợt cân mới.
                btn_timkiem.Enabled = true;
                gridControl1.Enabled = true;
                gridControl2.Enabled = true;
                gridControl3.Enabled = true;

                cbb_thoigian.Enabled = true;
                cbb_thoigian2.Enabled = !_isExtraWeighMode;
                dt_tungay.Enabled = true;
                btn_time.Enabled = true;

                //AI modified: Tỷ lệ chỉ mở khi chọn hóa chất; xưởng theo quyền.
                cbb_ti_le.Enabled = false;
                cbb_Xuong.Enabled = isAdmin;

                progressPanel1.Visible = false;

                _Thong_Bao_Can(
                    true,
                    Cls.Language.GroupENG
                        ? "Operation cancelled. Ready for a new weighing."
                        : "Đã hủy thao tác hiện tại. Các lượt đã lưu lên hệ thống vẫn được giữ.","WC-CANCEL-READY");
                SyncModernStabilityProgress(0, 0.0, null);
                SyncModernToleranceDisplay();
                SyncModernActiveJobStrip();
                SyncModernScaleGauges();
            }
            catch (Exception ex)
            {
                //AI modified: Không báo thành công nếu chưa hủy hoàn tất.
                if (!IsDisposed && IsHandleCreated)
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(
                        "Không thể hoàn tất hủy thao tác:\n" + ex.Message,
                        "Error!",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            finally
            {
                _cancelWeighing = false;

                if (!IsDisposed && IsHandleCreated)
                {
                    btn_clear.Enabled = true;

                    //AI modified: Gỡ rồi đăng ký lại để tránh xử lý mã quét trùng.
                    if(_scanner!=null){_scanner.OnScanCompleted -= Weigh_Chemical_ProcessQRCode;
                    _scanner.OnScanCompleted += Weigh_Chemical_ProcessQRCode;}
                }
            }
        }

        private async void btn_clear_Click(object sender, Janus.Windows.Ribbon.CommandEventArgs e)
        {
                await CancelWeighingAsync();
            // try
            // {
            //     ClsExecuteSQL._Delete_ScanLock();

            // //AI modified: Gọi hàm hủy và khôi phục giao diện riêng biệt.

            //     btn_timkiem.Enabled = true;
            //     gridControl1.Enabled = true;
            //     gridControl2.Enabled = true;
            //     gridControl3.Enabled = true;
            //     cbb_thoigian.Enabled = true;
            //     dt_tungay.Enabled = true;
            //     lbl_qrc_ma_thung.Text = null;
            //     _can_xong = null;
            //     _DaCoHoaChat = false;
            //     _canh_lbl_chocan();
            //     lbl_cho_can.Visible = false;
            //     _ToMauCan_Da_Can_Xong("x", 0.000m, null);
            //     btn_time.Enabled = true;

            //     cbb_ti_le.Enabled = false;
            //     //cbb_ti_le.SelectedIndex = 0;
            //     if (await ClsExecuteSQL._Check_Admin(_User_Can))
            //     {
            //         cbb_Xuong.Enabled = true;

            //     }
            //     else
            //     {
            //         cbb_Xuong.Enabled = false;

            //     }
            //     _ChoCan = false;
            //     if(Cls.Language.GroupENG)
            //         _Thong_Bao_Can(true, "Refesh");
            //     else
            //         _Thong_Bao_Can(true, "Làm mới thành công");
                
            //     _ClearTTChoCan();
            //     _saving = false;
            //     _scanner.OnScanCompleted += this.Weigh_Chemical_ProcessQRCode;
            // }
            // catch (Exception ex)
            // {
            //     Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err: {ex.Message}", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
            // }

        }

        private void btn_chemical_not_weigh_Click(object sender, Janus.Windows.Ribbon.CommandEventArgs e)
        {
            Chemical_Not_Weigh frm_nw = new Chemical_Not_Weigh();
            frm_nw._UserID = _UserID;
            frm_nw.StartPosition = FormStartPosition.CenterScreen;
            frm_nw.ShowDialog();
            btn_timkiem.PerformClick();
        }

        private void lbl_Can1_Click(object sender, EventArgs e)
        {
           
            
        }

        private void lbl_Can2_Click(object sender, EventArgs e)
        {
           
        }

        private void lbl_ten_can1_Click(object sender, EventArgs e)
        {
        }
    }
    
}
