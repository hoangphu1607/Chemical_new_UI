using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Weigh_Chemical_LVL.Database;

namespace Weigh_Chemical_LVL.Cls
{
    // Targets stay in the originating machine's SQLite; weighing records remain in SQL Server.
    internal sealed class ExtraWeighing
    {
        public readonly DateTime Date;
        public readonly string Time, Factory, Scope;
        public bool IsSharedPlanStoreActive { get; private set; }
        private readonly DataLocal local;
        private DataTable records;
        private List<ExtraWeighPlan> plans;
        private readonly Dictionary<string,DataTable> recipes=new Dictionary<string,DataTable>(StringComparer.OrdinalIgnoreCase);
        public DataTable Summary { get; private set; }
        public ExtraWeighing(string factory,DateTime date,string time)
        {
            Factory=factory.Trim();Date=date.Date;Time=time.Trim();
            Scope=string.Join("|",Info.CurrentFactory,Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),Time,Factory);
            local=new DataLocal();
        }
        private static string Text(DataRow r,string name){return Convert.ToString(r[name]).Trim();}
        private static decimal Number(DataRow r,string name){return r[name]==DBNull.Value?0m:Convert.ToDecimal(r[name]);}
        private static decimal Kg(DataRow r){return Number(r,"Weight")/(Text(r,"Unit").Equals("G",StringComparison.OrdinalIgnoreCase)?1000m:1m);}
        private async Task<DataTable> Query(string sql,params object[] values)
        {
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await c.OpenAsync();
                using(var iso=new SqlCommand("SET TRANSACTION ISOLATION LEVEL READ COMMITTED",c))await iso.ExecuteNonQueryAsync();
                using(var cmd=new SqlCommand(ClsExecuteSQL.RouteFormulaSources(sql),c))
                {
                    for(int i=0;i<values.Length;i+=2)cmd.Parameters.AddWithValue((string)values[i],values[i+1]??DBNull.Value);
                    var dt=new DataTable();await ClsExecuteSQL.ReadTableAsync(cmd,dt);return dt;
                }
            }
        }
        private static async Task<bool> HasSharedPlanTableAsync(SqlConnection c,SqlTransaction tx=null)
        {
            using(var cmd=new SqlCommand("SELECT CASE WHEN OBJECT_ID('dbo.Weigh_Chemical_ExtraPlan','U') IS NOT NULL THEN 1 ELSE 0 END",c,tx))
            {
                object v=await cmd.ExecuteScalarAsync();
                return v!=null&&v!=DBNull.Value&&Convert.ToInt32(v)==1;
            }
        }
        private async Task<List<ExtraWeighPlan>> ReadPlansAsync()
        {
            var localPlans=local.GetExtraPlans(Scope);
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await c.OpenAsync();
                using(var iso=new SqlCommand("SET TRANSACTION ISOLATION LEVEL READ COMMITTED",c))await iso.ExecuteNonQueryAsync();
                if(!await HasSharedPlanTableAsync(c)){IsSharedPlanStoreActive=false;return localPlans;}
                IsSharedPlanStoreActive=true;
                var dt=new DataTable();
                using(var cmd=new SqlCommand(@"SELECT PlanKey,Scope,ChemicalID,ChemicalName,BatchNo,LotStart,TargetKg,RecipeSignature
                    FROM dbo.Weigh_Chemical_ExtraPlan WHERE Scope=@Scope ORDER BY BatchNo",c))
                {
                    cmd.Parameters.AddWithValue("@Scope",Scope);
                    await ClsExecuteSQL.ReadTableAsync(cmd,dt);
                }
                var shared=dt.Rows.Cast<DataRow>().Select(r=>new ExtraWeighPlan
                {
                    PlanKey=Text(r,"PlanKey"),
                    Scope=Text(r,"Scope"),
                    ChemicalID=Text(r,"ChemicalID"),
                    ChemicalName=Text(r,"ChemicalName"),
                    BatchNo=Convert.ToInt32(r["BatchNo"]),
                    LotStart=Convert.ToInt32(r["LotStart"]),
                    TargetKg=Number(r,"TargetKg"),
                    RecipeSignature=Convert.ToString(r["RecipeSignature"])??string.Empty
                }).ToList();
                // Gộp các plan SQLite cũ chưa có trong SQL để không mất lượt đang dở trước khi nâng cấp.
                foreach(var lp in localPlans)
                    if(!shared.Any(sp=>sp.ChemicalID.Equals(lp.ChemicalID,StringComparison.OrdinalIgnoreCase)&&sp.BatchNo==lp.BatchNo))
                        shared.Add(lp);
                return shared.OrderBy(p=>p.BatchNo).ToList();
            }
        }
        private async Task SavePlansToStoreAsync(ExtraWeighPlan[] added,string createdBy,string createdMachine)
        {
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await c.OpenAsync();
                if(!await HasSharedPlanTableAsync(c))
                {
                    local.SaveExtraPlans(added);
                    return;
                }
                using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
                {
                    foreach(var plan in added)
                    {
                        using(var check=new SqlCommand("SELECT COUNT(*) FROM dbo.Weigh_Chemical_ExtraPlan WITH(UPDLOCK,HOLDLOCK) WHERE PlanKey=@PlanKey",c,tx))
                        {
                            check.Parameters.AddWithValue("@PlanKey",plan.PlanKey);
                            if(Convert.ToInt32(await check.ExecuteScalarAsync())>0)
                                throw new InvalidOperationException("Lượt cân thêm này vừa được máy khác tạo. Vui lòng bấm Tìm Kiếm để tải lại.");
                        }
                        using(var ins=new SqlCommand(@"INSERT INTO dbo.Weigh_Chemical_ExtraPlan
                            (PlanKey,Scope,ChemicalID,ChemicalName,BatchNo,LotStart,TargetKg,RecipeSignature,CreatedBy,CreatedMachine)
                            VALUES(@PlanKey,@Scope,@ChemicalID,@ChemicalName,@BatchNo,@LotStart,@TargetKg,@RecipeSignature,@CreatedBy,@CreatedMachine)",c,tx))
                        {
                            ins.Parameters.AddWithValue("@PlanKey",plan.PlanKey);
                            ins.Parameters.AddWithValue("@Scope",plan.Scope);
                            ins.Parameters.AddWithValue("@ChemicalID",plan.ChemicalID);
                            ins.Parameters.AddWithValue("@ChemicalName",plan.ChemicalName??string.Empty);
                            ins.Parameters.AddWithValue("@BatchNo",plan.BatchNo);
                            ins.Parameters.AddWithValue("@LotStart",plan.LotStart);
                            ins.Parameters.AddWithValue("@TargetKg",plan.TargetKg);
                            ins.Parameters.AddWithValue("@RecipeSignature",plan.RecipeSignature??string.Empty);
                            ins.Parameters.AddWithValue("@CreatedBy",(object)createdBy??DBNull.Value);
                            ins.Parameters.AddWithValue("@CreatedMachine",(object)createdMachine??DBNull.Value);
                            await ins.ExecuteNonQueryAsync();
                        }
                    }
                    tx.Commit();
                }
            }
        }
        private async Task DeletePlansFromStoreAsync(string id,int lotStart,HashSet<int> batches)
        {
            using(var c=new SqlConnection(Cls_String_Connect.ReadConnection))
            {
                await c.OpenAsync();
                if(await HasSharedPlanTableAsync(c))
                {
                    using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
                    {
                        string batchCol=ClsExecuteSQL.GetBatchColumnName();
                        string inList=string.Join(",",batches);
                        using(var chk=new SqlCommand(@"SELECT COUNT(*) FROM dbo.Weigh_Chemical WITH(UPDLOCK,HOLDLOCK)
                            WHERE ReportDate=@Date AND ReportTime=@Time AND Factory=@Factory AND ChemicalID=@ID AND Is_Extra=1
                              AND ISNULL(["+batchCol+@"],1) IN ("+inList+")",c,tx))
                        {
                            chk.Parameters.AddWithValue("@Date",Date);
                            chk.Parameters.AddWithValue("@Time",Time);
                            chk.Parameters.AddWithValue("@Factory",Factory);
                            chk.Parameters.AddWithValue("@ID",id);
                            if(Convert.ToInt32(await chk.ExecuteScalarAsync())>0)
                                throw new InvalidOperationException("Không thể xóa vì hợp chất đã có dữ liệu đơn chất được lưu trên SQL.");
                        }
                        using(var del=new SqlCommand("DELETE FROM dbo.Weigh_Chemical_ExtraPlan WHERE Scope=@Scope AND ChemicalID=@ID AND LotStart=@LotStart",c,tx))
                        {
                            del.Parameters.AddWithValue("@Scope",Scope);
                            del.Parameters.AddWithValue("@ID",id);
                            del.Parameters.AddWithValue("@LotStart",lotStart);
                            await del.ExecuteNonQueryAsync();
                        }
                        tx.Commit();
                    }
                }
            }
            local.DeleteExtraPlans(Scope,id,lotStart);
        }
        private async Task<DataTable> ReadRecordsAsync()
        {
            return await Query("SELECT ID,ChemicalID,ChemicalID_S,ISNULL(["+ClsExecuteSQL.GetBatchColumnName()+"],1) BatchNo,Weight,Unit,UserDate,Percentage,QrCode_Box,Temp,Humidity,IPLocal_Machine FROM dbo.Weigh_Chemical WHERE ReportDate=@Date AND ReportTime=@Time AND Factory=@Factory AND Is_Extra=1",
                "@Date",Date,"@Time",Time,"@Factory",Factory);
        }
        private async Task<DataTable> RecipeAsync(string id,string compoundName=null)
        {
            DataTable dt;if(recipes.TryGetValue(id,out dt))return dt;
            dt=await Query(@"SELECT g.CLBH_S ChemicalIDs,g.ZhPercent Per_DM,ISNULL(c.YWPM,'') ChemicalName
                FROM dbo.GLUES g LEFT JOIN dbo.clzl c ON c.cldh COLLATE DATABASE_DEFAULT=g.CLBH_S COLLATE DATABASE_DEFAULT WHERE g.CLBH=@ID", "@ID",id);
            if(dt.Rows.Count==0)
            {
                var helper=new ClsExecuteSQL{ExtraMode=true};
                try{await helper.EnsureExtraSupportedAsync();dt=await helper.ResolveExtraRecipeAsync(id,string.IsNullOrWhiteSpace(compoundName)?id:compoundName);}
                finally{helper.con.Dispose();}
            }
            if(!dt.Columns.Contains("IsHardener"))
            {
                dt.Columns.Add("IsHardener",typeof(int));
                foreach(DataRow row in dt.Rows)row["IsHardener"]=Text(row,"ChemicalName").IndexOf("Bot B",StringComparison.OrdinalIgnoreCase)>=0?1:0;
            }
            if(dt.Rows.Count==0||dt.Rows.Cast<DataRow>().Any(r=>Number(r,"Per_DM")<=0m)||dt.Rows.Cast<DataRow>().Select(r=>Text(r,"ChemicalIDs")).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=dt.Rows.Count)
                throw new InvalidOperationException("Không tìm thấy công thức hợp lệ cho "+id+". Chưa thể tạo lượt cân thêm.");
            recipes[id]=dt;return dt;
        }
        private static string Signature(DataTable recipe)
        {return string.Join(";",recipe.Rows.Cast<DataRow>().OrderBy(r=>Text(r,"ChemicalIDs"),StringComparer.OrdinalIgnoreCase).Select(r=>Text(r,"ChemicalIDs").ToUpperInvariant()+":"+Number(r,"Per_DM").ToString("G29",CultureInfo.InvariantCulture)));}
        public static DataTable EmptySummary()
        {
            var dt=new DataTable();
            foreach(var c in new[]{"No","ChemicalID","ChemicalName","Name","XFL","Stage","ReportTime","Factory","QrCode_Box","Temp","Humidity","BatchLabel"})dt.Columns.Add(c,typeof(string));
            dt.Columns.Add("ReportDate",typeof(DateTime));dt.Columns.Add("UserDate",typeof(DateTime));
            foreach(var c in new[]{"Total_DinhMuc","Total_Weight","Total_Percentage","LowerLimit","UpperLimit"})dt.Columns.Add(c,typeof(decimal));
            dt.Columns.Add("Da_Can_Du",typeof(int));dt.Columns.Add("BatchNo",typeof(int));dt.Columns.Add("IsFullBatch",typeof(bool));dt.Columns.Add("TargetKnown",typeof(bool));return dt;
        }
        private DataRow AddPlanRow(DataTable dt,string id,string name,int batch,decimal target,bool known)
        {
            var row=dt.NewRow();row["No"]=batch.ToString();row["ChemicalID"]=id;row["ChemicalName"]=name;row["Name"]=name;
            row["ReportDate"]=Date;row["ReportTime"]=Time;row["Factory"]=Factory;row["Stage"]=DBNull.Value;row["XFL"]="";
            row["BatchNo"]=batch;row["BatchLabel"]="Lượt "+batch;row["IsFullBatch"]=false;row["TargetKnown"]=known;
            row["Total_DinhMuc"]=target;row["Total_Weight"]=0m;row["Total_Percentage"]=0m;row["LowerLimit"]=target;row["UpperLimit"]=target;row["Da_Can_Du"]=0;
            dt.Rows.Add(row);return row;
        }
        public async Task LoadAsync()
        {
            var helper=new ClsExecuteSQL{ExtraMode=true};
            try{await helper.EnsureExtraSupportedAsync();}finally{helper.con.Dispose();}
            records=await ReadRecordsAsync();plans=await ReadPlansAsync();Summary=EmptySummary();
            foreach(var plan in plans)AddPlanRow(Summary,plan.ChemicalID,plan.ChemicalName,plan.BatchNo,plan.TargetKg,true);
            foreach(var group in records.Rows.Cast<DataRow>().GroupBy(r=>new{Id=Text(r,"ChemicalID"),Batch=Convert.ToInt32(r["BatchNo"])}))
                if(!plans.Any(p=>p.ChemicalID.Equals(group.Key.Id,StringComparison.OrdinalIgnoreCase)&&p.BatchNo==group.Key.Batch))
                {
                    var nameRows=await Query("SELECT cldh,YWPM FROM dbo.clzl WHERE cldh=@ID","@ID",group.Key.Id);
                    string resolvedName=nameRows.Rows.Count>0&&!string.IsNullOrWhiteSpace(Text(nameRows.Rows[0],"YWPM"))
                        ?Text(nameRows.Rows[0],"YWPM"):group.Key.Id;
                    AddPlanRow(Summary,group.Key.Id,resolvedName,group.Key.Batch,0m,false);
                }
            foreach(DataRow row in Summary.Rows)
            {
                string id=Text(row,"ChemicalID");int batch=Convert.ToInt32(row["BatchNo"]);var actual=records.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(r["BatchNo"])==batch).ToArray();
                DataTable recipe=null;
                try{recipe=await RecipeAsync(id,Text(row,"ChemicalName"));}catch(InvalidOperationException){if(Convert.ToBoolean(row["TargetKnown"]))throw;}
                var required=new HashSet<string>(recipe==null?Enumerable.Empty<string>():recipe.Rows.Cast<DataRow>().Select(r=>Text(r,"ChemicalIDs")),StringComparer.OrdinalIgnoreCase);
                int done=actual.Where(r=>Kg(r)>0m&&required.Contains(Text(r,"ChemicalID_S"))).Select(r=>Text(r,"ChemicalID_S")).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                decimal totalKg=actual.Sum(Kg);
                row["Total_Weight"]=totalKg;
                row["Da_Can_Du"]=recipe==null?2:(done>=required.Count&&required.Count>0?1:(done>0||totalKg>0m?2:0));
                if(actual.Length>0)
                {
                    row["UserDate"]=actual.Max(r=>r["UserDate"]==DBNull.Value?DateTime.MinValue:Convert.ToDateTime(r["UserDate"]));
                    foreach(var field in new[]{"QrCode_Box","Temp","Humidity"})row[field]=string.Join(";",actual.Select(r=>Text(r,field)).Where(v=>v.Length>0).Distinct());
                    row["Total_Percentage"]=actual.Sum(r=>Number(r,"Percentage"));
                }
            }
        }
        public bool KnownTarget(string id,int batch)
        {return plans!=null&&plans.Any(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)&&p.BatchNo==batch);}
        public decimal BotBPercent(string id,string compoundName)
        {
            DataTable recipe;if(!recipes.TryGetValue(id,out recipe)||recipe.Rows.Count<2||!recipe.Columns.Contains("IsHardener"))return 0m;
            var botB=recipe.Rows.Cast<DataRow>().Where(r=>Convert.ToInt32(r["IsHardener"])==1&&Text(r,"ChemicalName").IndexOf("Bot B",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            return botB.Length==1?Number(botB[0],"Per_DM"):0m;
        }
        public int[] GetLotBatches(string id,int batch)
        {
            var selected=plans==null?null:plans.SingleOrDefault(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)&&p.BatchNo==batch);
            if(selected==null)return new[]{batch};
            return plans.Where(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)&&p.LotStart==selected.LotStart)
                .Select(p=>p.BatchNo).OrderBy(n=>n).ToArray();
        }
        public async Task CancelUnweighedAsync(string id,int batch)
        {
            plans=await ReadPlansAsync();
            var selected=plans==null?null:plans.SingleOrDefault(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)&&p.BatchNo==batch);
            if(selected==null)throw new InvalidOperationException("Không tìm thấy lượt Cân thêm cần hủy.");
            var lotPlans=plans.Where(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)&&p.LotStart==selected.LotStart).ToArray();
            var batches=new HashSet<int>(lotPlans.Select(p=>p.BatchNo));
            records=await ReadRecordsAsync();
            bool hasSavedRecord=records!=null&&records.Rows.Cast<DataRow>().Any(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)
                &&batches.Contains(Convert.ToInt32(r["BatchNo"])));
            if(hasSavedRecord)throw new InvalidOperationException("Không thể xóa vì hợp chất đã có dữ liệu đơn chất được lưu trên SQL.");
            if(local.HasPartialWeightsForExtraLot(Date.ToString("yyyy-MM-dd"),Time,Factory,id,batches))
                throw new InvalidOperationException("Không thể xóa vì hợp chất còn lượt cân tạm; hãy bấm \"Hủy Thao Tác\" trước.");
            await DeletePlansFromStoreAsync(id,selected.LotStart,batches);
            await LoadAsync();
        }
        public int PendingBatch(string id)
        {
            var row=Summary.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID").Equals(id,StringComparison.OrdinalIgnoreCase)&&Convert.ToInt32(r["Da_Can_Du"])!=1).OrderBy(r=>Convert.ToInt32(r["BatchNo"])).FirstOrDefault();
            if(row==null)return 0;
            int batch=Convert.ToInt32(row["BatchNo"]);
            if(!KnownTarget(id,batch))throw new InvalidOperationException("Lượt cân thêm này đang dở trên máy khác hoặc thiếu định mức gốc. Vui lòng tiếp tục ở máy đã tạo lượt; không tạo lượt mới đè lên.");
            return batch;
        }
        public async Task<(string Id,string Name)> FindAsync(string raw)
        {
            string id=(raw??"").Trim().ToUpperInvariant();
            var names=await Query("SELECT cldh,YWPM FROM dbo.clzl WHERE cldh=@ID AND cldh LIKE 'W%'", "@ID",id);
            if(names.Rows.Count==0)throw new InvalidOperationException("Không tìm thấy mã hóa chất "+id+" trong nguồn dữ liệu hiện tại.");
            await RecipeAsync(id,Text(names.Rows[0],"YWPM"));return (id,Text(names.Rows[0],"YWPM"));
        }
        public async Task<int> CreateAsync(string id,string name,decimal qty)
        {
            if(qty<=0m||qty!=Math.Round(qty,6,MidpointRounding.AwayFromZero))throw new InvalidOperationException("Định mức phải lớn hơn 0, tối đa 6 số lẻ kg.");
            await LoadAsync();
            if(PendingBatch(id)>0)throw new InvalidOperationException("Hợp chất còn lượt cân thêm chưa hoàn tất.");
            var recipe=await RecipeAsync(id,name);
            decimal targetKg=qty;
            var existing=await Query("SELECT ISNULL(MAX(ISNULL(["+ClsExecuteSQL.GetBatchColumnName()+"],1)),0) BatchNo FROM dbo.Weigh_Chemical WHERE ReportDate=@Date AND ReportTime=@Time AND Factory=@Factory AND ChemicalID=@ID",
                "@Date",Date,"@Time",Time,"@Factory",Factory,"@ID",id);
            int start=Math.Max(Convert.ToInt32(existing.Rows[0][0]),plans.Where(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)).Select(p=>p.BatchNo).DefaultIfEmpty(0).Max())+1;
            var split=EmptySummary();AddPlanRow(split,id,name,start,targetKg,true);var helper=new ClsExecuteSQL{ExtraMode=true};
            try{await helper.ExpandTareBatchesInSummaryAsync(split,Factory,Date,Time,start-1);}finally{helper.con.Dispose();}
            var added=split.Rows.Cast<DataRow>().Select(r=>new ExtraWeighPlan{PlanKey=Scope+"|"+id+"|"+Convert.ToString(r["BatchNo"]),Scope=Scope,ChemicalID=id,ChemicalName=name,
                BatchNo=Convert.ToInt32(r["BatchNo"]),LotStart=start,TargetKg=Number(r,"Total_DinhMuc"),RecipeSignature=Signature(recipe)}).ToArray();
            await SavePlansToStoreAsync(added,Info.User,Environment.MachineName);await LoadAsync();return start;
        }
        public async Task ValidateAsync(string id,int batch)
        {
            var plan=plans.SingleOrDefault(p=>p.ChemicalID.Equals(id,StringComparison.OrdinalIgnoreCase)&&p.BatchNo==batch);
            if(plan==null)throw new InvalidOperationException("Không có định mức gốc của lượt cân thêm này.");
            recipes.Remove(id);var recipe=await RecipeAsync(id,plan.ChemicalName);
            if(Signature(recipe)!=plan.RecipeSignature)throw new InvalidOperationException("Công thức đã thay đổi từ lúc tạo lượt cân thêm. Chưa lưu; vui lòng kiểm tra kế hoạch.");
        }
    }
}
