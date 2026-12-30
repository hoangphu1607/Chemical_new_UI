// SQL Server 2008 keeps a committed transaction's isolation level when pooling a connection.
// StateChange seeds that legacy pool state on LocalDB before OpenConnect initializes the session.
// No production connection, persistent tables, camera, COM or weighing records are used.
using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

class PooledReadIsolationTests
{
 static int checks,seeded;
 static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;}
 static int Isolation(SqlConnection db,SqlTransaction tx=null)
 {using(var command=new SqlCommand("SELECT transaction_isolation_level FROM sys.dm_exec_sessions WHERE session_id=@@SPID",db,tx))return Convert.ToInt32(command.ExecuteScalar());}
 static void LegacyPoolState(SqlConnection db)
 {
  StateChangeEventHandler seed=null;seed=(sender,args)=>
  {
   if(args.CurrentState!=ConnectionState.Open)return;
   db.StateChange-=seed;
   using(var command=new SqlCommand("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE",db))command.ExecuteNonQuery();
   seeded++;
  };
  db.StateChange+=seed;
 }
 static int Main(string[] args){Run(args[0]).GetAwaiter().GetResult();return 0;}
 static async Task Run(string path)
 {
  var app=Assembly.LoadFrom(Path.GetFullPath(path));var config=app.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect");
  string local=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=5;Application Name=CodexPooledReadIsolation";
  config.GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{local});
  var info=app.GetType("Weigh_Chemical_LVL.Cls.Info");var factory=info.GetProperty("CurrentFactory");var factoryType=info.GetNestedType("Factory");
  factory.SetValue(null,Enum.Parse(factoryType,"LVL"));var helper=app.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");var instance=Activator.CreateInstance(helper,true);var open=helper.GetMethod("OpenConnect");
  using(var db=(SqlConnection)helper.GetField("con").GetValue(instance))
  {
   LegacyPoolState(db);await (Task)open.Invoke(instance,new object[]{db});
   Check(seeded==1,"Legacy Serializable pool state was injected before session initialization");
   Check(Isolation(db)==2,"Freshly opened LVL read connection must restore Read Committed instead of inheriting Serializable");
   using(var tx=db.BeginTransaction(IsolationLevel.Serializable))
   {
    await (Task)open.Invoke(instance,new object[]{db});
    Check(Isolation(db,tx)==4,"Opening an already open connection preserves the explicit save transaction's Serializable isolation");
    tx.Commit();
   }
   Check(Isolation(db)==4,"Save transaction is still Serializable after commit; fixture covers the next-scan risk");
   db.Close();LegacyPoolState(db);await (Task)open.Invoke(instance,new object[]{db});
   Check(Isolation(db)==2&&seeded==2,"The next LVL scan restores read isolation after a saved component");
   db.Close();factory.SetValue(null,Enum.Parse(factoryType,"LHG"));LegacyPoolState(db);await (Task)open.Invoke(instance,new object[]{db});
   Check(Isolation(db)==4&&seeded==3,"Other factories retain their existing connection initialization behavior");
   SqlConnection.ClearPool(db);
  }
  Console.WriteLine("Pooled read isolation: "+checks+" checks passed; LocalDB session state only");
 }
}
