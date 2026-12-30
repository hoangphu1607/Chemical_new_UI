using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DevExpress.XtraEditors;

namespace Weigh_Chemical_LVL.Cls
{
    internal sealed class SaveAttempt
    {
        public readonly string Id=Guid.NewGuid().ToString("N").Substring(0,8);
        public readonly Stopwatch Clock=Stopwatch.StartNew();
        public bool WriteStarted,Committed;
        public Func<bool> IsCancellationRequested;
        public string Phase="PRECHECK";
        public string FailureCode {get{return Committed?"WC-SAVE-REFRESH":WriteStarted?"WC-SAVE-UNKNOWN":"WC-SAVE-NOT-SAVED";}}
        public string ErrorCode(Exception error)
        {
            if(Committed||!WriteStarted)return FailureCode;
            var sql=error.GetBaseException() as System.Data.SqlClient.SqlException;
            if(sql!=null&&(sql.Number==2601||sql.Number==2627||sql.Number==50000||sql.Number==1205||sql.Number==207||sql.Number==208||sql.Number==229))
            {WriteStarted=false;return "WC-SAVE-REJECTED";}
            return FailureCode;
        }
    }
    internal static class WeighDiagnostics
    {
        private static readonly object Gate=new object();
        private static readonly string BuildValue=FileVersionInfo.GetVersionInfo(typeof(WeighDiagnostics).Assembly.Location).FileVersion+"/"+typeof(WeighDiagnostics).Module.ModuleVersionId.ToString("N").Substring(0,8);
        public static string Build {get{return BuildValue;}}
        public static string Tag(string message,string code,string operation,string source,int line)
        {
            if(string.IsNullOrWhiteSpace(message)||message.StartsWith("[WC-",StringComparison.Ordinal))return message;
            string remark=string.IsNullOrEmpty(code)?"WC-UI-"+source+"-"+line:code;
            return "["+remark+(string.IsNullOrEmpty(operation)?"":" #"+operation)+"] "+message;
        }
        internal static string Redact(string value)
        {return Regex.Replace(value??"",@"(?i)(password|pwd)\s*=\s*[^;\r\n]*","$1=***");}
        public static void Record(string code,string operation,string phase,long elapsed,string detail)
        {
            try
            {
                string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Weigh_Chemical","Logs");
                Directory.CreateDirectory(dir);
                string text=DateTimeOffset.Now.ToString("O")+" | "+Build+" | "+code+" | "+operation+" | "+phase+" | "+elapsed+"ms | "+Redact(detail).Replace("\r"," ").Replace("\n"," ")+Environment.NewLine;
                lock(Gate)File.AppendAllText(Path.Combine(dir,"weigh-"+DateTime.Today.ToString("yyyyMMdd")+".log"),text);
            }
            catch { /* Diagnostic storage must never turn a committed weighing into a failure. */ }
        }
    }
    internal static class DiagnosticMessageBox
    {
        public static DialogResult Show(string text,string caption="Thông báo",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None,
            [CallerMemberName]string source="",[CallerLineNumber]int line=0,[CallerFilePath]string file="")
        {
            string tagged=WeighDiagnostics.Tag(text,null,null,string.IsNullOrEmpty(file)?source:Path.GetFileNameWithoutExtension(file),line);
            if(icon==MessageBoxIcon.Error||icon==MessageBoxIcon.Warning)WeighDiagnostics.Record("WC-DIALOG",null,source+":"+line,0,tagged);
            return ShowTagged(null,tagged,caption,buttons,icon);
        }
        public static DialogResult Show(IWin32Window owner,string text,string caption,MessageBoxButtons buttons,MessageBoxIcon icon,
            [CallerMemberName]string source="",[CallerLineNumber]int line=0,[CallerFilePath]string file="")
        {
            string tagged=WeighDiagnostics.Tag(text,null,null,string.IsNullOrEmpty(file)?source:Path.GetFileNameWithoutExtension(file),line);
            return ShowTagged(owner,tagged,caption,buttons,icon);
        }

        private static DialogResult ShowTagged(IWin32Window owner,string tagged,string caption,MessageBoxButtons buttons,MessageBoxIcon icon)
        {
            string fullMessage=tagged+"\n\nRemark build: "+WeighDiagnostics.Build;
            if(!Environment.UserInteractive||UiPreferenceStore.Load()!=UiMode.Modern)
            {
                return owner!=null
                    ?System.Windows.Forms.MessageBox.Show(owner,fullMessage,caption,buttons,icon)
                    :System.Windows.Forms.MessageBox.Show(fullMessage,caption,buttons,icon);
            }

            try
            {
                return ShowModernDialog(owner,fullMessage,caption,buttons,icon);
            }
            catch
            {
                return owner!=null
                    ?System.Windows.Forms.MessageBox.Show(owner,fullMessage,caption,buttons,icon)
                    :System.Windows.Forms.MessageBox.Show(fullMessage,caption,buttons,icon);
            }
        }

