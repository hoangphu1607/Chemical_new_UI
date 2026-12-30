namespace Weigh_Chemical_LVL.Frm
{
    partial class Frm_UserID
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Frm_UserID));
            this.labelControl1 = new DevExpress.XtraEditors.LabelControl();
            this.txt_user = new DevExpress.XtraEditors.TextEdit();
            this.btn_Face = new DevExpress.XtraEditors.SimpleButton();
            this.labelControl3 = new DevExpress.XtraEditors.LabelControl();
            this.cbb_fac = new System.Windows.Forms.ComboBox();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.label1 = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.txt_user.Properties)).BeginInit();
            this.tableLayoutPanel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // labelControl1
            // 
            this.labelControl1.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.labelControl1.Appearance.Font = new System.Drawing.Font("Segoe UI", 18F, System.Drawing.FontStyle.Bold);
            this.labelControl1.Appearance.ForeColor = System.Drawing.Color.DarkSlateGray;
            this.labelControl1.Appearance.Options.UseFont = true;
            this.labelControl1.Appearance.Options.UseForeColor = true;
            this.labelControl1.Location = new System.Drawing.Point(8, 12);
            this.labelControl1.Name = "labelControl1";
            this.labelControl1.Size = new System.Drawing.Size(78, 32);
            this.labelControl1.TabIndex = 0;
            this.labelControl1.Text = "Số thẻ:";
            // 
            // txt_user
            // 
            this.txt_user.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.txt_user.EditValue = "";
            this.txt_user.Location = new System.Drawing.Point(142, 13);
            this.txt_user.Name = "txt_user";
            this.txt_user.Properties.Appearance.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(255)))), ((int)(((byte)(192)))));
            this.txt_user.Properties.Appearance.Font = new System.Drawing.Font("Tahoma", 20F);
            this.txt_user.Properties.Appearance.Options.UseBackColor = true;
            this.txt_user.Properties.Appearance.Options.UseFont = true;
            this.txt_user.Size = new System.Drawing.Size(156, 40);
            this.txt_user.TabIndex = 1;
            this.txt_user.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txt_user_KeyPress);
            // 
            // btn_Face
            // 
            this.btn_Face.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btn_Face.Enabled = false;
            this.btn_Face.ImageOptions.Image = ((System.Drawing.Image)(resources.GetObject("btn_Face.ImageOptions.Image")));
            this.btn_Face.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleCenter;
            this.btn_Face.Location = new System.Drawing.Point(304, 3);
            this.btn_Face.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.UltraFlat;
            this.btn_Face.LookAndFeel.UseDefaultLookAndFeel = false;
            this.btn_Face.Name = "btn_Face";
            this.tableLayoutPanel1.SetRowSpan(this.btn_Face, 2);
            this.btn_Face.Size = new System.Drawing.Size(98, 106);
            this.btn_Face.TabIndex = 5;
            this.btn_Face.Click += new System.EventHandler(this.btn_Face_Click);
            // 
            // labelControl3
            // 
            this.labelControl3.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.labelControl3.Appearance.Font = new System.Drawing.Font("Segoe UI", 18F, System.Drawing.FontStyle.Bold);
            this.labelControl3.Appearance.ForeColor = System.Drawing.Color.DarkSlateGray;
            this.labelControl3.Appearance.Options.UseFont = true;
            this.labelControl3.Appearance.Options.UseForeColor = true;
            this.labelControl3.Location = new System.Drawing.Point(8, 68);
            this.labelControl3.Name = "labelControl3";
            this.labelControl3.Size = new System.Drawing.Size(108, 32);
            this.labelControl3.TabIndex = 6;
            this.labelControl3.Text = "Nhà máy:";
            // 
            // cbb_fac
            // 
            this.cbb_fac.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.cbb_fac.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbb_fac.Font = new System.Drawing.Font("Tahoma", 20F);
            this.cbb_fac.FormattingEnabled = true;
            this.cbb_fac.Items.AddRange(new object[] {
            "LHG",
            "LVL",
            "JAZ",
            "JZS",
            "POL",
            "LYV",
            "LYY"});
            this.cbb_fac.Location = new System.Drawing.Point(142, 68);
            this.cbb_fac.Name = "cbb_fac";
            this.cbb_fac.Size = new System.Drawing.Size(156, 41);
            this.cbb_fac.TabIndex = 7;
            this.cbb_fac.SelectedIndexChanged += new System.EventHandler(this.cbb_fac_SelectedIndexChanged);
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.ColumnCount = 3;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.67152F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 40.68907F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25.63941F));
            this.tableLayoutPanel1.Controls.Add(this.labelControl1, 0, 0);
            this.tableLayoutPanel1.Controls.Add(this.labelControl3, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.btn_Face, 2, 0);
            this.tableLayoutPanel1.Controls.Add(this.cbb_fac, 1, 1);
            this.tableLayoutPanel1.Controls.Add(this.txt_user, 1, 0);
            this.tableLayoutPanel1.Controls.Add(this.label1, 2, 2);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(0, 0);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.Padding = new System.Windows.Forms.Padding(5, 0, 0, 0);
            this.tableLayoutPanel1.RowCount = 3;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 38.88889F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 38.88889F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 22.22222F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(405, 144);
            this.tableLayoutPanel1.TabIndex = 9;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.label1.Location = new System.Drawing.Point(304, 131);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(98, 13);
            this.label1.TabIndex = 9;
            this.label1.Text = "label1";
            this.label1.TextAlign = System.Drawing.ContentAlignment.BottomRight;
            // 
            // Frm_UserID
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(405, 144);
            this.Controls.Add(this.tableLayoutPanel1);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "Frm_UserID";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Login";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Frm_UserID_FormClosing);
            this.Load += new System.EventHandler(this.Frm_UserID_Load);
            this.Shown += new System.EventHandler(this.Frm_UserID_Shown);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.Frm_UserID_KeyDown);
            ((System.ComponentModel.ISupportInitialize)(this.txt_user.Properties)).EndInit();
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private DevExpress.XtraEditors.LabelControl labelControl1;
        private DevExpress.XtraEditors.TextEdit txt_user;
        private DevExpress.XtraEditors.SimpleButton btn_Face;
        private DevExpress.XtraEditors.LabelControl labelControl3;
        private System.Windows.Forms.ComboBox cbb_fac;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.Label label1;
    }
}