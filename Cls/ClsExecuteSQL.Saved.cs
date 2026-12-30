using System;
using System.Data;
using System.Data.SqlClient;
using System.Threading.Tasks;
namespace Weigh_Chemical_LVL.Cls
{
    partial class ClsExecuteSQL
    {
        internal async Task<DataTable> ReadSavedActualsAsync(DateTime date,string time,string factory,string chemical,int batch)
        {
            var builder=new SqlConnectionStringBuilder(Cls_String_Connect.ReadConnection){ConnectTimeout=5};
            using(var connection=new SqlConnection(builder.ConnectionString))
            using(var command=new SqlCommand("SELECT COL_LENGTH('dbo.Weigh_Chemical','Is_Extra'),COL_LENGTH('dbo.Weigh_Chemical',@Column)",connection){CommandTimeout=5})
            {
                await connection.OpenAsync();command.Parameters.AddWithValue("@Column",GetBatchColumnName());
                bool marker,hasBatch;
                using(var reader=await command.ExecuteReaderAsync()){await reader.ReadAsync();marker=!reader.IsDBNull(0);hasBatch=!reader.IsDBNull(1);}
                if(ExtraMode&&!marker)throw new InvalidOperationException("Thiếu Is_Extra; không thể đọc xác nhận Cân thêm.");
                if(batch>1&&!hasBatch)throw new InvalidOperationException("Thiếu cột mẻ để đọc xác nhận.");
                command.Parameters.Clear();
                command.CommandText="SELECT ID,ChemicalID,ChemicalID_S,Weight,Unit,Percentage,UserDate,UserID,QrCode_Box,Temp,Humidity FROM dbo.Weigh_Chemical WHERE ReportDate=@Date AND ReportTime=@Time AND Factory=@Factory AND ChemicalID=@Chemical"+
                    (hasBatch?" AND ISNULL(["+GetBatchColumnName()+"],1)=@Batch":"")+(marker?(ExtraMode?" AND Is_Extra=1":" AND ISNULL(Is_Extra,0)<>1"):"");
                command.Parameters.AddWithValue("@Date",date.Date);command.Parameters.AddWithValue("@Time",time);command.Parameters.AddWithValue("@Factory",factory);command.Parameters.AddWithValue("@Chemical",chemical);command.Parameters.AddWithValue("@Batch",batch);
                var result=new DataTable();await ReadTableAsync(command,result);return result;
            }
        }
    }
}