// Hidden form / combo behavior only; no form Load, database or serial operations.
using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Data;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using WeighForm=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
internal static class MergedTimeUiTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static int checks;
    private static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
    private static object Get(WeighForm f,string name){return typeof(WeighForm).GetField(name,Private).GetValue(f);}
    private static EventHandler Event(WeighForm f,string name){return (EventHandler)Delegate.CreateDelegate(typeof(EventHandler),f,typeof(WeighForm).GetMethod(name,Private));}
    private static void Rebuild(WeighForm f){typeof(WeighForm).GetMethod("RebuildSecondTimes",Private).Invoke(f,null);}
    [STAThread]
    public static int Main()
    {
        WeighForm f=null;try
        {
            f=new WeighForm();var first=(ComboBox)Get(f,"cbb_thoigian");var second=(ComboBox)Get(f,"cbb_thoigian2");
            first.SelectedIndexChanged-=Event(f,"cbb_thoigian_SelectedIndexChanged");
            second.SelectedIndexChanged-=Event(f,"cbb_thoigian2_SelectedIndexChanged");
            Check(second.SelectedIndex==0&&second.Text=="Không gộp","Default mode is normal single-period weighing");
            Check(second.Parent==first.Parent&&second.Left>=first.Right&&second.Top==first.Top,"Second combo is directly beside first");
            Check(second.Height==first.Height&&second.Font.Equals(first.Font),"Both combos have equal height and font");
            Check(second.Right<((Control)Get(f,"btn_timkiem")).Left,"Second combo does not overlap Search");
            first.Items.AddRange(new object[]{"7h00-8h00","8h30-9h30","9h30-10h30","10h30-11h30"});first.SelectedIndex=1;Rebuild(f);
            Check(second.Items.Cast<object>().Select(v=>v.ToString()).SequenceEqual(new[]{"Không gộp","9h30-10h30","10h30-11h30"}),"All later first-combo periods are offered");
            second.SelectedIndexChanged-=Event(f,"cbb_thoigian2_SelectedIndexChanged");second.SelectedIndex=2;
            var secondTime=typeof(WeighForm).GetProperty("SecondReportTime",Private);Check((string)secondTime.GetValue(f)=="10h30-11h30","Range end can be selected");
            var key=typeof(WeighForm).GetMethod("BuildSplitBatchKey",Private);
            string mergedKey=(string)key.Invoke(f,new object[]{"2026-11-30","8h30-9h30","B7","WP_OK","W_MAIN",1});
            second.SelectedIndex=0;Check(secondTime.GetValue(f)==null,"Index zero switches back to normal context");
            string normalKey=(string)key.Invoke(f,new object[]{"2026-11-30","8h30-9h30","B7","WP_OK","W_MAIN",1});
            Check(mergedKey!=normalKey&&mergedKey.Contains("9h30-10h30>10h30-11h30"),"SQLite partial keys cannot mix merged and normal weighing");
            first.SelectedIndex=3;Rebuild(f);Check(second.Items.Count==1&&second.SelectedIndex==0,"Last hour only offers No merge");
            first.SelectedIndex=0;Rebuild(f);Check(second.SelectedIndex==0&&second.Items.Count==4,"Changing primary hour resets mode and rebuilds all later options");
            first.Items.Clear();Rebuild(f);Check(second.Items.Count==1&&secondTime.GetValue(f)==null,"Empty schedule resets to normal mode");
            var grid=(GridControl)Get(f,"gridControl1");var view=(GridView)Get(f,"gridView1");var handle=f.Handle;grid.ForceInitialize();
            var focus=typeof(WeighForm).GetMethod("gridView1_FocusedRowChanged",Private);
            view.FocusedRowChanged-=(DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventHandler)Delegate.CreateDelegate(typeof(DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventHandler),f,focus);
            var data=new DataTable();data.Columns.Add("ChemicalID");data.Columns.Add("MergeHistoryTime");data.Columns.Add("Da_Can_Du",typeof(int));
            data.Rows.Add("WP_MIX","8h30-9h30",1);data.Rows.Add("WP_MIX","",0);grid.DataSource=data;
            var service=typeof(WeighForm).Assembly.GetType("Weigh_Chemical_LVL.Cls.MergedTimeWeighing");
            typeof(WeighForm).GetField("_mergedTimes",Private).SetValue(f,Activator.CreateInstance(service,new object[]{"B7",DateTime.Today,"8h30-9h30","10h30-11h30"}));
            var guard=typeof(WeighForm).GetMethod("RequirePendingMergedRow",Private);view.FocusedRowHandle=0;
            bool blocked=false;try{guard.Invoke(f,null);}catch(TargetInvocationException ex){blocked=ex.InnerException.Message.Contains("WC-MERGE-HISTORY");}
            Check(blocked,"Selecting completed source hour blocks scan before SQL with screenshot remark");
            Check((string)typeof(WeighForm).GetProperty("FocusedMergeHistoryTime",Private).GetValue(f)=="8h30-9h30","History selection carries its own source hour for detail loading");
            for(int row=0;row<2;row++)
            {
                var style=new RowCellStyleEventArgs(row,view.Columns["ChemicalID"],(DevExpress.XtraGrid.Views.Base.GridRowCellState)0,new DevExpress.Utils.AppearanceObject());
                typeof(WeighForm).GetMethod("gridView1_RowCellStyle",Private).Invoke(f,new object[]{view,style});
                Check(style.Appearance.ForeColor==(row==0?System.Drawing.Color.Blue:System.Drawing.Color.Black),row==0?"Actual row style paints completed A blue":"Actual row style paints untouched B black");
            }
            foreach(var action in new[]{"lbl_can_lai_Click","btn_can_lai_Click"})
            {
                typeof(WeighForm).GetMethod(action,Private).Invoke(f,new object[]{f,null});
                Check(((Control)Get(f,"lbl_thongbao")).Text.Contains("WC-MERGE-HISTORY"),action+" refuses historical deletion before showing a dialog or accessing SQL");
            }
            view.FocusedRowHandle=1;guard.Invoke(f,null);Check(true,"Same compound's pending row remains available for normal weighing");
            typeof(WeighForm).GetField("_mergedTimes",Private).SetValue(f,null);view.FocusedRowHandle=0;guard.Invoke(f,null);Check(true,"Normal single-hour mode is unaffected by merge history marker");
            typeof(WeighForm).GetMethod("_TimThanhCong",Private).Invoke(f,new object[]{"Test chemical"});
            Check(!first.Enabled&&!second.Enabled,"Both time selectors lock during active weighing");
            Console.WriteLine("Merged-time UI: "+checks+" checks passed; no database or serial");return 0;
        }
        finally{if(f!=null){typeof(WeighForm).GetMethod("KeepAwake",Private).Invoke(f,new object[]{false});f.Dispose();}}
    }
}
