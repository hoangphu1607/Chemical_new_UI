using System;using System.Data;using System.IO;using System.Linq;using System.Reflection;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using DevExpress.XtraGrid;using DevExpress.XtraGrid.Views.Grid;
using FormType=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
class SummaryNoSortTests
{
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;static FormType form;static int checks;
 static object Get(string name){return typeof(FormType).GetField(name,Flags).GetValue(form);}
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;}
 static void Format(){var task=(Task)typeof(FormType).GetMethod("_Grid1",Flags).Invoke(form,null);while(!task.IsCompleted){Application.DoEvents();Thread.Sleep(1);}task.GetAwaiter().GetResult();}
 static DataTable Fixture()
 {
  var table=new DataTable();foreach(string field in new[]{"No","ReportTime","ChemicalID","ChemicalName","Stage","Factory","Total_DinhMuc","Total_Weight","Total_Percentage","UserDate","QrCode_Box","Temp","Humidity"})table.Columns.Add(field,typeof(string));
  foreach(string no in new[]{"8","1","5","6","4","2","9","3","7"}){var row=table.NewRow();row["No"]=no;row["ChemicalID"]="WP_TEST_"+no;table.Rows.Add(row);}return table;
 }
 [STAThread]static int Main(string[] args)
 {
  var table=Fixture();if(args.Length>0){var fixture=new DataSet();fixture.ReadXml(Path.GetFullPath(args[0]));table=fixture.Tables["Summary"].Copy();}Exception failure=null;form=new FormType();var handle=form.Handle;
  form.BeginInvoke(new Action(()=>{try
  {
   var grid=(GridControl)Get("gridControl1");var view=(GridView)Get("gridView1");grid.ForceInitialize();
   var focus=typeof(FormType).GetMethod("gridView1_FocusedRowChanged",Flags);view.FocusedRowChanged-=(DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventHandler)Delegate.CreateDelegate(typeof(DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventHandler),form,focus);
   grid.DataSource=table;view.FocusedRowHandle=view.LocateByValue("No","9");var selected=view.GetFocusedDataRow();Format();
   var labels=Enumerable.Range(0,view.DataRowCount).Select(i=>view.GetRowCellValue(i,"No").ToString()).ToArray();
   Check(labels.SequenceEqual(new[]{"1","2","3","4","5","6","7","8","9"}),"B5 grid must display numeric No order; actual="+string.Join(",",labels));
   Check(object.ReferenceEquals(grid.DataSource,table)&&table.Rows[0]["No"].ToString()=="8","Sorting must not replace/mutate the shared summary table");
   Check(object.ReferenceEquals(view.GetFocusedDataRow(),selected),"Sorting preserves the selected compound DataRow when its visible index moves");
   var split=table.Clone();foreach(string label in new[]{"10","6-10","6-2","7","6-1","6","2","1"}){var row=split.NewRow();row.ItemArray=(object[])table.Rows[0].ItemArray.Clone();row["No"]=label;split.Rows.Add(row);}grid.DataSource=split;Format();
   labels=Enumerable.Range(0,view.DataRowCount).Select(i=>view.GetRowCellValue(i,"No").ToString()).ToArray();Check(labels.SequenceEqual(new[]{"1","2","6","6-1","6-2","6-10","7","10"}),"n-1/n-2 sort together, not as decimal or lexical strings");
   split.Rows[0]["No"]="6.10";split.Rows[1]["No"]="6.2";view.RefreshData();Check(view.LocateByValue("No","6.2")<view.LocateByValue("No","6.10"),"Legacy decimal-style batch labels keep numeric suffix ordering");
   Console.WriteLine("Summary No sorting: "+checks+" checks passed");
  }catch(Exception ex){failure=ex;}finally{Application.ExitThread();}}));
  try{Application.Run();if(failure!=null)throw failure;return 0;}finally{typeof(FormType).GetMethod("KeepAwake",Flags).Invoke(form,new object[]{false});form.Dispose();}
 }
}
