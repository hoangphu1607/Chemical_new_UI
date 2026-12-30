// Application.Run + disposable LocalDB only. Verifies values, DB scoping and UI responsiveness.
using System;using System.Data.SqlClient;using System.Diagnostics;using System.IO;using System.Linq;using System.Reflection;using System.Threading;using System.Threading.Tasks;using System.Windows.Forms;using Weigh_Chemical_LVL.Cls;
class PercentageConfigTests
{
 static int checks,failures;static Type helper=typeof(Info).Assembly.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");static Type config=typeof(Info).Assembly.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect");
 static void Check(bool ok,string text){checks++;if(!ok){failures++;Console.WriteLine("FAIL: "+text);}}
 static void Clear(){helper.GetField("_cachedPercentageMap",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);}
 static Task Read(string cs){config.GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{cs});return (Task)helper.GetMethod("GetChemicalPercentageConfigAsync").Invoke(Activator.CreateInstance(helper,true),null);}
 static object Result(Task t){return t.GetType().GetProperty("Result").GetValue(t);}
 static decimal MainPercentage(Task t){var d=(System.Collections.Generic.Dictionary<string,(decimal Percentage,int Dcm)>)Result(t);return d["Main"].Percentage;}
 static void Pump(Task t){var clock=Stopwatch.StartNew();while(!t.IsCompleted&&clock.ElapsedMilliseconds<8000){Application.DoEvents();Thread.Sleep(1);}if(!t.IsCompleted)throw new Exception("Configuration read exceeded test deadline");t.GetAwaiter().GetResult();Application.DoEvents();}
 static void Sql(string cs,string sql){using(var c=new SqlConnection(cs)){c.Open();using(var cmd=new SqlCommand(sql,c))cmd.ExecuteNonQuery();}}
 [STAThread]static int Main(string[] args)
 {
  string root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);string master=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True";var names=new[]{"CodexPercent_"+Guid.NewGuid().ToString("N"),"CodexPercent_"+Guid.NewGuid().ToString("N")};
  var connections=names.Select(n=>new SqlConnectionStringBuilder(master){InitialCatalog=n}.ConnectionString).ToArray();Exception error=null;
  try
  {
   for(int i=0;i<2;i++){Sql(master,"CREATE DATABASE ["+names[i]+"] ON PRIMARY(NAME=N'"+names[i]+"',FILENAME=N'"+Path.Combine(root,names[i]+".mdf")+"') LOG ON(NAME=N'"+names[i]+"_log',FILENAME=N'"+Path.Combine(root,names[i]+".ldf")+"')");Sql(connections[i],"CREATE TABLE dbo.Weigh_Chemical_Percentage(ChemicalType varchar(30),Percentage varchar(30),Dcm int);INSERT dbo.Weigh_Chemical_Percentage VALUES('Main','"+(i==0?"0.1":"0.2")+"',3),('B','0.0002',1)");}
   using(var shell=new Form()){var handle=shell.Handle;shell.BeginInvoke(new Action(()=>{try
   {
    Clear();var first=Read(connections[0]);Pump(first);Check(MainPercentage(first)==10m,"SQL factor0.1 remains10%, no formula changes");var second=Read(connections[1]);Pump(second);Check(MainPercentage(second)==20m,"Fresh helper cannot reuse cache from another database");
    Clear();using(var blocker=new SqlConnection(connections[0])){blocker.Open();using(var tx=blocker.BeginTransaction()){using(var cmd=new SqlCommand("UPDATE dbo.Weigh_Chemical_Percentage SET Percentage='0.3'",blocker,tx))cmd.ExecuteNonQuery();var release=Task.Run(async()=>{await Task.Delay(1800);tx.Rollback();});int ticks=0;long last=0,gap=0;var watch=Stopwatch.StartNew();using(var timer=new System.Windows.Forms.Timer{Interval=25}){timer.Tick+=(s,e)=>{long now=watch.ElapsedMilliseconds;gap=Math.Max(gap,now-last);last=now;ticks++;};timer.Start();var read=Read(connections[0]);Console.WriteLine("Read call returned atMs="+watch.ElapsedMilliseconds+" status="+read.Status);Pump(read);Console.WriteLine("Read completed atMs="+watch.ElapsedMilliseconds+" ticks="+ticks);timer.Stop();release.GetAwaiter().GetResult();Check(MainPercentage(read)==10m,"Blocked asynchronous read retains exact values");Check(ticks>15&&gap<800,"SQL lock does not block UI event loop");Console.WriteLine("Config lock elapsedMs="+watch.ElapsedMilliseconds+" UI ticks="+ticks+" maxGapMs="+gap);}}}
    Sql(connections[0],"UPDATE dbo.Weigh_Chemical_Percentage SET Percentage='invalid' WHERE ChemicalType='Main'");Clear();bool signalled=false;try{Pump(Read(connections[0]));}catch(Exception ex){signalled=ex.Message.Contains("WC-CONFIG-PERCENT");}Check(signalled,"SQL/config errors produce a diagnostic remark instead of silent default percentages");
   }catch(Exception ex){error=ex;}finally{Application.ExitThread();}}));Application.Run();}
   if(error!=null)throw error;Console.WriteLine("Percentage configuration: "+checks+" checks; failures="+failures);return failures==0?0:1;
  }
  finally{SqlConnection.ClearAllPools();foreach(string n in names)Sql(master,"IF DB_ID('"+n+"') IS NOT NULL BEGIN ALTER DATABASE ["+n+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;DROP DATABASE ["+n+"];END");}
 }
}
