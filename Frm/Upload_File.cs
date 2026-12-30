using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Frm
{
    public partial class Upload_File : Form
    {
        public Upload_File()
        {
            InitializeComponent();
            StartPosition = FormStartPosition.CenterScreen;
        }
        Cls.ClsExecuteSQL ClsExecuteSQL = new Cls.ClsExecuteSQL();
        OpenFileDialog choofdlog = new OpenFileDialog();
        public string _manv;
        private string FileName1;
        public string Versions;
        private async void LoadDsFile()
        {
            gridControl1.DataSource = null;

            var dt = await ClsExecuteSQL.DanhSachFielSystem();

            gridControl1.DataSource = dt;
        }
        private void btn_TimFile_Click(object sender, EventArgs e)
        {
            LoadDsFile();
        }

        private void btn_ChonFile_Click(object sender, EventArgs e)
        {
            choofdlog.Filter = "All Files (*.*)|*.*";
            choofdlog.FilterIndex = 1;
            choofdlog.Multiselect = false;
            if (choofdlog.ShowDialog() == DialogResult.OK)
            {
                txt_duongdan.Text = choofdlog.FileName;
                FileName1 = choofdlog.SafeFileName;
            }
            else
            {
                txt_duongdan.Text = "";
            }
        }

        private async void btn_Upload_Click(object sender, EventArgs e)
        {
            try
            {
                if (txt_duongdan.Text == "")
                {
                    Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Chọn File Upload!", "Select file!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                var dir = new DirectoryInfo(Path.GetDirectoryName(choofdlog.FileName));
                FileInfo[] files = dir.GetFiles(choofdlog.SafeFileName);
                FileInfo file = files[0];
                string version = file.LastWriteTime.ToString("yyyyMMddHHmmss");
                if (!await ClsExecuteSQL.UploadFile(txt_duongdan.Text, version, FileName1, _manv, Versions))
                    return;
                LoadDsFile();
                txt_duongdan.Clear();
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Upload File Thành Công", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                txt_duongdan.Clear();
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Error: \n " + ex.Message + "", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return;
            }
        }

        private async void btn_Xoa_Click(object sender, EventArgs e)
        {
            if (gridView1.RowCount <= 0)
                return;
            bool check = false;
            int sodong = 0;
            DataTable dataTable = (DataTable)gridControl1.DataSource;
            foreach (DataRow row in dataTable.Rows)
            {
                if (Convert.ToBoolean(row["Chon"]))
                {
                    if (Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Bạn muốn xóa ID: " + row["ID"].ToString() + ",FileName: " + row["UpdateFile"].ToString() + "", "Câu hỏi?", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                        return;
                    if (!await ClsExecuteSQL.DeleteFileSystem(Convert.ToInt16(row["ID"].ToString()), row["UpdateFile"].ToString()))
                        return;
                    sodong++;
                    check = true;
                }
            }
            if (!check)
            {
                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Cảnh báo: \nChưa có dòng nào được chọn để xóa", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            LoadDsFile();
            Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Xóa thành công! \nTổng dòng " + sodong + "", "Thông báo!", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
