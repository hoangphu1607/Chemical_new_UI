using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraGrid;
using Weigh_Chemical_LVL.Cls;
using WeighForm=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
internal static class WeighLimitUnitTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static int checks;
    private static object Get(WeighForm f,string name){return typeof(WeighForm).GetField(name,Private|BindingFlags.Public).GetValue(f);}
    private static void Set(WeighForm f,string name,object v){typeof(WeighForm).GetField(name,Private).SetValue(f,v);}
    private static string Text(WeighForm f,string name){return ((Control)Get(f,name)).Text;}
    private static void Check(bool v,string label){if(!v)throw new Exception(label);checks++;}
    private static void Show(WeighForm f,decimal target,decimal min,decimal max,decimal basis){typeof(WeighForm).GetMethod("ShowWeighLimitDisplay",Private).Invoke(f,new object[]{target,min,max,basis});}
    private static void Expect(WeighForm f,string target,string min,string max,string unit)
    {
        Check(Text(f,"lbl_DinhMuc")==target&&Text(f,"lbl_DinhMuc2")==target,"Both yellow targets: "+target);
        Check(Text(f,"lbl_min")==min+" ("+unit+")"&&Text(f,"lbl_min2")==min+" ("+unit+")","Both min values: "+min);
        Check(Text(f,"lbl_max")==max+" ("+unit+")"&&Text(f,"lbl_max2")==max+" ("+unit+")","Both max values: "+max);
        Check(Text(f,"lbl_hien_thi_dinh_muc").Contains("("+unit+")")&&Text(f,"lbl_hien_thi_dinh_muc2").Contains("("+unit+")"),"Both unit captions: "+unit);
    }
    [STAThread]
    public static int Main()
    {
        WeighForm form=null;var culture=CultureInfo.CurrentCulture;string oldName=Info.ChemicalName;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            form=new WeighForm();var handle=form.Handle;
            Show(form,0.0004m,0.0003m,0.0005m,0.0004m);Expect(form,"0.4","0.3","0.5","g");
            Show(form,0.0004m,0.00038m,0.00042m,0.0004m);Expect(form,"0.4","0.4","0.4","g");
            Show(form,0.000437m,0.000431m,0.000444m,0.0004m);Expect(form,"0.4","0.4","0.4","g");
            Show(form,3m,2.9m,3.1m,3m);Expect(form,"3000.0","2900.0","3100.0","g");
            Show(form,3.001m,2.99m,3.02m,3.001m);Expect(form,"3.001","2.990","3.020","kg");
            Show(form,0.4m,0.38m,0.42m,30m);Expect(form,"0.400","0.380","0.420","kg");
            Show(form,0.0004m,0.0004m,0.0004m,0.0004m);Expect(form,"0.4","0.4","0.4","g");
            Set(form,"_percentageConfigMap",new Dictionary<string,(decimal Percentage,int Dcm)>(StringComparer.OrdinalIgnoreCase){{"Main",(5m,3)},{"Processing",(3m,3)},{"Hard",(0.05m,3)},{"B",(0.02m,3)}});
            Set(form,"SplitWeighStandard",15m);Set(form,"_DaCoHoaChat",true);
            var table=new DataTable();table.Columns.Add("ChemicalIDs");table.Columns.Add("ChemicalName");table.Columns.Add("Per_DM",typeof(decimal));table.Columns.Add("Weight",typeof(decimal));table.Columns.Add("IsHardener",typeof(int));table.Columns.Add("Qty_DM",typeof(decimal));
            table.Rows.Add("W_SMALL","Main",100m,0m,0,0.0004m);((GridControl)Get(form,"gridControl3")).DataSource=table;
            ((Control)Get(form,"lbl_ma_hc")).Text="W_SMALL";Info.ChemicalName="Main";
            Set(form,"_Qty_DM",0.0004m); var percentages=(ComboBox)Get(form,"cbb_ti_le"); percentages.Items.Add("5%"); percentages.SelectedIndex=0;
            object[] args={0.0004m,5m,0m,0m,0m,0m};typeof(WeighForm).GetMethod("GetCurrentWeighLimits",Private).Invoke(form,args);
            Check((decimal)args[2]==0.0004m&&(decimal)args[3]==0.0004m&&(decimal)args[4]==0.0004m,"Sub-gram target and real bounds are not rounded to zero");
            typeof(WeighForm).GetMethod("_Max_Min",Private).Invoke(form,new object[]{(decimal?)0.0004m});Expect(form,"0.4","0.4","0.4","g");
            Check(table.Rows[0].Field<decimal>("Qty_DM")==0.0004m,"Formatting leaves raw detail target unchanged");
            table.Rows.Clear();table.Rows.Add("W_MAIN","Main",98.8m,0.036m,0,0.0326m);table.Rows.Add("W_BOT","Bot B",1.2m,0m,0,0.0004m);
            ((Control)Get(form,"lbl_ma_hc")).Text="W_BOT";Info.ChemicalName="Bot B";args=new object[]{0.0004m,0.02m,0m,0m,0m,0m};typeof(WeighForm).GetMethod("GetCurrentWeighLimits",Private).Invoke(form,args);
            Check((decimal)args[2]>0m&&(decimal)args[3]<=(decimal)args[2]&&(decimal)args[2]<=(decimal)args[4],"Tiny Bot B ratio bounds remain nonzero and ordered");
            Show(form,(decimal)args[2],(decimal)args[3],(decimal)args[4],0.0004m);Expect(form,"0.4","0.4","0.4","g");
            // Reproduce the photographed failure: raw min ~3.5009 g used to reject 3.5 g.
            table.Rows.Clear();table.Rows.Add("W_MAIN","Main",98.5m,0.233m,0,0.2285m);table.Rows.Add("W_BOT","Bot B",1.5m,0m,0,0.0035m);
            decimal botTarget=0.233m*1.5m/98.5m;Set(form,"_Qty_DM",botTarget);
            args=new object[]{botTarget,0.02m,0m,0m,0m,0m};typeof(WeighForm).GetMethod("GetCurrentWeighLimits",Private).Invoke(form,args);
            Check(0.233m*1.48m/98.5m>0.0035m,"Fixture reproduces hidden min greater than the shown 3.50 g");
            Check((decimal)args[2]==0.0035m&&(decimal)args[3]==0.0035m&&(decimal)args[4]==0.0036m,"Rounded bounds and target accept 3.5 g consistently");
            percentages.Items.Add("0.02%");percentages.SelectedIndex=percentages.Items.Count-1;
            typeof(WeighForm).GetMethod("_Max_Min",Private).Invoke(form,new object[]{(decimal?)botTarget});Expect(form,"3.5","3.5","3.6","g");
            Set(form,"_saving",true); // Prevent the test from launching a real save or opening SQL/serial.
            var update=typeof(WeighForm).GetMethod("UpdateScaleUI",Private);
            update.Invoke(form,new object[]{1,3.5m,"3.5","G"});
            Check(((Control)Get(form,"lbl_Can1")).BackColor==Color.FromArgb(0,176,80),"3.5 g turns green at rounded min");
            Check(Text(form,"lbl_Can1")=="3.5","Live grams use exactly one decimal");
            var countdown=typeof(WeighForm).GetMethod("_Cho_On_Dinh",Private);
            var stable=(Task<bool>)countdown.Invoke(form,new object[]{0,1,0.0035m,0.0002m,0.0035m,0.0036m});
            var clock=Stopwatch.StartNew();while(!stable.IsCompleted&&clock.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(1);}
            Check(stable.IsCompleted&&stable.GetAwaiter().GetResult(),"Stable 3.5 g completes countdown at the same rounded min");
            Set(form,"_countdownScaleId",1);Set(form,"_countdownAnchorWeightKg",0.0035m);
            update.Invoke(form,new object[]{1,3.6m,"3.6","G"});
            Check((string)Get(form,"display_Can1")=="3.6","Held countdown display still records the latest actual grams");
            update.Invoke(form,new object[]{1,3.4m,"3.4","G"});Check(((Control)Get(form,"lbl_Can1")).BackColor==Color.FromArgb(255,102,102),"3.4 g below rounded min remains red");
            var outside=(Task<bool>)countdown.Invoke(form,new object[]{0,1,0.0035m,0.0002m,0.0035m,0.0036m});
            clock.Restart();while(!outside.IsCompleted&&clock.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(1);}
            Check(outside.IsCompleted&&!outside.GetAwaiter().GetResult(),"Leaving min/max cancels gram countdown");
            var round=typeof(WeighForm).GetMethod("RoundWeighKg",BindingFlags.Static|BindingFlags.NonPublic);
            Check((decimal)round.Invoke(null,new object[]{0.00354999m,true})==0.0035m,"Gram rounding happens once, without rounding 3.54999 to 3.6");
            Check((decimal)round.Invoke(null,new object[]{3.56149m,false})==3.561m,"Kg uses three decimals");
            var scaleFormat=typeof(WeighForm).GetMethod("FormatScaleDisplayWeight",Private);
            Check((string)scaleFormat.Invoke(form,new object[]{3.549m,"G"})=="3.5","Saved gram display has one decimal");
            Check((string)scaleFormat.Invoke(form,new object[]{3.56149m,"KG"})=="3.561","Saved kg display has three decimals");
            Console.WriteLine("Weigh limit units: "+checks+" checks passed; gram precision, both scales, kg and small Bot B; no SQL/serial");return 0;
        }
        finally{if(form!=null){typeof(WeighForm).GetMethod("KeepAwake",Private).Invoke(form,new object[]{false});form.Dispose();}CultureInfo.CurrentCulture=culture;Info.ChemicalName=oldName;}
    }
}
