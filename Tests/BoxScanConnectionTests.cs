// Compile/run only with the isolated adapter build: DB_SQL getters reject non-LocalDB.
// Reproduces a delayed scan-lock callback closing a box validation connection it does not own.
using System;using System.Collections.Generic;using System.Data;using System.Data.SqlClient;using System.IO;using System.Reflection;using System.Threading.Tasks;
using Weigh_Chemical_LVL.Cls;
class BoxScanConnectionTests
{
 static int checks;
 static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;}
 static void Sql(SqlConnection db,string sql,SqlTransaction tx=null){using(var command=new SqlCommand(sql,db,tx))command.ExecuteNonQuery();}
 static SqlTransaction Hold(SqlConnection db,string table){var tx=db.BeginTransaction();using(var command=new SqlCommand("SELECT COUNT(*) FROM dbo."+table+" WITH(TABLOCKX,HOLDLOCK)",db,tx))command.ExecuteScalar();return tx;}
 static int Main(string[] args){Run(Path.GetFullPath(args[0])).GetAwaiter().GetResult();return 0;}
 static async Task Run(string root)
 {
  Directory.CreateDirectory(root);string name="CodexScanPerf_Box_"+Guid.NewGuid().ToString("N");
  string masterString=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=5";
  using(var master=new SqlConnection(masterString))
  {
   await master.OpenAsync();Sql(master,"CREATE DATABASE ["+name+"] ON PRIMARY(NAME=N'"+name+"',FILENAME=N'"+Path.Combine(root,name+".mdf")+"') LOG ON(NAME=N'"+name+"_log',FILENAME=N'"+Path.Combine(root,name+".ldf")+"')");
   try
   {
    var builder=new SqlConnectionStringBuilder(masterString){InitialCatalog=name};var app=typeof(Info).Assembly;var helperType=app.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
    app.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect").GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{builder.ConnectionString});Info.CurrentFactory=Info.Factory.LVL;
    var getter=app.GetType("DB_SQL.ConnectDB").GetProperty("StringCnn_EIP",BindingFlags.Static|BindingFlags.NonPublic);
    Check(new SqlConnectionStringBuilder((string)getter.GetValue(null)).InitialCatalog==name,"DB_SQL uses the disposable test database before scanner calls");
    using(var db=new SqlConnection(builder.ConnectionString))using(var scanBlocker=new SqlConnection(builder.ConnectionString))using(var boxBlocker=new SqlConnection(builder.ConnectionString))
    {
     await db.OpenAsync();await scanBlocker.OpenAsync();await boxBlocker.OpenAsync();
     Sql(db,"CREATE TABLE dbo.QIP_Chemical_ScanLock(ImportDate varchar(20),Timework varchar(40),RY varchar(40),Lean varchar(40));INSERT dbo.QIP_Chemical_ScanLock VALUES('2026-12-08','08h00-09h00','RY_TEST','B5-L1');CREATE TABLE dbo.Weigh_Code_Box(QrCode_Box varchar(100),Fac varchar(50));INSERT dbo.Weigh_Code_Box VALUES('PKB12345678901','B5')");
     Info.LockScanner=new List<InfoScanner>{new InfoScanner{ImportDate="2026-12-08",WorkTime="08h00-09h00",RY="RY_TEST",Lean="B5-L1"}};
     var helper=Activator.CreateInstance(helperType,true);using(var connection=(SqlConnection)helperType.GetField("con").GetValue(helper))
     {
      await (Task)helperType.GetMethod("OpenConnect").Invoke(helper,new object[]{connection});
      using(var lockScan=Hold(scanBlocker,"QIP_Chemical_ScanLock"))using(var lockBox=Hold(boxBlocker,"Weigh_Code_Box"))
      {
       var insert=helperType.GetMethod("_Insert_ScanLock");var lockTask=insert.Invoke(helper,null) as Task;
       var boxTask=(Task<bool>)helperType.GetMethod("_Check_Qrcode_Box").Invoke(helper,new object[]{"PKB12345678901","B5"});await Task.Delay(150);
       Check(!boxTask.IsCompleted,"Box query is deliberately waiting while the scan-lock read is also pending");
       lockScan.Rollback();await Task.Delay(200);
       if(lockTask!=null)await lockTask;
       bool remainedOpen=connection.State==ConnectionState.Open;
       lockBox.Rollback();bool accepted=false;Exception failure=null;try{accepted=await boxTask;}catch(Exception ex){failure=ex;Console.WriteLine("Reproduced CHECK_BOX error: "+ex.Message);}
       Check(remainedOpen&&failure==null&&accepted,"Completing scan-lock work must not close the independent in-flight box query");
       Check(lockTask!=null,"Scan-lock completion/errors are awaitable by the scanner");
      }
      await (Task)helperType.GetMethod("OpenConnect").Invoke(helper,new object[]{connection});
      var pending=Info.LockScanner;Info.LockScanner=null;
      await (Task)helperType.GetMethod("_Insert_ScanLock").Invoke(helper,null);
      Check(connection.State==ConnectionState.Open,"Missing lock input does not close a connection owned by the caller");
      Info.LockScanner=new List<InfoScanner>();await (Task)helperType.GetMethod("_Insert_ScanLock").Invoke(helper,null);
      Check(connection.State==ConnectionState.Open,"Empty lock input preserves caller connection ownership");
      Info.LockScanner=pending;Info.LockScanner.Add(new InfoScanner{ImportDate="2026-12-08",WorkTime="09h00-10h00",RY="RY_TEST",Lean="B5-L1"});
      await (Task)helperType.GetMethod("_Insert_ScanLock").Invoke(helper,null);
      using(var command=new SqlCommand("SELECT COUNT(DISTINCT Timework) FROM dbo.QIP_Chemical_ScanLock",db))Check(Convert.ToInt32(command.ExecuteScalar())==2,"Merged report locking keeps both original work times");
      Check(connection.State==ConnectionState.Open,"Writing new report locks also preserves the caller connection");
      Sql(db,"DROP TABLE dbo.QIP_Chemical_ScanLock");Exception lockError=null;
      try{await (Task)helperType.GetMethod("_Insert_ScanLock").Invoke(helper,null);}catch(Exception error){lockError=error;}
      Check(lockError?.GetBaseException() is SqlException&&((SqlException)lockError.GetBaseException()).Number==208,"SQL lock errors propagate through Task instead of escaping async void");
      Check(connection.State==ConnectionState.Open,"Failed report locking also leaves the caller connection intact");
     }
    }
   }
   finally{Info.LockScanner=null;SqlConnection.ClearAllPools();Sql(master,"ALTER DATABASE ["+name+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;DROP DATABASE ["+name+"]");}
  }
  Console.WriteLine("Box scan connection ownership: "+checks+" checks passed; disposable LocalDB only");
 }
}
