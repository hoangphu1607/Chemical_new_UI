using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Weigh_Chemical
    {
        private sealed class ScanAttempt
        {
            public readonly string Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            public readonly Stopwatch Clock = Stopwatch.StartNew();
            public string Phase = "CHECK_INPUT";
            public bool Failed;
        }
        private ScanAttempt _scanAttempt;
        private Timer _scanWaitTimer;

        private string ScanRemark(string message, string code)
        {
            return WeighDiagnostics.Tag(message, code, _scanAttempt?.Id, "ProcessQRCodeAsync", 0);
        }

        private void SetScanPhase(string phase)
        {
            if (_scanAttempt == null) return;
            _scanAttempt.Phase = phase;
            progressPanel1.Description = ScanRemark("Đang xử lý mã quét: " + phase, "WC-SCAN-WAIT");
            WeighDiagnostics.Record("WC-SCAN-PHASE", _scanAttempt.Id, phase, _scanAttempt.Clock.ElapsedMilliseconds, null);
        }

        private async Task ProcessTrackedScanAsync(string qr)
        {
            var scan = new ScanAttempt();
            _scanAttempt = scan;
            string description = progressPanel1.Description;
            using (var monitor = new Timer { Interval = 15000 })
            {
                _scanWaitTimer = monitor;
                monitor.Tick += (sender, args) =>
                {
                    if (scan.Phase == "USER_INPUT") return;
                    monitor.Stop();
                    string message = Cls.Language.GroupENG
                        ? "Still processing the scan at " + scan.Phase + ". No weighing has started. Wait for the result; do not restart or rescan repeatedly."
                        : "Đang chờ xử lý mã quét tại " + scan.Phase + ". Chưa bắt đầu cân. Chờ kết quả; không tắt app hoặc quét liên tục. Gửi ảnh mã này nếu vẫn chờ lâu.";
                    _Thong_Bao_Can(false, ScanRemark(message, "WC-SCAN-SLOW"));
                    WeighDiagnostics.Record("WC-SCAN-SLOW", scan.Id, scan.Phase, scan.Clock.ElapsedMilliseconds, null);
                };
                try
                {
                    SetScanPhase("CHECK_INPUT");
                    monitor.Start();
                    await ProcessQRCodeAsync(qr);
                }
                finally
                {
                    monitor.Stop();
                    _scanWaitTimer = null;
                    if (!IsDisposed) { progressPanel1.Visible = false; progressPanel1.Description = description; }
                    WeighDiagnostics.Record("WC-SCAN-END", scan.Id, scan.Failed ? "FAILED_" + scan.Phase : "FINISHED_" + scan.Phase, scan.Clock.ElapsedMilliseconds, null);
                    _scanAttempt = null;
                }
            }
        }

        private void ReportScanFailure(Exception error, string source)
        {
            if (_scanAttempt != null) _scanAttempt.Failed = true;
            string phase = _scanAttempt?.Phase ?? source;
            string message = ScanRemark("Không xử lý được mã quét tại " + phase + ".\n" + error.Message, "WC-SCAN-ERROR");
            string singleLine = ScanRemark("Lỗi quét (" + phase + "): " + (error.Message ?? "").Replace("\r", " ").Replace("\n", " "), "WC-SCAN-ERROR");
            WeighDiagnostics.Record("WC-SCAN-ERROR", _scanAttempt?.Id, phase, _scanAttempt?.Clock.ElapsedMilliseconds ?? 0, error.Message);
            _Thong_Bao_Can(false, singleLine, "WC-SCAN-ERROR");
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(async () =>
                {
                    await Task.Delay(350);
                    if (!IsDisposed)
                        DiagnosticMessageBox.Show(message, "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }));
        }
    }
}
