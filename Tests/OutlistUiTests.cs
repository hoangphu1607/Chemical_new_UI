// Hidden form / combo behavior only; no form Load, database or serial operations.
using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using WeighForm=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
internal static class OutlistUiTests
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
            var handle=f.Handle;typeof(WeighForm).GetMethod("_TimThanhCong",Private).Invoke(f,new object[]{"Test chemical"});
            Check(!first.Enabled&&!second.Enabled,"Both time selectors lock during active weighing");
            var mode=(Control)Get(f,"btn_che_do_can");
            Check(mode.Text=="Chế độ: Hệ thống"&&mode.Parent==first.Parent,"Default system mode and toolbar placement retained");
            Check(mode.Left>=((Control)Get(f,"btn_timkiem")).Right&&mode.Right<((Control)Get(f,"lbl_chat_da_can")).Left,"Mode button fits between search and count without overlapping");
            typeof(WeighForm).GetField("_ChoCan",Private).SetValue(f,false);
            first.Items.AddRange(new object[]{"8h30-9h30","9h30-10h30"});first.SelectedIndex=0;
            typeof(WeighForm).GetField("_isExtraWeighMode",Private).SetValue(f,true);Rebuild(f);
            Check(!second.Enabled&&second.SelectedIndex==0,"Extra mode disables time merging after rebuild");
            string extraKey=(string)key.Invoke(f,new object[]{"2026-11-30","8h30-9h30","B7","WP_OK","W_MAIN",1});
            Check(extraKey.EndsWith("|EXTRA:1")&&extraKey!=normalKey,"Partial keys isolate extra from system and merged data");
            var selection=typeof(WeighForm).GetMethod("CanSelectExtraCompound",BindingFlags.Static|BindingFlags.NonPublic);
            Check(!(bool)selection.Invoke(null,new object[]{"WP_A","WP_B",true}),"Incomplete compound cannot be replaced in its locked container");
            Check((bool)selection.Invoke(null,new object[]{"WP_A","WP_A",true}),"Same incomplete compound may resume");
            Check((bool)selection.Invoke(null,new object[]{"WP_A","WP_B",false}),"Completed compound permits another compound");
            var router=typeof(WeighForm).GetMethod("ShouldCreateExtraPlan",BindingFlags.Static|BindingFlags.NonPublic);
            Check(!(bool)router.Invoke(null,new object[]{"WP_SOLO",true,"WP_SOLO",false,false}),"Pending single WP scan must enter weighing rather than reopen plan");
            Check((bool)router.Invoke(null,new object[]{"WP_SOLO",true,"WP_SOLO",true,false}),"Completed single WP scan starts a new entered-target lot");
            Check((bool)router.Invoke(null,new object[]{"W_SMALL",true,"W_SMALL",true,false}),"Completed standalone W scan starts another extra lot");
            Check(!(bool)router.Invoke(null,new object[]{"W_MAIN",true,"WP_OK",true,false}),"Compound component scan cannot silently create a standalone lot");
            Check((bool)router.Invoke(null,new object[]{"WP_OK",false,"WP_OTHER",false,false}),"Compound code outside focused detail selects its extra plan");
            Check(!(bool)router.Invoke(null,new object[]{"W_MAIN",true,"WP_OK",false,true}),"Parsed supplier label remains a component scan");            var parser=typeof(WeighForm).GetMethod("TryParseExtraQtyDm",BindingFlags.Static|BindingFlags.NonPublic);
            foreach(string text in new[]{"0","-1","abc","1e3","1.0000001","1,2,3"}){object[] input={text,0m};Check(!(bool)parser.Invoke(null,input),"Reject invalid extra target: "+text);}
            foreach(string text in new[]{"0.0004","15","3,5"}){object[] input={text,0m};Check((bool)parser.Invoke(null,input)&&((decimal)input[1])>0m,"Accept kg target preserving precision: "+text);}
            typeof(WeighForm).GetField("_saving",Private).SetValue(f,true);
            Check((bool)typeof(WeighForm).GetMethod("OutlistBusy",Private).Invoke(f,null),"Cannot switch mode during save");
            typeof(WeighForm).GetField("_saving",Private).SetValue(f,false);typeof(WeighForm).GetField("_ChoCan",Private).SetValue(f,true);
            Check((bool)typeof(WeighForm).GetMethod("OutlistBusy",Private).Invoke(f,null),"Cannot switch mode during weighing");
            typeof(WeighForm).GetField("_ChoCan",Private).SetValue(f,false);
            ((Control)Get(f,"lbl_qrc_ma_thung")).Text="PK_TEST";
            Check((bool)typeof(WeighForm).GetMethod("OutlistBusy",Private).Invoke(f,null),"Scanned container must be cancelled before switching modes and discarding System scan locks");
            ((Control)Get(f,"lbl_qrc_ma_thung")).Text="";
            string isolated=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"outlist-ui-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(isolated);Environment.CurrentDirectory=isolated;
            SQLitePCL.Batteries_V2.Init();Weigh_Chemical_LVL.Database.DataLocal.Instant.CreateTable();
            var local=Weigh_Chemical_LVL.Database.DataLocal.Instant;
            local.SavePartialWeight(new Weigh_Chemical_LVL.DataModels.TempSaveScale{BatchKey=extraKey,QtyDM=30m,Weight=14.5m,TargetWeight=15m,Unit="KG",CreatedAt=DateTime.Now});
            local.SavePartialWeight(new Weigh_Chemical_LVL.DataModels.TempSaveScale{BatchKey="unrelated-system-key",Weight=5m,TargetWeight=5m,Unit="KG",CreatedAt=DateTime.Now});
            typeof(WeighForm).GetField("_SplitBatchKey",Private).SetValue(f,extraKey);
            typeof(WeighForm).GetMethod("ConfigureSplitWeighStandard",Private).Invoke(f,new object[]{30m,"kg"});
            Check((decimal)typeof(WeighForm).GetField("SplitWeighStandard",Private).GetValue(f)==15m,"Resuming extra partial reuses 15kg choice without prompting or clearing data");
            Check(local.GetPartialCount(extraKey)==1&&local.GetPartialCount("unrelated-system-key")==1,"Resume preserves all unrelated system/extra partial records");
            Console.WriteLine("Outlist UI: "+checks+" checks passed; hidden form and isolated SQLite only");return 0;
        }
        finally{if(f!=null){typeof(WeighForm).GetMethod("KeepAwake",Private).Invoke(f,new object[]{false});f.Dispose();}}
    }
}
