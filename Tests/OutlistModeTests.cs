using System;
using System.Reflection;
internal static class OutlistModeTests {
 static int checks;
 static void Check(bool b,string m){if(!b)throw new Exception(m);checks++;}
 static int Main(string[] args){
 var a=Assembly.LoadFrom(System.IO.Path.GetFullPath(args[0]));var t=a.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
 var m=t.GetMethod("FilterWeighMode",BindingFlags.Static|BindingFlags.NonPublic);Check(m!=null,"Mode-aware read filtering exists");
 foreach(string sql in new[]{"SELECT we.Weight FROM dbo.Weigh_Chemical we WHERE we.ChemicalID=@id","SELECT wl.Weight FROM GLUES g LEFT JOIN Weigh_Chemical wl ON wl.ChemicalID=g.CLBH","SELECT Weight FROM [dbo].[Weigh_Chemical] WHERE ID=@id"}){
 string system=(string)m.Invoke(null,new object[]{sql,false,true}),extra=(string)m.Invoke(null,new object[]{sql,true,true});
 Check(system.Contains("ISNULL(Is_Extra,0)<>1"),"System retains marker0/NULL/2 and excludes extra");Check(extra.Contains("ISNULL(Is_Extra,0)=1"),"Extra reads only marker1");
 Check((string)m.Invoke(null,new object[]{sql,false,false})==sql,"Legacy schema system SQL unchanged");
 }
 Console.WriteLine("Outlist mode: "+checks+" checks passed");return 0;
 }
}