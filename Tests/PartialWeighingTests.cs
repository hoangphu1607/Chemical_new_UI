using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using DevExpress.XtraGrid;
using Weigh_Chemical_LVL.Cls;
using Weigh_Chemical_LVL.Database;
using Weigh_Chemical_LVL.DataModels;
using WeighForm = Weigh_Chemical_LVL.Frm.Weigh_Chemical;

internal static class PartialWeighingTests
{
    private static int checks;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool value, string label) { if (!value) throw new Exception(label); checks++; }
    private static void Set(WeighForm form, string name, object value) { typeof(WeighForm).GetField(name, Private).SetValue(form, value); }
    private static void Text(WeighForm form, string name, string value) { ((Control)typeof(WeighForm).GetField(name, Private).GetValue(form)).Text=value; }
    private static decimal[] Limits(WeighForm form, decimal qty, decimal per)
    {
        object[] args={ qty, per, 0m, 0m, 0m, 0m };
        typeof(WeighForm).GetMethod("GetCurrentWeighLimits", Private).Invoke(form, args);
        return new[] { (decimal)args[2], (decimal)args[3], (decimal)args[4], (decimal)args[5] };
    }
    private static void Expect(decimal[] actual, decimal target, decimal min, decimal max, decimal saved, string label)
    {
        Check(actual[0]==target && actual[1]==min && actual[2]==max && actual[3]==saved,
            label+": got target/min/max/saved="+string.Join("/",actual));
    }
    private static void Add(string key, decimal weight)
    {
        DataLocal.Instant.SavePartialWeight(new TempSaveScale { BatchKey=key, Weight=weight, Unit="KG", CreatedAt=DateTime.Now });
    }
    private static void Compound(WeighForm form, string id, string name, bool hard, bool secondary=false, decimal mainWeight=0m, decimal mainPercent=100m)
    {
        Info.ChemicalName=name; Info.ChemicalID=id; Set(form,"_IsCurrentChemicalHardener",hard); Text(form,"lbl_ma_hc",id);
        var table=new DataTable();
        table.Columns.Add("ChemicalIDs",typeof(string)); table.Columns.Add("ChemicalName",typeof(string));
        table.Columns.Add("Per_DM",typeof(decimal)); table.Columns.Add("Weight",typeof(decimal)); table.Columns.Add("IsHardener",typeof(int));
        if (secondary) table.Rows.Add("MAIN","Main",mainPercent,mainWeight,0);
        table.Rows.Add(id,name,secondary ? 100m-mainPercent : 100m,0m,hard ? 1 : 0);
        ((GridControl)typeof(WeighForm).GetField("gridControl3",Private).GetValue(form)).DataSource=table;
    }
    [STAThread]
    public static int Main()
    {
        WeighForm form=null; string originalDirectory=Environment.CurrentDirectory;
        string originalName=Info.ChemicalName, originalId=Info.ChemicalID;
        try
        {
            // Relative data.db is redirected into a unique test-only folder before any SQLite access.
            string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"partial-tests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory); Environment.CurrentDirectory=directory;
            SQLitePCL.Batteries_V2.Init(); DataLocal.Instant.CreateTable();
            form=new WeighForm(); var handle=form.Handle;
            Set(form,"_percentageConfigMap",new Dictionary<string,(decimal Percentage,int Dcm)>(StringComparer.OrdinalIgnoreCase)
                { {"Main",(5m,3)}, {"Processing",(3m,3)}, {"Hard",(0.05m,3)}, {"B",(0.02m,3)} });
            Set(form,"SplitWeighStandard",15m); Compound(form,"MAIN","Main",false);
            Set(form,"_SplitBatchKey","under-first");
            Expect(Limits(form,30m,5m),15m,14.25m,15.75m,0m,"First load has normal 5% tolerance");
            Add("under-first",14.5m);
            var final=Limits(form,30m,5m);
            Expect(final,15.5m,14.725m,16.275m,14.5m,"Final load compensates missing 15.5 kg and has its own tolerance");
            Check(15m>=final[1] && 15m<=final[2],"Final actual weight 15 kg is accepted");
            Check(29.5m>=final[3]+final[1] && 29.5m<=final[3]+final[2],"Cumulative SQL bounds accept the same allowed final weight");
            Check(16.3m>final[2],"Above final Max is still rejected");
            Set(form,"_SplitBatchKey","over-first"); Add("over-first",15.5m);
            Expect(Limits(form,30m,5m),14.5m,13.775m,15.225m,15.5m,"Overweight first load reduces final target");
            Set(form,"_SplitBatchKey","three-loads");
            Expect(Limits(form,45m,5m),15m,14.25m,15.75m,0m,"First of three loads has tolerance");
            Add("three-loads",14.5m);
            Expect(Limits(form,45m,5m),15m,14.25m,15.75m,14.5m,"Middle load also has tolerance");
            Add("three-loads",15.2m);
            Expect(Limits(form,45m,5m),15.3m,14.535m,16.065m,29.7m,"Last of three compensates both actual weights");
            Set(form,"_SplitBatchKey","short-final"); Add("short-final",15m); Add("short-final",14.5m);
            Expect(Limits(form,31m,5m),1.5m,1.425m,1.575m,29.5m,"Short last load uses its own target tolerance");
            Set(form,"_SplitBatchKey","single");
            Expect(Limits(form,10m,5m),10m,9.5m,10.5m,0m,"Unsplit behavior unchanged");
            Expect(Limits(form,15m,5m),15m,14.25m,15.75m,0m,"Exactly standard remains a normal single load");
            Set(form,"_SplitBatchKey","tare"); Set(form,"_CurrentTareWeightKg",0.2m);
            Expect(Limits(form,30m,5m),15m,14.25m,15.75m,0m,"Tare is not added to every partial load");
            Add("tare",14.5m);
            Expect(Limits(form,30m,5m),15.5m,14.735m,16.265m,14.5m,"Last load preserves existing tare treatment");
            Set(form,"_CurrentTareWeightKg",0m);
            Compound(form,"HARD","Hardener",true,true,270m,90m); Set(form,"_SplitBatchKey","hard");
            Expect(Limits(form,30m,0.05m),15m,14.925m,15.075m,0m,"Hardener ratio tolerance applies to first load");
            Add("hard",14.95m);
            Expect(Limits(form,30m,0.05m),15.05m,14.975m,15.125m,14.95m,"Hardener final compensates and retains ratio tolerance");
            Compound(form,"BOT","Bot B",false,true,1470m,98m); Set(form,"_SplitBatchKey","bot");
            Expect(Limits(form,30m,0.02m),15m,14.85m,15.15m,0m,"Bot B ratio tolerance applies to every load");
            Add("bot",14.9m);
            Expect(Limits(form,30m,0.02m),15.1m,14.949m,15.251m,14.9m,"Bot B final target compensates");
            Check(typeof(WeighForm).GetMethod("TryAutoSaveFullBatchChemicalAsync",Private)==null,"Scan-only insert path removed");
            Check(typeof(WeighForm).GetMethod("ShouldAutoSaveOnScan",Private)==null,"Full-batch scan shortcut removed");
            Check(DataLocal.Instant.GetPartialCount("under-first")==1,"Other batch keys remain isolated");
            Set(form,"_DaCoHoaChat",true); Set(form,"_Max_Mins",true); Set(form,"_Qty_DM",30m);
            decimal beforeFailure = DataLocal.Instant.GetPartialTotal("bot");
            typeof(WeighForm).GetMethod("StopAutomaticSaveAfterError",Private).Invoke(form,null);
            Check(!(bool)typeof(WeighForm).GetField("_DaCoHoaChat",Private).GetValue(form),"Save failure disarms automatic weighing");
            Check(!(bool)typeof(WeighForm).GetField("_Max_Mins",Private).GetValue(form),"Save failure disarms limits");
            Check(DataLocal.Instant.GetPartialTotal("bot")==beforeFailure,"Save failure preserves pending partial amounts");
            Check((decimal)typeof(WeighForm).GetField("_Qty_DM",Private).GetValue(form)==30m,"Save failure preserves current target");
            Set(form,"_reportDataReady",true); Set(form,"_detailDataReady",true);
            object oldSaveTask=typeof(WeighForm).GetField("_activeSaveTask",Private).GetValue(form);
            typeof(WeighForm).GetMethod("_Save",Private).Invoke(form,new object[]{1});
            Check(object.ReferenceEquals(oldSaveTask,typeof(WeighForm).GetField("_activeSaveTask",Private).GetValue(form)),"Serial cannot restart saving after a failure");
            Compound(form,"MAIN","Main",false);Set(form,"SplitWeighStandard",15m);Set(form,"_SplitBatchKey","tiny-final");
            Add("tiny-final",15m);Add("tiny-final",15m);
            Expect(Limits(form,30.0004m,5m),0.0004m,0.0004m,0.0004m,30m,"Positive0.4g final load survives rounding and remains weighable");
            Set(form,"_DaCoHoaChat",true);Set(form,"_Qty_DM",30.0004m);Text(form,"cbb_ti_le","5%");
            typeof(WeighForm).GetMethod("_Max_Min",Private).Invoke(form,new object[]{(decimal?)30.0004m});
            Check(((Control)typeof(WeighForm).GetField("lbl_DinhMuc",Private).GetValue(form)).Text=="0.4","Final tiny target is shown as0.4 instead of0.000");
            Check(((Control)typeof(WeighForm).GetField("lbl_hien_thi_dinh_muc",Private).GetValue(form)).Text.Contains("(g)"),"Final small partial uses gram heading");
            Set(form,"_SplitBatchKey","changed-target");Text(form,"lbl_qrc_ma_thung","PK_ORIGINAL");
            DataLocal.Instant.SavePartialWeight(new TempSaveScale{BatchKey="changed-target",QtyDM=30m,TargetWeight=15m,Weight=14.5m,Unit="KG",QrCodeBox="PK_ORIGINAL",CreatedAt=DateTime.Now});
            foreach(decimal changedQty in new[]{40m,10m})
            {
                bool rejected=false;
                try{typeof(WeighForm).GetMethod("ConfigureSplitWeighStandard",Private).Invoke(form,new object[]{changedQty,"kg"});}
                catch(TargetInvocationException ex){rejected=ex.InnerException is InvalidOperationException;}
                Check(rejected,"Changed original target is rejected even when new target is below15kg: "+changedQty);
                Check(DataLocal.Instant.GetPartialTotal("changed-target")==14.5m,"Rejected resume preserves previous actuals");
            }
            Text(form,"lbl_qrc_ma_thung","PK_OTHER");bool wrongBox=false;
            try{typeof(WeighForm).GetMethod("ConfigureSplitWeighStandard",Private).Invoke(form,new object[]{30m,"kg"});}
            catch(TargetInvocationException ex){wrongBox=ex.InnerException is InvalidOperationException;}
            Check(wrongBox,"A different container cannot inherit partial weights");
            Text(form,"lbl_qrc_ma_thung","PK_ORIGINAL");
            typeof(WeighForm).GetMethod("ConfigureSplitWeighStandard",Private).Invoke(form,new object[]{30m,"kg"});
            Check((decimal)typeof(WeighForm).GetField("SplitWeighStandard",Private).GetValue(form)==15m,"Unchanged context resumes15kg standard");
            Expect(Limits(form,30m,5m),15.5m,14.725m,16.275m,14.5m,"Unchanged resumed partial still compensates actual weight");
            Set(form,"_SplitBatchKey","gram-metadata");
            DataLocal.Instant.SavePartialWeight(new TempSaveScale{BatchKey="gram-metadata",QtyDM=30m,TargetWeight=15m,Weight=14.5m,Unit="G",QrCodeBox="PK_ORIGINAL",CreatedAt=DateTime.Now});
            typeof(WeighForm).GetMethod("ConfigureSplitWeighStandard",Private).Invoke(form,new object[]{30m,"kg"});
            Check((decimal)typeof(WeighForm).GetField("SplitWeighStandard",Private).GetValue(form)==15m,"Physical gram unit metadata does not conflict with canonical kg partial storage");
            Set(form,"_SplitBatchKey","invalid-partial");
            DataLocal.Instant.SavePartialWeight(new TempSaveScale{BatchKey="invalid-partial",QtyDM=30m,TargetWeight=15m,Weight=14.5m,Unit="INVALID",QrCodeBox="PK_ORIGINAL",CreatedAt=DateTime.Now});
            bool invalid=false;
            try{typeof(WeighForm).GetMethod("ConfigureSplitWeighStandard",Private).Invoke(form,new object[]{30m,"kg"});}
            catch(TargetInvocationException ex){invalid=ex.InnerException is InvalidOperationException;}
            Check(invalid&&DataLocal.Instant.GetPartialCount("invalid-partial")==1,"Invalid partial metadata is rejected and preserved");
            Console.WriteLine("PASS: "+checks+" partial-weigh checks using isolated SQLite; no SQL Server or scale ports."); return 0;
        }
        catch(Exception e) { Console.Error.WriteLine(e); return 1; }
        finally
        {
            if(form!=null) { typeof(WeighForm).GetMethod("KeepAwake",Private).Invoke(form,new object[]{false}); form.Dispose(); }
            Environment.CurrentDirectory=originalDirectory; Info.ChemicalName=originalName; Info.ChemicalID=originalId;
        }
    }
}