using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    partial class ClsExecuteSQL
    {
        private async Task<DataTable> ExtraQueryAsync(string sql,params object[] values)
        {
            using(var cmd=new SqlCommand(RouteFormulaSources(sql),con))
            {
                for(int i=0;i<values.Length;i+=2)cmd.Parameters.AddWithValue((string)values[i],values[i+1]??DBNull.Value);
                var dt=new DataTable();await ReadTableAsync(cmd,dt);return dt;
            }
        }
        private static readonly Regex BotBAliasPattern = new Regex(
            @"^\s*(?<base>.+?)\s*\+\s*(?<rate>\d+(?:[.,]\d+)?)\s*%\s*(?:Bot\s*)?B(?:\s*\([^)]*\))?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool TryParseBotBAlias(string compoundName, out string normalizedBase, out decimal ratePercent)
        {
            normalizedBase = string.Empty;
            ratePercent = 0m;
            var match = BotBAliasPattern.Match(compoundName ?? string.Empty);
            if (!match.Success) return false;
            string baseNorm = NormalizeExtraName(match.Groups["base"].Value);
            string rateText = match.Groups["rate"].Value.Replace(',', '.');
            if (baseNorm.Length == 0 || !decimal.TryParse(rateText, NumberStyles.Number, CultureInfo.InvariantCulture, out ratePercent) || ratePercent <= 0m)
                return false;
            normalizedBase = baseNorm;
            return true;
        }

        internal async Task<DataTable> ResolveExtraRecipeAsync(string id,string compoundName)
        {
            var recipe=await ExtraQueryAsync(@"SELECT g.CLBH_S ChemicalIDs,ISNULL(c.YWPM,g.CLBH_S) ChemicalName,
                CONVERT(decimal(18,6),g.ZhPercent) Per_DM,
                CASE WHEN c.zwpm LIKE N'%硬化剂%' OR c.zwpm LIKE N'%硬化劑%' OR c.YWPM LIKE '%Bot B%' THEN 1 ELSE 0 END IsHardener
                FROM dbo.GLUES g LEFT JOIN dbo.clzl c ON c.cldh COLLATE DATABASE_DEFAULT=g.CLBH_S COLLATE DATABASE_DEFAULT WHERE g.CLBH=@ID", "@ID",id);
            if(recipe.Rows.Count>0)return recipe;

            // Outlist labels can use a local alias (for example "007V+2% B" or "PR-505A+2% B")
            // whose own CLBH has no GLUES rows. Reuse a uniquely matching ERP recipe by the
            // normalized base chemical name and Bot B percentage printed in its name.
            string target=(compoundName??"").Trim();
            if(TryParseBotBAlias(target,out string targetBaseNorm,out decimal targetRate))
            {
                string candidateSql=Info.CurrentFactory==Info.Factory.LVL
                    ?@"SELECT ParentID,ParentName,ChemicalIDs,ChemicalName,CONVERT(decimal(18,6),Per_DM) Per_DM,IsHardener
                        FROM OPENQUERY([LIY_ERP], 'SELECT p.CLDH ParentID,p.YWPM ParentName,g.CLBH_S ChemicalIDs,
                        ISNULL(c.YWPM,g.CLBH_S) ChemicalName,g.ZhPercent Per_DM,
                        CASE WHEN c.zwpm LIKE N''%硬化剂%'' OR c.zwpm LIKE N''%硬化劑%'' OR c.YWPM LIKE ''%Bot B%'' THEN 1 ELSE 0 END IsHardener
                        FROM LIY_ERP.dbo.GLUES g JOIN LIY_ERP.dbo.clzl p ON p.CLDH=g.CLBH
                        LEFT JOIN LIY_ERP.dbo.clzl c ON c.CLDH=g.CLBH_S
                        WHERE p.YWPM LIKE ''%Bot B%''')"
                    :@"SELECT p.CLDH ParentID,p.YWPM ParentName,g.CLBH_S ChemicalIDs,
                        ISNULL(c.YWPM,g.CLBH_S) ChemicalName,CONVERT(decimal(18,6),g.ZhPercent) Per_DM,
                        CASE WHEN c.zwpm LIKE N'%硬化剂%' OR c.zwpm LIKE N'%硬化劑%' OR c.YWPM LIKE '%Bot B%' THEN 1 ELSE 0 END IsHardener
                        FROM dbo.GLUES g JOIN dbo.clzl p ON p.CLDH COLLATE DATABASE_DEFAULT=g.CLBH COLLATE DATABASE_DEFAULT
                        LEFT JOIN dbo.clzl c ON c.CLDH COLLATE DATABASE_DEFAULT=g.CLBH_S COLLATE DATABASE_DEFAULT
                        WHERE p.YWPM LIKE '%Bot B%'";
                var candidates=await ExtraQueryAsync(candidateSql);
                var match=candidates.Rows.Cast<DataRow>().Where(r=>
                    TryParseBotBAlias(Convert.ToString(r["ParentName"]),out string candBaseNorm,out decimal candRate)
                    &&string.Equals(candBaseNorm,targetBaseNorm,StringComparison.Ordinal)
                    &&candRate==targetRate)
                    .GroupBy(r=>Convert.ToString(r["ParentID"]),StringComparer.OrdinalIgnoreCase).ToArray();
                if(match.Length>1)throw new InvalidOperationException("Có nhiều công thức ERP phù hợp với "+target+". Cần khai báo mã công thức rõ ràng trước khi cân thêm.");
                if(match.Length==1)
                {
                    recipe=match[0].CopyToDataTable();
                    if(!recipe.Rows.Cast<DataRow>().Any(r=>Convert.ToInt32(r["IsHardener"])==1))
                        throw new InvalidOperationException("Công thức "+target+" tìm được không có đơn chất Bot B; không thể dùng cho cân thêm.");
                    return recipe;
                }
            }

            return await ExtraQueryAsync(@"SELECT cldh ChemicalIDs,YWPM ChemicalName,CAST(100 AS decimal(18,6)) Per_DM,
                CASE WHEN zwpm LIKE N'%硬化剂%' OR zwpm LIKE N'%硬化劑%' OR YWPM LIKE '%Bot B%' THEN 1 ELSE 0 END IsHardener FROM dbo.clzl WHERE cldh=@ID", "@ID",id);
        }
        // Extra targets come from the entered plan, never from production NormQty.
        private async Task<DataTable> ReadExtraDetailAsync(string date,string time,string factory,string id,decimal target,int batch)
        {
            if(!await HasExtraColumnAsync())throw new InvalidOperationException("CSDL chưa hỗ trợ Cân thêm.");
            var nameRows=await ExtraQueryAsync("SELECT YWPM FROM dbo.clzl WHERE cldh=@ID", "@ID",id);
            string compoundName=nameRows.Rows.Count==0?id:Convert.ToString(nameRows.Rows[0][0]);
            var recipe=await ResolveExtraRecipeAsync(id,compoundName);
            var actual=await ExtraQueryAsync("SELECT ID,ChemicalID_S,Weight,Unit,Percentage,UserID,UserDate,Temp,Humidity FROM dbo.Weigh_Chemical WHERE ReportDate=@Date AND ReportTime=@Time AND Factory=@Factory AND ChemicalID=@ID AND ISNULL(["+GetBatchColumnName()+"],1)=@Batch AND Is_Extra=1",
                "@Date",DateTime.Parse(date).Date,"@Time",time,"@Factory",factory,"@ID",id,"@Batch",batch);
            var dt=new DataTable();foreach(string name in new[]{"No","ChemicalID","ChemicalIDs","ChemicalName","UserID","Temp","Humidity"})dt.Columns.Add(name,typeof(string));
            foreach(string name in new[]{"Qty_DM","Per_DM","Percentage","Weight","LowerLimit","UpperLimit","do_chech_G","do_chech_KG"})dt.Columns.Add(name,typeof(decimal));
            dt.Columns.Add("Da_Can_Du",typeof(int));dt.Columns.Add("IsHardener",typeof(int));dt.Columns.Add("UserDate",typeof(DateTime));dt.Columns.Add("ID",typeof(long));
            int no=0;
            foreach(DataRow component in recipe.Rows.Cast<DataRow>().OrderBy(r=>Convert.ToInt32(r["IsHardener"])).ThenByDescending(r=>Convert.ToDecimal(r["Per_DM"])))
            {
                string componentId=Convert.ToString(component["ChemicalIDs"]).Trim();decimal percent=Convert.ToDecimal(component["Per_DM"]),qty=target*percent/100m;
                var saved=actual.Rows.Cast<DataRow>().Where(r=>string.Equals(Convert.ToString(r["ChemicalID_S"]).Trim(),componentId,StringComparison.OrdinalIgnoreCase)).ToArray();
                var row=dt.NewRow();row["No"]=(++no).ToString();row["ChemicalID"]=id;row["ChemicalIDs"]=componentId;row["ChemicalName"]=component["ChemicalName"];
                row["Qty_DM"]=qty;row["Per_DM"]=percent;row["IsHardener"]=component["IsHardener"];
                row["Weight"]=saved.Sum(r=>(r["Weight"]==DBNull.Value?0m:Convert.ToDecimal(r["Weight"]))/
                    (Convert.ToString(r["Unit"]).Equals("G",StringComparison.OrdinalIgnoreCase)?1000m:1m));
                decimal deviation=saved.Length==0||saved[0]["Percentage"]==DBNull.Value?0m:Convert.ToDecimal(saved[0]["Percentage"]);
                row["Percentage"]=deviation;row["LowerLimit"]=qty*(1m-deviation/100m);row["UpperLimit"]=qty*(1m+deviation/100m);
                row["Da_Can_Du"]=Convert.ToDecimal(row["Weight"])>0m?1:0;row["do_chech_G"]=0m;row["do_chech_KG"]=0m;
                if(saved.Length>0)
                {
                    var last=saved.OrderByDescending(r=>Convert.ToInt64(r["ID"])).First();
                    foreach(string field in new[]{"ID","UserID","UserDate","Temp","Humidity"})row[field]=last[field];
                }
                dt.Rows.Add(row);
            }
            return dt;
        }
        private static string NormalizeExtraName(string text)
        {
            if(string.IsNullOrWhiteSpace(text))return string.Empty;
            string decomposed=text.Replace('Đ','D').Replace('đ','d').Normalize(NormalizationForm.FormD);
            var sb=new StringBuilder(decomposed.Length);
            foreach(char ch in decomposed)
            {
                if(CharUnicodeInfo.GetUnicodeCategory(ch)!=UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC),@"[\s%\-_/().,:+*]","").ToUpperInvariant();
        }
        private async Task<DataTable> ReadExtraScanAsync(string date,string time,string factory,string id,decimal target,int batch,string scanned,bool byName)
        {
            var detail=await ReadExtraDetailAsync(date,time,factory,id,target,batch);var result=detail.Clone();
            if(!byName)
            {
                string code=(scanned??"").Trim();
                if(code.Length==0)return result;
                foreach(DataRow row in detail.Rows)
                    if(Convert.ToString(row["ChemicalIDs"]).Trim().Equals(code,StringComparison.OrdinalIgnoreCase))
                        result.ImportRow(row);
                return result;
            }
            string scanNorm=NormalizeExtraName(scanned);
            if(scanNorm.Length==0)return result;
            var aliases=await ExtraQueryAsync(@"IF OBJECT_ID('dbo.Weigh_Chemical_Mapping','U') IS NOT NULL
                AND COL_LENGTH('dbo.Weigh_Chemical_Mapping','cldh') IS NOT NULL
                AND COL_LENGTH('dbo.Weigh_Chemical_Mapping','SupplierChemicalName') IS NOT NULL
            BEGIN
                IF COL_LENGTH('dbo.Weigh_Chemical_Mapping','IsActive') IS NOT NULL
                    EXEC(N'SELECT cldh, SupplierChemicalName FROM dbo.Weigh_Chemical_Mapping WHERE IsActive = 1');
                ELSE
                    EXEC(N'SELECT cldh, SupplierChemicalName FROM dbo.Weigh_Chemical_Mapping');
            END");
            Func<DataRow,string[]> namesFor=row=>
            {
                string component=Convert.ToString(row["ChemicalIDs"]).Trim();
                var list=new System.Collections.Generic.List<string>();
                string primary=NormalizeExtraName(Convert.ToString(row["ChemicalName"]));
                if(primary.Length>0)list.Add(primary);
                if(aliases.Columns.Contains("cldh")&&aliases.Columns.Contains("SupplierChemicalName"))
                {
                    foreach(DataRow a in aliases.Rows)
                    {
                        if(!string.Equals(Convert.ToString(a["cldh"]).Trim(),component,StringComparison.OrdinalIgnoreCase))continue;
                        string aliasNorm=NormalizeExtraName(Convert.ToString(a["SupplierChemicalName"]));
                        if(aliasNorm.Length>0)list.Add(aliasNorm);
                    }
                }
                return list.ToArray();
            };
            var rows=detail.Rows.Cast<DataRow>().Select(r=>new{Row=r,Names=namesFor(r)}).ToArray();
            var matched=rows.Where(x=>x.Names.Any(n=>n.Equals(scanNorm,StringComparison.Ordinal))).ToArray();
            if(matched.Length==0)matched=rows.Where(x=>x.Names.Any(n=>n.Contains(scanNorm))).ToArray();
            if(matched.Length==0)matched=rows.Where(x=>x.Names.Any(n=>n.Length>=4&&scanNorm.Contains(n))).ToArray();
            foreach(var item in matched)result.ImportRow(item.Row);
            if(result.Rows.Count>1)throw new InvalidOperationException("Tên scan trùng nhiều đơn chất; vui lòng scan đúng mã đơn chất.");
            return result;
        }
    }
}
