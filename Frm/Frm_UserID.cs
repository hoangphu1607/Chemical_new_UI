using Authority;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Weigh_Chemical_LVL.Cls;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Frm_UserID : Form
    {
        public string _LaunchUsername { get; set; }
        public Frm_UserID()
        {
            InitializeComponent();
            _LaunchUsername = Program.LaunchUsername;
            this.KeyPreview = true;
            //this.TopMost = true;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;/// k cho keo dan form 
            StartPosition = FormStartPosition.CenterScreen;
            //  this.Version = GetAppVersion();
            //cbb_fac.SelectedIndex = 0;

            string filePath = Path.Combine(Application.StartupPath, "version.txt");

            var fileinfo = new FileInfo(filePath);
            if (fileinfo.Exists)
                fileinfo.Delete();


            File.WriteAllText(filePath, Application.ProductVersion);
            label1.Text = $"Version: {Application.ProductVersion}";

            InitializeDualShellLoginUi();
        }
        public string UserID { get; set; }
        public string Version { get; set; }
        public string Version_New { get; set; }
        public string Fac { get; set; }
        //string Pass = "50589_LEDIEP_ITSOFT";
        Cls.ClsExecuteSQL ClsExecuteSQL = new Cls.ClsExecuteSQL();
        //public async Task<string> _version_new()
        //{
        //    return await ClsExecuteSQL._vsr_new();
        //}
        //public string GetAppVersion()
        //{
        //    string exePath = Application.ExecutablePath;
        //    var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);
        //    return info.ProductVersion;
        //}
        DirectoryInfo GetServerDebug( string path)
        {
            DirectoryInfo directoryInfo = new DirectoryInfo(path);

            // Lấy danh sách các thư mục con và sắp xếp giảm dần theo thời gian sửa đổi
            DirectoryInfo latestFolder = directoryInfo.GetDirectories().Where(r=>!r.Name.StartsWith("Up"))
                .OrderByDescending(d => d.LastWriteTime)
                .FirstOrDefault();

            if (latestFolder != null)
            {


                return latestFolder;

            }
            else return null;

        }
        string WorkingDriveShare(string Folder_Chemical, string FolderShare)
        {           
            var text = "";
            try
            {

                var server = GetServerDebug(Folder_Chemical);

                var pathfiles = new FileInfo(Path.Combine(server.FullName, "Notification.txt"));

                if (!pathfiles.Exists)
                    File.WriteAllText(pathfiles.FullName, "");
                else text = File.ReadAllText(pathfiles.FullName);


                //cap nhat updateapp

                var upgrade_folder_server= new DirectoryInfo(Path.Combine(Directory.GetParent(server.FullName).FullName, "UpgradeApp"));


                var startup_folder_local = new DirectoryInfo(Path.Combine(Directory.GetParent(Application.StartupPath).FullName, "UpgradeApp"));


                if (upgrade_folder_server.Exists && new FileInfo(Path.Combine(upgrade_folder_server.FullName, "version.txt")).Exists)
                {
                    var txt_arr_version_server = File.ReadAllText(Path.Combine(upgrade_folder_server.FullName, "version.txt")).Split('\n');
                    


                    Version ver1 = new Version(txt_arr_version_server[0]);

                    if (startup_folder_local.Exists)
                    {
                        if (new FileInfo(Path.Combine(startup_folder_local.FullName, "version.txt")).Exists)
                        {
                            var txt_arr_version_local = File.ReadAllText(Path.Combine(startup_folder_local.FullName, "version.txt")).Split('\n');
                            
                            Version ver2 = new Version(txt_arr_version_local[0]);

                            if (ver1 > ver2)
                            {
                                foreach (var file in upgrade_folder_server.GetFiles())
                                {

                                    File.Copy(file.FullName, Path.Combine(startup_folder_local.FullName, file.Name), true);
                                }
                            }
                        }
                        else // khong tim thay file version local
                        {
                            foreach (var file in upgrade_folder_server.GetFiles())
                            {

                                File.Copy(file.FullName, Path.Combine(startup_folder_local.FullName, file.Name), true);
                            }
                        }
                    }
                    else // khong tim thay folder upgrade
                    {
                        startup_folder_local.Create();
                        foreach (var file in upgrade_folder_server.GetFiles())
                        {
                            File.Copy(file.FullName, Path.Combine(startup_folder_local.FullName, file.Name), true);
                        }
                    }
                }
            }
            catch (Exception xx)
            {

                throw xx;
                
            }
            return text;
        }
      
        async Task< string> CheckThongBao()
        {
            string text = "";
            Info.CurrentFactory = this.cbb_fac.Text == "LVL" ? Info.Factory.LVL :
                                  this.cbb_fac.Text == "LHG" ? Info.Factory.LHG :
                                  this.cbb_fac.Text == "POL" ? Info.Factory.POL :
                                  this.cbb_fac.Text == "LYV" ? Info.Factory.LYV :
                                  this.cbb_fac.Text == "JAZ" ? Info.Factory.JAZ :
                                  this.cbb_fac.Text == "JZS" ? Info.Factory.JZS : Info.Factory.LYY;
            await Task.Run(new Action(() =>
            {
                try
                {
                    switch (Cls.Info.CurrentFactory)
                    {
                        case Info.Factory.LHG:
                            string server_LHG = @"\\192.168.30.1\qc erp\ERP Team\File\CAN HOA CHAT\WeightChemical";
                            
                            string folder_share_HG = @"\\192.168.30.1\qc erp";
                            if (PingHost())
                            {

                                try
                                {
                                    if (new DirectoryInfo(folder_share_HG).Exists) //has network
                                    {
                                        text = WorkingDriveShare(server_LHG, folder_share_HG);
                                    }
                                    else
                                    {
                                        var credentialsHG = new NetworkCredential("user", "lgh@123");

                                        using (new NetworkConnection(folder_share_HG, credentialsHG))
                                        {
                                            text = WorkingDriveShare(server_LHG, folder_share_HG);
                                        }
                                    }

                                }
                                catch (Exception xx)
                                {
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"CheckThongBao => {Cls.Info.CurrentFactory}:\n{xx}");
                                }

                            }
                         

                            break;
                        case Info.Factory.LVL:
                            string server_LVL = @"\\192.168.60.6\tyxuan2\ERP Tool\ChemicalWeight";
                            string folderShare = @"\\192.168.60.6\tyxuan2\";
                            var _idvl = @"tyxuan2\86029";
                            var _passvl = @"Tin@42025";

                            if(PingHost())
                                try
                                {
                                    if (new DirectoryInfo(folderShare).Exists) //has network
                                    {
                                        text = WorkingDriveShare(server_LVL, folderShare);
                                    }
                                    else
                                    {
                                        var credentialsHG = new NetworkCredential(_idvl, _passvl);

                                        using (new NetworkConnection(folderShare, credentialsHG))
                                        {
                                            text = WorkingDriveShare(server_LVL, folderShare);
                                        }
                                    }

                                }
                                catch (Exception xx)
                                {
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"CheckThongBao => {Cls.Info.CurrentFactory}:\n{xx}");

                                }


                            break;
                        case Info.Factory.JZS:

                            string server_JZS = @"\\192.168.211.2\WeightChemical";
                            var _id = "BPM_JZS";
                            var _pass = "Jiazhi@2025";
                            if(PingHost())
                                try
                                {
                                    if (new DirectoryInfo(server_JZS).Exists) //has network
                                    {
                                        text = WorkingDriveShare(server_JZS, server_JZS);
                                    }
                                    else
                                    {
                                        var credentialsHG = new NetworkCredential(_id, _pass);

                                        using (new NetworkConnection(server_JZS, credentialsHG))
                                        {
                                            text = WorkingDriveShare(server_JZS, server_JZS);
                                        }
                                    }

                                }
                                catch (Exception xx)
                                {
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"CheckThongBao => {Cls.Info.CurrentFactory}:\n{xx}");

                                }


                            break;
                        case Info.Factory.JAZ:


                        case Info.Factory.POL:

                        case Info.Factory.LYV:

                        case Info.Factory.LYY:

                        default:
                            break;
                    }
                }
                catch (Exception xx)
                {

                    text = xx.Message;
                }

                
            }));
            return text;
        }
        bool PingHost()
        {
            try
            {
                // var ip = Cls.Info.CurrentFactory == Info.Factory.LHG ? "192.168.30.1" : Cls.Info.CurrentFactory ==Info.Factory.LVL ? "192.168.60.6" : "192.168.211.2";
                var ip = "";
                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.LHG:
                        ip = @"192.168.30.1";
                        break;
                    case Info.Factory.LVL:
                        ip = @"192.168.60.6";
                        break;
                    case Info.Factory.JAZ:
                        ip = @"192.168.211.1";
                        break;
                    case Info.Factory.JZS:
                        ip = "192.168.211.1";
                        break;
                    case Info.Factory.POL:
                        break;
                    case Info.Factory.LYV:
                        break;
                    case Info.Factory.LYY:
                        break;
                    default:
                        break;
                }
                Ping ping = new Ping();
                PingReply reply = ping.Send(ip, 1000);

                return reply.Status == IPStatus.Success;
            }
            catch
            {
                return false;
            }
        }

        private async void txt_user_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar != (char)Keys.Enter)
                return;
            try
            {
                if (e.KeyChar == Convert.ToChar(Keys.Enter))
                {

                    var txt = await CheckThongBao();

                    if (!string.IsNullOrEmpty(txt.Split(';')[0]))
                    {

                        if (txt.Split(';').Length > 1)
                        {
                            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(txt.Split(';')[0], "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        else Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(txt.Split(';')[0], "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }

                    txt_user.Enabled = false;
                    if (!string.IsNullOrWhiteSpace(txt_user.Text.Trim()))
                    {
                        if(txt_user.Text == "LHG68712" || txt_user.Text == "LVL86029" && txt_user.Text != "LVL86230")
                        {
                            this.DialogResult = DialogResult.OK;
                          Info.User=  this.UserID = txt_user.Text;
                           
                            this.Fac = cbb_fac.Text;// gửi UserID ra ngoài
                            Info.CurrentFactory = this.Fac == "LVL" ? Info.Factory.LVL :
                                                  this.Fac == "LHG" ? Info.Factory.LHG :
                                                  this.Fac == "LYY" ? Info.Factory.LYY :
                                                  this.Fac == "LYV" ? Info.Factory.LYV :
                                                  this.Fac == "JAZ" ? Info.Factory.JAZ :
                                                  this.Fac == "JZS" ? Info.Factory.JZS :
                                                  this.Fac == "LYY" ? Info.Factory.LYY :
                                                  Info.Factory.POL;
                                                       

                            // this.Version = GetAppVersion();
                            this.Close();
                        }
                        else
                        {
                            if (await new Cls.ClsExecuteSQL()._Check_UserID(txt_user.Text))
                            {

                               
                                this.DialogResult = DialogResult.OK;
                                Info.User= this.UserID = txt_user.Text;

                                this.Fac = cbb_fac.Text;// gửi UserID ra ngoài
                                                        // this.Version = GetAppVersion();

                                Info.CurrentFactory = this.Fac == "LVL" ? Info.Factory.LVL :
                         this.Fac == "LHG" ? Info.Factory.LHG :
                         this.Fac == "LYY" ? Info.Factory.LYY :
                         this.Fac == "LYV" ? Info.Factory.LYV :
                          this.Fac == "JAZ" ? Info.Factory.JAZ :
                           this.Fac == "JZS" ? Info.Factory.JZS :
                           this.Fac == "LYY" ? Info.Factory.LYY :
                           Info.Factory.POL;

                                this.Close();
                            }
                            else
                            {
                                if(Cls.Language.GroupENG)

                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("ID Card is not exist ", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                else
                                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Số thẻ không đúng hoặc đã nghỉ ", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);

                            }
                        }
                      
                    }
                }
            }
            catch (Exception ex)
            {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Err txt_user_KeyPress:\n" + ex.Message, "Message!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                return;
            }
            finally
            {
                txt_user.Text = null;
                txt_user.Enabled = true;
                txt_user.Focus();

            }
        }

        private async void Frm_UserID_KeyDown(object sender, KeyEventArgs e)
        {
          
        }

  

        private async void Frm_UserID_Load(object sender, EventArgs e)
        {
            //var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;

            //string fullVersion = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";

            //if (!string.IsNullOrWhiteSpace(cbb_fac.Text))
            //{
            //    Cls_String_Connect.Factory = cbb_fac.Text;
            //    Cls_String_Connect.Connection();
            //}
            //else
            //{
            //    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Không có nhà máy!", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error);

            //}
            //this.Version_New = await _version_new();
            if (!string.IsNullOrEmpty(Weigh_Chemical_LVL.Properties.Settings.Default.DefaultFactory))
            {
                if (cbb_fac.Items.Contains(Weigh_Chemical_LVL.Properties.Settings.Default.DefaultFactory))
                    cbb_fac.SelectedItem = Weigh_Chemical_LVL.Properties.Settings.Default.DefaultFactory;
            }

            SyncModernLoginFactoryState();
        }

        private async void _check_Protocol(string _AccountID)
        {
            try
            {
                string manv = string.Empty;
               
                // Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(_AccountID);
                if (!await new Cls.ClsExecuteSQL()._check_acc(_AccountID))
                {
                    if (cbb_fac.Text == "LYY")
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"This AccountID: {_AccountID} do not ", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    else 
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Tài khoản AccountID {_AccountID} chưa đăng ký ứng dụng Weigh Chemical trên lAI YIH ALADDIN", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                // tìm xem có tk trên ứng dụng  
                DataTable dt = await new Cls.ClsExecuteSQL().tim_AccountActual(_AccountID);
                if (dt.Rows.Count > 0)
                {
                    manv = dt.Rows[0]["AccountActual"].ToString();

                }
                else
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Tài khoản AccountActual {_AccountID} chưa đăng ký ứng dụng Weigh Chemical trên lAI YIH ALADDIN", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // tìm xem có tên trên ứng dụng  K 

                DataTable dtname = await new Cls.ClsExecuteSQL()._tim_user_tren_Weigh_Chemical(manv);
                if (dtname.Rows.Count > 0)
                {
                    manv = dtname.Rows[0]["UserID"].ToString();
                }
                else
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Tài khoản AccountActual {_AccountID} chưa có phần quyền trên ứng dụng Weigh Chemical", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!string.IsNullOrWhiteSpace(manv))
                {
                    this.DialogResult = DialogResult.OK;
                    this.UserID = manv;
                    this.Fac = cbb_fac.Text;// gửi UserID ra ngoài
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err {ex.Message}", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {

            }

        }

        private void Frm_UserID_Shown(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_LaunchUsername))
            {
                BeginInvoke(new Action(() =>
                {
                    _check_Protocol(_LaunchUsername);
                }));
            }
        }

        private  void btn_Face_Click(object sender, EventArgs e)
        {
            try
            {                
                CameraID.Program.FaceRecognized += Program_FaceRecognized;

                try
                {
                    CameraID.Program.ShowFormMain(cbb_fac.Text, this);
                }
                finally
                {
                    CameraID.Program.FaceRecognized -= Program_FaceRecognized;
                }
            }
            catch (Exception ex)
            {
                if (cbb_fac.Text == "LYY")
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err{ex.Message}", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else { Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show($"Err{ex.Message}", "Lỗi!", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                
            }
        }

        private void Program_FaceRecognized(string maThe)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => Program_FaceRecognized(maThe)));
                return;
            }

            txt_user.Text = maThe;
           

            if (!string.IsNullOrEmpty(txt_user.Text))
            {
                BeginInvoke(new Action(() =>
                {
                    txt_user.Focus();
                    KeyPressEventArgs args = new KeyPressEventArgs((char)Keys.Enter);

                    txt_user_KeyPress(txt_user, args);

                }));
            }
        }

        private  void cbb_fac_SelectedIndexChanged(object sender, EventArgs e)
        {


            if (!string.IsNullOrWhiteSpace(cbb_fac.Text))
            {
                if (cbb_fac.Text == "LYY" || cbb_fac.Text == "POL") 
                {
                    labelControl1.Text = "ID CARD";
                    labelControl3.Text = "FACTORY";
                }
                else { labelControl1.Text = "SỐ THẺ"; labelControl3.Text = "NHÀ MÁY"; }

                if (!Cls.Cls_String_Connect.string_Connect(cbb_fac.Text))
                {
                    btn_Face.Enabled = false;
                    txt_user.Enabled = false;

                    if (cbb_fac.Text == "LYY" || cbb_fac.Text =="POL")
                    {
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("This is not supported! (string_Connect).", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    else { Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Không có nhà máy này! (string_Connect).", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                    

                }
                else
                {
                    Fac = cbb_fac.Text;
                    //this.Version_New = await _version_new();
                    btn_Face.Enabled = true;
                    txt_user.Enabled = true;
                }

                SyncModernLoginFactoryState();
            }
            else
            {
                if (cbb_fac.Text == "LYY" || cbb_fac.Text == "POL")
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("This is not supported! (string_Connect).", "Warning!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else { Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Không có nhà máy này! (string_Connect).", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                Application.Exit();
            }
        }

        private void Frm_UserID_FormClosing(object sender, FormClosingEventArgs e)
        {
            string fac = cbb_fac.Text;

            if (Weigh_Chemical_LVL.Properties.Settings.Default.DefaultFactory != fac)
            {
                Weigh_Chemical_LVL.Properties.Settings.Default.DefaultFactory = fac;
                Weigh_Chemical_LVL.Properties.Settings.Default.Save();
            }
        }
    }
}
