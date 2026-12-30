using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Weigh_Chemical.Frm
{

    public class BaseRaw : Form
    {

        StringBuilder rawBuffer = new StringBuilder();
        private StringBuilder qrCodeBuffer = new StringBuilder();
        private Timer qrTimer = new Timer();
        protected event Action<string> OnScanCompleted;
        private Timer antiStuckTimer = new Timer();
        private List<string> List_Qrcode = new List<string>();

        public BaseRaw()
        {
            qrTimer.Interval = 500;
            qrTimer.Tick += qrTimer_Tick;
            antiStuckTimer.Interval = 800;
            antiStuckTimer.Tick += AntiStuck_Tick;
            LoadList_Qrcode();
        }
        private const int RID_INPUT = 0x10000003;
        private const int WM_KEYDOWN = 0x0100;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const int WM_INPUT = 0x00FF;

        //================= STRUCT WINAPI =================\\

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER
        {
            public int dwType;
            public int dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWKEYBOARD
        {
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUT
        {
            public RAWINPUTHEADER header;
            public RAWKEYBOARD keyboard;
        }
        // ================================================== \\
        public static class RawInputNative
        {
            [DllImport("User32.dll")]
            public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, int uiNumDevices, int cbSize);

            [DllImport("User32.dll")]
            public static extern int GetRawInputData(IntPtr hRawInput, int uiCommand, IntPtr pData, ref int pcbSize, int cbSizeHeader);
        }

        [DllImport("user32.dll")]
        private static extern int ToUnicode(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags);

        [DllImport("user32.dll")]
        private static extern bool GetKeyboardState(byte[] lpKeyState);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RAWINPUTDEVICE[] rid = new RAWINPUTDEVICE[1];
            rid[0].usUsagePage = 0x01;   // Generic Desktop Controls
            rid[0].usUsage = 0x06;       // Keyboard
            rid[0].dwFlags = RIDEV_INPUTSINK;   // nhận phím dù KHÔNG FOCUS
            rid[0].hwndTarget = this.Handle;

            bool result = RawInputNative.RegisterRawInputDevices(rid, 1, Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
            if (!result)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Đăng ký RAW INPUT thất bại!", "Thông báo!", MessageBoxButtons.OKCancel, MessageBoxIcon.Error);

                    }));
                }
            }
        }
        private void LoadList_Qrcode()
        {
            string[] keywords = { "Chemical Name:", "CHEMICAL NAME:", "chemical name:" ,"W", "w","PK", "pk" };

            foreach (string s in keywords)
            {
                if (!List_Qrcode.Contains(s))
                    List_Qrcode.Add(s);
            }

        }
        private void qrTimer_Tick(object sender, EventArgs e)
        {
            qrTimer.Stop();
            string full = qrCodeBuffer.ToString().Trim();
            qrCodeBuffer.Clear();

            if (!List_Qrcode.Any(x => full.Contains(x)))
                return;

            if (!string.IsNullOrEmpty(full))
                OnScanCompleted?.Invoke(full);

        }
        private void AntiStuck_Tick(object sender, EventArgs e)
        {
            antiStuckTimer.Stop();

            if (rawBuffer.Length > 0)
            {
                rawBuffer.Clear();     // XÓA CHUỖI GÕ quá thời gian
            }
        }

        protected override void WndProc(ref Message m)
        {

            if (m.Msg == WM_INPUT)
            {
                int size = 0;
                RawInputNative.GetRawInputData(m.LParam, 0x10000003, IntPtr.Zero, ref size, Marshal.SizeOf(typeof(RAWINPUTHEADER)));

                if (size > 0)
                {
                    IntPtr buffer = Marshal.AllocHGlobal(size);
                    try
                    {
                        if (RawInputNative.GetRawInputData(m.LParam, 0x10000003, buffer, ref size, Marshal.SizeOf(typeof(RAWINPUTHEADER))) == size)
                        {
                            RAWINPUT raw = (RAWINPUT)Marshal.PtrToStructure(buffer, typeof(RAWINPUT));


                            if (raw.keyboard.Message == WM_KEYDOWN)
                            {
                                antiStuckTimer.Stop();
                                antiStuckTimer.Start();
                                int vkey = raw.keyboard.VKey;
                                ushort scan = raw.keyboard.MakeCode;

                                // Bỏ phím F1-F12
                                if (vkey >= (int)Keys.F1 && vkey <= (int)Keys.F12)
                                    return;

                                // ENTER = kết thúc 1 dòng, đưa vào buffer lớn
                                if (vkey == (int)Keys.Enter)
                                {
                                    string qr = rawBuffer.ToString();
                                    rawBuffer.Clear();
                                    qrCodeBuffer.AppendLine(qr);

                                    // Reset timer để chờ dòng tiếp theo
                                    qrTimer.Stop();
                                    qrTimer.Start();
                                    return;
                                }
                                // SPACE
                                if (vkey == (int)Keys.Space)
                                {
                                    rawBuffer.Append(' ');
                                    return;
                                }

                                char ch = ConvertVKeyToChar(vkey, scan);
                                if (ch != '\0')
                                    rawBuffer.Append(ch);

                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
            }
            base.WndProc(ref m);


        }

        private char ConvertVKeyToChar(int vkey, int scanCode)
        {
            try
            {
                byte[] keyboardState = new byte[256];
                GetKeyboardState(keyboardState);

                StringBuilder buffer = new StringBuilder(2);

                int result = ToUnicode((uint)vkey, (uint)scanCode, keyboardState, buffer, buffer.Capacity, 0);

                if (result > 0)
                    return buffer[0];

                return '\0';
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err ConvertVKeyToChar:\n" + ex.Message + "", "Thông Báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return '\0';
            }
        }
    }
}
