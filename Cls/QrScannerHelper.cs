using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Frm
{
    public class QrScannerHelper : IDisposable
    {
        private readonly Form _owner;
        private StringBuilder _rawBuffer = new StringBuilder();
        private StringBuilder _qrCodeBuffer = new StringBuilder();
        private Timer _qrTimer = new Timer();
        private Timer _antiStuckTimer = new Timer();
        private List<string> _listQrcode = new List<string>();
        private bool _scanCompleted = false;

        public event Action<string> OnScanCompleted;

        private const int WM_KEYDOWN = 0x0100;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        public const int WM_INPUT = 0x00FF;

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE { public ushort usUsagePage; public ushort usUsage; public uint dwFlags; public IntPtr hwndTarget; }
        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER { public int dwType; public int dwSize; public IntPtr hDevice; public IntPtr wParam; }
        [StructLayout(LayoutKind.Sequential)]
        public struct RAWKEYBOARD { public ushort MakeCode; public ushort Flags; public ushort Reserved; public ushort VKey; public uint Message; public uint ExtraInformation; }
        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUT { public RAWINPUTHEADER header; public RAWKEYBOARD keyboard; }

        public static class RawInputNative
        {
            [DllImport("User32.dll")] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, int uiNumDevices, int cbSize);
            [DllImport("User32.dll")] public static extern int GetRawInputData(IntPtr hRawInput, int uiCommand, IntPtr pData, ref int pcbSize, int cbSizeHeader);
        }

        [DllImport("user32.dll")]
        private static extern int ToUnicode(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags);
        [DllImport("user32.dll")]
        private static extern bool GetKeyboardState(byte[] lpKeyState);

        public QrScannerHelper(Form owner)
        {
            LoadListQrcode();
            _owner = owner;
            _qrTimer.Interval = 500;
           // _qrTimer.Interval = 800;
            _qrTimer.Tick += QrTimer_Tick;
            _antiStuckTimer.Interval = 800;
            //_antiStuckTimer.Interval = 1500;
            _antiStuckTimer.Tick += AntiStuck_Tick;
           
        }

        private void LoadListQrcode()
        {
            string[] keywords = { "Chemical Name:", "CHEMICAL NAME:", "chemical name:", "W", "w", "PK", "pk" };
            foreach (string s in keywords)
                if (!_listQrcode.Contains(s))
                    _listQrcode.Add(s);
        }

        public void RegisterRawInput(IntPtr handle)
        {
            var rid = new RAWINPUTDEVICE[1];
            rid[0].usUsagePage = 0x01;
            rid[0].usUsage = 0x06;
            rid[0].dwFlags = RIDEV_INPUTSINK;
            rid[0].hwndTarget = handle;
            if (!RawInputNative.RegisterRawInputDevices(rid, 1, Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Đăng ký RAW INPUT thất bại!", "Thông báo!", MessageBoxButtons.OKCancel, MessageBoxIcon.Error);
        }

        public void ProcessWndProc(ref Message m)
        {
            if (m.Msg != WM_INPUT) return;
            if (_scanCompleted)
                return;
            int size = 0;
            RawInputNative.GetRawInputData(m.LParam, 0x10000003, IntPtr.Zero, ref size, Marshal.SizeOf(typeof(RAWINPUTHEADER)));
            if (size <= 0) return;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (RawInputNative.GetRawInputData(m.LParam, 0x10000003, buffer, ref size, Marshal.SizeOf(typeof(RAWINPUTHEADER))) != size) return;
                RAWINPUT raw = (RAWINPUT)Marshal.PtrToStructure(buffer, typeof(RAWINPUT));
                if (raw.keyboard.Message != WM_KEYDOWN) return;

                _antiStuckTimer.Stop();
                _antiStuckTimer.Start();
                int vkey = raw.keyboard.VKey;
                ushort scan = raw.keyboard.MakeCode;

                if (vkey >= (int)Keys.F1 && vkey <= (int)Keys.F12) return;

                // Không cho TAB và BACKSPACE của súng scan làm ảnh hưởng GridView
                if (vkey == (int)Keys.Tab || vkey == (int)Keys.Back) return;

                //if (vkey == (int)Keys.Enter)
                //{
                //    _qrCodeBuffer.AppendLine(_rawBuffer.ToString());
                //    _rawBuffer.Clear();
                //    _qrTimer.Stop();
                //    _qrTimer.Start();
                //    return;
                //}
                if (vkey == (int)Keys.Enter)
                {
                    // Enter = kết thúc 1 dòng scan
                    _antiStuckTimer.Stop();

                    string line = _rawBuffer.ToString().Trim();
                    _rawBuffer.Clear();

                    if (string.IsNullOrWhiteSpace(line))
                        return;

                    _qrCodeBuffer.AppendLine(line);

                    // Gặp Chemical Name thì hoàn thành toàn bộ QR
                    if (line.IndexOf("Chemical Name:", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _scanCompleted = true;

                        string full = _qrCodeBuffer.ToString().Trim();
                        _qrCodeBuffer.Clear();

                        _qrTimer.Stop();

                        OnScanCompleted?.Invoke(full);

                        // Khóa nhận QR mới trong 300ms
                        _qrTimer.Interval = 1000;
                        _qrTimer.Start();

                        return;
                    }

                    // Chưa gặp Chemical Name thì tiếp tục chờ dòng tiếp theo
                    _qrTimer.Stop();
                    _qrTimer.Interval = 500;
                    _qrTimer.Start();

                    return;
                }
                if (vkey == (int)Keys.Space) { _rawBuffer.Append(' '); return; }
                char ch = ConvertVKeyToChar(vkey, scan);
                if (ch != '\0') _rawBuffer.Append(ch);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private void QrTimer_Tick(object sender, EventArgs e)
        {
            //_qrTimer.Stop();
            //string full = _qrCodeBuffer.ToString().Trim();
            //_qrCodeBuffer.Clear();
            //if (!_listQrcode.Any(x => full.Contains(x))) return;
            //if (!string.IsNullOrEmpty(full))
            //    OnScanCompleted?.Invoke(full);
            _qrTimer.Stop();

            // Nếu vừa hoàn thành 1 mã QR
            // thì chỉ mở khóa để quét mã tiếp theo
            if (_scanCompleted)
            {
                _scanCompleted = false;

                _qrCodeBuffer.Clear();
                _rawBuffer.Clear();

                // QR tiếp theo quay lại thời gian chờ mặc định
                _qrTimer.Interval = 500;

                return;
            }

            string full = _qrCodeBuffer.ToString().Trim();
            _qrCodeBuffer.Clear();

            if (string.IsNullOrWhiteSpace(full))
                return;

            if (!_listQrcode.Any(x => full.Contains(x)))
            {
                //if (_owner is Weigh_Chemical form)
                //{
                //    form._Thong_Bao_Can(false, $"Qrcode not default: ({full})");
                //}
                return;
            }
         

            if (!string.IsNullOrEmpty(full))
                OnScanCompleted?.Invoke(full);
        }

        private void AntiStuck_Tick(object sender, EventArgs e)
        {
            _antiStuckTimer.Stop();
            _rawBuffer.Clear();

        }

        private char ConvertVKeyToChar(int vkey, int scanCode)
        {
            try
            {
                byte[] keyboardState = new byte[256];
                GetKeyboardState(keyboardState);
                StringBuilder buffer = new StringBuilder(2);
                int result = ToUnicode((uint)vkey, (uint)scanCode, keyboardState, buffer, buffer.Capacity, 0);
                return result > 0 ? buffer[0] : '\0';
            }
            catch { return '\0'; }
        }

        public void Dispose()
        {
            _qrTimer?.Dispose();
            _antiStuckTimer?.Dispose();
        }
    }
}
