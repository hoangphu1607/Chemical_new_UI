using System;
using System.Reflection;
internal static class FormulaSourceTests {
 static int count;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;}
 public static int Main(string[] args){
 var a=Assembly.LoadFrom(System.IO.Path.GetFullPath(args[0]));var helper=a.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
 var method=helper.GetMethod("RouteFormulaSources",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
 Check(method!=null,"Factory-aware formula routing must exist");
 var info=a.GetType("Weigh_Chemical_LVL.Cls.Info");var factory=info.GetProperty("CurrentFactory");var ft=info.GetNestedType("Factory");
 foreach(string f in new[]{"LVL","LHG","JZS","LYV"}){
 factory.SetValue(null,Enum.Parse(ft,f));
 foreach(string sql in new[]{"SELECT g.ZhPercent FROM dbo.GLUES g LEFT JOIN [dbo].[CLZL] cz ON g.CLBH_S=cz.CLDH","SELECT CLBH,ZhPercent FROM [dbo].[GLUES]","SELECT [dbo].GLUES.ZhPercent,clzl.YWPM FROM [dbo].GLUES LEFT JOIN clzl ON [dbo].GLUES.CLBH_S=clzl.cldh WHERE clzl.cldh=@id","SELECT cldh FROM clzl WHERE cldh LIKE 'W%'","SELECT * FROM LIY_ERP.LIY_ERP.dbo.GLUES g"}){
 string routed=(string)method.Invoke(null,new object[]{sql});
 if(f!="LVL")Check(routed==sql,f+" original SQL unchanged");else{
 Check(routed.Contains("LIY_ERP.LIY_ERP.dbo.")||routed.Contains("OPENQUERY([LIY_ERP]"),"LVL remote source selected");
 if(!sql.Contains("LIY_ERP.LIY_ERP.dbo."))Check(routed.Contains("OPENQUERY([LIY_ERP]"),"LVL uses pass-through reads to avoid distributed joins");
 Check((string)method.Invoke(null,new object[]{routed})==routed,"Routing idempotent");
 if(sql.IndexOf("clzl",StringComparison.OrdinalIgnoreCase)>=0)Check((routed.Contains("WHERE cldh LIKE 'W%'")||routed.Contains("WHERE cldh LIKE ''W%''")),"Remote CLZL restricted to W materials");
 }
 }
 Check((string)method.Invoke(null,new object[]{"SELECT * FROM dbo.Weigh_Chemical_Percentage"})=="SELECT * FROM dbo.Weigh_Chemical_Percentage","Tolerance source unchanged");
 }
 var summaryMethod=helper.GetMethod("RouteSummaryFormulaSources",BindingFlags.Static|BindingFlags.NonPublic);Check(summaryMethod!=null,"Summary snapshot routing exists");
 factory.SetValue(null,Enum.Parse(ft,"LVL"));
 string summarySql=(string)summaryMethod.Invoke(null,new object[]{"SELECT g.CLBH FROM dbo.GLUES g LEFT JOIN dbo.CLZL c ON c.cldh=g.CLBH WHERE EXISTS(SELECT 1 FROM dbo.GLUES g2 WHERE g2.CLBH=g.CLBH)",new[]{"WP_TEST","WP'QUOTE"}});
 Check(summarySql.Split(new[]{"OPENQUERY([LIY_ERP]"},StringSplitOptions.None).Length-1==2,"Summary reads each remote table once even when referenced repeatedly");
 Check(summarySql.Contains("CLBH IN (''WP_TEST'',''WP''''QUOTE'')"),"Remote recipe filter escapes codes and reads only requested compounds");
 Check(summarySql.Contains("#WCRecipe")&&summarySql.Contains("#WCMaterial"),"Summary references local per-request snapshots");
 factory.SetValue(null,Enum.Parse(ft,"LHG"));Check((string)summaryMethod.Invoke(null,new object[]{"SELECT * FROM GLUES",new[]{"WP_TEST"}})=="SELECT * FROM GLUES","Other factory summary SQL unchanged");
 Console.WriteLine("Formula source: "+count+" checks passed");return 0;
 }
}