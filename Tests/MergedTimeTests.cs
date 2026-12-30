// Explicit integration test. All writes are confined to a disposable LocalDB database.
using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;
internal static class MergedTimeTests
{
    private static int checks;
    private static Type service;
    private static string factory="LVL";
    private static SqlConnection db;
    private static string migration,rollback;
    private const string T1="8h30-9h30",T2="10h30-11h30";
    private static readonly DateTime Date=new DateTime(2026,11,30);
    private static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;}
    private static string Physical(string sql){return factory=="LVL"?System.Text.RegularExpressions.Regex.Replace(sql,@"(?<!Split)BatchNo","SplitBatchNo"):sql;}
    private static void Sql(string sql){sql=Physical(sql);using(var c=new SqlCommand(sql,db){CommandTimeout=30})c.ExecuteNonQuery();}
    private static object Scalar(string sql){sql=Physical(sql);using(var c=new SqlCommand(sql,db))return c.ExecuteScalar();}
    private static DataTable Snapshot()
    {
        var table=new DataTable();using(var adapter=new SqlDataAdapter(Physical("SELECT ID,ReportDate,ReportTime,Factory,Stage,ChemicalID,ChemicalID_S,Weight,Unit,UserID,UserDate,YN,Percentage,IPLocal_Machine,QrCode_Box,Temp,Humidity,BatchNo,CONVERT(int,Is_Extra) Is_Extra FROM dbo.Weigh_Chemical ORDER BY ID"),db))adapter.Fill(table);return table;
    }
    private static bool Same(DataTable a,DataTable b)
    {return a.Rows.Count==b.Rows.Count&&a.Rows.Cast<DataRow>().Zip(b.Rows.Cast<DataRow>(),(x,y)=>x.ItemArray.SequenceEqual(y.ItemArray)).All(v=>v);}

    private static object New(){return Activator.CreateInstance(service,new object[]{"B7",Date,T1,T2});}
    private static object Call(object instance,string name,params object[] args)
    {
        var task=(Task)service.GetMethod(name).Invoke(instance,args);task.GetAwaiter().GetResult();
        return task.GetType().GetProperty("Result")?.GetValue(task);
    }
    private static void Load(object instance,object previous=null,Func<string,string,bool> pending=null){Call(instance,"LoadAsync",previous,pending);}
    private static DataTable Summary(object instance){return (DataTable)service.GetProperty("Summary").GetValue(instance);}
    private static bool Has(object instance,string id){return Summary(instance).Rows.Cast<DataRow>().Any(r=>Convert.ToString(r["ChemicalID"])==id);}
    private static bool Save(object instance,string id,string component,decimal weight,string unit="KG",string per="10%",decimal min=0.001m,decimal max=100m)
    {return (bool)Call(instance,"SaveAsync",id,component,weight,unit,"TEST",per,"127.0.0.1","PK_TEST","25","60",1,min,max);}
    private static void Expect(Action action,string part)
    {
        try{action();}catch(Exception e){Check(e.ToString().Contains(part),"Expected "+part+"; actual "+e);return;}
        throw new Exception("Expected failure: "+part);
    }
    private static void Add(string id,decimal d1,decimal d2,decimal type=2m)
    {
        Sql("INSERT dbo.QIP_Chemical_List VALUES('"+id+"','"+id+"');INSERT dbo.Weigh_Chemical_Type VALUES('"+id+"',"+type.ToString(CultureInfo.InvariantCulture)+");INSERT dbo.GLUES VALUES('"+id+"','W_MAIN',100)");
        if(d1>=0)Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL)VALUES(1,'"+id+"',"+d1.ToString(CultureInfo.InvariantCulture)+",'C')");
        if(d2>=0)Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL)VALUES(2,'"+id+"',"+d2.ToString(CultureInfo.InvariantCulture)+",'C')");
    }
    private static void Schema()
    {
        Sql(@"CREATE TABLE dbo.Weigh_Chemical(ID bigint IDENTITY PRIMARY KEY,ReportDate smalldatetime NOT NULL,ReportTime nvarchar(150) NOT NULL,
            Factory nvarchar(50) NOT NULL,Stage varchar(250),ChemicalID nvarchar(250) NOT NULL,Weight decimal(18,4),Unit varchar(20),UserID varchar(10),UserDate smalldatetime,YN varchar(5),ChemicalID_S nvarchar(150) NOT NULL,Percentage decimal(18,4),IPLocal_Machine varchar(50),QrCode_Box varchar(100),Temp varchar(50),Humidity varchar(50),BatchNo int NOT NULL DEFAULT(1),Is_Extra bit NULL DEFAULT(0));
            CREATE TABLE dbo.QIP_Chemical_report(ReportID int PRIMARY KEY,Stage nvarchar(50),ReportTime nvarchar(150),ReportDate smalldatetime,Factory nvarchar(50),Line nvarchar(50),Article nvarchar(50),RY nvarchar(50),Qty decimal(18,4));
            CREATE TABLE dbo.QIP_Chemical_report_detail(DetailID int IDENTITY,ReportID int,ChemicalID nvarchar(250),ChemicalQty decimal(18,6),DestroyQty decimal(18,6),XFL nvarchar(50),NormQty decimal(18,6),Shipment nvarchar(50),MSL nvarchar(50),MSL_CDC nvarchar(50));
            CREATE TABLE dbo.QIP_Chemical_List(ChemicalID nvarchar(250),ChemicalName nvarchar(250));
            CREATE TABLE dbo.QIP_Chemical_2htimes(ChemicalID nvarchar(250));
            CREATE TABLE dbo.We_Chemical_Not_Weigh(ChemicalID nvarchar(250));
            CREATE TABLE dbo.clzl(CLDH nvarchar(250),YWPM nvarchar(250),zwpm nvarchar(250));
            CREATE TABLE dbo.GLUES(CLBH nvarchar(250) COLLATE Chinese_Taiwan_Stroke_CI_AS,CLBH_S nvarchar(250) COLLATE Chinese_Taiwan_Stroke_CI_AS,ZhPercent decimal(18,4));
            CREATE TABLE dbo.Weigh_Chemical_Type(CLBH nvarchar(250),TimeUse decimal(10,2));
            CREATE TABLE dbo.Weigh_Chemical_Tru_Bi(CLBH_S nvarchar(250),KhoiLuongTinh decimal(18,6),KhoiLuongCaBaoBi decimal(18,6));
            INSERT dbo.QIP_Chemical_report VALUES(1,'C','8h30-9h30','20261130','B7','L1','A1','RY1',100),(2,'O','10h30-11h30','20261130','B7','L2','A2','RY2',200);
            INSERT dbo.clzl VALUES('W_MAIN','Main',''),('W_BOT','Bot B',''),('W_SMALL','Small',''),('W_TARE','Tare','');");
        Add("WP_OK",4m,6m);Add("WP_PART",4m,6m);Add("WP_DONE",4m,6m);Add("WP_ONE",4m,-1m);Add("WP_TWO",-1m,6m);Add("WP_TYPE1",4m,6m,1m);Add("WP_ZERO",0m,6m);Add("WP_LOCAL",4m,6m);Add("WP_FAIL",4m,6m);Add("WP_RACE",4m,6m);Add("WP_B",0.5m,0.5m);Add("WP_G",0.04m,0.06m);Add("WP_CHANGE",4m,6m);Add("WP_TARE",4m,6m);Add("WP_SOLO",4m,6m);Add("WP_UPDATED",4m,6m);Add("WP_CONFIG",4m,6m);Add("WP_DIRECTTARE",4m,6m);
        Sql(@"UPDATE dbo.GLUES SET ZhPercent=98.8 WHERE CLBH='WP_PART';INSERT dbo.GLUES VALUES('WP_PART','W_BOT',1.2);
            UPDATE dbo.GLUES SET CLBH_S='W_TARE' WHERE CLBH='WP_TARE';INSERT dbo.Weigh_Chemical_Tru_Bi VALUES('W_TARE',1,1);
            DELETE dbo.GLUES WHERE CLBH IN('WP_B','WP_G','WP_SOLO','WP_DIRECTTARE');INSERT dbo.Weigh_Chemical_Tru_Bi VALUES('WP_DIRECTTARE',1,1);INSERT dbo.GLUES VALUES('WP_B','W_MAIN',98.8),('WP_B','W_BOT',1.2),('WP_G','W_MAIN',99),('WP_G','W_SMALL',1);
            INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,Stage,ChemicalID,ChemicalID_S,Weight,Unit) VALUES
            ('20261130','8h30-9h30','B7','C','WP_PART','W_MAIN',1,'KG'),('20261130','8h30-9h30','B7','C','WP_DONE','W_MAIN',4,'KG'),('20261130','10h30-11h30','B7','O','WP_DONE','W_MAIN',6,'KG');");
    }
    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture; factory=args.Length>4?args[4]:"LVL";
        string dir=Path.GetFullPath(args[3]),workspace=Path.GetFullPath(@"E:\Winform\Weigh_LVL\Dev_WeighChemical")+Path.DirectorySeparatorChar;
        if(!dir.StartsWith(workspace,StringComparison.OrdinalIgnoreCase))throw new Exception("Workspace artifacts required");Directory.CreateDirectory(dir);
        var a=Assembly.LoadFrom(Path.GetFullPath(args[0]));service=a.GetType("Weigh_Chemical_LVL.Cls.MergedTimeWeighing",true);migration=File.ReadAllText(args[1]);rollback=File.ReadAllText(args[2]);
        var info=a.GetType("Weigh_Chemical_LVL.Cls.Info");info.GetProperty("CurrentFactory").SetValue(null,Enum.Parse(info.GetNestedType("Factory"),factory));
        string name="CodexMergedTime_"+Guid.NewGuid().ToString("N"),masterString=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=10";
        using(var master=new SqlConnection(masterString))
        {
            master.Open();try
            {
                using(var c=new SqlCommand("CREATE DATABASE ["+name+"] ON PRIMARY(NAME=N'"+name+"',FILENAME=N'"+Path.Combine(dir,name+".mdf").Replace("'","''")+"') LOG ON(NAME=N'"+name+"_log',FILENAME=N'"+Path.Combine(dir,name+".ldf").Replace("'","''")+"');ALTER DATABASE ["+name+"] SET COMPATIBILITY_LEVEL=100;",master))c.ExecuteNonQuery();
                var builder=new SqlConnectionStringBuilder(masterString){InitialCatalog=name};
                a.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect").GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{builder.ConnectionString});
                using(db=new SqlConnection(builder.ConnectionString))
                {
                    db.Open();Schema();
                    Sql(@";WITH Numbers AS(SELECT TOP(35000) ROW_NUMBER() OVER(ORDER BY a.object_id,b.object_id) n FROM sys.all_objects a CROSS JOIN sys.all_objects b)
                        INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit,Is_Extra)
                        SELECT '20000101','0h00-1h00','ARCHIVE','HIST'+CAST(n AS varchar(10)),'W_MAIN',0.1234,'KG',CASE WHEN n%3=0 THEN NULL WHEN n%3=1 THEN 0 ELSE 1 END FROM Numbers");
                    var historical=Snapshot();

                    var times=(string[])service.GetMethod("LaterTimes").Invoke(null,new object[]{new[]{"7h00-8h00",T1,"9h30-10h30",T2},T1});
                    Check(times.SequenceEqual(new[]{"9h30-10h30",T2}),"Combo offers all later periods, never earlier periods");
                    Check(((string[])service.GetMethod("LaterTimes").Invoke(null,new object[]{new[]{T1,T2},T2})).Length==0,"Last period has no second period");
                    var split=(decimal[])service.GetMethod("Allocate").Invoke(null,new object[]{9m,new decimal[]{4m,6m}});Check(split[0]==3.6m&&split[1]==5.4m&&split.Sum()==9m,"4:6 allocation conserves actual total");
                    Expect(()=>Load(New()),"Is_Extra=2");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==35003,"Unsupported bit schema does not write records");
                    Sql(migration);Sql(migration);Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical"))==35003,"Schema upgrade is repeatable and retains records");
                    Check(Same(historical,Snapshot()),"Upgrade preserves all 35,003 existing IDs, weights, flags and other values");
                    Sql(rollback);Check(Convert.ToString(Scalar("SELECT TYPE_NAME(user_type_id) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.Weigh_Chemical') AND name='Is_Extra'"))=="bit","Schema can be rolled back before merged rows exist");Check(Same(historical,Snapshot()),"Schema rollback preserves all historical rows including NULL/0/1 flags");Sql(migration);
                    Add("WP_MIX",4m,6m);Add("WP_MIX_B",4m,6m);Add("WP_EQUAL",4m,4m);
                    Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit)VALUES('20261130','8h30-9h30','B7','WP_EQUAL','W_MAIN',4,'KG'),('20261130','10h30-11h30','B7','WP_EQUAL','W_MAIN',4000,'G')");
                    Sql(@"UPDATE dbo.GLUES SET ZhPercent=98.8 WHERE CLBH='WP_MIX_B';INSERT dbo.GLUES VALUES('WP_MIX_B','W_BOT',1.2);
                        INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,Stage,ChemicalID,ChemicalID_S,Weight,Unit) VALUES
                        ('20261130','8h30-9h30','B7','C','WP_MIX','W_MAIN',4,'KG'),
                        ('20261130','8h30-9h30','B7','C','WP_MIX_B','W_MAIN',3.952,'KG'),
                        ('20261130','8h30-9h30','B7','C','WP_MIX_B','W_BOT',48,'G');");
                    var plan=New();Load(plan,null,(id,component)=>id=="WP_LOCAL");
                    var mixed=Summary(plan).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_MIX").ToArray();
                    Check(mixed.Length==2,"Completed A and untouched B remain separate visible rows for the same compound");
                    var history=mixed.Single(r=>Convert.ToString(r["MergeHistoryTime"])==T1);
                    var pending=mixed.Single(r=>Convert.ToString(r["MergeHistoryTime"])=="");
                    Check(Convert.ToInt32(history["Da_Can_Du"])==1&&Convert.ToDecimal(history["Total_Weight"])==4m,"Completed A retains blue status and actual weight");
                    Check(Convert.ToInt32(pending["Da_Can_Du"])==0&&Convert.ToDecimal(pending["Total_Weight"])==0m&&Convert.ToDecimal(pending["Total_DinhMuc"])==6m,"Untouched B is black with only its own pending target");
                    Check((string)service.GetMethod("SourceTime").Invoke(plan,new object[]{"WP_MIX"})==T2,"Pending scan reads B rather than completed A");
                    var mixedDetails=(DataTable)Call(plan,"DetailsAsync","WP_MIX",6m,1);
                    Check(Convert.ToDecimal(mixedDetails.Rows[0]["Qty_DM"])==6m&&Convert.ToDecimal(mixedDetails.Rows[0]["Weight"])==0m,"Completed A never satisfies pending B's component");
                    var mixedLines=(DataTable)Call(plan,"LinesAsync","2026-11-30",T1,"B7","WP_MIX");
                    Check(mixedLines.Rows.Count==1&&Convert.ToString(mixedLines.Rows[0]["SourceReportTime"])==T2,"Pending line grid excludes completed source hour");
                    Check(Save(plan,"WP_MIX","W_MAIN",6m),"Mixed compound saves remaining B only");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_MIX'"))==2&&Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_MIX' AND ReportTime='8h30-9h30'"))==4m,"Saving B preserves A without duplicate rows");
                    var mixedActual=(DataTable)service.GetMethod("CommittedActuals",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(plan,new object[]{"WP_MIX",1});
                    Check(mixedActual.Rows.Count==1&&Convert.ToString(mixedActual.Rows[0]["ReportTime"])==T2,"Fast committed confirmation contains only this pending allocation");
                    var mixedBot=(DataTable)Call(plan,"DetailsAsync","WP_MIX_B",6m,1);
                    Check(mixedBot.Rows.Cast<DataRow>().All(r=>Convert.ToDecimal(r["Weight"])==0m),"Both pending components ignore completed-hour main and Bot B weights");
                    Sql("UPDATE dbo.Weigh_Chemical SET Weight=3.9 WHERE ChemicalID='WP_MIX_B' AND ReportTime='8h30-9h30' AND ChemicalID_S='W_MAIN'");
                    Expect(()=>Save(plan,"WP_MIX_B","W_MAIN",5.928m),"đã thay đổi");
                    Sql("UPDATE dbo.Weigh_Chemical SET Weight=3.952 WHERE ChemicalID='WP_MIX_B' AND ReportTime='8h30-9h30' AND ChemicalID_S='W_MAIN'");
                    Check(Save(plan,"WP_MIX_B","W_MAIN",5.928m),"Pending main saves despite a completed main in A");
                    Check(Save(plan,"WP_MIX_B","W_BOT",72m,"G","0.02%",0.0719m,0.0721m),"Pending Bot B uses only B main actual and keeps gram allocation");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_MIX_B'"))==4&&Convert.ToDecimal(Scalar("SELECT SUM(CASE WHEN Unit='G' THEN Weight/1000 ELSE Weight END) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_MIX_B' AND ReportTime='8h30-9h30'"))==4m,"Finishing pending compound preserves completed-hour components");
                    Check(Has(plan,"WP_ONE")&&Has(plan,"WP_TWO")&&Has(plan,"WP_ZERO"),"Whitelisted compounds present in only one source period remain eligible");
                    Check(Has(plan,"WP_OK")&&Has(plan,"WP_B"),"Both untouched common TimeUse=2 compounds eligible");
                    foreach(var excluded in new[]{"WP_PART","WP_TYPE1","WP_LOCAL","WP_TARE","WP_DIRECTTARE"})Check(!Has(plan,excluded),"Excluded "+excluded);
                    var completedRows=Summary(plan).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_DONE").ToArray();
                    Check(completedRows.Length==1&&Convert.ToInt32(completedRows[0]["Da_Can_Du"])==1,"Fully completed hours combine into one blue row");
                    Check(Convert.ToDecimal(completedRows[0]["Total_DinhMuc"])==10m&&Convert.ToDecimal(completedRows[0]["Total_Weight"])==10m,"Completed row adds targets and actuals across both hours");
                    var historyDetails=(DataTable)Call(plan,"HistoryDetailsAsync","WP_DONE",1);
                    Check(historyDetails.Rows.Cast<DataRow>().Sum(r=>Convert.ToDecimal(r["Weight"]))==10m&&historyDetails.Rows.Cast<DataRow>().Sum(r=>Convert.ToDecimal(r["Qty_DM"]))==10m,"History component detail represents the combined completed row");
                    var historyLines=(DataTable)Call(plan,"HistoryLinesAsync","WP_DONE");
                    Check(historyLines.Rows.Count==2&&historyLines.Rows.Cast<DataRow>().Select(r=>Convert.ToString(r["SourceReportTime"])).Distinct().Count()==2,"Completed history line details retain both original hours");
                    var equal=Summary(plan).Rows.Cast<DataRow>().Single(r=>Convert.ToString(r["ChemicalID"])=="WP_EQUAL");
                    Check(Convert.ToDecimal(equal["Total_Weight"])==8m,"Equal physical weights in kg/g count twice, never SUM DISTINCT");
                    var equalDetails=(DataTable)Call(plan,"HistoryDetailsAsync","WP_EQUAL",1);
                    Check(Convert.ToDecimal(equalDetails.Rows[0]["Weight"])==8m,"Equal history component weights retain both actual IDs");
                    Check(Summary(plan).Rows.Cast<DataRow>().Count(r=>Convert.ToString(r["ChemicalID"])=="WP_OK"&&Convert.ToInt32(r["Da_Can_Du"])==0)==1,"Untouched hours still combine into one black row");
                    var row=Summary(plan).Rows.Cast<DataRow>().Single(r=>Convert.ToString(r["ChemicalID"])=="WP_OK");Check(Convert.ToDecimal(row["Total_DinhMuc"])==10m,"Summary target is sum of the two selected hours only");
                    var lines=(DataTable)Call(plan,"LinesAsync","2026-11-30",T1,"B7","WP_OK");Check(lines.Rows.Count==2&&lines.Rows.Cast<DataRow>().Select(r=>Convert.ToString(r["SourceReportTime"])).Distinct().Count()==2,"Line details retain source hour");
                    var attemptType=a.GetType("Weigh_Chemical_LVL.Cls.SaveAttempt");var saveAttempt=Activator.CreateInstance(attemptType,true);
                    attemptType.GetField("IsCancellationRequested").SetValue(saveAttempt,(Func<bool>)(()=>true));service.GetProperty("ActiveSaveAttempt",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(plan,saveAttempt);
                    var beforeCancelledWrite=Snapshot();Check(!Save(plan,"WP_OK","W_MAIN",9m,min:9m,max:11m)&&Same(beforeCancelledWrite,Snapshot())&&!(bool)attemptType.GetField("WriteStarted").GetValue(saveAttempt),"Cancellation before merged INSERT preserves every period and not-written outcome");
                    attemptType.GetField("IsCancellationRequested").SetValue(saveAttempt,(Func<bool>)(()=>false));
                    Check(Save(plan,"WP_OK","W_MAIN",9m,min:9m,max:11m),"Merged weight at total min saves");
                    Check((bool)attemptType.GetField("WriteStarted").GetValue(saveAttempt)&&(bool)attemptType.GetField("Committed").GetValue(saveAttempt),"Merged outcome changes to committed after transaction commit");
                    var cached=(DataTable)service.GetMethod("CommittedActuals",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(plan,new object[]{"WP_OK",1});
                    Check(cached.Rows.Count==2&&cached.Rows.Cast<DataRow>().Sum(r=>Convert.ToDecimal(r["Weight"]))==9m,"Merged fast refresh uses actual committed period rows");
                    var completeDetail=(DataTable)Call(plan,"DetailsAsync","WP_OK",10m,1);
                    var projector=a.GetType("Weigh_Chemical_LVL.Cls.SavedWeighingRefresh");
                    var quickDetail=(DataTable)projector.GetMethod("Details").Invoke(null,new object[]{completeDetail,cached,(Func<DataRow,bool>)(r=>false)});
                    Check(Convert.ToDecimal(quickDetail.Rows[0]["Weight"])==Convert.ToDecimal(completeDetail.Rows[0]["Weight"])&&Convert.ToInt64(quickDetail.Rows[0]["ID"])==Convert.ToInt64(completeDetail.Rows[0]["ID"]),"Merged quick projection preserves full detail total and source record ID");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND Is_Extra=2"))==2,"Two separate hour rows marked Is_Extra=2");
                    Check(Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND ReportTime='8h30-9h30'"))==3.6m&&Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND ReportTime='10h30-11h30'"))==5.4m,"Source-hour weights allocated 3.6 / 5.4 kg");
                    Check(Convert.ToString(Scalar("SELECT Stage FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND ReportTime='10h30-11h30'"))=="O","Each hour keeps its source stage");
                    Expect(()=>Save(plan,"WP_OK","W_MAIN",9m,min:9m,max:11m),"đã được lưu");
                    var solo=(DataTable)Call(plan,"DetailsAsync","WP_SOLO",10m,1);
                    Check(solo.Rows.Count==1&&Convert.ToDecimal(solo.Rows[0]["Qty_DM"])==10m,"Standalone common chemical uses combined target rather than first hour only");
                    Check(Save(plan,"WP_SOLO","WP_SOLO",10m),"Standalone chemical saves separately to both periods");
                    Check(Save(plan,"WP_UPDATED","W_MAIN",10m),"Snapshot update fixture saves initially");
                    Sql("UPDATE dbo.Weigh_Chemical SET Weight=Weight+0.1 WHERE ChemicalID='WP_UPDATED' AND ReportTime='8h30-9h30'");
                    Expect(()=>Save(plan,"WP_UPDATED","W_MAIN",10m),"đã thay đổi");
                    var changed=New();Load(changed,plan);Check(Has(changed,"WP_UPDATED"),"Updated completed weights remain visible as history after reload");
                    Expect(()=>Save(changed,"WP_UPDATED","W_MAIN",10m),"WC-MERGE-HISTORY");
                    Sql("UPDATE dbo.Weigh_Chemical_Type SET TimeUse=1 WHERE CLBH='WP_CONFIG'");
                    Expect(()=>Save(plan,"WP_CONFIG","W_MAIN",10m),"không còn đủ điều kiện");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_CONFIG'"))==0,"Changed eligibility never inserts either hour");
                    var fresh=New();Load(fresh);Check(Has(fresh,"WP_OK"),"Fresh merge selection shows completed compound as history");
                    Expect(()=>Save(fresh,"WP_OK","W_MAIN",9m),"WC-MERGE-HISTORY");
                    var resumed=New();Load(resumed,plan);Check(Has(resumed,"WP_OK"),"Own completed rows stay visible in current session for normal completion UI");
                    Sql("ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT CK_TestSecondHourFailure CHECK(NOT(ChemicalID='WP_FAIL' AND ReportTime='10h30-11h30'))");
                    Expect(()=>Save(plan,"WP_FAIL","W_MAIN",10m),"CK_TestSecondHourFailure");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_FAIL'"))==0,"Second-hour insert failure rolls back first-hour insert");
                    Sql("ALTER TABLE dbo.Weigh_Chemical DROP CONSTRAINT CK_TestSecondHourFailure");
                    Check(Save(plan,"WP_FAIL","W_MAIN",10m),"Failed transaction can be retried explicitly after cause fixed");
                    var racer1=New();var racer2=New();Load(racer1);Load(racer2);
                    Func<object,bool> tryRace=state=>{try{return Save(state,"WP_RACE","W_MAIN",10m);}catch(Exception e){if(e.ToString().Contains("đã thay đổi"))return false;throw;}};
                    var race=Task.WhenAll(Task.Run(()=>tryRace(racer1)),Task.Run(()=>tryRace(racer2))).GetAwaiter().GetResult();Check(race[0]!=race[1],"Concurrent merged saves accept exactly one writer");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RACE'"))==2,"Concurrent retry cannot duplicate either hour");
                    Expect(()=>Save(plan,"WP_G","W_SMALL",0.9m,"G","0%",0.0008m,0.0011m),"không đạt Min");Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_G'"))==0,"Per-hour bound failure never leaves partial allocation");
                    Check(Save(plan,"WP_G","W_SMALL",1m,"G","0%",0.001m,0.001m),"Small gram component allocates successfully");
                    Check(Convert.ToDecimal(Scalar("SELECT SUM(Weight) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_G'"))==1m,"Allocated grams conserve one-decimal measured total");
                    Expect(()=>Save(plan,"WP_B","W_BOT",12m,"G","0.02%",0.0118m,0.0122m),"chất chính");
                    Check(Save(plan,"WP_B","W_MAIN",0.988m,"KG","5%",0.93m,1.04m),"Main chemical saves for both hours first");
                    var continuing=New();Load(continuing,plan);Check(Has(continuing,"WP_B"),"Own partial compound remains available for Bot B continuation");
                    var botDetails=(DataTable)Call(continuing,"DetailsAsync","WP_B",1m,1);Check(botDetails.Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalIDs"])=="W_MAIN").Sum(r=>Convert.ToDecimal(r["Weight"]))==0.988m,"Combined main actual drives secondary target");
                    Check(Save(continuing,"WP_B","W_BOT",12m,"G","0.02%",0.0118m,0.0122m),"Bot B is split and validated per source-hour main actual");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_B'"))==4,"Each component is saved separately for each hour");
                    Sql("UPDATE dbo.QIP_Chemical_report_detail SET NormQty=7 WHERE ChemicalID='WP_CHANGE' AND ReportID=2");Expect(()=>Save(plan,"WP_CHANGE","W_MAIN",10m),"Định mức kế hoạch đã thay đổi");
                    Expect(()=>Sql(rollback),"Merged records exist");Check(Convert.ToString(Scalar("SELECT TYPE_NAME(user_type_id) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.Weigh_Chemical') AND name='Is_Extra'"))=="tinyint","Rollback refuses to lose existing Is_Extra=2 markers");
                    var sqlHelper=Activator.CreateInstance(a.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL"),true);
                    var normalTask=(Task<DataTable>)sqlHelper.GetType().GetMethod("_Tong_Hoa_Chat").Invoke(sqlHelper,new object[]{"B7",Date,T1});
                    var normal=normalTask.GetAwaiter().GetResult();
                    var tareRows=normal.Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_TARE").ToArray();
                    Check(tareRows.Length==4&&tareRows.Select(r=>Convert.ToInt32(r["BatchNo"])).SequenceEqual(new[]{1,2,3,4}),"Normal grid expands configured compound into n-1 through n-4");
                    Check(tareRows.Sum(r=>Convert.ToDecimal(r["Total_DinhMuc"]))==4m,"Split grid conserves source target");
                    var helperType=sqlHelper.GetType();
                    Sql("EXEC sys.sp_rename 'dbo.Weigh_Chemical.BatchNo','MissingBatchForTest','COLUMN'");
                    helperType.GetField("_cachedHasBatchNo",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
                    var unsplit=normal.Clone();unsplit.ImportRow(tareRows[0]);unsplit.Rows[0]["Total_DinhMuc"]=4m;
                    var expansion=helperType.GetMethod("ExpandTareBatchesInSummaryAsync",BindingFlags.Instance|BindingFlags.NonPublic);
                    Expect(()=>((Task)expansion.Invoke(sqlHelper,new object[]{unsplit,"B7",Date,T1,0})).GetAwaiter().GetResult(),"Không thể tách mẻ n-1/n-2");
                    Sql("EXEC sys.sp_rename 'dbo.Weigh_Chemical.MissingBatchForTest','BatchNo','COLUMN'");
                    helperType.GetField("_cachedHasBatchNo",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);
                    Check(normal.Rows.Cast<DataRow>().Any(r=>Convert.ToString(r["ChemicalID"])=="WP_TYPE1")&&normal.Rows.Cast<DataRow>().Any(r=>Convert.ToString(r["ChemicalID"])=="WP_ONE"),"Normal one-hour SQL still shows chemicals excluded only from merged mode");
                    ((SqlConnection)sqlHelper.GetType().GetField("con").GetValue(sqlHelper)).Dispose();
                    Check(Convert.ToInt32(Scalar("SELECT @@TRANCOUNT"))==0,"No transaction leaks after failed operations");
                    const string middle="9h30-10h30";
                    Sql("INSERT dbo.QIP_Chemical_report VALUES(3,'S','9h30-10h30','20261130','B7','L3','A3','RY3',300)");
                    foreach(string compound in new[]{"WP_RANGE","WP_RANGE_FAIL","WP_RANGE_USED","WP_RANGE_MISSING"})Add(compound,4m,6m);
                    Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL) VALUES(3,'WP_RANGE',5,'S'),(3,'WP_RANGE_FAIL',5,'S'),(3,'WP_RANGE_USED',5,'S')");
                    Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit) VALUES('20261130','9h30-10h30','B7','WP_RANGE_USED','W_MAIN',1,'KG')");
                    var rangeTimes=new[]{T1,middle,T2};
                    var selected=(string[])service.GetMethod("SelectRange").Invoke(null,new object[]{new[]{"7h30-8h30",T1,middle,T2,"12h00-13h00"},T1,T2});
                    Check(selected.SequenceEqual(rangeTimes),"Selected range contains every intermediate item and excludes outside hours");
                    Func<object> newRange=()=>Activator.CreateInstance(service,new object[]{"B7",Date,rangeTimes});
                    var range=newRange();Load(range);
                    Check(Has(range,"WP_RANGE")&&Has(range,"WP_RANGE_USED"),"Intermediate completed compound remains visible alongside pending source hours");
                    var usedRows=Summary(range).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_RANGE_USED").ToArray();
                    Check(usedRows.Length==2&&usedRows.Any(r=>Convert.ToString(r["MergeHistoryTime"])==middle&&Convert.ToInt32(r["Da_Can_Du"])==1)&&usedRows.Any(r=>Convert.ToString(r["MergeHistoryTime"])==""&&Convert.ToDecimal(r["Total_DinhMuc"])==10m&&Convert.ToInt32(r["Da_Can_Du"])==0),"Middle hour is blue while A/C form a black pending row");
                    Check(Save(range,"WP_RANGE_USED","W_MAIN",10m),"Nonadjacent pending source hours save without the completed middle hour");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE_USED'"))==3&&Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE_USED' AND ReportTime='9h30-10h30'"))==1m,"Completed middle hour remains untouched during new allocations");
                    var completedRange=newRange();Load(completedRange);
                    var completeRangeRows=Summary(completedRange).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_RANGE_USED").ToArray();
                    Check(completeRangeRows.Length==1&&Convert.ToInt32(completeRangeRows[0]["Da_Can_Du"])==1&&Convert.ToDecimal(completeRangeRows[0]["Total_DinhMuc"])==15m&&Convert.ToDecimal(completeRangeRows[0]["Total_Weight"])==11m,"Three completed hours reload as one blue row preserving all actuals");
                    Check(Convert.ToDecimal(Summary(range).Rows.Cast<DataRow>().Single(r=>Convert.ToString(r["ChemicalID"])=="WP_RANGE")["Total_DinhMuc"])==15m,"Combined target includes middle hour");
                    var rangeLines=(DataTable)Call(range,"LinesAsync","2026-11-30",T1,"B7","WP_RANGE");
                    Check(rangeLines.Rows.Count==3,"Line locks cover all three source hours");
                    var rangeDetails=(DataTable)Call(range,"DetailsAsync","WP_RANGE",15m,1);
                    Check(Convert.ToDecimal(rangeDetails.Rows[0]["Qty_DM"])==15m,"Component detail uses all three hour targets");
                    Check(Save(range,"WP_RANGE","W_MAIN",15m),"Three-hour physical weighing saves");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE' AND Is_Extra=2"))==3,"Each hour gets its own marked record");
                    Check(Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE' AND ReportTime='9h30-10h30'"))==5m&&Convert.ToDecimal(Scalar("SELECT SUM(Weight) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE'"))==15m,"Intermediate allocation correct and actual total conserved");
                    Sql("ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT CK_RangeLast CHECK(NOT(ChemicalID='WP_RANGE_FAIL' AND ReportTime='10h30-11h30'))");
                    Expect(()=>Save(range,"WP_RANGE_FAIL","W_MAIN",15m),"CK_RangeLast");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE_FAIL'"))==0,"Last-hour failure rolls back earlier two hour inserts");
                    Sql("ALTER TABLE dbo.Weigh_Chemical DROP CONSTRAINT CK_RangeLast");
                    Sql("UPDATE dbo.QIP_Chemical_report_detail SET NormQty=6 WHERE ChemicalID='WP_RANGE_FAIL' AND ReportID=3");
                    Expect(()=>Save(range,"WP_RANGE_FAIL","W_MAIN",15m),"Định mức kế hoạch đã thay đổi");
                    Check(Has(range,"WP_RANGE_MISSING"),"Whitelisted compound missing middle hour remains eligible");
                    Check(Save(range,"WP_RANGE_MISSING","W_MAIN",10m),"Compound absent from middle saves only its two actual source hours");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE_MISSING'"))==2&&Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_RANGE_MISSING' AND ReportTime='9h30-10h30'"))==0,"No invented record for missing middle hour");
                    Add("WP_MIDDLE_ONLY",-1m,-1m);Sql("DELETE dbo.GLUES WHERE CLBH='WP_MIDDLE_ONLY';INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL) VALUES(3,'WP_MIDDLE_ONLY',2,'S')");
                    var middleOnly=newRange();Load(middleOnly);
                    Check(Has(middleOnly,"WP_MIDDLE_ONLY"),"Compound present only in intermediate hour is discovered");
                    Check((string)service.GetMethod("SourceTime").Invoke(middleOnly,new object[]{"WP_MIDDLE_ONLY"})==middle,"Scan context uses an hour which actually contains the compound");
                    var middleDetail=(DataTable)Call(middleOnly,"DetailsAsync","WP_MIDDLE_ONLY",2m,1);
                    Check(middleDetail.Rows.Count==1&&Convert.ToDecimal(middleDetail.Rows[0]["Qty_DM"])==2m,"Standalone intermediate-only chemical detail loads");
                    Check(Save(middleOnly,"WP_MIDDLE_ONLY","WP_MIDDLE_ONLY",2m),"Single-source compound in range saves its own source hour");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_MIDDLE_ONLY' AND ReportTime='9h30-10h30'"))==1,"Single source writes exactly one record");
                    var partialRange=newRange();Load(partialRange,null,(id,component)=>id=="WP_RANGE_FAIL");
                    Check(!Has(partialRange,"WP_RANGE_FAIL"),"Local partial in any source slot excludes compound");
                    var overlappingTimes=new[]{"16h00-16h30","16h00-17h30","17h00-17h30"};
                    var overlapSelection=(string[])service.GetMethod("SelectRange").Invoke(null,new object[]{overlappingTimes,overlappingTimes[0],overlappingTimes[2]});
                    Check(overlapSelection.SequenceEqual(overlappingTimes),"Overlapping periods remain three distinct selected report slots");
                    Sql("INSERT dbo.QIP_Chemical_report VALUES(4,'C','16h00-16h30','20261130','B7','L4','A4','RY4',10),(5,'O','16h00-17h30','20261130','B7','L5','A5','RY5',20),(6,'S','17h00-17h30','20261130','B7','L6','A6','RY6',30)");
                    foreach(string compound in new[]{"WP_OVERLAP","WP_OVERLAP_FAIL"})
                    {
                        Sql("INSERT dbo.QIP_Chemical_List VALUES('"+compound+"','"+compound+"');INSERT dbo.Weigh_Chemical_Type VALUES('"+compound+"',2);INSERT dbo.GLUES VALUES('"+compound+"','W_MAIN',100)");
                        Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL) VALUES(4,'"+compound+"',1,'C'),(5,'"+compound+"',2,'O'),(6,'"+compound+"',3,'S')");
                    }
                    var overlapping=Activator.CreateInstance(service,new object[]{"B7",Date,overlapSelection});Load(overlapping);
                    Check(Convert.ToDecimal(Summary(overlapping).Rows.Cast<DataRow>().Single(r=>Convert.ToString(r["ChemicalID"])=="WP_OVERLAP")["Total_DinhMuc"])==6m,"Same-start overlapping slots contribute each source target once");
                    Check(((DataTable)Call(overlapping,"LinesAsync","2026-11-30",overlappingTimes[0],"B7","WP_OVERLAP")).Rows.Count==3,"Line locks retain exact overlapping report labels");
                    Check(Save(overlapping,"WP_OVERLAP","W_MAIN",6m),"User overlapping schedule can save normally");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OVERLAP'"))==3,"Overlapping slots do not collapse records by common starting hour");
                    Check(Convert.ToDecimal(Scalar("SELECT Weight FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OVERLAP' AND ReportTime='16h00-17h30'"))==2m,"Longer overlapping middle slot gets correct allocation");
                    Sql("ALTER TABLE dbo.Weigh_Chemical ADD CONSTRAINT CK_OverlapLast CHECK(NOT(ChemicalID='WP_OVERLAP_FAIL' AND ReportTime='17h00-17h30'))");
                    Expect(()=>Save(overlapping,"WP_OVERLAP_FAIL","W_MAIN",6m),"CK_OverlapLast");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OVERLAP_FAIL'"))==0,"Overlapping-range last insert failure rolls back all source rows");
                    Expect(()=>Activator.CreateInstance(service,new object[]{"B7",Date,new[]{overlappingTimes[0],overlappingTimes[0]}}),"Dải giờ gộp không hợp lệ");
                    Expect(()=>Activator.CreateInstance(service,new object[]{"B7",Date,new[]{overlappingTimes[0],"bad-slot"}}),"Dải giờ gộp không hợp lệ");
                    // A stable plan must not fail because the UI rounds each stage/XFL group.
                    Add("WP_PLAN_ROUND",4.0004m,6.0004m);
                    Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL) VALUES(1,'WP_PLAN_ROUND',0.0004,'S')");
                    var roundedPlan=New();Load(roundedPlan);
                    Check(Save(roundedPlan,"WP_PLAN_ROUND","W_MAIN",10m),"Unchanged fractional/grouped plan saves without a false plan-changed rejection");

                    Add("WP_PLAN_NEW",25.8075m,24.9925m);
                    var sourcePlan=New();Load(sourcePlan);
                    Call(sourcePlan,"ValidatePlanAsync","WP_PLAN_NEW");
                    Check(Convert.ToDecimal(Summary(sourcePlan).Rows.Cast<DataRow>().Single(r=>Convert.ToString(r["ChemicalID"])=="WP_PLAN_NEW")["Total_DinhMuc"])==50.801m,"Original B1-sized displayed target remains 50.801 kg");
                    Sql("INSERT dbo.QIP_Chemical_report_detail(ReportID,ChemicalID,NormQty,XFL) VALUES(2,'WP_PLAN_NEW',0.516,'C')");
                    Expect(()=>Call(sourcePlan,"ValidatePlanAsync","WP_PLAN_NEW"),"WC-MERGE-PLAN-CHANGED");
                    Expect(()=>Call(sourcePlan,"ValidatePlanAsync","WP_PLAN_NEW"),"24.9925 -> 25.5085 kg");
                    Expect(()=>Call(sourcePlan,"ValidatePlanAsync","WP_PLAN_NEW"),"+0.516 kg");
                    Expect(()=>Call(sourcePlan,"ValidatePlanAsync","WP_PLAN_NEW"),T2);
                    var unchangedActuals=Snapshot();
                    Expect(()=>Save(sourcePlan,"WP_PLAN_NEW","W_MAIN",50.801m),"WC-MERGE-PLAN-CHANGED");
                    Check(Same(unchangedActuals,Snapshot()),"Changed plan is rejected before any merged INSERT");
                    var reloadedPlan=New();Load(reloadedPlan);
                    Call(reloadedPlan,"ValidatePlanAsync","WP_PLAN_NEW");
                    Check(Save(reloadedPlan,"WP_PLAN_NEW","W_MAIN",51.317m),"Explicit reload uses the new target and saves both hours");
                    Check(Convert.ToDecimal(Scalar("SELECT SUM(Weight) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_PLAN_NEW'"))==51.317m,"Reload preserves the complete allocated actual total");

                    Add("WP_PLAN_TINY",4m,6m);var tinyPlan=New();Load(tinyPlan);
                    Sql("UPDATE dbo.QIP_Chemical_report_detail SET NormQty=NormQty+0.0001 WHERE ChemicalID='WP_PLAN_TINY' AND ReportID=2");
                    Expect(()=>Call(tinyPlan,"ValidatePlanAsync","WP_PLAN_TINY"),"+0.0001 kg");
                    Add("WP_PLAN_SECOND",4m,6m);
                    Sql("UPDATE dbo.GLUES SET ZhPercent=98.8 WHERE CLBH='WP_PLAN_SECOND';INSERT dbo.GLUES VALUES('WP_PLAN_SECOND','W_BOT',1.2)");
                    var secondPlan=New();Load(secondPlan);Check(Save(secondPlan,"WP_PLAN_SECOND","W_MAIN",9.88m),"First component saves before subsequent plan change");
                    Sql("UPDATE dbo.QIP_Chemical_report_detail SET NormQty=NormQty+0.1 WHERE ChemicalID='WP_PLAN_SECOND' AND ReportID=2");
                    var savedMain=Snapshot();
                    Expect(()=>Call(secondPlan,"ValidatePlanAsync","WP_PLAN_SECOND"),"WC-MERGE-PLAN-CHANGED");
                    Expect(()=>Save(secondPlan,"WP_PLAN_SECOND","W_BOT",120m,"G"),"WC-MERGE-PLAN-CHANGED");
                    Check(Same(savedMain,Snapshot()),"Plan change before secondary preserves the already committed main component without duplicate writes");
                    Console.WriteLine("Merged times: "+checks+" checks passed; actual SQL helpers + atomic allocation + concurrency + rollback in LocalDB only");return 0;
                }
            }
            finally
            {
                SqlConnection.ClearAllPools();using(var c=new SqlCommand("IF DB_ID(N'"+name+"') IS NOT NULL BEGIN ALTER DATABASE ["+name+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;DROP DATABASE ["+name+"];END",master))c.ExecuteNonQuery();
            }
        }
    }
}
