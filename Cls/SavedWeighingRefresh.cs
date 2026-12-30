using System;
using System.Data;
using System.Linq;

namespace Weigh_Chemical_LVL.Cls
{
    internal static class SavedWeighingRefresh
    {
        private static decimal Number(DataRow row,string field){return row.Table.Columns.Contains(field)&&row[field]!=DBNull.Value?Convert.ToDecimal(row[field]):0m;}
        private static string Text(DataRow row,string field){return row.Table.Columns.Contains(field)?Convert.ToString(row[field]).Trim():"";}
        internal static decimal Kg(DataRow row){return Number(row,"Weight")/(Text(row,"Unit").Equals("G",StringComparison.OrdinalIgnoreCase)?1000m:1m);}
        public static DataTable Details(DataTable source,DataTable actual,Func<DataRow,bool> secondary)
        {
            if(source==null||source.Rows.Count==0)throw new InvalidOperationException("Thiếu chi tiết công thức đang cân; cần tải lại dữ liệu.");
            if(source.Rows.Cast<DataRow>().Select(r=>Text(r,"ChemicalIDs")).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=source.Rows.Count)throw new InvalidOperationException("Chi tiết công thức trùng mã đơn chất; cần kiểm tra trước khi cập nhật kết quả.");
            var result=source.Copy();
            foreach(DataRow row in result.Rows)
            {
                var saved=actual.Rows.Cast<DataRow>().Where(r=>Text(r,"ChemicalID_S").Equals(Text(row,"ChemicalIDs"),StringComparison.OrdinalIgnoreCase)).ToArray();
                row["Weight"]=saved.Sum(Kg);
                var latest=saved.OrderBy(r=>Number(r,"ID")).FirstOrDefault();
                foreach(string field in new[]{"ID","UserID","UserDate","Temp","Humidity","Percentage"})
                    if(result.Columns.Contains(field))row[field]=latest==null?(field=="Percentage"?(object)0m:DBNull.Value):(latest.Table.Columns.Contains(field)?latest[field]:DBNull.Value);
                if(result.Columns.Contains("Da_Can_Du"))row["Da_Can_Du"]=Number(row,"Weight")>0m?1:0;
            }
            var mains=result.Rows.Cast<DataRow>().Where(r=>!secondary(r)).ToArray();
            if(mains.Length>0&&mains.All(r=>Number(r,"Weight")>0m&&Number(r,"Per_DM")>0m))
            {
                decimal weight=mains.Sum(r=>Number(r,"Weight")),percent=mains.Sum(r=>Number(r,"Per_DM"));
                foreach(DataRow row in result.Rows)if(secondary(row))row["Qty_DM"]=weight*Number(row,"Per_DM")/percent;
            }
            for(int i=0;i<result.Rows.Count;i++)
            {
                var row=result.Rows[i];decimal target=Number(row,"Qty_DM"),weight=Number(row,"Weight"),per=Number(row,"Percentage");
                result.ExtendedProperties["Qty_Net_"+i]=target;
                if(result.Columns.Contains("LowerLimit"))row["LowerLimit"]=target*(1m-per/100m);
                if(result.Columns.Contains("UpperLimit"))row["UpperLimit"]=target*(1m+per/100m);
                if(result.Columns.Contains("do_chech_G"))row["do_chech_G"]=weight>0m?Math.Round((weight-target)*1000m,1):0m;
            }
            return result;
        }
        public static void Summary(DataTable summary,DataTable detail,DataTable actual,string chemical,int batch)
        {
            var required=detail.Rows.Cast<DataRow>().Select(r=>Text(r,"ChemicalIDs")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            int done=required.Count(id=>actual.Rows.Cast<DataRow>().Any(r=>Text(r,"ChemicalID_S").Equals(id,StringComparison.OrdinalIgnoreCase)&&Kg(r)>0m));
            foreach(DataRow row in summary.Rows)
            {
                int number=row.Table.Columns.Contains("BatchNo")?Convert.ToInt32(row["BatchNo"]):1;
                if(!Text(row,"ChemicalID").Equals(chemical,StringComparison.OrdinalIgnoreCase)||number!=batch||Text(row,"MergeHistoryTime").Length>0)continue;
                row["Total_Weight"]=actual.Rows.Cast<DataRow>().Sum(Kg);row["Total_Percentage"]=actual.Rows.Cast<DataRow>().Sum(r=>Number(r,"Percentage"));
                row["Da_Can_Du"]=done==0?0:done==required.Length?1:2;
                decimal target=Number(row,"Total_DinhMuc"),per=Number(row,"Total_Percentage");
                if(summary.Columns.Contains("LowerLimit"))row["LowerLimit"]=Math.Round(target*(1m-per/100m),3);
                if(summary.Columns.Contains("UpperLimit"))row["UpperLimit"]=Math.Round(target*(1m+per/100m),3);
                foreach(string field in new[]{"Temp","Humidity","QrCode_Box"})if(summary.Columns.Contains(field))row[field]=string.Join(";",actual.Rows.Cast<DataRow>().Select(r=>Text(r,field)).Where(v=>v.Length>0).Distinct());
                if(summary.Columns.Contains("UserDate")&&actual.Rows.Count>0)row["UserDate"]=actual.Rows.Cast<DataRow>().Where(r=>r["UserDate"]!=DBNull.Value).Select(r=>Convert.ToDateTime(r["UserDate"])).DefaultIfEmpty(DateTime.MinValue).Max();
            }
        }
    }
}
