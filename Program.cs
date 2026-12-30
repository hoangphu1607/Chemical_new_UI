using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SQLitePCL;
namespace Weigh_Chemical_LVL
{
    public static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        /// 
        public static string LaunchUsername { get; set; }
        public static string LaunchPassword { get; set; }
        public static string Factory { get; private set; }
        public static string UserID { get; private set; }
        [STAThread]

        static void Main(string[] args)
        {
            try
            {
                Batteries_V2.Init();

                if (!AppInstanceHelper.EnsureSingleInstance())
                    return;
                if (args.Length >= 2)
                {
                    LaunchUsername = args[0];
                    LaunchPassword = args[1];
                }
                else if (args.Length == 1)
                {
                    LaunchUsername = args[0];
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Cls.UiPreferenceStore.Load();
                // Application.Run(new Frm.Weigh_Chemical());
                //Application.Run(new Frm.Frm_UserID());

                var login = new Frm.Frm_UserID();

                if (login.ShowDialog() == DialogResult.OK)
                {
                    //string userId = login.Tag?.ToString();
                    string userId = login.UserID;
                    UserID = userId;
                    //string ver = login.Version;
                    //string ver_new = login.Version_New;
                    string fac = login.Fac;
                    Factory = fac;

                    bool switchRequested;
                    do
                    {
                        switchRequested = false;
                        using (var main = new Frm.Weigh_Chemical())
                        {
                            main._UserID = userId;
                            //main._Version = ver;
                            //main._Version_New = ver_new;
                            main._Fac = fac;
                            Application.Run(main);
                            switchRequested = main.SwitchUiModeRequested;
                        }
                    } while (switchRequested);
                }

            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err:{ex.Message}", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

        }

        public static DialogResult ShowMain_LVL(string factory, string userid, Form owner)
        {
            if (string.IsNullOrEmpty(factory))
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Thiếu tham số Factory, UserID!", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);

                return DialogResult.Cancel;
            }
            Cls.Cls_String_Connect.string_Connect(factory);
            DialogResult result = DialogResult.Cancel;
            bool switchRequested;
            do
            {
                switchRequested = false;
                using (var frm = new Frm.Weigh_Chemical())
                {
                    frm.StartPosition = FormStartPosition.CenterScreen;
                    frm._UserID = userid.ToUpper();
                    frm._Fac = factory.ToUpper();
                    result = frm.ShowDialog(owner);
                    switchRequested = frm.SwitchUiModeRequested;
                }
            } while (switchRequested);
            return result;
        }

        public static class AppInstanceHelper
        {
            private static Mutex _mutex;

            public static bool EnsureSingleInstance()
            {
                string exeName = Process.GetCurrentProcess().ProcessName;
                bool createdNew;
                _mutex = new Mutex(true, $"Global\\{exeName}", out createdNew);
                if (!createdNew)
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Ứng dụng \"{exeName}\" đang chạy!\nVui lòng không mở thêm.",
                                    "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                Application.ApplicationExit += (s, e) =>
                {
                    try { _mutex?.ReleaseMutex(); } catch { }
                };
                return true;
            }
        }
    }
}