        private static DialogResult ShowModernDialog(IWin32Window owner,string fullMessage,string caption,MessageBoxButtons buttons,MessageBoxIcon icon)
        {
            Color accentColor=UiTheme.HeaderNavy;
            Color badgeBg=Color.FromArgb(219,234,254);
            Color badgeFg=UiTheme.HeaderNavy;
            string badgeSymbol="i";

            switch(icon)
            {
                case MessageBoxIcon.Error:
                    accentColor=UiTheme.MaxBoxBorder;
                    badgeBg=UiTheme.MaxBoxBg;
                    badgeFg=UiTheme.MaxBoxFg;
                    badgeSymbol="✕";
                    break;
                case MessageBoxIcon.Warning:
                    accentColor=UiTheme.AmberBorder;
                    badgeBg=UiTheme.AmberBg;
                    badgeFg=UiTheme.AmberFg;
                    badgeSymbol="!";
                    break;
                case MessageBoxIcon.Question:
                    accentColor=UiTheme.HeaderNavyMid;
                    badgeBg=Color.FromArgb(219,234,254);
                    badgeFg=UiTheme.HeaderNavyMid;
                    badgeSymbol="?";
                    break;
            }

            Font bodyFont=UiTheme.CreateUiFont(10F,FontStyle.Regular);
            Size measured=TextRenderer.MeasureText(fullMessage??string.Empty,bodyFont,new Size(400,0),TextFormatFlags.WordBreak);
            int bodyHeight=Math.Max(90,Math.Min(340,measured.Height+36));

            Control ownerControl=owner as Control;
            bool hasUsableOwner=owner!=null&&(ownerControl==null||(!ownerControl.IsDisposed&&ownerControl.IsHandleCreated&&ownerControl.Visible));
            bool allowCloseBox=buttons!=MessageBoxButtons.YesNo&&buttons!=MessageBoxButtons.AbortRetryIgnore;

            using(var dlg=new Form
            {
                Text=string.IsNullOrEmpty(caption)?"Thông báo":caption,
                StartPosition=hasUsableOwner?FormStartPosition.CenterParent:FormStartPosition.CenterScreen,
                FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,
                MinimizeBox=false,
                ControlBox=allowCloseBox,
                ShowInTaskbar=false,
                ClientSize=new Size(500,4+40+bodyHeight+56),
                BackColor=UiTheme.CardBg,
                KeyPreview=true
            })
            {
                var accentTop=new Panel{Dock=DockStyle.Top,Height=4,BackColor=accentColor};
                var headerBar=new Panel{Dock=DockStyle.Top,Height=40,BackColor=UiTheme.HeaderNavy,Padding=new Padding(16,0,16,0)};
                var lblCaption=new Label
                {
                    Dock=DockStyle.Fill,
                    Text=dlg.Text,
                    ForeColor=Color.White,
                    Font=UiTheme.CreateUiFont(10.5F,FontStyle.Bold),
                    TextAlign=ContentAlignment.MiddleLeft
                };
                headerBar.Controls.Add(lblCaption);

                var contentPanel=new Panel{Dock=DockStyle.Fill,BackColor=UiTheme.CardBg,Padding=new Padding(16,14,16,10)};
                var badgeHost=new Panel{Dock=DockStyle.Left,Width=48,BackColor=UiTheme.CardBg};
                var lblBadge=new Label
                {
                    Text=badgeSymbol,
                    Location=new Point(0,2),
                    Size=new Size(36,36),
                    BackColor=badgeBg,
                    ForeColor=badgeFg,
                    Font=UiTheme.CreateUiFont(14F,FontStyle.Bold),
                    TextAlign=ContentAlignment.MiddleCenter
                };
                badgeHost.Controls.Add(lblBadge);

                var scrollHost=new Panel{Dock=DockStyle.Fill,BackColor=UiTheme.CardBg,AutoScroll=true};
                var lblBody=new Label
                {
                    AutoSize=true,
                    MaximumSize=new Size(400,0),
                    Location=new Point(0,2),
                    Font=bodyFont,
                    ForeColor=UiTheme.TextPrimary,
                    Text=fullMessage??string.Empty
                };
                scrollHost.Controls.Add(lblBody);
                contentPanel.Controls.Add(scrollHost);
                contentPanel.Controls.Add(badgeHost);

                var footer=new Panel{Dock=DockStyle.Bottom,Height=56,BackColor=Color.FromArgb(248,250,252)};
                var divider=new Panel{Dock=DockStyle.Top,Height=1,BackColor=UiTheme.CardBorder};
                var buttonFlow=new FlowLayoutPanel
                {
                    Dock=DockStyle.Fill,
                    FlowDirection=FlowDirection.RightToLeft,
                    WrapContents=false,
                    Padding=new Padding(14,10,14,10),
                    BackColor=Color.Transparent
                };

                bool eng=Language.GroupENG;
                SimpleButton CreateBtn(string label,DialogResult result,bool primary)
                {
                    var btn=new SimpleButton
                    {
                        Text=label,
                        DialogResult=result,
                        Size=new Size(96,34),
                        Margin=new Padding(8,0,0,0)
                    };
                    btn.Appearance.Font=UiTheme.CreateUiFont(9.5F,FontStyle.Bold);
                    if(primary)
                        UiTheme.StyleModernButton(btn,UiTheme.HeaderNavy,Color.White);
                    else
                        UiTheme.StyleModernButton(btn,UiTheme.CardBg,UiTheme.TextPrimary,UiTheme.CardBorder);
                    return btn;
                }

                // FlowDirection.RightToLeft places the first added control on the far right.
                switch(buttons)
                {
                    case MessageBoxButtons.OKCancel:
                    {
                        var cancelBtn=CreateBtn(eng?"Cancel":"Hủy",DialogResult.Cancel,false);
                        var okBtn=CreateBtn(eng?"OK":"Đồng ý",DialogResult.OK,true);
                        buttonFlow.Controls.Add(cancelBtn);
                        buttonFlow.Controls.Add(okBtn);
                        dlg.AcceptButton=okBtn;
                        dlg.CancelButton=cancelBtn;
                        break;
                    }
                    case MessageBoxButtons.YesNo:
                    {
                        var noBtn=CreateBtn(eng?"No":"Không",DialogResult.No,false);
                        var yesBtn=CreateBtn(eng?"Yes":"Có",DialogResult.Yes,true);
                        buttonFlow.Controls.Add(noBtn);
                        buttonFlow.Controls.Add(yesBtn);
                        dlg.AcceptButton=yesBtn;
                        dlg.CancelButton=noBtn;
                        break;
                    }
                    case MessageBoxButtons.YesNoCancel:
                    {
                        var cancelBtn=CreateBtn(eng?"Cancel":"Hủy",DialogResult.Cancel,false);
                        var noBtn=CreateBtn(eng?"No":"Không",DialogResult.No,false);
                        var yesBtn=CreateBtn(eng?"Yes":"Có",DialogResult.Yes,true);
                        buttonFlow.Controls.Add(cancelBtn);
                        buttonFlow.Controls.Add(noBtn);
                        buttonFlow.Controls.Add(yesBtn);
                        dlg.AcceptButton=yesBtn;
                        dlg.CancelButton=cancelBtn;
                        break;
                    }
                    case MessageBoxButtons.RetryCancel:
                    {
                        var cancelBtn=CreateBtn(eng?"Cancel":"Hủy",DialogResult.Cancel,false);
                        var retryBtn=CreateBtn(eng?"Retry":"Thử lại",DialogResult.Retry,true);
                        buttonFlow.Controls.Add(cancelBtn);
                        buttonFlow.Controls.Add(retryBtn);
                        dlg.AcceptButton=retryBtn;
                        dlg.CancelButton=cancelBtn;
                        break;
                    }
                    case MessageBoxButtons.AbortRetryIgnore:
                    {
                        var ignoreBtn=CreateBtn(eng?"Ignore":"Bỏ qua",DialogResult.Ignore,false);
                        var retryBtn=CreateBtn(eng?"Retry":"Thử lại",DialogResult.Retry,false);
                        var abortBtn=CreateBtn(eng?"Abort":"Dừng",DialogResult.Abort,true);
                        buttonFlow.Controls.Add(ignoreBtn);
                        buttonFlow.Controls.Add(retryBtn);
                        buttonFlow.Controls.Add(abortBtn);
                        dlg.AcceptButton=abortBtn;
                        break;
                    }
                    default:
                    {
                        var okBtn=CreateBtn(eng?"OK":"Đồng ý",DialogResult.OK,true);
                        buttonFlow.Controls.Add(okBtn);
                        dlg.AcceptButton=okBtn;
                        dlg.CancelButton=okBtn;
                        break;
                    }
                }

                footer.Controls.Add(buttonFlow);
                footer.Controls.Add(divider);

                dlg.Controls.Add(contentPanel);
                dlg.Controls.Add(footer);
                dlg.Controls.Add(headerBar);
                dlg.Controls.Add(accentTop);

                DialogResult dr=hasUsableOwner?dlg.ShowDialog(owner):dlg.ShowDialog();
                if(buttons==MessageBoxButtons.OK&&dr==DialogResult.Cancel)
                    return DialogResult.OK;
                return dr;
            }
        }
    }
}