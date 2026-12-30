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
internal static class OutlistIntegrationTests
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

    private static object New(){return Activator.CreateInstance(service,new object[]{"B7",Date,T1});}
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
        Sql(@"UPDATE dbo.GLUES SET CLBH_S='W_TARE' WHERE CLBH='WP_TARE';INSERT dbo.Weigh_Chemical_Tru_Bi VALUES('W_TARE',1,1);
            DELETE dbo.GLUES WHERE CLBH IN('WP_B','WP_G','WP_SOLO','WP_DIRECTTARE');INSERT dbo.Weigh_Chemical_Tru_Bi VALUES('WP_DIRECTTARE',1,1);INSERT dbo.GLUES VALUES('WP_B','W_MAIN',98.8),('WP_B','W_BOT',1.2),('WP_G','W_MAIN',99),('WP_G','W_SMALL',1);
            INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,Stage,ChemicalID,ChemicalID_S,Weight,Unit) VALUES
            ('20261130','8h30-9h30','B7','C','WP_PART','W_MAIN',1,'KG'),('20261130','8h30-9h30','B7','C','WP_DONE','W_MAIN',4,'KG'),('20261130','10h30-11h30','B7','O','WP_DONE','W_MAIN',6,'KG');");
    }
    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture; factory=args.Length>4?args[4]:"LVL";
        string dir=Path.GetFullPath(args[3]),workspace=Path.GetFullPath(@"E:\Winform\Weigh_LVL\Dev_WeighChemical")+Path.DirectorySeparatorChar;
        if(!dir.StartsWith(workspace,StringComparison.OrdinalIgnoreCase))throw new Exception("Workspace artifacts required");Directory.CreateDirectory(dir);
        var a=Assembly.LoadFrom(Path.GetFullPath(args[0]));service=a.GetType("Weigh_Chemical_LVL.Cls.ExtraWeighing",false);migration=File.ReadAllText(args[1]);rollback=File.ReadAllText(args[2]);
        var info=a.GetType("Weigh_Chemical_LVL.Cls.Info");info.GetProperty("CurrentFactory").SetValue(null,Enum.Parse(info.GetNestedType("Factory"),factory));
        string sqlite=Path.Combine(dir,"extra-sqlite-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(sqlite);Environment.CurrentDirectory=sqlite;
        Assembly.LoadFrom(Path.Combine(Path.GetDirectoryName(a.Location),"SQLitePCLRaw.batteries_v2.dll")).GetType("SQLitePCL.Batteries_V2").GetMethod("Init").Invoke(null,null);
        string name="CodexOutlist_"+Guid.NewGuid().ToString("N"),masterString=@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=10";
        using(var master=new SqlConnection(masterString))
        {
            master.Open();try
            {
                using(var c=new SqlCommand("CREATE DATABASE ["+name+"] ON PRIMARY(NAME=N'"+name+"',FILENAME=N'"+Path.Combine(dir,name+".mdf").Replace("'","''")+"') LOG ON(NAME=N'"+name+"_log',FILENAME=N'"+Path.Combine(dir,name+".ldf").Replace("'","''")+"');ALTER DATABASE ["+name+"] SET COMPATIBILITY_LEVEL=100;",master))c.ExecuteNonQuery();
                var builder=new SqlConnectionStringBuilder(masterString){InitialCatalog=name};
                a.GetType("Weigh_Chemical_LVL.Cls.Cls_String_Connect").GetProperty("ReadConnection").GetSetMethod(true).Invoke(null,new object[]{builder.ConnectionString});
                using(db=new SqlConnection(builder.ConnectionString))
                {
                    db.Open();Schema();Sql(migration);
                    Sql("INSERT dbo.clzl VALUES('W_ROUND','Rounded-up material',''),('W_ROUND_DOWN','Rounded-down material','');INSERT dbo.Weigh_Chemical_Tru_Bi VALUES('W_ROUND',0.4445,0.4445),('W_ROUND_DOWN',0.4454,0.4454)");
                    Sql("INSERT dbo.clzl VALUES('WP_OK','Compound OK',''),('WP_B','Compound B',''),('WP_TARE','Compound Tare',''),('WP_CONFIG','Compound Config','')");
                    var helperType=a.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL");
                    if(service==null)
                    {
                        Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit,BatchNo,Is_Extra) VALUES('20261130','8h30-9h30','B7','WP_OK','W_MAIN',99,'KG',1,1),('20261130','8h30-9h30','B7','WP_OK','W_MAIN',2,'KG',2,2)");
                        var compatible=Activator.CreateInstance(helperType,true);
                        var system=((Task<DataTable>)helperType.GetMethod("_Tong_Hoa_Chat").Invoke(compatible,new object[]{"B7",Date,T1})).GetAwaiter().GetResult();
                        Check(system.Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_OK").Sum(r=>Convert.ToDecimal(r["Total_Weight"]))==2m,"Rollback summary excludes extra1 but retains merged2");
                        var components=((Task<DataTable>)helperType.GetMethod("_Hop_Chat_Don_Chat").Invoke(compatible,new object[]{"2026-11-30",T1,"B7","WP_OK",4m,1})).GetAwaiter().GetResult();
                        Check(components.Rows.Cast<DataRow>().All(r=>Convert.ToDecimal(r["Weight"])==0m),"Rollback detail excludes extra in same batch");
                        Check(((Task<bool>)helperType.GetMethod("_Insert_Can").Invoke(compatible,new object[]{"2026-11-30",T1,"B7","C","WP_OK",4m,"KG","TEST","W_MAIN","10%","127.0.0.1",4m,4.4m,3.6m,"PK_TEST","25","60",1})).GetAwaiter().GetResult(),"Rollback System can save its batch alongside extra");
                        Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND Is_Extra=1 AND Weight=99"))==1,"Rollback preserves extra actuals");
                        Check(a.GetType("Weigh_Chemical_LVL.Frm.Weigh_Chemical").GetField("_isExtraWeighMode",BindingFlags.NonPublic|BindingFlags.Instance)==null,"Rollback retains original System-only UI");
                        ((SqlConnection)helperType.GetField("con").GetValue(compatible)).Dispose();
                        Console.WriteLine("Rollback compatibility: "+checks+" checks passed; isolated LocalDB only");return 0;
                    }
                    Func<bool,int,string,string,decimal,string,bool> insert=(extra,batch,id,component,weight,ip)=>
                    {
                        var helper=Activator.CreateInstance(helperType,true);helperType.GetProperty("ExtraMode").SetValue(helper,extra);
                        try{return ((Task<bool>)helperType.GetMethod("_Insert_Can").Invoke(helper,new object[]{"2026-11-30",T1,"B7","C",id,weight,"KG","TEST",component,"10%",ip,weight,weight+0.1m,Math.Max(0m,weight-0.1m),"PK_TEST","25","60",batch})).GetAwaiter().GetResult();}
                        finally{((SqlConnection)helperType.GetField("con").GetValue(helper)).Dispose();}
                    };
                    Func<object,string,int> pending=(instance,id)=>(int)service.GetMethod("PendingBatch").Invoke(instance,new object[]{id});
                    Func<object,string,string,decimal,int> create=(instance,id,name_,qty)=>(int)Call(instance,"CreateAsync",id,name_,qty);
                    var extraPlan=New();Call(extraPlan,"LoadAsync");Check(Summary(extraPlan).Rows.Count==0,"Extra list starts empty without inheriting production records");
                    Check(insert(false,1,"WP_OK","W_MAIN",10m,"127.0.0.1"),"System record saved normally");
                    int first=create(extraPlan,"WP_OK","Compound OK",10m);Check(first==2,"New extra lot allocates independent physical batch beyond existing records");
                    Check(pending(extraPlan,"WP_OK")==2,"New target waits for actual weighing, no scan-only save");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND Is_Extra=1"))==0,"Creating a plan never inserts SQL weighing data");
                    Call(extraPlan,"ValidateAsync","WP_OK",first);Check(insert(true,first,"WP_OK","W_MAIN",10.2m,"127.0.0.1"),"Extra actual weight is saved");
                    Check(Convert.ToInt32(Scalar("SELECT Is_Extra FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND BatchNo=2"))==1,"Extra marker1 written");
                    Check(Scalar("SELECT Stage FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND BatchNo=2")==DBNull.Value,"Extra Stage stays NULL");
                    var quick=Activator.CreateInstance(helperType,true);helperType.GetProperty("ExtraMode").SetValue(quick,true);
                    var quickActual=((Task<DataTable>)helperType.GetMethod("ReadSavedActualsAsync",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(quick,new object[]{Date,T1,"B7","WP_OK",first})).GetAwaiter().GetResult();
                    var quickRecipe=((Task<DataTable>)helperType.GetMethod("_Hop_Chat_Don_Chat").Invoke(quick,new object[]{"2026-11-30",T1,"B7","WP_OK",10m,first})).GetAwaiter().GetResult();
                    a.GetType("Weigh_Chemical_LVL.Cls.SavedWeighingRefresh").GetMethod("Summary").Invoke(null,new object[]{Summary(extraPlan),quickRecipe,quickActual,"WP_OK",first});
                    Check(pending(extraPlan,"WP_OK")==0,"Extra next-lot eligibility updates through quick projection without full reload");
                    ((SqlConnection)helperType.GetField("con").GetValue(quick)).Dispose();
                    Call(extraPlan,"LoadAsync");Check(pending(extraPlan,"WP_OK")==0,"Completed lot allows new lot");
                    var secondSession=New();Call(secondSession,"LoadAsync");
                    Check(Convert.ToDecimal(Summary(secondSession).Rows[0]["Total_DinhMuc"])==10m,"Original target survives local service restart independently of actual10.2");
                    int second=create(secondSession,"WP_OK","Compound OK",6m);Check(second==3,"Repeated compound creates another lot without overwriting first");
                    Check(insert(true,second,"WP_OK","W_MAIN",6.1m,"127.0.0.1"),"Second extra lot stored separately");
                    Expect(()=>insert(true,second,"WP_OK","W_MAIN",6.1m,"127.0.0.1"),"Mẻ 3");
                    var normal=Activator.CreateInstance(helperType,true);
                    var normalTable=((Task<DataTable>)helperType.GetMethod("_Tong_Hoa_Chat").Invoke(normal,new object[]{"B7",Date,T1})).GetAwaiter().GetResult();
                    Check(normalTable.Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_OK").Sum(r=>Convert.ToDecimal(r["Total_Weight"]))==10m,"System summary excludes both extra lots");
                    var detail=((Task<DataTable>)helperType.GetMethod("_Hop_Chat_Don_Chat").Invoke(normal,new object[]{"2026-11-30",T1,"B7","WP_OK",10m,first})).GetAwaiter().GetResult();
                    Check(detail.Rows.Cast<DataRow>().All(r=>Convert.ToDecimal(r["Weight"])==0m),"System details do not inherit extra batch actuals");
                    ((SqlConnection)helperType.GetField("con").GetValue(normal)).Dispose();
                    var bplan=New();Call(bplan,"LoadAsync");int b=create(bplan,"WP_B","Compound B",1m);
                    Check(insert(true,b,"WP_B","W_MAIN",0.988m,"127.0.0.1"),"Extra main component saved first");
                    Call(bplan,"LoadAsync");Check(pending(bplan,"WP_B")==b,"Incomplete lot resumes the same target/batch");
                    Expect(()=>create(bplan,"WP_B","Compound B",2m),"chưa hoàn tất");
                    Expect(()=>insert(true,b,"WP_B","W_BOT",0.012m,"127.0.0.2"),"máy hoặc thùng khác");
                    Check(insert(true,b,"WP_B","W_BOT",0.012m,"127.0.0.1"),"Same originating owner may finish secondary chemical");
                    var tare=New();Call(tare,"LoadAsync");int tb=create(tare,"WP_TARE","Compound Tare",3m);
                    var tarePlans=Summary(tare).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_TARE").ToArray();
                    Check(tarePlans.Length==3&&tarePlans.Sum(r=>Convert.ToDecimal(r["Total_DinhMuc"]))==3m,"Extra compound respects configured n-1/n-2 split and conserves target");
                    foreach(var row in tarePlans)Check(insert(true,Convert.ToInt32(row["BatchNo"]),"WP_TARE","W_TARE",1m,"127.0.0.1"),"Each split extra row requires and stores actual weighing");
                    Call(tare,"LoadAsync");Check(create(tare,"WP_TARE","Compound Tare",2m)==4,"Repeated split lot continues with new batch identities");
                    var relocated=Activator.CreateInstance(service,new object[]{"B1",Date,T1});Call(relocated,"LoadAsync");Check(Summary(relocated).Rows.Count==0,"Workshop context isolates plans and saved records");
                    var racePlan=New();Call(racePlan,"LoadAsync");int rb=create(racePlan,"WP_CONFIG","Compound Config",2m);
                    Func<bool> race=()=>{try{return insert(true,rb,"WP_CONFIG","W_MAIN",2m,"127.0.0.1");}catch(Exception e){if(e.ToString().Contains("Mẻ "+rb))return false;throw;}};
                    var raced=Task.WhenAll(Task.Run(race),Task.Run(race)).GetAwaiter().GetResult();Check(raced[0]!=raced[1],"Concurrent same extra batch accepts exactly one writer");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_CONFIG' AND Is_Extra=1"))==1,"Concurrent retry cannot duplicate actual weight");
                    var mergedType=a.GetType("Weigh_Chemical_LVL.Cls.MergedTimeWeighing");var merged=Activator.CreateInstance(mergedType,new object[]{"B7",Date,T1,T2});
                    ((Task)mergedType.GetMethod("LoadAsync").Invoke(merged,new object[]{null,null})).GetAwaiter().GetResult();
                    Check(((DataTable)mergedType.GetProperty("Summary").GetValue(merged)).Rows.Cast<DataRow>().Any(r=>Convert.ToString(r["ChemicalID"])=="WP_CONFIG"),"Extra-only actuals do not exclude untouched system compound from time merge");
                    Sql("UPDATE dbo.GLUES SET ZhPercent=99 WHERE CLBH='WP_TARE'");Expect(()=>Call(tare,"ValidateAsync","WP_TARE",4),"Công thức đã thay đổi");
                    Sql("UPDATE dbo.GLUES SET ZhPercent=100 WHERE CLBH='WP_TARE'");
                    // A machine without the originating SQLite cannot invent a target for an incomplete SQL lot.
                    Sql("INSERT dbo.Weigh_Chemical(ReportDate,ReportTime,Factory,ChemicalID,ChemicalID_S,Weight,Unit,BatchNo,Is_Extra) VALUES('20261130','8h30-9h30','B7','WP_B','W_MAIN',1,'KG',99,1)");
                    var unknown=New();Call(unknown,"LoadAsync");Expect(()=>pending(unknown,"WP_B"),"máy khác");
                    var single=Activator.CreateInstance(helperType,true);helperType.GetProperty("ExtraMode").SetValue(single,true);
                    var singleDetails=((Task<DataTable>)helperType.GetMethod("_Hop_Chat_Don_Chat").Invoke(single,new object[]{"2026-11-30",T1,"B7","W_SMALL",0.0004m,1})).GetAwaiter().GetResult();
                    Check(singleDetails.Rows.Count==1&&Convert.ToDecimal(singleDetails.Rows[0]["Qty_DM"])==0.0004m,"Standalone out-of-list detail uses entered0.4g without a production report");
                    var singleCode=((Task<DataTable>)helperType.GetMethod("_Tim_HC_TheoMa").Invoke(single,new object[]{"2026-11-30",T1,"B7","W_SMALL","W_SMALL",0.0004m,1})).GetAwaiter().GetResult();
                    Check(singleCode.Rows.Count==1&&Convert.ToDecimal(singleCode.Rows[0]["Qty_DM"])==0.0004m,"Standalone code scan uses exact extra target");
                    var singleName=((Task<DataTable>)helperType.GetMethod("_Tim_Hoa_Chat_TheoTen").Invoke(single,new object[]{"2026-11-30",T1,"B7","W_SMALL","Small",0.0004m,1})).GetAwaiter().GetResult();
                    Check(singleName.Rows.Count==1&&Convert.ToDecimal(singleName.Rows[0]["Qty_DM"])==0.0004m,"Standalone name scan resolves independently of production list");
                    Sql("INSERT dbo.clzl VALUES('WP_SOLO','Standalone compound','')");
                    var entered=((Task<DataTable>)helperType.GetMethod("_Hop_Chat_Don_Chat").Invoke(single,new object[]{"2026-11-30",T1,"B7","WP_SOLO",0.7m,1})).GetAwaiter().GetResult();
                    Check(Convert.ToDecimal(entered.Rows[0]["Qty_DM"])==0.7m,"Standalone WP extra target never falls back to production4kg");
                    Check(((Task<bool>)helperType.GetMethod("_Insert_Can").Invoke(single,new object[]{"2026-11-30",T1,"B7",null,"W_SMALL",0.4m,"G","TEST","W_SMALL","3%","127.0.0.1",0.0004m,0.00045m,0.00035m,"PK_TEST","25","60",1})).GetAwaiter().GetResult(),"Standalone0.4g extra actual reaches SQL in grams");
                    var gramDetail=((Task<DataTable>)helperType.GetMethod("_Hop_Chat_Don_Chat").Invoke(single,new object[]{"2026-11-30",T1,"B7","W_SMALL",0.0004m,1})).GetAwaiter().GetResult();
                    Check(Convert.ToDecimal(gramDetail.Rows[0]["Weight"])==0.0004m,"Extra detail converts stored grams to kg without rounding away subgram actual");
                    Sql("CREATE TABLE dbo.Weigh_Chemical_Mapping(cldh nvarchar(250),SupplierChemicalName nvarchar(250),IsActive bit);INSERT dbo.Weigh_Chemical_Mapping VALUES('W_MAIN','SUPPLIER-MAIN(20KG)',1)");
                    var mapped=((Task<DataTable>)helperType.GetMethod("_Tim_Hoa_Chat_TheoTen").Invoke(single,new object[]{"2026-11-30",T1,"B7","WP_OK","SUPPLIER MAIN 20KG",2m,first})).GetAwaiter().GetResult();
                    Check(mapped.Rows.Count==1&&Convert.ToDecimal(mapped.Rows[0]["Qty_DM"])==2m,"Supplier-name mapping resolves extra component with entered target");                    ((SqlConnection)helperType.GetField("con").GetValue(single)).Dispose();                                        Add("WP_TINY_TAIL",0m,0m);Sql("UPDATE dbo.GLUES SET CLBH_S='W_TARE' WHERE CLBH='WP_TINY_TAIL';INSERT dbo.clzl VALUES('WP_TINY_TAIL','Tiny tail','')");
                    var tiny=New();Call(tiny,"LoadAsync");int tinyStart=create(tiny,"WP_TINY_TAIL","Tiny tail",2.0004m);
                    var tinyRows=Summary(tiny).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_TINY_TAIL").OrderBy(r=>Convert.ToInt32(r["BatchNo"])).ToArray();
                    Check(tinyRows.Length==3&&tinyRows.Sum(r=>Convert.ToDecimal(r["Total_DinhMuc"]))==2.0004m,"me-n conserves1+1+0.0004kg without dropping0.4g tail");
                    Check(Convert.ToDecimal(tinyRows[2]["Total_DinhMuc"])==0.0004m,"Tiny final grid batch remains positive");
                    Check(pending(tiny,"WP_TINY_TAIL")==tinyStart,"Tiny-tail plan still requires actual weighing");
                    foreach(var row in tinyRows)
                    {
                        decimal target=Convert.ToDecimal(row["Total_DinhMuc"]);int batch=Convert.ToInt32(row["BatchNo"]);
                        Check(insert(true,batch,"WP_TINY_TAIL","W_TARE",target,"127.0.0.1"),"Every tiny-tail grid batch saves independently");
                    }
                    Call(tiny,"LoadAsync");Check(pending(tiny,"WP_TINY_TAIL")==0,"All three grid batches finish only after their actuals exist");
                    Check(Convert.ToDecimal(Scalar("SELECT SUM(Weight) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_TINY_TAIL' AND Is_Extra=1"))==2.0004m,"SQL total retains exact original tiny-tail target");
                    Add("WP_ROUND_CAP",0m,0m);Sql("UPDATE dbo.GLUES SET CLBH_S='W_ROUND' WHERE CLBH='WP_ROUND_CAP';INSERT dbo.clzl VALUES('WP_ROUND_CAP','Rounded full target','')");
                    var rounded=New();Call(rounded,"LoadAsync");create(rounded,"WP_ROUND_CAP","Rounded full target",0.8891m);
                    var roundedRows=Summary(rounded).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_ROUND_CAP").ToArray();
                    Check(roundedRows.Length==2&&roundedRows.All(r=>Convert.ToDecimal(r["Total_DinhMuc"])>0m),"Rounded full target cannot create a negative final batch");
                    Check(roundedRows.Sum(r=>Convert.ToDecimal(r["Total_DinhMuc"]))==0.8891m,"Rounded-up full targets conserve original total");
                    Add("WP_ROUND_DOWN",0m,0m);Sql("UPDATE dbo.GLUES SET CLBH_S='W_ROUND_DOWN' WHERE CLBH='WP_ROUND_DOWN';INSERT dbo.clzl VALUES('WP_ROUND_DOWN','Rounded-down full target','')");
                    var down=New();Call(down,"LoadAsync");create(down,"WP_ROUND_DOWN","Rounded-down full target",0.8907m);
                    var downRows=Summary(down).Rows.Cast<DataRow>().Where(r=>Convert.ToString(r["ChemicalID"])=="WP_ROUND_DOWN").ToArray();
                    Check(downRows.Length==3&&downRows.Sum(r=>Convert.ToDecimal(r["Total_DinhMuc"]))==0.8907m,"Rounded-down full target also conserves positive final remainder");
                    var cumulative=Activator.CreateInstance(helperType,true);helperType.GetProperty("ExtraMode").SetValue(cumulative,true);
                    Check(((Task<bool>)helperType.GetMethod("_Insert_Can").Invoke(cumulative,new object[]{"2026-11-30",T1,"B7",null,"WP_CUM_TAIL",30000.4m,"G","TEST","W_MAIN","5%","127.0.0.1",30.0004m,30.0004m,30.0004m,"PK_TEST","25","60",1})).GetAwaiter().GetResult(),"Final cumulative total30.0004kg can be stored in native grams");
                    Check(Convert.ToDecimal(Scalar("SELECT Weight/1000.0 FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_CUM_TAIL' AND Is_Extra=1"))==30.0004m,"Cumulative SQL save preserves0.4g tail");
                    ((SqlConnection)helperType.GetField("con").GetValue(cumulative)).Dispose();
                    // Physical batch variants remain supported.
                    Sql("EXEC sys.sp_rename 'dbo.Weigh_Chemical.BatchNo','SplitBatchNo','COLUMN'");
                    info.GetProperty("CurrentFactory").SetValue(null,Enum.Parse(info.GetNestedType("Factory"),"LVL"));
                    Check(insert(true,100,"WP_OK","W_MAIN",1m,"127.0.0.1"),"LVL extra write retains SplitBatchNo");
                    Check(Convert.ToInt32(Scalar("SELECT COUNT(*) FROM dbo.Weigh_Chemical WHERE ChemicalID='WP_OK' AND SplitBatchNo=100 AND Is_Extra=1"))==1,"LVL writes correct column and marker");
                    Sql("CREATE UNIQUE INDEX UX_LegacyModeTest ON dbo.Weigh_Chemical(ChemicalID,Factory,ReportTime,ReportDate,ChemicalID_S,SplitBatchNo)");
                    var incompatible=Activator.CreateInstance(helperType,true);
                    Expect(()=>((Task)helperType.GetMethod("EnsureExtraSupportedAsync",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(incompatible,null)).GetAwaiter().GetResult(),"chưa phân biệt chế độ");
                    ((SqlConnection)helperType.GetField("con").GetValue(incompatible)).Dispose();                    Console.WriteLine("Outlist integration: "+checks+" checks passed; isolated LocalDB + SQLite only");return 0;
                }
            }
            finally
            {
                SqlConnection.ClearAllPools();using(var c=new SqlCommand("IF DB_ID(N'"+name+"') IS NOT NULL BEGIN ALTER DATABASE ["+name+"] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;DROP DATABASE ["+name+"];END",master))c.ExecuteNonQuery();
            }
        }
    }
}
