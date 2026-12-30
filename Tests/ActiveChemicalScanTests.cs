// Hidden form only: no Form.Load, SQL calls, scale ports or real scanner input.
using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using WeighForm=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
internal static class ActiveChemicalScanTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static int checks;
    private static object Get(WeighForm f,string name){return typeof(WeighForm).GetField(name,Private).GetValue(f);}
    private static void Set(WeighForm f,string name,object value){typeof(WeighForm).GetField(name,Private).SetValue(f,value);}
    private static Control Label(WeighForm f,string name){return (Control)Get(f,name);}
    private static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
    private static Action<string> Handler(WeighForm f){var scanner=Get(f,"_scanner");return (Action<string>)scanner.GetType().GetField("OnScanCompleted",Private).GetValue(scanner);}
    private static void Scan(WeighForm f,string qr){Handler(f)(qr);}
    private static void Quiet(WeighForm f,string qr)
    {
        Label(f,"lbl_thongbao").Text="KEEP CURRENT STATUS";Label(f,"lbl_thongbao").ForeColor=Color.Lime;
        Scan(f,qr);
        Check(Label(f,"lbl_thongbao").Text=="KEEP CURRENT STATUS" && Label(f,"lbl_thongbao").ForeColor==Color.Lime,"Correct chemical must be silent: "+qr);
    }
    [STAThread]
    public static int Main()
    {
        WeighForm form=null;
        try
        {
            form=new WeighForm();var handle=form.Handle;
            Set(form,"_reportDataReady",true);Set(form,"_detailDataReady",true);
            Label(form,"lbl_ma_hc").Text="W216000152";Label(form,"lbl_ten_hc").Text="LOCTITE BONDACE 007V (20KG)";
            typeof(WeighForm).GetMethod("_TimThanhCong",Private).Invoke(form,new object[]{Label(form,"lbl_ten_hc").Text});
            Check(Handler(form).GetInvocationList().Count(d=>d.Method.Name=="Weigh_Chemical_ProcessQRCode")==1,"Scanner stays registered while weighing");
            typeof(WeighForm).GetMethod("_TimThanhCong",Private).Invoke(form,new object[]{Label(form,"lbl_ten_hc").Text});
            Check(Handler(form).GetInvocationList().Count(d=>d.Method.Name=="Weigh_Chemical_ProcessQRCode")==1,"Repeated setup does not duplicate scanner subscription");
            Set(form,"_DaCoHoaChat",true);Set(form,"_Qty_DM",1.234m);Set(form,"_CurrentBatchNo",2);Set(form,"_SplitBatchKey","scan-test-batch-2");
            Set(form,"_countdownScaleId",1);Set(form,"_countdownAnchorWeightKg",1.23m);
            string[] fields={"_DaCoHoaChat","_ChoCan","_Qty_DM","_CurrentBatchNo","_SplitBatchKey","_countdownScaleId","_countdownAnchorWeightKg","_activeScanTask","_activeSaveTask"};
            var before=fields.Select(n=>Get(form,n)).ToArray();
            Quiet(form,"W216000152");Quiet(form,"  w216000152  ");Quiet(form,"Lot: A\r\nChemical Name: LOCTITE BONDACE 007V (20KG)\r\n");
            Quiet(form,"chemical name: loctite_bondace-007v (20kg)");Quiet(form,"   ");
            Set(form,"_activeChemicalScanName","007V");Quiet(form,"Chemical Name: 007V");
            foreach(string wrong in new[]{"W216000496","W216000152X","Chemical Name: LOCTITE BONDACE 505 (20KG)","Chemical Name: 007V EXTRA","PKB12345678901"})
            {
                Scan(form,wrong);
                Check(Label(form,"lbl_thongbao").ForeColor==Color.Red,"Wrong scan displays red warning");
                Check(Label(form,"lbl_thongbao").Text.Contains("W216000152") && Label(form,"lbl_thongbao").Text.Contains("007V"),"Warning identifies chemical currently being weighed");
            }
            for(int i=0;i<fields.Length;i++)Check(object.Equals(before[i],Get(form,fields[i])),"Scan does not change weighing/target/batch/countdown or launch async processing: "+fields[i]);
            string warning=Label(form,"lbl_thongbao").Text;Scan(form,"W216000152");Check(Label(form,"lbl_thongbao").Text==warning,"Correct rescan creates no new notification after a warning");
            Set(form,"_saving",true);Scan(form,"W216000496");Check((bool)Get(form,"_saving") && (decimal)Get(form,"_Qty_DM")==1.234m,"Warning during saving leaves weighing task intact");
            Set(form,"_cancelWeighing",true);Label(form,"lbl_thongbao").Text="CANCEL IN PROGRESS";Scan(form,"W216000496");Check(Label(form,"lbl_thongbao").Text=="CANCEL IN PROGRESS","Cancellation still ignores scanner input");
            Console.WriteLine("Active chemical scanning: "+checks+" checks passed; no SQL, ports or enrollment");return 0;
        }
        finally{if(form!=null){typeof(WeighForm).GetMethod("KeepAwake",Private).Invoke(form,new object[]{false});form.Dispose();}}
    }
}
