using System;using System.Data;using System.Linq;using System.Reflection;
class SaveFlowTests{
 static int count;static void Check(bool v,string label){if(!v)throw new Exception(label);count++;}
 static object Call(Type t,string m,params object[] args){return t.GetMethod(m,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);}
 static int Main(string[] args){var a=Assembly.LoadFrom(System.IO.Path.GetFullPath(args[0]));var diag=a.GetType("Weigh_Chemical_LVL.Cls.WeighDiagnostics");Check(diag!=null,"Diagnostics must exist");
 var text=(string)Call(diag,"Tag","Đã lưu","WC-SAVE-OK","ABC123","SaveWeighingAsync",10);Check(text.Contains("WC-SAVE-OK")&&text.Contains("ABC123"),"Code and operation visible in screenshot");
 Check(((string)Call(diag,"Tag",text,"WC-UI",null,"Other",20))==text,"Existing remark is not duplicated");
 var attemptType=a.GetType("Weigh_Chemical_LVL.Cls.SaveAttempt");var attempt=Activator.CreateInstance(attemptType,true);
 Check((string)attemptType.GetProperty("FailureCode").GetValue(attempt)=="WC-SAVE-NOT-SAVED","Pre-write failure is not saved");
 attemptType.GetField("WriteStarted").SetValue(attempt,true);Check((string)attemptType.GetProperty("FailureCode").GetValue(attempt)=="WC-SAVE-UNKNOWN","Write failure is ambiguous");
 attemptType.GetField("Committed").SetValue(attempt,true);Check((string)attemptType.GetProperty("FailureCode").GetValue(attempt)=="WC-SAVE-REFRESH","Committed failure must never say not saved");
 var projector=a.GetType("Weigh_Chemical_LVL.Cls.SavedWeighingRefresh");Check(projector!=null,"Local committed snapshot projection must exist");
 var detail=new DataTable();detail.Columns.Add("ChemicalIDs");detail.Columns.Add("ChemicalName");foreach(var c in new[]{"Qty_DM","Per_DM","Weight","Percentage","LowerLimit","UpperLimit","do_chech_G"})detail.Columns.Add(c,typeof(decimal));detail.Columns.Add("Da_Can_Du",typeof(int));detail.Columns.Add("ID",typeof(long));detail.Columns.Add("UserDate",typeof(DateTime));detail.Columns.Add("Temp");detail.Columns.Add("Humidity");detail.Columns.Add("UserID");
 detail.Rows.Add("W_MAIN","Main",0.0326m,98.8m,0m,0m,0m,0m,0m,0,DBNull.Value,DBNull.Value,"","","");detail.Rows.Add("W_B","Bot B",0.0004m,1.2m,0m,0m,0m,0m,0m,0,DBNull.Value,DBNull.Value,"","","");
 var actual=new DataTable();actual.Columns.Add("ChemicalID_S");actual.Columns.Add("Weight",typeof(decimal));actual.Columns.Add("Unit");actual.Columns.Add("Percentage",typeof(decimal));actual.Columns.Add("ID",typeof(long));actual.Columns.Add("UserDate",typeof(DateTime));actual.Columns.Add("UserID");actual.Columns.Add("Temp");actual.Columns.Add("Humidity");
 actual.Rows.Add("W_MAIN",36m,"G",5m,123L,DateTime.Today,"TEST","25","60");
 var result=(DataTable)Call(projector,"Details",detail,actual,(Func<DataRow,bool>)(r=>r["ChemicalIDs"].ToString()=="W_B"));
 Check((decimal)result.Rows[0]["Weight"]==0.036m,"Gram actual converted to canonical kg");Check((decimal)result.Rows[1]["Qty_DM"]==0.036m*1.2m/98.8m,"Secondary target follows actual main after commit");
 Check((decimal)detail.Rows[0]["Weight"]==0m,"Projection does not mutate displayed source before validation");Check((long)result.Rows[0]["ID"]==123L,"Real saved ID retained");
 Check((decimal)result.Rows[1]["Weight"]==0m&&(int)result.Rows[1]["Da_Can_Du"]==0,"Unsaved secondary remains pending");
 var summary=new DataTable();summary.Columns.Add("ChemicalID");summary.Columns.Add("BatchNo",typeof(int));foreach(var c in new[]{"Total_Weight","Total_Percentage","Total_DinhMuc","LowerLimit","UpperLimit"})summary.Columns.Add(c,typeof(decimal));summary.Columns.Add("Da_Can_Du",typeof(int));
 summary.Rows.Add("WP_TEST",2,0m,0m,0.04m,0.04m,0.04m,0);summary.Rows.Add("WP_TEST",3,0m,0m,0.05m,0.05m,0.05m,0);
 Call(projector,"Summary",summary,result,actual,"WP_TEST",2);
 Check((decimal)summary.Rows[0]["LowerLimit"]==0.038m&&(decimal)summary.Rows[0]["UpperLimit"]==0.042m,"Summary bounds match refreshed percentage and target");Check((int)summary.Rows[0]["Da_Can_Du"]==2,"Summary remains partial while secondary is missing");Check((decimal)summary.Rows[1]["Total_Weight"]==0m&&(int)summary.Rows[1]["Da_Can_Du"]==0,"Other me-n batches remain untouched");
 summary.Columns.Add("MergeHistoryTime");summary.Rows.Add("WP_TEST",2,4m,5m,4m,3.8m,4.2m,1,"8h30-9h30");
 Call(projector,"Summary",summary,result,actual,"WP_TEST",2);
 Check((decimal)summary.Rows[2]["Total_Weight"]==4m&&(int)summary.Rows[2]["Da_Can_Du"]==1,"Pending fast refresh never changes blue history of the same compound and batch");
 Check((string)Call(diag,"Redact","Password=secret;Pwd=abc;Other=OK")=="Password=***;Pwd=***;Other=OK","Log masks password values");
 Console.WriteLine("Save flow: "+count+" checks passed");return 0;
 }
}
