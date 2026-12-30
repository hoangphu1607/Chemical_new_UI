using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    internal sealed class MergedCompound
    {
        public string Id;
        public string[] Stages;
        public decimal[] Targets;
        public decimal[] PlanTargets;
        // Concurrency checks use the same unrounded source totals at load, scan and save.
        public decimal[] SourcePlanTargets;
        public decimal Total { get { return Targets.Sum(); } }
        public readonly HashSet<long> OwnedIds = new HashSet<long>();
        public DataTable Recipe;
    }

    internal sealed class MergedTimeWeighing
    {
        public readonly string Factory, Time1, Time2;
        public readonly DateTime Date;
        internal SaveAttempt ActiveSaveAttempt {get;set;}
        private readonly string[] times;
        public string[] Times { get { return (string[])times.Clone(); } }
        private readonly Dictionary<string, MergedCompound> compounds = new Dictionary<string, MergedCompound>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, decimal[]> historyTargets = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        private DataTable records;
        public DataTable Summary { get; private set; }
        public MergedTimeWeighing(string factory, DateTime date, string first, string second)
            : this(factory,date,new[]{first,second}) { }
        public MergedTimeWeighing(string factory, DateTime date, string[] selectedTimes)
        {
            Factory=factory.Trim(); Date=date.Date;
            times=(selectedTimes??new string[0]).Select(t=>(t??"").Trim()).ToArray();
            if(times.Length<2||times.Distinct().Count()!=times.Length||times.Any(t=>ParseTime(t)==null))
                throw new InvalidOperationException("Dải giờ gộp không hợp lệ.");
            // ReportTime labels identify separate plans, even when their clock ranges overlap.
            // The selected order comes from SelectRange over the primary combo, not interval arithmetic.
            Time1=times.First();Time2=times.Last();
        }
        public bool SameSelection(string factory,DateTime date,string first,string second)
        { return Factory==factory.Trim()&&Date==date.Date&&Time1==first.Trim()&&Time2==second.Trim(); }
        public static string[] SelectRange(IEnumerable<string> values,string first,string last)
        {
            var list=values.ToArray();int start=Array.IndexOf(list,first),end=Array.IndexOf(list,last);
            if(start<0||end<=start)throw new InvalidOperationException("Vui lòng chọn giờ kết thúc sau giờ bắt đầu.");
            return list.Skip(start).Take(end-start+1).ToArray();
        }
        private static int[] ParseTime(string value)
        {
            var m=Regex.Match(value??"",@"^\s*(\d{1,2})[hH:](\d{1,2})\s*-\s*(\d{1,2})[hH:](\d{1,2})\s*$");
            if(!m.Success)return null;
            int h1=int.Parse(m.Groups[1].Value),m1=int.Parse(m.Groups[2].Value),h2=int.Parse(m.Groups[3].Value),m2=int.Parse(m.Groups[4].Value);
            if(h1>23||h2>24||m1>59||m2>59||(h2==24&&m2!=0))return null;
            int start=h1*60+m1,end=h2*60+m2;return end>start?new[]{start,end}:null;
        }
        public static string[] LaterTimes(IEnumerable<string> values,string first)
        {
            var selected=ParseTime(first);if(selected==null)return new string[0];
            return values.Where(v=>v!=first&&ParseTime(v)!=null&&ParseTime(v)[0]>=selected[1]).Distinct().ToArray();
        }
        private static decimal Number(DataRow r,string name) { return r[name]==DBNull.Value?0m:Convert.ToDecimal(r[name]); }
        private static string Text(DataRow r,string name){return Convert.ToString(r[name]).Trim();}
        private static decimal WeightKg(DataRow r){return Number(r,"Weight")/(string.Equals(Text(r,"Unit"),"G",StringComparison.OrdinalIgnoreCase)?1000m:1m);}
        private static bool Secondary(DataRow r)
        {return (r.Table.Columns.Contains("IsHardener")&&Number(r,"IsHardener")==1m)||Text(r,"ChemicalName").IndexOf("Bot B",StringComparison.OrdinalIgnoreCase)>=0;}
        private static decimal RoundKg(decimal kg,decimal basis)
        {return basis<=3m?Math.Round(kg*1000m,1,MidpointRounding.AwayFromZero)/1000m:Math.Round(kg,3,MidpointRounding.AwayFromZero);}
        public static decimal[] Allocate(decimal totalKg,params decimal[] targets)
        {
            if(totalKg<=0m||targets.Length<1||targets.Any(t=>t<=0m))throw new InvalidOperationException("Định mức các giờ và trọng lượng cân phải lớn hơn 0.");
            var result=new decimal[targets.Length];decimal sum=targets.Sum(),remaining=totalKg;
            for(int i=0;i<result.Length;i++)
            {
                result[i]=i==result.Length-1?remaining:Math.Round(totalKg*targets[i]/sum,4,MidpointRounding.AwayFromZero);
                remaining-=result[i];
            }
            if(result.Any(w=>w<=0m))throw new InvalidOperationException("Khối lượng phân bổ cho một giờ quá nhỏ; vui lòng chọn Không gộp.");
            return result;
        }
        private async Task<DataTable> Query(SqlConnection connection,string sql,SqlTransaction transaction=null,params object[] parameters)
        {
            string slots=string.Join(",",times.Select((t,i)=>"@Slot"+i));
            sql=sql.Replace("IN (@T1,@T2)","IN ("+slots+")").Replace("IN(@T1,@T2)","IN ("+slots+")");
            using(var command=new SqlCommand(ClsExecuteSQL.RouteFormulaSources(sql),connection,transaction))
            {
                for(int i=0;i<parameters.Length;i+=2) command.Parameters.AddWithValue((string)parameters[i],parameters[i+1]??DBNull.Value);
                for(int i=0;i<times.Length;i++)command.Parameters.AddWithValue("@Slot"+i,times[i]);
                var table=new DataTable();await ClsExecuteSQL.ReadTableAsync(command,table).ConfigureAwait(false);return table;
            }
        }
        private async Task EnsureSchema(SqlConnection c)
        {
            var schema=await Query(c,"SELECT c.name AS ColumnName,t.name AS TypeName FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id WHERE c.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND c.name IN('Is_Extra','BatchNo','SplitBatchNo')");
            if(!schema.Rows.Cast<DataRow>().Any(r=>Text(r,"ColumnName")==ClsExecuteSQL.GetBatchColumnName()&&Text(r,"TypeName")=="int"))
                throw new InvalidOperationException($"CSDL chưa có cột {ClsExecuteSQL.GetBatchColumnName()} kiểu int theo cấu trúc cân hiện tại. IT cần kiểm tra bảng trước khi bật cân gộp.");
            if(!schema.Rows.Cast<DataRow>().Any(r=>Text(r,"ColumnName")=="Is_Extra"&&new[]{"tinyint","smallint","int"}.Contains(Text(r,"TypeName"))))
                throw new InvalidOperationException("CSDL chưa hỗ trợ Is_Extra=2 cho cân gộp. IT cần chạy script 20261130_MergedTime_IsExtra.sql; chọn Không gộp để cân như bình thường.");
        }
        private async Task<DataTable> ReadRecords(SqlConnection c,SqlTransaction transaction=null,string chemical=null)
        {
            string hint=transaction==null?"":" WITH (UPDLOCK,HOLDLOCK)";
            return await Query(c,"SELECT ID,ChemicalID,ChemicalID_S,ReportTime,Weight,Unit,UserID,ISNULL(["+ClsExecuteSQL.GetBatchColumnName()+"],1) AS BatchNo,UserDate,QrCode_Box,Temp,Humidity,Stage,Percentage,Is_Extra FROM dbo.Weigh_Chemical"+hint+
                " WHERE ISNULL(Is_Extra,0)<>1 AND ReportDate=@Date AND Factory=@Factory AND ReportTime IN (@T1,@T2)"+(chemical==null?"":" AND ChemicalID=@Chemical"),transaction,
                "@Date",Date,"@Factory",Factory,"@T1",Time1,"@T2",Time2,"@Chemical",chemical);
        }
        private static bool OwnsAll(MergedCompound model,IEnumerable<DataRow> rows)
        { return rows.All(r=>model.OwnedIds.Contains(Convert.ToInt64(r["ID"]))); }
        private static bool MatchesSnapshot(MergedCompound model,IEnumerable<DataRow> current,DataTable snapshot)
        {
            if(snapshot==null)return model.OwnedIds.Count==0&&!current.Any();
            var expected=snapshot.Rows.Cast<DataRow>().Where(r=>model.OwnedIds.Contains(Convert.ToInt64(r["ID"]))).ToDictionary(r=>Convert.ToInt64(r["ID"]));
            var rows=current.ToArray();
            return rows.Length==model.OwnedIds.Count&&expected.Count==model.OwnedIds.Count&&rows.All(r=>
                expected.ContainsKey(Convert.ToInt64(r["ID"]))&&expected[Convert.ToInt64(r["ID"])].ItemArray.SequenceEqual(r.ItemArray));
        }
        private bool ActiveTime(MergedCompound model,string time)
        {int index=Array.IndexOf(times,time);return index>=0&&model.Targets[index]>0m;}
        private Task<DataTable> ReadPlanAsync(SqlConnection c,SqlTransaction transaction=null,string id=null)
        {
            return Query(c,@"SELECT d.ChemicalID,r.ReportTime,SUM(ISNULL(d.NormQty,0)) Qty
                FROM dbo.QIP_Chemical_report r JOIN dbo.QIP_Chemical_report_detail d ON d.ReportID=r.ReportID
                WHERE r.ReportDate=@Date AND r.Factory=@Factory AND r.ReportTime IN (@T1,@T2)"+
                (id==null?"":" AND d.ChemicalID=@Chemical")+" GROUP BY d.ChemicalID,r.ReportTime",transaction,
                "@Date",Date,"@Factory",Factory,"@Chemical",id);
        }
        private decimal[] SourceTargets(DataTable plan,string id)
        {
            var rows=plan.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)).ToArray();
            return times.Select(time=>rows.Where(r=>Text(r,"ReportTime")==time).Sum(r=>Number(r,"Qty"))).ToArray();
        }
        private void RequireSamePlan(string id,decimal[] expected,decimal[] current)
        {
            var changed=Enumerable.Range(0,times.Length).Where(i=>expected[i]!=current[i]).ToArray();
            if(changed.Length==0)return;
            string changes=string.Join("\n",changed.Take(4).Select(i=>times[i]+": "+expected[i].ToString("0.######",CultureInfo.InvariantCulture)+
                " -> "+current[i].ToString("0.######",CultureInfo.InvariantCulture)+" kg ("+
                (current[i]-expected[i]).ToString("+0.######;-0.######;0",CultureInfo.InvariantCulture)+" kg)"));
            if(changed.Length>4)changes+="\nCòn "+(changed.Length-4)+" khung giờ thay đổi.";
            throw new InvalidOperationException("[WC-MERGE-PLAN-CHANGED] Định mức kế hoạch đã thay đổi.\n"+
                "Hợp chất "+id+"; xưởng "+Factory+"; ngày "+Date.ToString("dd/MM/yyyy")+".\n"+changes+
                "\nSo sánh định mức nguồn chưa làm tròn. Chưa cân: bấm Tìm Kiếm để tải kế hoạch mới rồi quét lại."+
                "\nNếu đã có tua tạm hoặc đã lưu đơn chất: giữ nguyên dữ liệu, nhờ quản lý đối chiếu trước khi tiếp tục; không cân lại phần đã lưu.");
        }
        public async Task ValidatePlanAsync(string id)
        {
            MergedCompound model;if(!compounds.TryGetValue(id,out model))
                throw new InvalidOperationException("[WC-MERGE-HISTORY] Hợp chất không thuộc phần chưa cân của kế hoạch gộp.");
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await new ClsExecuteSQL().OpenConnect(c);
                RequireSamePlan(id,model.SourcePlanTargets,SourceTargets(await ReadPlanAsync(c,null,id),id));
            }
        }
        public async Task LoadAsync(MergedTimeWeighing previous=null, Func<string,string,bool> hasSourcePartial=null)
        {
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await new ClsExecuteSQL().OpenConnect(c);await EnsureSchema(c);
                var sourcePlan=await ReadPlanAsync(c);
                var summaries=new List<DataTable>();
                foreach(string time in times) summaries.Add(await new ClsExecuteSQL()._Tong_Hoa_Chat(Factory,Date,time));
                DataTable first=summaries[0];
                var allowed=await Query(c,@"SELECT DISTINCT LTRIM(RTRIM(t.CLBH)) CLBH FROM dbo.Weigh_Chemical_Type t
                    WHERE t.TimeUse=2 AND NOT EXISTS(SELECT 1 FROM dbo.Weigh_Chemical_Tru_Bi b WHERE b.CLBH_S COLLATE DATABASE_DEFAULT=t.CLBH COLLATE DATABASE_DEFAULT AND ISNULL(b.KhoiLuongTinh,0)>0) AND NOT EXISTS(SELECT 1 FROM dbo.GLUES g JOIN dbo.Weigh_Chemical_Tru_Bi b ON b.CLBH_S COLLATE DATABASE_DEFAULT=g.CLBH_S COLLATE DATABASE_DEFAULT
                    WHERE g.CLBH COLLATE DATABASE_DEFAULT=t.CLBH COLLATE DATABASE_DEFAULT AND ISNULL(b.KhoiLuongTinh,0)>0)");
                records=await ReadRecords(c);
                var recipes=await Query(c,@"SELECT g.CLBH,g.CLBH_S AS ChemicalIDs,ISNULL(c.YWPM,'') AS ChemicalName,g.ZhPercent AS Per_DM,
                    CASE WHEN c.zwpm LIKE N'%硬化劑%' OR c.YWPM LIKE '%Bot B%' THEN 1 ELSE 0 END IsHardener
                    FROM dbo.GLUES g LEFT JOIN dbo.clzl c ON c.CLDH COLLATE DATABASE_DEFAULT=g.CLBH_S COLLATE DATABASE_DEFAULT
                    WHERE EXISTS(SELECT 1 FROM dbo.Weigh_Chemical_Type t WHERE t.CLBH COLLATE DATABASE_DEFAULT=g.CLBH COLLATE DATABASE_DEFAULT AND t.TimeUse=2)");
                var allowedIds=new HashSet<string>(allowed.Rows.Cast<DataRow>().Select(r=>Text(r,"CLBH")),StringComparer.OrdinalIgnoreCase);
                // Do not accept a new source baseline with summaries loaded from an older plan.
                var confirmedPlan=await ReadPlanAsync(c);
                foreach(string id in sourcePlan.Rows.Cast<DataRow>().Concat(confirmedPlan.Rows.Cast<DataRow>()).Select(r=>Text(r,"ChemicalID")).Distinct(StringComparer.OrdinalIgnoreCase).Where(allowedIds.Contains))
                    RequireSamePlan(id,SourceTargets(sourcePlan,id),SourceTargets(confirmedPlan,id));
                Summary=first.Clone();foreach(var column in new[]{"DinhMuc_T1","DinhMuc_T2"})if(!Summary.Columns.Contains(column))Summary.Columns.Add(column,typeof(decimal));
                Summary.Columns.Add("MergeHistoryTime",typeof(string));Summary.Columns.Add("MergeSourceTimes",typeof(string));
                int no=0;
                foreach(var group in summaries.SelectMany(table=>table.Rows.Cast<DataRow>()).GroupBy(r=>Text(r,"ChemicalID"),StringComparer.OrdinalIgnoreCase))
                {
                    string id=group.Key;
                    var sourceRows=summaries.Select(table=>table.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)).ToArray()).ToArray();
                    if(!allowedIds.Contains(id))continue;
                    var targets=sourceRows.Select(rows=>rows.Sum(r=>Number(r,"Total_DinhMuc"))).ToArray();
                    if(targets.All(dm=>dm<=0m)||targets.Any(dm=>dm<0m))continue;
                    var model=new MergedCompound{Id=id,PlanTargets=(decimal[])targets.Clone(),SourcePlanTargets=SourceTargets(confirmedPlan,id),Targets=targets,Stages=sourceRows.Select(rows=>string.Join("+",rows.Select(r=>Text(r,"Stage")).Distinct())).ToArray()};
                    var actual=records.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)).ToArray();
                    model.Recipe=recipes.Clone();
                    foreach(var recipe in recipes.Rows.Cast<DataRow>().Where(r=>Text(r,"CLBH").Equals(id,StringComparison.OrdinalIgnoreCase)))model.Recipe.ImportRow(recipe);
                    if(model.Recipe.Rows.Count==0)model.Recipe.Rows.Add(id,id,Text(group.First(),"Name"),100m,0);
                    if(model.Recipe.Rows.Cast<DataRow>().Select(r=>Text(r,"ChemicalIDs")).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=model.Recipe.Rows.Count)
                        throw new InvalidOperationException("Công thức hợp chất có đơn chất lặp; cần kiểm tra trước khi cân gộp.");
                    // Completed source hours are read-only history. They must never satisfy a
                    // pending component or receive another allocation when other hours are weighed.
                    var completedTimes=new HashSet<string>();
                    var completedTargets=new decimal[times.Length];
                    for(int i=0;i<times.Length;i++)
                    {
                        var saved=actual.Where(r=>Text(r,"ReportTime")==times[i]).ToArray();
                        bool complete=targets[i]>0m&&saved.Length==model.Recipe.Rows.Count&&
                            model.Recipe.Rows.Cast<DataRow>().All(recipe=>saved.Count(r=>Text(r,"ChemicalID_S").Equals(Text(recipe,"ChemicalIDs"),StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(r["BatchNo"])==1&&WeightKg(r)>0m)==1);
                        if(!complete)continue;
                        completedTimes.Add(times[i]);
                        completedTargets[i]=targets[i];
                        targets[i]=0m;
                    }
                    if(completedTimes.Count>0)
                    {
                        historyTargets[id]=completedTargets;
                        int firstCompleted=Array.FindIndex(completedTargets,t=>t>0m);
                        var history=Summary.NewRow();foreach(DataColumn column in first.Columns)history[column.ColumnName]=sourceRows[firstCompleted][0][column.ColumnName];
                        var saved=actual.Where(r=>completedTimes.Contains(Text(r,"ReportTime"))).ToArray();
                        history["No"]=(++no).ToString();history["Total_DinhMuc"]=completedTargets.Sum();history["Total_Weight"]=saved.Sum(WeightKg);history["Da_Can_Du"]=1;
                        history["MergeHistoryTime"]=history["MergeSourceTimes"]=string.Join("; ",times.Where(completedTimes.Contains));
                        foreach(string field in new[]{"QrCode_Box","Temp","Humidity"})
                            if(Summary.Columns.Contains(field))history[field]=string.Join(";",saved.Select(r=>Text(r,field)).Where(v=>v.Length>0).Distinct());
                        if(Summary.Columns.Contains("UserDate"))
                        {var dates=saved.Where(r=>r["UserDate"]!=DBNull.Value).Select(r=>Convert.ToDateTime(r["UserDate"])).ToArray();history["UserDate"]=dates.Length==0?(object)DBNull.Value:dates.Max();}
                        if(Summary.Columns.Contains("XFL"))history["XFL"]=string.Join("+",sourceRows.Where((rows,i)=>completedTargets[i]>0m).SelectMany(rows=>rows).Select(r=>Text(r,"XFL")).Where(v=>v.Length>0).Distinct());
                        Summary.Rows.Add(history);
                    }
                    if(targets.All(t=>t<=0m))continue;
                    var pendingActual=actual.Where(r=>!completedTimes.Contains(Text(r,"ReportTime"))).ToArray();
                    MergedCompound old=null;
                    if(previous!=null&&previous.SameSelection(Factory,Date,Time1,Time2)&&previous.times.SequenceEqual(times)&&previous.compounds.TryGetValue(id,out old)&&
                        (!old.PlanTargets.SequenceEqual(model.PlanTargets)||!old.SourcePlanTargets.SequenceEqual(model.SourcePlanTargets)))old=null;
                    var expected=old==null?new DataRow[0]:previous.records.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)&&!completedTimes.Contains(Text(r,"ReportTime"))&&old.OwnedIds.Contains(Convert.ToInt64(r["ID"]))).ToArray();
                    if(pendingActual.Length!=expected.Length||pendingActual.Any(r=>old==null||!expected.Any(e=>e.ItemArray.SequenceEqual(r.ItemArray))))continue;
                    if(hasSourcePartial!=null&&model.Recipe.Rows.Cast<DataRow>().Any(r=>hasSourcePartial(id,Text(r,"ChemicalIDs"))))continue;
                    model.OwnedIds.UnionWith(actual.Select(r=>Convert.ToInt64(r["ID"])));
                    compounds.Add(id,model);
                    int sourceIndex=Array.FindIndex(targets,t=>t>0m);
                    var row=Summary.NewRow();foreach(DataColumn column in first.Columns)row[column.ColumnName]=sourceRows[sourceIndex][0][column.ColumnName];row["No"]=(++no).ToString();
                    row["MergeHistoryTime"]="";row["MergeSourceTimes"]=string.Join("; ",times.Where((time,i)=>targets[i]>0m));
                    row["Total_DinhMuc"]=model.Total;row["DinhMuc_T1"]=targets.First();row["DinhMuc_T2"]=targets.Last();row["BatchNo"]=1;row["BatchLabel"]="";row["IsFullBatch"]=false;
                    int required=model.Recipe.Rows.Count;
                    int completed=model.Recipe.Rows.Cast<DataRow>().Count(recipe=>times.Where((time,i)=>targets[i]>0m).All(time=>pendingActual.Any(r=>Text(r,"ReportTime")==time&&Text(r,"ChemicalID_S").Equals(Text(recipe,"ChemicalIDs"),StringComparison.OrdinalIgnoreCase)&&WeightKg(r)>0m)));
                    row["Total_Weight"]=pendingActual.Sum(WeightKg);row["Da_Can_Du"]=pendingActual.Length==0?0:(completed==required?1:2);
                    Summary.Rows.Add(row);
                }
            }
        }
        public string SourceTime(string id)
        {
            MergedCompound model;if(!compounds.TryGetValue(id,out model))throw new InvalidOperationException("Hợp chất không thuộc dải giờ gộp.");
            return times[Array.FindIndex(model.Targets,t=>t>0m)];
        }
        private decimal[] RequireHistory(string id)
        {
            decimal[] targets;
            if(!historyTargets.TryGetValue(id,out targets))throw new InvalidOperationException("[WC-MERGE-HISTORY] Không có lịch sử của hợp chất trong dải giờ đang chọn.");
            return targets;
        }
        public async Task<DataTable> HistoryDetailsAsync(string id,int batch)
        {
            var targets=RequireHistory(id);int first=Array.FindIndex(targets,t=>t>0m);decimal total=targets.Sum();
            var detail=await new ClsExecuteSQL()._Hop_Chat_Don_Chat(Date.ToString("yyyy-MM-dd"),times[first],Factory,id,total,batch);
            foreach(DataRow row in detail.Rows)row["Qty_DM"]=total*Number(row,"Per_DM")/100m;
            var actual=records.Clone();
            foreach(DataRow row in records.Rows)
            {
                int slot=Array.IndexOf(times,Text(row,"ReportTime"));
                if(Text(row,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(row["BatchNo"])==batch&&slot>=0&&targets[slot]>0m)actual.ImportRow(row);
            }
            return SavedWeighingRefresh.Details(detail,actual,Secondary);
        }
        public async Task<DataTable> HistoryLinesAsync(string id)
        {
            var targets=RequireHistory(id);DataTable result=null;int no=0;
            for(int i=0;i<times.Length;i++)
            {
                if(targets[i]<=0m)continue;
                var lines=await new ClsExecuteSQL()._ChiTiet(Date.ToString("yyyy-MM-dd"),times[i],Factory,id);
                if(result==null){result=lines.Clone();if(!result.Columns.Contains("SourceReportTime"))result.Columns.Add("SourceReportTime",typeof(string));}
                foreach(DataRow line in lines.Rows)
                {var row=result.NewRow();foreach(DataColumn column in lines.Columns)row[column.ColumnName]=line[column.ColumnName];row["No"]=(++no).ToString();row["SourceReportTime"]=times[i];result.Rows.Add(row);}
            }
            return result;
        }
        internal DataTable CommittedActuals(string id,int batch)
        {
            var result=records.Clone();
            MergedCompound model;if(!compounds.TryGetValue(id,out model))return result;
            foreach(DataRow row in records.Rows)
                if(Text(row,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(row["BatchNo"])==batch&&ActiveTime(model,Text(row,"ReportTime")))result.ImportRow(row);
            return result;
        }
        public async Task<DataTable> DetailsAsync(string id,decimal target,int batch)
        {
            MergedCompound model;if(!compounds.TryGetValue(id,out model))throw new InvalidOperationException("Hợp chất không thuộc kế hoạch gộp hiện tại.");
            var detail=await new ClsExecuteSQL()._Hop_Chat_Don_Chat(Date.ToString("yyyy-MM-dd"),SourceTime(id),Factory,id,target,batch);
            foreach(DataRow row in detail.Rows) row["Qty_DM"] = target * Number(row,"Per_DM") / 100m;
            model.Recipe=detail.Copy();ApplyWeights(detail,id,batch);return detail;
        }
        public void ApplyWeights(DataTable table,string id,int batch)
        {
            MergedCompound model;if(!compounds.TryGetValue(id,out model))throw new InvalidOperationException("Hợp chất không thuộc kế hoạch gộp hiện tại.");
            foreach(DataRow row in table.Rows)
            {
                var component=Text(row,"ChemicalIDs");
                if(table.Columns.Contains("Qty_DM") && model.Recipe!=null)
                {
                    var recipe=model.Recipe.Rows.Cast<DataRow>().SingleOrDefault(r=>Text(r,"ChemicalIDs").Equals(component,StringComparison.OrdinalIgnoreCase));
                    if(recipe==null)throw new InvalidOperationException("Đơn chất không thuộc công thức cân gộp hiện tại.");
                    row["Qty_DM"]=model.Total*Number(recipe,"Per_DM")/100m;
                }
                row["Weight"]=records.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)&&Text(r,"ChemicalID_S").Equals(component,StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(r["BatchNo"])==batch&&ActiveTime(model,Text(r,"ReportTime"))).Sum(WeightKg);
                if(table.Columns.Contains("Da_Can_Du"))row["Da_Can_Du"]=Number(row,"Weight")>0m?1:0;
            }
        }
        public async Task<DataTable> LinesAsync(string date,string time,string factory,string id)
        {
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await c.OpenAsync();
                var result=await Query(c,@";WITH Filtered AS (
                    SELECT r.ReportTime AS SourceReportTime,r.Line,r.Article,r.RY,r.Qty,CONVERT(decimal(18,3),d.NormQty) Qty_DinhMuc
                    FROM dbo.QIP_Chemical_report r JOIN dbo.QIP_Chemical_report_detail d ON d.ReportID=r.ReportID
                    WHERE r.ReportDate=@Date AND r.Factory=@Factory AND r.ReportTime IN(@T1,@T2) AND d.ChemicalID=@Chemical)
                    SELECT CAST(ROW_NUMBER() OVER(ORDER BY t.SourceReportTime,t.Line) AS varchar(10)) No,t.SourceReportTime,t.Line,
                        STUFF((SELECT '|'+t2.Article FROM Filtered t2 WHERE t2.SourceReportTime=t.SourceReportTime AND t2.Line=t.Line FOR XML PATH(''),TYPE).value('.','nvarchar(max)'),1,1,'') Article,
                        STUFF((SELECT '|'+t2.RY FROM Filtered t2 WHERE t2.SourceReportTime=t.SourceReportTime AND t2.Line=t.Line FOR XML PATH(''),TYPE).value('.','nvarchar(max)'),1,1,'') RY,
                        SUM(t.Qty_DinhMuc) Qty_DinhMuc,SUM(t.Qty) Qty FROM Filtered t GROUP BY t.SourceReportTime,t.Line ORDER BY t.SourceReportTime,t.Line",null,
                        "@Date",Date,"@Factory",Factory,"@T1",Time1,"@T2",Time2,"@Chemical",id);
                MergedCompound model;if(!compounds.TryGetValue(id,out model))throw new InvalidOperationException("[WC-MERGE-HISTORY] Dòng đã cân chỉ để xem; vui lòng chọn dòng chưa cân.");
                foreach(var row in result.Rows.Cast<DataRow>().Where(r=>!ActiveTime(model,Text(r,"SourceReportTime"))).ToArray())result.Rows.Remove(row);
                return result;
            }
        }
        private static decimal[] PeriodBounds(MergedCompound model,DataRow component,DataTable actual,string time,decimal dm,decimal per)
        {
            decimal percent=Number(component,"Per_DM"),target=dm*percent/100m,min,max;
            if(Secondary(component)&&model.Recipe.Rows.Count>1)
            {
                decimal sum=0m,percents=0m;
                foreach(DataRow main in model.Recipe.Rows)
                {
                    if(Secondary(main))continue;
                    decimal weight=actual.Rows.Cast<DataRow>().Where(r=>Text(r,"ReportTime")==time&&Text(r,"ChemicalID_S")==Text(main,"ChemicalIDs")).Sum(WeightKg);
                    if(weight<=0m)throw new InvalidOperationException("Cần cân đủ chất chính của tất cả khung giờ trước khi cân chất phụ.");
                    sum+=weight;percents+=Number(main,"Per_DM");
                }
                if(percents<=0m)throw new InvalidOperationException("Không xác định được tỷ lệ chất chính.");
                target=sum*percent/percents;min=sum*Math.Max(0m,percent-per)/percents;max=sum*(percent+per)/percents;
            }
            else {min=target*(1m-per/100m);max=target*(1m+per/100m);}
            return new[]{RoundKg(min,target),RoundKg(max,target)};
        }
        private async Task ValidateRecipeAsync(SqlConnection c,MergedCompound model,string id,SqlTransaction transaction=null)
        {
            var eligibility=await Query(c,@"SELECT 1 FROM dbo.Weigh_Chemical_Type t WHERE t.CLBH=@Chemical AND t.TimeUse=2
                AND NOT EXISTS(SELECT 1 FROM dbo.Weigh_Chemical_Tru_Bi b WHERE b.CLBH_S COLLATE DATABASE_DEFAULT=t.CLBH COLLATE DATABASE_DEFAULT AND ISNULL(b.KhoiLuongTinh,0)>0)
                AND NOT EXISTS(SELECT 1 FROM dbo.GLUES g JOIN dbo.Weigh_Chemical_Tru_Bi b ON b.CLBH_S COLLATE DATABASE_DEFAULT=g.CLBH_S COLLATE DATABASE_DEFAULT WHERE g.CLBH COLLATE DATABASE_DEFAULT=t.CLBH COLLATE DATABASE_DEFAULT AND ISNULL(b.KhoiLuongTinh,0)>0)",transaction,"@Chemical",id);
            if(eligibility.Rows.Count==0)throw new InvalidOperationException("Hợp chất không còn đủ điều kiện cân gộp hoặc thuộc bảng trừ bì.");
            var recipeNow=await Query(c,"SELECT CLBH_S,ZhPercent FROM dbo.GLUES WHERE CLBH=@Chemical",transaction,"@Chemical",id);
            if(recipeNow.Rows.Count>0 && (recipeNow.Rows.Count!=model.Recipe.Rows.Count || recipeNow.Rows.Cast<DataRow>().Any(r=>!model.Recipe.Rows.Cast<DataRow>().Any(p=>Text(p,"ChemicalIDs")==Text(r,"CLBH_S") && Number(p,"Per_DM")==Number(r,"ZhPercent")))))
                throw new InvalidOperationException("Công thức pha đã thay đổi; vui lòng tải lại kế hoạch.");
        }
        public async Task<bool> SaveAsync(string id,string componentId,decimal weight,string unit,string user,string percentage,string ip,string box,string temp,string humidity,int batch,decimal minKg,decimal maxKg)
        {
            MergedCompound model;if(!compounds.TryGetValue(id,out model)||model.Recipe==null)throw new InvalidOperationException("[WC-MERGE-HISTORY] Hợp chất đã cân chỉ để xem; không lưu lại. Vui lòng chọn dòng chưa cân.");
            var component=model.Recipe.Rows.Cast<DataRow>().Single(r=>Text(r,"ChemicalIDs").Equals(componentId,StringComparison.OrdinalIgnoreCase));
            decimal kg=unit.Equals("G",StringComparison.OrdinalIgnoreCase)?weight/1000m:weight;
            if(kg<=0m||kg<minKg||kg>maxKg)throw new InvalidOperationException("Tổng cân gộp nằm ngoài Min–Max.");
            decimal per=decimal.Parse(percentage.Trim().TrimEnd('%').Trim(),CultureInfo.CurrentCulture);
            if(batch!=1)throw new InvalidOperationException("Cân gộp không áp dụng cho các mẻ tách theo bảng trừ bì.");
            var activeIndices=Enumerable.Range(0,times.Length).Where(i=>model.Targets[i]>0m).ToArray();
            var allocated=Allocate(kg,activeIndices.Select(i=>model.Targets[i]).ToArray());
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await c.OpenAsync();await EnsureSchema(c);
                // Linked ERP reads outside the local transaction avoid promoting it to DTC.
                if(Info.CurrentFactory==Info.Factory.LVL)await ValidateRecipeAsync(c,model,id);

                using(var transaction=c.BeginTransaction(IsolationLevel.Serializable))
                {
                    if(Info.CurrentFactory!=Info.Factory.LVL)await ValidateRecipeAsync(c,model,id,transaction);
                    var actual=await ReadRecords(c,transaction,id);
                    if(!OwnsAll(model,actual.Rows.Cast<DataRow>()) || !MatchesSnapshot(model,actual.Rows.Cast<DataRow>(),records))throw new InvalidOperationException("Dữ liệu các giờ đã thay đổi hoặc đã có máy khác cân. Chưa lưu; vui lòng tải lại kế hoạch.");
                    if(actual.Rows.Cast<DataRow>().Any(r=>Text(r,"ChemicalID_S").Equals(componentId,StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(r["BatchNo"])==batch&&ActiveTime(model,Text(r,"ReportTime"))))
                        throw new InvalidOperationException("Đơn chất/mẻ này đã được lưu cho kế hoạch gộp.");
                    RequireSamePlan(id,model.SourcePlanTargets,SourceTargets(await ReadPlanAsync(c,transaction,id),id));
                    var localType=await Query(c,"SELECT 1 FROM dbo.Weigh_Chemical_Type WHERE CLBH=@Chemical AND TimeUse=2",transaction,"@Chemical",id);
                    var localTare=await Query(c,"SELECT CLBH_S FROM dbo.Weigh_Chemical_Tru_Bi WHERE ISNULL(KhoiLuongTinh,0)>0",transaction);
                    if(localType.Rows.Count==0||localTare.Rows.Cast<DataRow>().Any(r=>Text(r,"CLBH_S").Equals(id,StringComparison.OrdinalIgnoreCase)||model.Recipe.Rows.Cast<DataRow>().Any(p=>Text(p,"ChemicalIDs").Equals(Text(r,"CLBH_S"),StringComparison.OrdinalIgnoreCase))))
                        throw new InvalidOperationException("Hợp chất không còn đủ điều kiện cân gộp hoặc thuộc bảng trừ bì.");
                    if(ActiveSaveAttempt?.IsCancellationRequested?.Invoke()==true){transaction.Rollback();return false;}
                    var ids=new List<long>();
                    for(int allocationIndex=0;allocationIndex<activeIndices.Length;allocationIndex++)
                    {
                        int i=activeIndices[allocationIndex];string time=times[i];decimal dm=model.Targets[i];
                        var bounds=PeriodBounds(model,component,actual,time,dm,per);
                        if(allocated[allocationIndex]<bounds[0]||allocated[allocationIndex]>bounds[1])throw new InvalidOperationException($"Phân bổ cho {time} không đạt Min–Max của riêng khung giờ; chưa lưu toàn bộ dải giờ.");
                        if(ActiveSaveAttempt!=null)ActiveSaveAttempt.WriteStarted=true;
                        var result=await Query(c,@"DECLARE @Ids TABLE(ID bigint); INSERT dbo.Weigh_Chemical
                            (ReportDate,ReportTime,Factory,Stage,ChemicalID,ChemicalID_S,Weight,Unit,UserID,UserDate,YN,Percentage,IPLocal_Machine,QrCode_Box,Temp,Humidity,["+ClsExecuteSQL.GetBatchColumnName()+@"],Is_Extra)
                            OUTPUT INSERTED.ID INTO @Ids VALUES(@Date,@Time,@Factory,@Stage,@Chemical,@Component,@Weight,@Unit,@User,GETDATE(),'1',@Per,@Ip,@Box,@Temp,@Humidity,@Batch,2);SELECT ID FROM @Ids;",transaction,
                            "@Date",Date,"@Time",time,"@Factory",Factory,"@Stage",model.Stages[i],"@Chemical",id,"@Component",componentId,
                            "@Weight",unit.Equals("G",StringComparison.OrdinalIgnoreCase)?allocated[allocationIndex]*1000m:allocated[allocationIndex],"@Unit",unit,"@User",user,"@Per",per,"@Ip",ip,"@Box",box,"@Temp",temp,"@Humidity",humidity,"@Batch",batch);
                        ids.Add(Convert.ToInt64(result.Rows[0][0]));
                    }
                    var updated=await ReadRecords(c,transaction,id);
                    transaction.Commit();if(ActiveSaveAttempt!=null)ActiveSaveAttempt.Committed=true;model.OwnedIds.UnionWith(ids);
                    foreach(var old in records.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)).ToArray())records.Rows.Remove(old);
                    foreach(DataRow row in updated.Rows)records.ImportRow(row);
                }
            }
            return true;
        }
    }
}
