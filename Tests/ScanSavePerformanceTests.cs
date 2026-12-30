// Run ONLY with the isolated build whose DB_SQL connection getters reject non-LocalDB.
// Unexpected popup calls throw in this build so failed tests never leave a modal dialog open.
// Exercises the real decoded-code scan method, stability wait, SQL save and UI refresh.
// No Form.Load, physical scanner, scale port, camera or production database writes.
using System;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Weigh_Chemical_LVL.Cls;
using Weigh_Chemical_LVL.Database;
using FormType=Weigh_Chemical_LVL.Frm.Weigh_Chemical;
class ScanSavePerformanceTests
{
 // Make child Visible assertions meaningful without running startup SQL, camera or COM setup.
 sealed class VisibleFixtureForm : FormType
 {
  protected override void OnLoad(EventArgs e) { }
  protected override void OnShown(EventArgs e) { }
  protected override bool ShowWithoutActivation { get { return true; } }
 }
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static FormType form;static SqlConnection db;static int checks;static long maxGap,lastTick;static readonly Stopwatch clock=Stopwatch.StartNew();
 static object Get(string field){return typeof(FormType).GetField(field,Flags).GetValue(form);}
 static void Set(string field,object value){typeof(FormType).GetField(field,Flags).SetValue(form,value);}
 static Task Invoke(string method,params object[] values){return (Task)typeof(FormType).GetMethod(method,Flags).Invoke(form,values);}
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
 static void Sql(string sql){using(var command=new SqlCommand(sql,db))command.ExecuteNonQuery();}
 static int Count(string chemical){using(var command=new SqlCommand("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID=@ID",db)){command.Parameters.AddWithValue("@ID",chemical);return Convert.ToInt32(command.ExecuteScalar());}}
 static long Pump(Task task){var watch=Stopwatch.StartNew();while(!task.IsCompleted&&watch.ElapsedMilliseconds<15000){Application.DoEvents();Thread.Sleep(1);}Check(task.IsCompleted,"Operation completes within 15s");task.GetAwaiter().GetResult();Application.DoEvents();return watch.ElapsedMilliseconds;}
 static object Result(Task task){return task.GetType().GetProperty("Result").GetValue(task);}
 static DataSet captured;
 static void ReplaceFixtureTable(string name,DataTable source,bool copyRows=true)
 {
  string columns=string.Join(",",source.Columns.Cast<DataColumn>().Select(c=>"["+c.ColumnName+"] "+(c.DataType==typeof(string)?"nvarchar(4000)":c.DataType==typeof(int)?"int":c.DataType==typeof(long)?"bigint":c.DataType==typeof(decimal)?"decimal(28,8)":c.DataType==typeof(DateTime)?"datetime":c.DataType==typeof(bool)?"bit":c.DataType==typeof(double)?"float":c.DataType==typeof(byte)?"tinyint":"nvarchar(4000)")));
  Sql("IF OBJECT_ID('dbo."+name+"') IS NOT NULL DROP TABLE dbo.["+name+"];CREATE TABLE dbo.["+name+"]("+columns+")");
  if(copyRows&&source.Rows.Count>0)using(var bulk=new SqlBulkCopy(db)){bulk.DestinationTableName="dbo.["+name+"]";foreach(DataColumn c in source.Columns)bulk.ColumnMappings.Add(c.ColumnName,c.ColumnName);bulk.WriteToServer(source);}
 }
 static void ScanCallback(string qr)
 {
  var scanner=Get("_scanner");var handler=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);
  var watch=Stopwatch.StartNew();handler(qr);Pump((Task)Get("_activeScanTask"));
  Console.WriteLine("Scanner callback "+qr+" ms="+watch.ElapsedMilliseconds+" armed="+Get("_ChoCan")+" status="+((Control)Get("lbl_thongbao")).Text);
  Check((bool)Get("_ChoCan"),"Full QR callback arms weighing");
 }
 static void ResetCapturedCase(GridView view,string id)
 {
  Sql("DELETE dbo.Weigh_Chemical WHERE ChemicalID='"+id+"'");
  typeof(FormType).GetMethod("ResetScaleRotationState",Flags).Invoke(form,null);
  var summary=(DataTable)((GridControl)Get("gridControl1")).DataSource;
  foreach(DataRow row in summary.Rows)if(row["ChemicalID"].ToString()==id){row["Total_Weight"]=0m;row["Da_Can_Du"]=0;}
  Select(view,id);Set("_TGC",0);Set("_User_Can","LVL86029");
 }
 static void CheckCapturedComponents(GridView view,string id,bool names)
 {
  ResetCapturedCase(view,id);
  var recipe=(DataTable)((GridControl)Get("gridControl3")).DataSource;
  string[] codes=recipe.Rows.Cast<DataRow>().Select(r=>r["ChemicalIDs"].ToString()).ToArray();
  string[] labels=recipe.Rows.Cast<DataRow>().Select(r=>r["ChemicalName"].ToString()).ToArray();
  for(int i=0;i<codes.Length;i++)
  {
   Console.WriteLine("Starting component "+i+" "+id+"/"+codes[i]);
   if(id=="WP01000260"&&i==1&&!names)
   {
    var scanner=Get("_scanner");var callback=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);
    callback("w126000496");Pump((Task)Get("_activeScanTask"));Check(!(bool)Get("_ChoCan")&&((Control)Get("lbl_thongbao")).Text.Contains("WC-SCAN-NOT-FOUND"),"User-supplied transposed code is rejected clearly without hanging");
    Check(Count(id)==1,"Incorrect component does not save or lose the first component");
   }
   ScanCallback(names?"Chemical Name: "+labels[i]:" "+codes[i].ToLowerInvariant()+" ");
   decimal target=(decimal)Get("_Qty_DM");
   if(id=="WP01000109"&&i==1)Check(Math.Round(target*1000m,1)==64.9m,"Photographed hardener target remains 64.9g after main actual 1299.0g");
   decimal actual=id=="WP01000109"&&i==0?1299m:Math.Round(target*1000m,1);form.display_Can1=actual.ToString(System.Globalization.CultureInfo.InvariantCulture);form.display_Unit1="G";
   var selected=view.GetFocusedDataRow();SaveFromEntry(1);Check(Count(id)==i+1,"Each component commits once through actual form save");
   Check(ReferenceEquals(view.GetFocusedDataRow(),selected)&&view.GetFocusedDataRow()["ChemicalID"].ToString()==id,"Save refresh and numeric sorting keep the selected compound aligned with details");
   Check(Get("_pendingCommittedSave")==null,"Saved component refresh completes");
  }
  Check(!((Control)Get("progressPanel1")).Visible,"Full two-component workflow clears loading overlay");
  Console.WriteLine("Captured LVL fixture completed "+id+" with "+(names?"QR names":"component codes")+" and user LVL86029");
 }
 static void CheckCapturedLiveFrames(GridView view,string id="WP01000260")
 {
  ResetCapturedCase(view,id);decimal main=0m,secondary=0m;
  var recipe=(DataTable)((GridControl)Get("gridControl3")).DataSource;string mainName=recipe.Rows[0]["ChemicalName"].ToString(),secondaryName=recipe.Rows[1]["ChemicalName"].ToString();
  var update=typeof(FormType).GetMethod("UpdateScaleUI",Flags);
  using(var timer=new System.Windows.Forms.Timer{Interval=80})
  {
   timer.Tick+=(s,e)=>
   {
    form.display_Can2=main.ToString(System.Globalization.CultureInfo.InvariantCulture);form.display_Unit2="KG";
    form.display_Can1=secondary.ToString(System.Globalization.CultureInfo.InvariantCulture);form.display_Unit1="G";
    update.Invoke(form,new object[]{2,main,form.display_Can2,"KG"});update.Invoke(form,new object[]{1,secondary,form.display_Can1,"G"});
   };
   timer.Start();ScanCallback("Chemical Name: "+mainName);main=id=="WP01000109"?1.299m:Math.Round((decimal)Get("_Qty_DM"),3);
   var previous=(Task)Get("_activeSaveTask");var watch=Stopwatch.StartNew();while((object.ReferenceEquals(previous,Get("_activeSaveTask"))||!((Task)Get("_activeSaveTask")).IsCompleted)&&watch.ElapsedMilliseconds<7000){Application.DoEvents();Thread.Sleep(5);}Pump((Task)Get("_activeSaveTask"));Check(Count(id)==1,"Continuous KG frames auto-save first component on scale2");
   ScanCallback("Chemical Name: "+secondaryName);secondary=Math.Round((decimal)Get("_Qty_DM")*1000m,1);
   previous=(Task)Get("_activeSaveTask");watch.Restart();while((object.ReferenceEquals(previous,Get("_activeSaveTask"))||!((Task)Get("_activeSaveTask")).IsCompleted)&&watch.ElapsedMilliseconds<7000){Application.DoEvents();Thread.Sleep(5);}Pump((Task)Get("_activeSaveTask"));timer.Stop();
   Check(Count(id)==2&&Get("_pendingCommittedSave")==null,"Continuous frames + held main load allow secondary scan and auto-save on scale1 without restart");
  }
  Console.WriteLine("Captured KG-to-G live-frame transition passed for "+id);
 }
 static void CheckSecondScanWhileSqlWaits(GridView view,string id="WP01000260")
 {
  ResetCapturedCase(view,id);
  var recipe=(DataTable)((GridControl)Get("gridControl3")).DataSource;string mainCode=recipe.Rows[0]["ChemicalIDs"].ToString(),secondaryCode=recipe.Rows[1]["ChemicalIDs"].ToString(),secondaryName=recipe.Rows[1]["ChemicalName"].ToString();
  ScanCallback(mainCode);form.display_Can1=Math.Round((decimal)Get("_Qty_DM")*1000m,1).ToString(System.Globalization.CultureInfo.InvariantCulture);form.display_Unit1="G";SaveFromEntry(1);
  Check(Count(id)==1&&!(bool)Get("_ChoCan"),"Slow-read case first commits the main component before scanning its secondary");
  using(var blocker=new SqlConnection(db.ConnectionString))
  {
   blocker.Open();using(var held=blocker.BeginTransaction())
   {
    // Hold a deterministic lock rather than relying on a non-changing update to retain one.
    using(var command=new SqlCommand("SELECT COUNT(*) FROM dbo.Weigh_Chemical_Percentage WITH (TABLOCKX,HOLDLOCK)",blocker,held))command.ExecuteScalar();
    var helper=Get("ClsExecuteSQL");helper.GetType().GetField("_cachedPercentageMap",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
    var scanner=Get("_scanner");var callback=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);
    var release=Task.Run(async()=>{await Task.Delay(2500);held.Rollback();});
    try
    {
     callback("Chemical Name: "+secondaryName);var scan=(Task)Get("_activeScanTask");Pump(Task.Delay(150));
     Check(!scan.IsCompleted,"Second scan really waits for blocked SQL percentage read; status="+((Control)Get("lbl_thongbao")).Text+" armed="+Get("_ChoCan"));
     callback("W_OTHER");Check(ReferenceEquals(scan,Get("_activeScanTask")),"A further scan cannot replace the pending second scan");
     Check(((Control)Get("lbl_thongbao")).Text.Contains("WC-SCAN-BUSY"),"Pending scan is explained instead of silently dropping the next QR");
     var monitor=(System.Windows.Forms.Timer)Get("_scanWaitTimer");Check(monitor.Interval==15000,"Production scan wait warning starts after 15 seconds");monitor.Interval=200;
     Pump(Task.Delay(350));Check(((Control)Get("lbl_thongbao")).Text.Contains("WC-SCAN-SLOW")&&((Control)Get("lbl_thongbao")).Text.Contains("READ_TOLERANCE"),"Slow scan reports the exact waiting phase and operation");
     Pump(scan);Check((bool)Get("_ChoCan")&&((Control)Get("lbl_ma_hc")).Text==secondaryCode,"Second scan resumes with correct component after SQL lock is released");
     Check(Count(id)==1,"Scan wait and repeat QR never INSERT a second weighing");
     Check(Get("_scanWaitTimer")==null,"Scan wait monitor is disposed after completion");
    }
    finally{Pump(release);}
   }
  }
  Console.WriteLine("Blocked SQL second-scan recovery and diagnostic remarks passed");
 }
 static void BoxCallback(string code,bool delayLock=false)
 {
  var scanner=Get("_scanner");var callback=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);
  var label=(Control)Get("lbl_qrc_ma_thung");label.Text="";var watch=Stopwatch.StartNew();
  if(delayLock)
  {
   using(var blocker=new SqlConnection(db.ConnectionString))
   {
    blocker.Open();using(var held=blocker.BeginTransaction())
    using(var timer=new System.Windows.Forms.Timer{Interval=100})
    {
     using(var command=new SqlCommand("SELECT COUNT(*) FROM dbo.QIP_Chemical_ScanLock WITH(TABLOCKX,HOLDLOCK)",blocker,held))command.ExecuteScalar();
     var release=Task.Run(async()=>{await Task.Delay(700);held.Rollback();});bool checkedWaiting=false;Exception failure=null;Task scan=null;
     timer.Tick+=(sender,args)=>{timer.Stop();try{Check(scan!=null&&!scan.IsCompleted&&label.Text.Length==0,"Box is not accepted before delayed report locking finishes");callback(code);Check(ReferenceEquals(scan,Get("_activeScanTask")),"Repeated box scan cannot start a second task while report lock is pending");checkedWaiting=true;}catch(Exception ex){failure=ex;}};
     timer.Start();callback(code);scan=(Task)Get("_activeScanTask");Pump(scan);Pump(release);timer.Stop();if(failure!=null)throw failure;Check(checkedWaiting,"Pending lock was observed through the real UI message loop");
    }
   }
  }
  else{callback(code);Pump((Task)Get("_activeScanTask"));}
  Check(label.Text==code&&!(bool)Get("_ChoCan"),"Validated box is ready without starting component weighing");
  Check(!((Control)Get("progressPanel1")).Visible,"Box scan clears the loading overlay");
  Console.WriteLine("Box callback completed ms="+watch.ElapsedMilliseconds);
 }
 static void CheckBoxesAcrossCompounds(GridView view)
 {
  var combo=(ComboBox)Get("cbb_Xuong");var changed=(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),form,typeof(FormType).GetMethod("cbb_Xuong_SelectedIndexChanged",Flags));combo.SelectedIndexChanged-=changed;
  try{combo.DataSource=null;combo.Items.Clear();combo.Items.Add("B5");combo.SelectedIndex=0;}finally{combo.SelectedIndexChanged+=changed;}
  string[] ids={"WP01000260","WP01000177"};string[] boxes={"PKB12345678901","PKB12345678902"};
  Sql("DELETE dbo.Weigh_Chemical WHERE ChemicalID IN ('WP01000260','WP01000177');DELETE dbo.QIP_Chemical_ScanLock");
  ResetCapturedCase(view,ids[0]);
  for(int round=0;round<ids.Length;round++)
  {
   string id=ids[round];if(round>0)Select(view,id);Set("_TGC",0);Set("_User_Can","LVL86029");
   Check(Info.LockScanner!=null&&Info.LockScanner.Count>0,"Compound line loader produced nonempty real report lock input");
   BoxCallback(boxes[round],round==1);
   var recipe=(DataTable)((GridControl)Get("gridControl3")).DataSource;var codes=recipe.Rows.Cast<DataRow>().Select(r=>r["ChemicalIDs"].ToString()).ToArray();
   for(int component=0;component<codes.Length;component++)
   {
    Check(((Control)Get("lbl_qrc_ma_thung")).Text==boxes[round],"Same validated box is retained between components");
    ScanCallback(codes[component]);form.display_Can1=Math.Round((decimal)Get("_Qty_DM")*1000m,1).ToString(System.Globalization.CultureInfo.InvariantCulture);form.display_Unit1="G";SaveFromEntry(1);
    Check(Count(id)==component+1,"Box journey saves each component exactly once");
    if(component==0)
    {
     var input=Get("_scanner");var attempt=(Action<string>)input.GetType().GetField("OnScanCompleted",Flags).GetValue(input);attempt(boxes[1-round]);Pump((Task)Get("_activeScanTask"));
     Check(((Control)Get("lbl_qrc_ma_thung")).Text==boxes[round]&&Count(id)==1&&Convert.ToString(Get("_can_xong"))=="NO","Switching boxes halfway through a compound stays rejected and keeps the saved first component");
    }
   }
   Check(((Control)Get("lbl_qrc_ma_thung")).Text.Length==0&&Get("_can_xong")==null&&!(bool)Get("_ChoCan"),"Completing the compound naturally releases its box for the next compound");
  }
  using(var command=new SqlCommand("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE (ChemicalID='WP01000260' AND QrCode_Box='PKB12345678901') OR (ChemicalID='WP01000177' AND QrCode_Box='PKB12345678902')",db))Check(Convert.ToInt32(command.ExecuteScalar())==4,"Both compounds keep their own box on all four committed rows");
  using(var command=new SqlCommand("SELECT COUNT(*) FROM (SELECT ImportDate,Timework,RY,Lean FROM dbo.QIP_Chemical_ScanLock GROUP BY ImportDate,Timework,RY,Lean HAVING COUNT(*)>1) d",db))Check(Convert.ToInt32(command.ExecuteScalar())==0,"Repeated report locking retains existing idempotent behavior");
  var scanner=Get("_scanner");var callback=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);callback("PKB00000000000");Pump((Task)Get("_activeScanTask"));Check(((Control)Get("lbl_qrc_ma_thung")).Text.Length==0&&Count(ids[1])==2,"Unknown box stays rejected without changing saved weights");
  Set("_isExtraWeighMode",true);try
  {
   using(var blocker=new SqlConnection(db.ConnectionString))
   {
    blocker.Open();using(var held=blocker.BeginTransaction())
    {
     using(var command=new SqlCommand("SELECT COUNT(*) FROM dbo.QIP_Chemical_ScanLock WITH(TABLOCKX,HOLDLOCK)",blocker,held))command.ExecuteScalar();
     BoxCallback(boxes[0]);held.Rollback();
    }
   }
  }finally{Set("_isExtraWeighMode",false);}
  Console.WriteLine("Complete compound A -> scan next box -> complete compound B passed without restarting");
 }
 static void Select(GridView view,string id,int batch=1)
 {
  for(int i=0;i<view.DataRowCount;i++){var row=view.GetDataRow(i);if(row["ChemicalID"].ToString()==id&&Convert.ToInt32(row["BatchNo"])==batch){view.FocusedRowHandle=i;var load=Invoke("LoadFocusedChemicalAsync");Pump(load);Check((bool)Result(load),"Selected batch detail loaded");((Control)Get("lbl_qrc_ma_thung")).Text="PK_TEST";return;}}
  throw new Exception("Missing test batch "+id+"/"+batch);
 }
 static void SaveFromEntry(int scale)
 {typeof(FormType).GetMethod("_Save",Flags).Invoke(form,new object[]{scale});Pump((Task)Get("_activeSaveTask"));}
 static void CheckSplitWorkflows(GridView view)
 {
  Set("_TGC",0);Select(view,"WP_PERF_SPLIT");int choices=0;
  using(var timer=new System.Windows.Forms.Timer{Interval=25})
  {
   timer.Tick+=(s,e)=>{foreach(Form dialog in Application.OpenForms.Cast<Form>().ToArray())if(dialog.GetType().Name=="frm_Dialogchoice"){dialog.GetType().GetProperty("SelectedColor").SetValue(dialog,15);choices++;dialog.DialogResult=DialogResult.OK;dialog.Close();}};
   timer.Start();var scan=Invoke("_TimTenHoaChatTheoMa","W_MAIN");Pump(scan);timer.Stop();Check((bool)Result(scan)&&choices==1,"30kg scan opens split dialog and accepts 15kg standard");
  }
  string key=(string)Get("_SplitBatchKey");form.display_Can1="14.500";form.display_Unit1="KG";SaveFromEntry(1);
  Check(Count("WP_PERF_SPLIT")==0&&DataLocal.Instant.GetPartialCount(key)==1&&DataLocal.Instant.GetPartialTotal(key)==14.5m,"First 14.5kg load stays in SQLite only");
  var first=(Task)Get("_activeSaveTask");SaveFromEntry(1);Check(object.ReferenceEquals(first,Get("_activeSaveTask"))&&DataLocal.Instant.GetPartialCount(key)==1,"Holding the first load cannot save it again before unload");
  var unload=typeof(FormType).GetMethod("ShouldWaitForSplitUnload",Flags);bool waiting=true;
  for(int i=0;i<20&&waiting;i++){waiting=(bool)unload.Invoke(form,new object[]{1,0m});if(waiting)Pump(Task.Delay(100));}
  Check(!waiting,"Several stable zero readings release the next load");
  object[] values={30m,0m,0};decimal remaining=(decimal)typeof(FormType).GetMethod("GetSplitTargetWeight",Flags).Invoke(form,values);Check(remaining==15.5m,"Final target compensates actual first load");
  form.display_Can1="15.500";form.display_Unit1="KG"; // A real new scale frame carries both fields after the unload/reset.
  SaveFromEntry(1);Check(Count("WP_PERF_SPLIT")==1&&DataLocal.Instant.GetPartialCount(key)==0,"Final load writes one SQL total and removes only confirmed partials; status="+((Control)Get("lbl_thongbao")).Text+" rows="+Count("WP_PERF_SPLIT")+" partials="+DataLocal.Instant.GetPartialCount(key));
  using(var command=new SqlCommand("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_PERF_SPLIT'",db))Check(Convert.ToDecimal(command.ExecuteScalar())==30m,"Saved SQL total is 14.5+15.5kg");
  foreach(int batch in new[]{1,2})
  {
   Select(view,"WP_TARE",batch);var scan=Invoke("_TimTenHoaChatTheoMa","W_TARE");Pump(scan);Check((bool)Result(scan)&&Count("WP_TARE")==batch-1,"n-"+batch+" scan alone does not save or inherit the previous batch weight");
   form.display_Can1=batch==1?"1.000":"0.990";form.display_Unit1="KG";SaveFromEntry(1);Check(Count("WP_TARE")==batch,"n-"+batch+" physically weighed and saved separately");
  }
  using(var command=new SqlCommand("SELECT COUNT(DISTINCT BatchNo) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_TARE'",db))Check(Convert.ToInt32(command.ExecuteScalar())==2,"Separate n-1/n-2 rows keep distinct batch keys");
  Select(view,"WP_TARE",1);var duplicate=Invoke("_TimTenHoaChatTheoMa","W_TARE");Pump(duplicate);Check(!(bool)Result(duplicate)&&Count("WP_TARE")==2,"Rescanning saved n-1 refuses another weighing without duplicate SQL");
  Console.WriteLine("Full form >15kg and n-1/n-2 workflows passed.");
 }
 static void CheckMergedPlanScans(GridView view)
 {
  Sql("CREATE TABLE dbo.Weigh_Chemical_Mapping(cldh nvarchar(250),SupplierChemicalName nvarchar(250),IsActive bit)");
  var service=typeof(Info).Assembly.GetType("Weigh_Chemical_LVL.Cls.MergedTimeWeighing",true);
  var merge=Activator.CreateInstance(service,new object[]{"B7",new DateTime(2026,11,30),"8h30-9h30","10h30-11h30"});
  Pump((Task)service.GetMethod("LoadAsync").Invoke(merge,new object[]{null,null}));
  Set("_mergedTimes",merge);((GridControl)Get("gridControl1")).DataSource=service.GetProperty("Summary").GetValue(merge);Set("_TGC",0);
  Select(view,"WP_CHANGE");Sql("UPDATE dbo.QIP_Chemical_report_detail SET NormQty=NormQty+0.516 WHERE ChemicalID='WP_CHANGE' AND ReportID=2");
  // The isolated diagnostic adapter captures this expected popup instead of showing a modal dialog.
  Environment.SetEnvironmentVariable("CODEX_MERGE_PLAN_CAPTURE","1");
  try
  {
   foreach(string qr in new[]{"W_MAIN","Chemical Name: Main"})
   {
    Environment.SetEnvironmentVariable("CODEX_MERGE_PLAN_MESSAGE",null);
    var scanner=Get("_scanner");var callback=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);
    callback(qr);Pump((Task)Get("_activeScanTask"));
    string message=Environment.GetEnvironmentVariable("CODEX_MERGE_PLAN_MESSAGE")??"";
    Check(message.Contains("WC-MERGE-PLAN-CHANGED")&&message.Contains("CHECK_MERGE_PLAN")&&message.Contains("+0.516 kg"),"Code and name scanner paths explain changed plan before weighing");
    Check(!(bool)Get("_ChoCan")&&Count("WP_CHANGE")==0,"Changed plan neither arms scales nor inserts actual weights");
    Check(!((Control)Get("progressPanel1")).Visible,"Rejected plan scan closes the loading overlay");
   }
   Select(view,"WP_B");ScanCallback("W_MAIN");form.display_Can1="988.0";form.display_Unit1="G";SaveFromEntry(1);
   Check(Count("WP_B")==2,"Unchanged merged main component saves once per source hour");
   ScanCallback("W_BOT");Check(((Control)Get("lbl_qrc_ma_thung")).Text=="PK_TEST","Secondary scan reuses the main component's box without another box scan");
   form.display_Can1="12.0";form.display_Unit1="G";SaveFromEntry(1);
   Check(Count("WP_B")==4&&Get("_pendingCommittedSave")==null,"Second merged component commits both source hours without restarting");
   Select(view,"WP_PERF_SPLIT");
   using(var timer=new System.Windows.Forms.Timer{Interval=25})
   {
    timer.Tick+=(s,e)=>{foreach(Form dialog in Application.OpenForms.Cast<Form>().ToArray())if(dialog.GetType().Name=="frm_Dialogchoice"){dialog.GetType().GetProperty("SelectedColor").SetValue(dialog,15);dialog.DialogResult=DialogResult.OK;dialog.Close();}};
    timer.Start();ScanCallback("W_MAIN");timer.Stop();
   }
   string key=(string)Get("_SplitBatchKey");form.display_Can1="14.500";form.display_Unit1="KG";SaveFromEntry(1);
   Check(DataLocal.Instant.GetPartialCount(key)==1&&DataLocal.Instant.GetPartialTotal(key)==14.5m,"Merged >15kg main keeps its first load in isolated SQLite");
   Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL)VALUES(2,'WP_PERF_SPLIT',0.516,'C')");
   var unload=typeof(FormType).GetMethod("ShouldWaitForSplitUnload",Flags);bool waiting=true;
   for(int i=0;i<20&&waiting;i++){waiting=(bool)unload.Invoke(form,new object[]{1,0m});if(waiting)Pump(Task.Delay(100));}
   Check(!waiting,"Merged split load can be unloaded normally");
   Environment.SetEnvironmentVariable("CODEX_MERGE_PLAN_MESSAGE",null);
   form.display_Can1="15.500";form.display_Unit1="KG";SaveFromEntry(1);
   string saveError=Environment.GetEnvironmentVariable("CODEX_MERGE_PLAN_MESSAGE")??"";
   Check(saveError.Contains("WC-MERGE-PLAN-CHANGED")&&saveError.Contains("WC-SAVE-NOT-SAVED"),"Mid-weigh plan change reports not-written outcome with detailed plan remark");
   Check(Count("WP_PERF_SPLIT")==0&&DataLocal.Instant.GetPartialTotal(key)>=14.5m,"Final save rechecks plan and retains partials instead of inserting or discarding them");
  }
  finally{Environment.SetEnvironmentVariable("CODEX_MERGE_PLAN_CAPTURE",null);}
  Console.WriteLine("Merged plan scan/save: "+checks+" checks passed; code/name preflight, same-box secondary, changed-plan partial preservation; LocalDB/SQLite only");
 }
 [STAThread]static int Main(string[] values)
 {
  string root=Path.GetFullPath(values[0]);Directory.CreateDirectory(root);string original=Environment.CurrentDirectory;
  bool slowConfiguration=values.Length>2&&values[2]=="slow-configuration";
  bool splitOnly=values.Length>2&&values[2]=="split-workflows";
  bool mergePlanMode=values.Length>2&&values[2]=="merge-plan";
  bool capturedMode=values.Length>3&&values[2]=="captured-components";
  if(capturedMode){captured=new DataSet();captured.ReadXml(values[3]);}
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  string name="CodexScanPerf_"+Guid.NewGuid().ToString("N");string masterString=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=5";
  using(var master=new SqlConnection(masterString))
  {
   master.Open();using(var command=new SqlCommand("CREATE DATABASE ["+name+"] ON PRIMARY(NAME=N'"+name+"',FILENAME=N'"+Path.Combine(root,name+".mdf")+"') LOG ON(NAME=N'"+name+"_log',FILENAME=N'"+Path.Combine(root,name+".ldf")+"')",master))command.ExecuteNonQuery();
   try
   {
    var builder=new SqlConnectionStringBuilder(masterString){InitialCatalog=name};
    var assembly=typeof(Info).Assembly;var config=assembly.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect");config.GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{builder.ConnectionString});Info.CurrentFactory=Info.Factory.LHG;
    var routing=assembly.GetType("DB_SQL.ConnectDB",true);var connectionProperty=routing.GetProperty("StringCnn_EIP",BindingFlags.Static|BindingFlags.NonPublic);
    Check(new SqlConnectionStringBuilder((string)connectionProperty.GetValue(null)).InitialCatalog==name,"Isolated routing enforced before any app SQL call");
    using(db=new SqlConnection(builder.ConnectionString))
    {
     db.Open();var fixture=Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MergedTimeTests.exe")).GetType("MergedTimeTests");var statics=BindingFlags.Static|BindingFlags.NonPublic;
     fixture.GetField("factory",statics).SetValue(null,"LHG");fixture.GetField("db",statics).SetValue(null,db);fixture.GetMethod("Schema",statics).Invoke(null,null);
     Sql(File.ReadAllText(values[1]));
     Sql("CREATE TABLE dbo.Weigh_Setup(IP_Local_Machine varchar(50),Assets varchar(20),Name_Weigh nvarchar(30));INSERT dbo.Weigh_Setup VALUES('127.0.0.1','1',N'CÂN 1'),('127.0.0.1','2',N'CÂN 2');CREATE TABLE dbo.Weigh_Limit(UserID varchar(10),Admin int);CREATE TABLE dbo.QIP_Report_TemHumGlue(Temp varchar(50),Humidity varchar(50),Hours varchar(20),Position varchar(50),date datetime);INSERT dbo.QIP_Report_TemHumGlue VALUES('25','60','08','KEO',GETDATE());CREATE TABLE dbo.Weigh_Chemical_Percentage(ChemicalType varchar(30),Percentage decimal(18,4),Dcm int);INSERT dbo.Weigh_Chemical_Percentage VALUES('Main',0.1,3),('Processing',0.03,3),('B',0.0002,3),('Hard',0.0005,3)");
     for(int i=0;i<6;i++)fixture.GetMethod("Add",statics).Invoke(null,new object[]{"WP_PERF"+i,4m,-1m,2m});
     fixture.GetMethod("Add",statics).Invoke(null,new object[]{"WP_PERF_SPLIT",30m,-1m,2m});
     if(capturedMode)
     {
      Sql("CREATE TABLE dbo.Weigh_Code_Box(QrCode_Box varchar(100),Fac varchar(50));INSERT dbo.Weigh_Code_Box VALUES('PKB12345678901','B5'),('PKB12345678902','B5');CREATE TABLE dbo.QIP_Chemical_ScanLock(ImportDate varchar(20),Timework varchar(150),RY varchar(100),Lean varchar(100))");
      ReplaceFixtureTable("QIP_Chemical_report",captured.Tables["Reports"]);ReplaceFixtureTable("QIP_Chemical_report_detail",captured.Tables["Plan"]);
      ReplaceFixtureTable("GLUES",captured.Tables["GLUES"]);ReplaceFixtureTable("clzl",captured.Tables["clzl"]);ReplaceFixtureTable("Weigh_Chemical_Percentage",captured.Tables["Percentage"]);
      Sql("DELETE dbo.Weigh_Chemical;EXEC sp_rename 'dbo.Weigh_Chemical.BatchNo','SplitBatchNo','COLUMN'");
      Info.CurrentFactory=Info.Factory.LVL;
     }
     string sqlite=Path.Combine(root,"sqlite-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(sqlite);Environment.CurrentDirectory=sqlite;SQLitePCL.Batteries_V2.Init();DataLocal.Instant.CreateTable();
     form=capturedMode||mergePlanMode?(FormType)new VisibleFixtureForm():new FormType();
     if(capturedMode||mergePlanMode){form.ShowInTaskbar=false;form.WindowState=FormWindowState.Normal;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-20000,-20000);form.Opacity=0;form.Show();Check(form.Visible,"Parent form is visible for real loading-overlay visibility checks");}
     var handle=form.Handle;var grid=(GridControl)Get("gridControl1");var view=(GridView)Get("gridView1");grid.ForceInitialize();((GridControl)Get("gridControl2")).ForceInitialize();((GridControl)Get("gridControl3")).ForceInitialize();
     SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());Control.CheckForIllegalCrossThreadCalls=true;
     Exception workflowFailure=null;
     form.BeginInvoke(new Action(()=>
     {
      try
      {
     var focused=typeof(FormType).GetMethod("gridView1_FocusedRowChanged",Flags);view.FocusedRowChanged-=(DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventHandler)Delegate.CreateDelegate(typeof(DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventHandler),form,focused);
     var helper=Get("ClsExecuteSQL");
     if(capturedMode)
     {
      var connection=(SqlConnection)helper.GetType().GetField("con").GetValue(helper);
      connection.StateChange+=(sender,args)=>{if(args.CurrentState==ConnectionState.Open)using(var seed=new SqlCommand("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE",connection))seed.ExecuteNonQuery();};
     }
     if(capturedMode){grid.DataSource=captured.Tables["Summary"].Copy();Pump(Invoke("_Grid1"));}
     else{var summaryTask=(Task<DataTable>)helper.GetType().GetMethod("_Tong_Hoa_Chat").Invoke(helper,new object[]{"B7",new DateTime(2026,11,30),"8h30-9h30"});Pump(summaryTask);grid.DataSource=summaryTask.Result;}
     Set("_ipLocal_machine","127.0.0.1");Set("_User_Can","TEST");Set("_reportDataReady",true);Set("_TGC",3);
     lastTick=clock.ElapsedMilliseconds;using(var timer=new System.Windows.Forms.Timer{Interval=25})
     {
      timer.Tick+=(sender,e)=>{long now=clock.ElapsedMilliseconds;maxGap=Math.Max(maxGap,now-lastTick);lastTick=now;};timer.Start();
      for(int i=0;i<(capturedMode||splitOnly||mergePlanMode?0:slowConfiguration?1:6);i++)
      {
       string id="WP_PERF"+i;view.FocusedRowHandle=view.LocateByValue("ChemicalID",id);
       var load=Invoke("LoadFocusedChemicalAsync");long loadMs=Pump(load);Check((bool)Result(load),"Actual detail/line loading succeeds");((Control)Get("lbl_qrc_ma_thung")).Text="PK_TEST";
       long scanMs;
       using(var blocker=new SqlConnection(builder.ConnectionString))
       {
        SqlTransaction held=null;Task release=Task.FromResult(true);
        if(slowConfiguration)
        {
         blocker.Open();held=blocker.BeginTransaction();using(var lockConfig=new SqlCommand("UPDATE dbo.Weigh_Chemical_Percentage SET Percentage=0.3",blocker,held))lockConfig.ExecuteNonQuery();
         release=Task.Run(async()=>{await Task.Delay(2500);held.Rollback();});
         helper.GetType().GetField("_cachedPercentageMap",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
         Console.WriteLine("Cold config probe starts on UI context="+SynchronizationContext.Current.GetType().Name+" thread="+Thread.CurrentThread.ManagedThreadId);
         var configClock=Stopwatch.StartNew();Pump((Task)helper.GetType().GetMethod("GetChemicalPercentageConfigAsync").Invoke(helper,null));
         Console.WriteLine("Cold config method ms="+configClock.ElapsedMilliseconds);
        }
        var scanClock=Stopwatch.StartNew();try{var scan=Invoke("_TimTenHoaChatTheoMa","W_MAIN");Pump(scan);scanMs=scanClock.ElapsedMilliseconds;Check((bool)Result(scan)&&(bool)Get("_ChoCan"),"Decoded scanner code arms normal weighing");}
        finally{release.GetAwaiter().GetResult();if(held!=null)held.Dispose();}
       }
       // Repeated same-code/wrong-code events while weighing must not start another task or alter target.
       var scanner=Get("_scanner");var handler=(Action<string>)scanner.GetType().GetField("OnScanCompleted",Flags).GetValue(scanner);
       decimal target=(decimal)Get("_Qty_DM");for(int n=0;n<100;n++)handler(n%2==0?"W_MAIN":"W_OTHER");Check((decimal)Get("_Qty_DM")==target&&Count(id)==0,"Repeated scanner events neither save nor change active target");
       int scale=i%2+1;form.display_Can1=form.display_Can2=i%2==0?"4.000":"4000.0";form.display_Unit1=form.display_Unit2=i%2==0?"KG":"G";
       var saveClock=Stopwatch.StartNew();var save=Invoke("SaveWeighingAsync",scale);Pump(save);long saveMs=saveClock.ElapsedMilliseconds;
       var attempt=Get("_saveAttempt");Check((bool)attempt.GetType().GetField("Committed").GetValue(attempt)&&Count(id)==1,"Actual form save commits exactly one weighing row");
       Check(Get("_pendingCommittedSave")==null&&(bool)Get("_reportDataReady")&&(bool)Get("_detailDataReady")&&((Control)Get("gridControl1")).Enabled,"After save UI is ready for next compound without full report reload");
       Check(((Control)Get("lbl_thongbao")).Text.Contains("WC-SAVE-OK"),"Success has the correct screenshot remark");
       Console.WriteLine("Round="+i+" Scale="+scale+" NativeUnit="+(i%2==0?"KG":"G")+" DetailLoadMs="+loadMs+" ScanMs="+scanMs+" SaveIncludingStabilityMs="+saveMs+" MaxUiTickGapMs="+maxGap);
      }
      timer.Stop();
     }
     if(mergePlanMode)CheckMergedPlanScans(view);
     else if(capturedMode)
     {
      string chemical=values.Length>4?values[4]:"WP01000260";
      CheckCapturedComponents(view,chemical,false);CheckCapturedComponents(view,chemical,true);
      if(values.Length<=4)CheckCapturedComponents(view,"WP01000177",true);
      CheckCapturedLiveFrames(view,chemical);
      if(values.Length<=4)CheckBoxesAcrossCompounds(view);
      CheckSecondScanWhileSqlWaits(view,chemical);
      Console.WriteLine("Captured second-component scan: "+checks+" checks passed");
     }
     else if(slowConfiguration)
     {
      Check(maxGap<1000,"Slow percentage configuration does not block UI");
      var readClock=Stopwatch.StartNew();
      int ticks=0;using(var timer=new System.Windows.Forms.Timer{Interval=25})
      {
       timer.Tick+=(s,e)=>ticks++;timer.Start();Pump(DB_SQL.ConnectDB.FillDataTable("WAITFOR DELAY '00:00:01';SELECT CAST(0.0004 AS decimal(18,6)) AS Weight",DB_SQL.Database.EIP));timer.Stop();
      }
      Check(ticks>15,"Hardener/name lookup SQL reader remains asynchronous on UI thread");
      Console.WriteLine("General SQL delayed read ms="+readClock.ElapsedMilliseconds+" UI ticks="+ticks);
      ticks=0;
      using(var timer=new System.Windows.Forms.Timer{Interval=25})
      {
       timer.Tick+=(s,e)=>ticks++;timer.Start();
       string query="WAITFOR DELAY '00:00:01';SELECT Name_Weigh FROM Weigh_Setup WHERE IP_Local_Machine = @IP AND Assets = @Assets";
       var one=DB_SQL.ConnectDB.SelectData(query,new[]{"127.0.0.1","1"},DB_SQL.Database.EIP);
       var two=DB_SQL.ConnectDB.SelectData(query,new[]{"127.0.0.1","2"},DB_SQL.Database.EIP);
       Pump(Task.WhenAll(one,two));timer.Stop();
       Check(ticks>15,"Parameterized scale lookup does not block UI");
       Check(one.Result.Rows[0][0].ToString()=="CÂN 1"&&two.Result.Rows[0][0].ToString()=="CÂN 2","Concurrent metadata queries use independent connections and preserve parameters");
      }
      Console.WriteLine("Slow configuration probe: max UI tick gap="+maxGap+"ms; "+(maxGap>=1000?"FOUND_UI_BLOCK while reading percentage configuration":"UI remained responsive"));
     }
     else
     {
      Check(maxGap<1000,"No UI event-loop gap of one second during scan/save workload");
      CheckSplitWorkflows(view);
      Console.WriteLine("Scan/save performance: "+checks+" checks passed; "+(splitOnly?">15kg + n-1/n-2":"normal saves + >15kg + n-1/n-2 + 600 scan events")+"; isolated routing/LocalDB/SQLite only; max UI tick gap="+maxGap+"ms");
     }
      }
      catch(Exception ex){workflowFailure=ex;}
      finally{Application.ExitThread();}
     }));
     Application.Run();
     if(workflowFailure!=null)throw new InvalidOperationException("Scan/save workload failed",workflowFailure);
    }
    return 0;
   }
   finally
   {
    if(form!=null){typeof(FormType).GetMethod("KeepAwake",Flags).Invoke(form,new object[]{false});form.Dispose();}
    Environment.CurrentDirectory=original;SqlConnection.ClearAllPools();using(var command=new SqlCommand("ALTER DATABASE ["+name+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;DROP DATABASE ["+name+"]",master))command.ExecuteNonQuery();
   }
  }
 }
}
