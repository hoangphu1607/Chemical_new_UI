using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Cls
{
    partial class ClsExecuteSQL
    {
        public SqlConnection con = new SqlConnection();
        public SqlConnection con2 = new SqlConnection();
        public SqlConnection con301 = new SqlConnection();

        public bool ExtraMode { get; set; }
        internal SaveAttempt ActiveSaveAttempt { get; set; }

        internal async Task<bool> HasExtraColumnAsync()
        {
            await OpenConnect(con);
            using(var cmd=new SqlCommand("SELECT CASE WHEN COL_LENGTH('dbo.Weigh_Chemical','Is_Extra') IS NULL THEN 0 ELSE 1 END",con))
                return Convert.ToInt32(await cmd.ExecuteScalarAsync())==1;
        }
        internal static string FilterWeighMode(string sql,bool extra,bool hasColumn)
        {
            if(!hasColumn)return sql;
            return Regex.Replace(sql,@"(?i)\b(FROM|JOIN)\s+(?:\[?dbo\]?\.)?\[?Weigh_Chemical\]?(?![\w.])",m=>
            {
                var alias=Regex.Match(sql.Substring(m.Index+m.Length),@"^\s+([A-Za-z_][A-Za-z0-9_]*)");
                bool named=alias.Success&&!new[]{"WHERE","ON","LEFT","RIGHT","INNER","GROUP","ORDER","JOIN","WITH","FOR"}.Contains(alias.Groups[1].Value.ToUpperInvariant());
                return m.Groups[1].Value+" (SELECT * FROM dbo.Weigh_Chemical WHERE ISNULL(Is_Extra,0)"+(extra?"=1":"<>1")+")"+(named?"":" AS Weigh_Chemical");
            });
        }
        private async Task<string> PrepareWeighModeSqlAsync(string sql)
        {
            bool has=await HasExtraColumnAsync();
            if(ExtraMode&&!has)throw new InvalidOperationException("CSDL chưa có Is_Extra; chưa thể bật Cân thêm.");
            return FilterWeighMode(sql,ExtraMode,has);
        }
        internal async Task EnsureExtraSupportedAsync()
        {
            if(!await HasExtraColumnAsync()||!await HasBatchNoColumnAsync())
                throw new InvalidOperationException("Cân thêm cần Is_Extra và cột số mẻ hiện tại. Không đổi tên SplitBatchNo của LVL.");
            using(var cmd=new SqlCommand(@"SELECT TOP(1) i.name FROM sys.indexes i WHERE i.object_id=OBJECT_ID('dbo.Weigh_Chemical') AND i.is_unique=1 AND i.is_disabled=0
                AND EXISTS(SELECT 1 FROM sys.index_columns k WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0)
                AND NOT EXISTS(SELECT 1 FROM sys.index_columns k JOIN sys.columns c ON c.object_id=k.object_id AND c.column_id=k.column_id
                    WHERE k.object_id=i.object_id AND k.index_id=i.index_id AND k.key_ordinal>0
                    AND c.name NOT IN('ChemicalID','ChemicalID_S','Factory','ReportDate','ReportTime','Stage','BatchNo','SplitBatchNo'))",con))
            {
                object index=await cmd.ExecuteScalarAsync();
                if(index!=null&&index!=DBNull.Value)throw new InvalidOperationException("Khóa "+index+" chưa phân biệt chế độ/lượt cân thêm. IT cần rà khóa; ứng dụng không tự sửa cấu trúc bảng.");
            }
        }

        private const string ErpGluesSource="OPENQUERY([LIY_ERP], 'SELECT CLBH, CLBH_S, ZhPercent FROM LIY_ERP.dbo.GLUES')";
        private const string ErpMaterialSource="OPENQUERY([LIY_ERP], 'SELECT cldh, ywpm, zwpm FROM LIY_ERP.dbo.clzl WHERE cldh LIKE ''W%''')";
        private DataTable _summaryRecipe;
        internal static string RouteSummaryFormulaSources(string sql,string[] chemicals)
        {
            if(Info.CurrentFactory!=Info.Factory.LVL||string.IsNullOrEmpty(sql))return sql;
            string glueSource=ErpGluesSource,materialSource=ErpMaterialSource;
            if(chemicals!=null)
            {
                string literals=string.Join(",",chemicals.Distinct(StringComparer.OrdinalIgnoreCase).Select(id=>"''"+id.Replace("'","''''")+"''"));
                if(literals.Length<6000)
                {
                    string filter=chemicals.Length==0?"1=0":"{0} IN ("+literals+")";
                    glueSource=ErpGluesSource.Substring(0,ErpGluesSource.Length-2)+" WHERE "+filter.Replace("{0}","CLBH")+"')";
                    materialSource=ErpMaterialSource.Substring(0,ErpMaterialSource.Length-2)+" AND "+filter.Replace("{0}","cldh")+"')";
                }
            }
            string routed=RouteFormulaSources(sql).Replace(ErpGluesSource,"#WCRecipe").Replace(ErpMaterialSource,"#WCMaterial");
            return "SET NOCOUNT ON; IF OBJECT_ID('tempdb..#WCRecipe') IS NOT NULL DROP TABLE #WCRecipe; IF OBJECT_ID('tempdb..#WCMaterial') IS NOT NULL DROP TABLE #WCMaterial; "+
                "SELECT * INTO #WCRecipe FROM "+glueSource+"; SELECT * INTO #WCMaterial FROM "+materialSource+"; "+
                "CREATE INDEX IX_WCRecipe ON #WCRecipe(CLBH); CREATE INDEX IX_WCMaterial ON #WCMaterial(cldh); "+routed;
        }
        // Only LVL reads the current ERP recipe; other factories retain their SQL sources.
        internal static string RouteFormulaSources(string sql)
        {
            if (Info.CurrentFactory != Info.Factory.LVL || string.IsNullOrEmpty(sql)) return sql;
            sql = System.Text.RegularExpressions.Regex.Replace(sql,
                @"(?i)\[?dbo\]?\.\[?GLUES\]?\.", "GLUES.");
            return System.Text.RegularExpressions.Regex.Replace(sql,
                @"(?i)\b(FROM|JOIN)\s+(?:\[?dbo\]?\.)?\[?(GLUES|CLZL)\]?(?![\w.])", match =>
                {
                    string table = match.Groups[2].Value.ToUpperInvariant();
                    string rest = sql.Substring(match.Index + match.Length);
                    var alias = System.Text.RegularExpressions.Regex.Match(rest, @"^\s+(?:AS\s+)?([A-Za-z_][A-Za-z0-9_]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    bool hasAlias = alias.Success && !new[] { "WHERE", "LEFT", "RIGHT", "INNER", "FULL", "CROSS", "JOIN", "ON", "GROUP", "ORDER", "UNION", "WITH", "FOR" }.Contains(alias.Groups[1].Value.ToUpperInvariant());
                    // Execute each ERP table read on the linked server; join the returned columns locally.
                    string source = table == "GLUES" ? ErpGluesSource : ErpMaterialSource;
                    return match.Groups[1].Value + " " + source + (hasAlias ? "" : " AS " + table);
                });
        }

        // Read asynchronously without blocking the UI in SqlDataAdapter.Fill.
        internal static Task ReadTableAsync(SqlCommand command, DataTable table)
        {return ReadTablesAsync(command,table,null);}
        private static async Task ReadTablesAsync(SqlCommand command,DataTable table,DataTable second)
        {
            command.CommandText=RouteFormulaSources(command.CommandText);
            using(var reader=await command.ExecuteReaderAsync().ConfigureAwait(false))
            {
                while(reader.FieldCount==0)if(!await reader.NextResultAsync().ConfigureAwait(false))return;
                await ReadCurrentTableAsync(reader,table).ConfigureAwait(false);
                bool captured=false;
                while(await reader.NextResultAsync().ConfigureAwait(false))
                {
                    if(second!=null&&!captured&&reader.FieldCount>0){await ReadCurrentTableAsync(reader,second).ConfigureAwait(false);captured=true;}
                    else while(await reader.ReadAsync().ConfigureAwait(false)){}
                }
            }
        }
        private static async Task ReadCurrentTableAsync(SqlDataReader reader,DataTable table)
        {
            for(int i=0;i<reader.FieldCount;i++)table.Columns.Add(reader.GetName(i),reader.GetFieldType(i));
            while(await reader.ReadAsync().ConfigureAwait(false))
            {var values=new object[reader.FieldCount];reader.GetValues(values);table.Rows.Add(values);}
        }

        public async Task OpenConnect(SqlConnection con)
        {
            string Err = "OpenConnect";
            try
            {
                if (string.IsNullOrWhiteSpace(Cls_String_Connect.ReadConnection))
                {
                    if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {
                        throw new Exception($"{Err}\nConnectString is null.");
                    }
                    else throw new Exception($"{Err}\nKhông có chuỗi kết nối server.");


                }
                if (con.State == ConnectionState.Open)
                    return;
                con.ConnectionString = Cls_String_Connect.ReadConnection;
                if (con.State != ConnectionState.Open)
                {
                    try
                    {
                        await con.OpenAsync();
                    }
                    catch (SqlException ex)
                    {
                        int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                        if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                        {
                            if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                            {
                                throw new Exception($"Network is issue {Err} : {ex.Message} \n(ErrID: {ex.Number})");
                            }
                            else throw new Exception($" {Err} : {ex.Message} \n(ErrID: {ex.Number})");
                        }
                    }
                    catch (InvalidOperationException ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            throw new Exception($"Can not connect to server {Err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Kết nối server không hợp lệ {Err}. \n" + ex.Message + "");
                    }
                    catch (TimeoutException ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            
                            throw new Exception($"Query Timeout {Err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Try vấn quá thời gian cho phép (câu try vấn bị treo) {Err}. \n" + ex.Message + "");
                    }
                    catch (Exception ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            
                            throw new Exception($"Network is not available {Err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Không kết nối mạng {Err}. \n" + ex.Message + "");
                    }
                }
                // SQL Server 2008 pools the isolation level left by a committed save transaction.
                // Initialize only a newly opened LVL session; the early return above preserves active transactions.
                if (Info.CurrentFactory == Info.Factory.LVL && con.State == ConnectionState.Open)
                {
                    try
                    {
                        using (var command = new SqlCommand("SET TRANSACTION ISOLATION LEVEL READ COMMITTED;", con) { CommandTimeout = 5 })
                            await command.ExecuteNonQueryAsync();
                    }
                    catch (Exception ex)
                    {
                        con.Close();
                        throw new InvalidOperationException("[WC-SQL-READ-SESSION] Không khôi phục được chế độ đọc của kết nối LVL.", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error.({Err}). \n" + ex.Message + "");
            }

        }

        public async Task OpenConnect3(SqlConnection con)
        {
            string err = "OpenConnect3";
            try
            {
                if (string.IsNullOrWhiteSpace(Cls_String_Connect.ReadConnection3))
                {
                    if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {                        
                        throw new Exception($"ConnectString is null.");
                    }
                    else throw new Exception($"Không có chuỗi kết nối server.");
                }
                if (con.State == ConnectionState.Open)
                    return;
                con.ConnectionString = Cls_String_Connect.ReadConnection3;
                if (con.State != ConnectionState.Open)
                {
                    try
                    {
                        await con.OpenAsync();
                    }
                    catch (SqlException ex)
                    {
                        int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                        if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                        {
                            if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                            {
                                
                                throw new Exception($"Network is issue {err} : {ex.Message} \n(ErrID: {ex.Number})");
                            }
                            else throw new Exception($" {err} : {ex.Message} \n(ErrID: {ex.Number})");
                        }
                    }
                    catch (InvalidOperationException ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {                            
                            throw new Exception($"Can not connect to server {err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Kết nối server không hợp lệ {err}. \n" + ex.Message + "");
                    }
                    catch (TimeoutException ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            
                            throw new Exception($"Query Timeout  {err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Try vấn quá thời gian cho phép (câu try vấn bị treo) {err}. \n" + ex.Message + "");
                    }
                    catch (Exception ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            
                            throw new Exception($"Can not connect to server{err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Không kết nối mạng {err}. \n" + ex.Message + "");
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error.({err}). \n" + ex.Message + "");
            }

        }
        public void CloseConnect3(SqlConnection con)
        {
            try
            {
                if (con != null && con.State == ConnectionState.Open)
                    this.con301.Close();
                else
                    return;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {
                        
                        throw new Exception($"Err CloseConnect3: {ex.Message} \n(ErrID: {ex.Number})");
                    }
                    else throw new Exception($" CloseConnect3: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error:(CloseConnect3). \n" + ex.Message + "");
            }
        }

        public async Task OpenConnectUp(SqlConnection con)
        {
            string Err = "OpenConnectUp";
            try
            {

                if (string.IsNullOrWhiteSpace(Cls_String_Connect.ReadConnection2))
                {
                    if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {
                        
                        throw new Exception($"OpenConnectUP\nCan not connect to server.");
                    }
                    else 
                        throw new Exception($"OpenConnectUP\nKhông có chuỗi kết nối server.");
                }
                if (con.State == ConnectionState.Open)
                    return;
                con.ConnectionString = Cls_String_Connect.ReadConnection2;
                if (con.State != ConnectionState.Open)
                {
                    try
                    {
                        await con.OpenAsync();
                    }
                    catch (SqlException ex)
                    {
                        int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                        if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                        {
                            if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                            {
                                
                                throw new Exception($"Network is issue{Err} : {ex.Message} \n(ErrID: {ex.Number})");
                            }
                            else 
                            throw new Exception($" {Err} : {ex.Message} \n(ErrID: {ex.Number})");
                        }
                    }
                    catch (InvalidOperationException ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {                            
                            throw new Exception($"Can not connect to server({Err}).\n"+ ex.Message + "");
                        }
                        else throw new Exception($"Kết nối server không hợp lệ ({Err}).\n"+ ex.Message + "");
                    }
                    catch (TimeoutException ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            throw new Exception($"Query Timeout {Err}. \n" + ex.Message + "");
                            
                        }
                        else throw new Exception($"Try vấn quá thời gian cho phép (câu try vấn bị treo) {Err}. \n" + ex.Message + "");
                    }
                    catch (Exception ex)
                    {
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            throw new Exception($"Can not connect to server {Err}. \n" + ex.Message + "");
                        }
                        else throw new Exception($"Kết nối server không hợp lệ {Err}. \n" + ex.Message + "");
                        
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error.({Err}). \n" + ex.Message + "");
            }

        }

        public void CloseConnectUp(SqlConnection con)
        {
            
            try
            {
                if (con != null && con.State == ConnectionState.Open)
                    this.con.Close();
                else
                    return;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {
                        
                        throw new Exception($"Network is issue (CloseConnectUp): {ex.Message} \n(ErrID: {ex.Number})");
                    }
                    else throw new Exception($" (CloseConnectUp): {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error:(CloseConnectUp). \n" + ex.Message + "");
            }
        }
        public async Task CloseConnect(SqlConnection con)
        {
            try
            {
                if (con != null && con.State == ConnectionState.Open)
                    this.con.Close();
                else
                    return;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"CloseConnect: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error:(CloseConnect). \n" + ex.Message + "");
            }
        }

        public async Task<string> KN()
        {
            var Err = "KN";
            string IP = "";
            try
            {
                await OpenConnect(con);
                IP = con.DataSource.ToString();
                if (string.IsNullOrWhiteSpace(IP))
                {

                    if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {
                        
                        throw new Exception($"Can not connect to Server! ({Err})");
                    }
                    else throw new Exception($"không có địa chỉ máy chủ server! ({Err})");
                }
                return IP;
            }
            catch (Exception ex)
            {
                throw new Exception("Error:(KN)!\n"+ ex.Message + "");
            }
        }
        public string IP_PC()
        {
            return IP_PC(new SqlConnectionStringBuilder(Cls_String_Connect.ReadConnection).DataSource);
        }

        public string IP_PC(string sqlDataSource)
        {
            string host = SqlRouteHost(sqlDataSource);
            var adapters = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up).ToArray();
            var assigned = adapters.SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(u => u.Address).Where(IsUsableMachineIpv4).Distinct().ToArray();
            // A local SQL server has no remote route. Only an unambiguous physical LAN is allowed.
            bool localServer = host == "." || host.Equals("(local)", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase) ||
                host == "127.0.0.1";
            if (localServer)
            {
                var lan = adapters.Where(n =>
                    (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) &&
                    !System.Text.RegularExpressions.Regex.IsMatch(n.Name + " " + n.Description,
                        "virtual|vethernet|hyper-v|vmware|loopback|tunnel", System.Text.RegularExpressions.RegexOptions.IgnoreCase) &&
                    n.GetIPProperties().GatewayAddresses.Any(g => IsUsableMachineIpv4(g.Address)))
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(u => u.Address);
                return SelectRoutedMachineIpv4(lan, assigned);
            }

            IPAddress literal;
            var destinations = IPAddress.TryParse(host, out literal) ? new[] { literal } : Dns.GetHostAddresses(host);
            var routes = new List<IPAddress>();
            foreach (var destination in destinations.Where(IsUsableMachineIpv4))
            {
                try
                {
                    // UDP Connect only asks Windows for a route; no payload or SQL login is sent.
                    // Named-instance and explicit SQL ports share the same destination-IP route.
                    using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                    {
                        socket.Connect(new IPEndPoint(destination, 1433));
                        routes.Add(((IPEndPoint)socket.LocalEndPoint).Address);
                    }
                }
                catch (SocketException) { /* Another resolved IPv4 may still have a usable route. */ }
            }
            return SelectRoutedMachineIpv4(routes, assigned);
        }

        private static bool IsUsableMachineIpv4(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) return false;
            byte[] bytes = address.GetAddressBytes();
            return bytes[0] != 0 && bytes[0] < 224 && !(bytes[0] == 169 && bytes[1] == 254);
        }

        private static string SqlRouteHost(string dataSource)
        {
            string host = (dataSource ?? string.Empty).Trim();
            if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase)) host = host.Substring(4).Trim();
            int comma = host.IndexOf(',');
            if (comma >= 0) host = host.Substring(0, comma).Trim();
            int instance = host.IndexOf('\\');
            if (instance >= 0) host = host.Substring(0, instance).Trim();
            if (string.IsNullOrWhiteSpace(host) || host.Contains(":"))
                throw new InvalidOperationException("Cannot determine an IPv4 SQL server route. Check the SQL server name/protocol.");
            return host;
        }

        private static string SelectRoutedMachineIpv4(IEnumerable<IPAddress> routed, IEnumerable<IPAddress> assigned)
        {
            var local = new HashSet<IPAddress>(assigned.Where(IsUsableMachineIpv4));
            var candidates = routed.Where(IsUsableMachineIpv4).Where(local.Contains).Distinct().ToArray();
            if (candidates.Length == 1) return candidates[0].ToString();
            if (candidates.Length > 1)
                throw new InvalidOperationException("Multiple local IPv4 routes to SQL Server. Check the network routes before configuring Weigh_Setup.");
            throw new InvalidOperationException("No usable local IPv4 route to SQL Server. Check the LAN/VPN connection and SQL server address.");
        }

        public string GetLocalIPv4()
        {
            // Keep legacy callers on the same SQL route; never use public DNS as the fallback route.
            return IP_PC();
        }
        public async Task<DataTable> Ds_Factory()
        {
            DataTable dataTable = new DataTable();
            try
            {
                //using (SqlConnection conn = new SqlConnection(ReadConnection))
                //{
                await CloseConnect(this.con);

                await OpenConnect(this.con);
                //await this.con.OpenAsync();
                using (SqlCommand cmd = new SqlCommand(@" SELECT Factory FROM QIP_Chemical_report WHERE ISNULL(Factory,'')<>'' GROUP BY Factory ORDER BY Factory ASC", this.con))
                {
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }
                // }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(Ds_Factory): {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" Ds_Factory: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("(Ds_Factory):\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        public async Task<DataTable> Factory_User(string User)
        {
            DataTable dataTable = new DataTable();
            try
            {
                //using (SqlConnection conn = new SqlConnection(ReadConnection))
                //{
                await CloseConnect(this.con);

                await OpenConnect(this.con);
                //await this.con.OpenAsync();
                using (SqlCommand cmd = new SqlCommand(@" select Factory from Weigh_Limit where  UserID = @UserID", this.con))
                {
                    cmd.Parameters.AddWithValue("@UserID", User);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }
                // }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(Factory_User):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" (Factory_User):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("(Factory_User):\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        public async Task<DataTable> Ds_Time(DateTime Ngay, string Fac)
        {
            DataTable dataTable = new DataTable();
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                using (SqlCommand cmd = new SqlCommand(@"SELECT ReportTime FROM QIP_Chemical_report 
                                                        WHERE ReportDate = @ReportDates AND Factory = @Fac and ReportTime not in ('CH','SA')
	                                                    GROUP BY ReportTime
                                                        ORDER BY LEN(ReportTime), ReportTime
	                                                    --ORDER BY CAST(RIGHT('0' + SUBSTRING(ReportTime, 1, CHARINDEX('h', ReportTime)-1), 2) + ':' + 
			                                                    --SUBSTRING( ReportTime,  CHARINDEX('h', ReportTime)+1,CHARINDEX('-', ReportTime) - CHARINDEX('h', ReportTime) - 1) AS datetime)", this.con))
                {
                    cmd.Parameters.AddWithValue("@ReportDates", Ngay.Date);
                    cmd.Parameters.AddWithValue("@Fac", Fac);
                    await ReadTableAsync(cmd, dataTable).ConfigureAwait(false);
                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(Ds_Time):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"(Ds_Time):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("(Ds_Time:)\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }

        private static Dictionary<string, (decimal Percentage, int Dcm)> _cachedPercentageMap;
        private static DateTime _cachedPercentageMapUtc = DateTime.MinValue;
        private static string _cachedPercentageConnStr;
        private static readonly object PercentageCacheGate = new object();

        public async Task<Dictionary<string, (decimal Percentage, int Dcm)>> GetChemicalPercentageConfigAsync()
        {
            string connStr = Cls_String_Connect.ReadConnection;
            lock(PercentageCacheGate)
            if (_cachedPercentageMap != null &&
                string.Equals(_cachedPercentageConnStr, connStr, StringComparison.OrdinalIgnoreCase) &&
                (DateTime.UtcNow - _cachedPercentageMapUtc).TotalSeconds < 60)
            {
                return _cachedPercentageMap;
            }

            var map = new Dictionary<string, (decimal Percentage, int Dcm)>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string sql = @"IF OBJECT_ID('dbo.Weigh_Chemical_Percentage', 'U') IS NOT NULL
                                  AND COL_LENGTH('dbo.Weigh_Chemical_Percentage', 'ChemicalType') IS NOT NULL
                               BEGIN
                                   SELECT CONVERT(DECIMAL(18, 4), ISNULL(Percentage, 0)) AS Percentage,
                                          ISNULL(Dcm, 3) AS Dcm,
                                          LTRIM(RTRIM(ISNULL(ChemicalType, ''))) AS ChemicalType
                                   FROM dbo.Weigh_Chemical_Percentage
                                   WHERE ISNULL(LTRIM(RTRIM(ChemicalType)), '') <> ''
                               END";
                var dt = new DataTable();
                using (var connection = new SqlConnection(connStr))
                using (SqlCommand cmd = new SqlCommand(sql, connection))
                {
                    await connection.OpenAsync();
                    await ReadTableAsync(cmd,dt);
                }

                foreach (DataRow r in dt.Rows)
                {
                    string chemType = Convert.ToString(r["ChemicalType"])?.Trim();
                    if (string.IsNullOrEmpty(chemType))
                        continue;

                    decimal.TryParse(Convert.ToString(r["Percentage"]), out decimal pct);
                    int dcm = 3;
                    if (int.TryParse(Convert.ToString(r["Dcm"]), out int parsedDcm))
                        dcm = Math.Max(0, Math.Min(6, parsedDcm));

                    // Bảng Weigh_Chemical_Percentage lưu dạng hệ số thập phân (vd: 0.1000 = 10%, 0.0002 = 0.02%) nên nhân 100 để ra %
                    map[chemType] = (pct * 100m, dcm);
                }

                lock(PercentageCacheGate)
                {
                    _cachedPercentageMap = map;
                    _cachedPercentageMapUtc = DateTime.UtcNow;
                    _cachedPercentageConnStr = connStr;
                }
            }
            catch(Exception ex)
            {
                WeighDiagnostics.Record("WC-CONFIG-PERCENT",null,"READ_CONFIG",0,ex.Message);
                throw new InvalidOperationException("[WC-CONFIG-PERCENT] Không đọc được cấu hình sai số cân. Đã dừng lượt scan; kiểm tra kết nối/cấu hình trước khi thử lại.\n"+ex.Message,ex);
            }

            return map;
        }

        public async Task<DataTable> Ds_TiLe()
        {
            DataTable dataTable = new DataTable();
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"IF COL_LENGTH('dbo.Weigh_Chemical_Percentage', 'ChemicalType') IS NOT NULL
                                   SELECT CONVERT(DECIMAL(18, 4), ISNULL(Percentage, 0)) AS Percentage,
                                          ISNULL(Dcm, 3) AS Dcm,
                                          LTRIM(RTRIM(ISNULL(ChemicalType, ''))) AS ChemicalType
                                   FROM dbo.Weigh_Chemical_Percentage
                               ELSE
                                   SELECT CONVERT(DECIMAL(18, 4), ISNULL(Percentage, 0)) AS Percentage
                                   FROM dbo.Weigh_Chemical_Percentage";
                using (SqlCommand cmd = new SqlCommand(sql, this.con))
                {
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }


                // dataTable =await DB.ConnectDB.FillDataTable(@"select convert( decimal(18,1), isnull(Percentage,0))Percentage from Weigh_Chemical_Percentage", DB.Database.EIP);
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456,-2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(Ds_Time)\n: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"(Ds_Time):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("(Ds_Time):\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        public async Task<DataTable> _Tong_Hoa_Chat(string Xuong, DateTime Ngay, string Thoi_Gian)
        {
            _summaryRecipe=null;
            string err = "_Tong_Hoa_Chat";
            DataTable dataTable = new DataTable();
            try
            {

                string sql = "";


                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.POL:
                        sql = $@"SET NOCOUNT ON;

                           DECLARE @ReportDate VARCHAR(20) = @ReportDates;
                        DECLARE @Factory    VARCHAR(20) = @Factorys;
                        DECLARE @ReportTime VARCHAR(20) = @ReportTimes;

                        IF OBJECT_ID('tempdb..#Temp_BaoBieu') IS NOT NULL DROP TABLE #Temp_BaoBieu;

                        SELECT 
                            ReportID, 
                            REPLACE(REPLACE(Stage, ' (CHINH)', ''), ' (PHU)', '') AS Stage, 
                            ReportTime, 
                            ReportDate, 
                            Factory
                        INTO #Temp_BaoBieu
                        FROM dbo.QIP_Chemical_report
                        WHERE ReportDate = @ReportDate
                          AND Factory    = @Factory
                          AND ReportTime = @ReportTime
                        GROUP BY ReportID, Stage, ReportTime, ReportDate, Factory;

						

                        -- Tổng hợp dữ liệu cân theo từng hóa chất
                        ;WITH WeighSummary AS (
                            SELECT 
                                we.ChemicalID,
                                we.ReportDate,
                                we.ReportTime,
                                we.Factory,
                                SUM(CASE WHEN UPPER(we.Unit) = 'G' THEN CONVERT(DECIMAL(18,3), ISNULL(we.Weight, 0) / 1000.0)
                                         ELSE CONVERT(DECIMAL(18,3), ISNULL(we.Weight, 0)) END) AS TotalWeight,
                                COUNT(DISTINCT CASE WHEN ISNULL(we.Weight, 0) > 0 THEN we.ChemicalID_S END) AS WeighedCount,
                                SUM(we.Percentage) AS AvgPercentage,
                                MAX(we.UserDate) AS MaxUserDate,
                                MAX(we.QrCode_Box) AS QrCode_Box,
                                -- Dùng STRING_AGG nếu SQL Server >= 2017 (hoặc giữ STUFF nếu dùng bản cũ)
                                STUFF((
                                    SELECT ';' + CAST(w2.Temp AS VARCHAR(50))
                                    FROM dbo.Weigh_Chemical w2
                                    WHERE w2.ChemicalID = we.ChemicalID
                                      AND w2.ReportDate = we.ReportDate
                                      AND w2.ReportTime = we.ReportTime
                                      AND w2.Factory    = we.Factory
                                      AND w2.Temp IS NOT NULL
                                    GROUP BY w2.Temp
                                    FOR XML PATH('')
                                ), 1, 1, '') AS Agg_Temp,
                                STUFF((
                                    SELECT ';' + CAST(w3.Humidity AS VARCHAR(50))
                                    FROM dbo.Weigh_Chemical w3
                                    WHERE w3.ChemicalID = we.ChemicalID
                                      AND w3.ReportDate = we.ReportDate
                                      AND w3.ReportTime = we.ReportTime
									  AND w3.Factory    = we.Factory
                                      AND w3.Humidity IS NOT NULL
                                    GROUP BY w3.Humidity
                                    FOR XML PATH('')
                                ), 1, 1, '') AS Agg_Humidity
                            FROM dbo.Weigh_Chemical we
                            WHERE we.ReportDate = @ReportDate
                              AND we.ReportTime = @ReportTime
                              AND we.Factory    = @Factory
                            GROUP BY we.ChemicalID, we.ReportDate, we.ReportTime, we.Factory
                        ),
                        ChemicalDetail AS (
                            SELECT 
                                d.ChemicalID,
                                COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS RawChemicalName,
                                d.XFL,
                                d.NormQty,
                                bb.Stage,
                                bb.ReportTime,
                                bb.ReportDate,
                                bb.Factory
                            FROM dbo.QIP_Chemical_report_detail d
                            INNER JOIN #Temp_BaoBieu bb 
                                ON d.ReportID = bb.ReportID
                            LEFT JOIN dbo.QIP_Chemical_List b 
                                ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
                            LEFT JOIN [dbo].[clzl] c 
                                ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
                            WHERE (d.ChemicalID LIKE 'W%' OR d.ChemicalID LIKE 'Q%')
                              AND NOT EXISTS (
                                  SELECT 1 FROM dbo.We_Chemical_Not_Weigh nw 
                                  WHERE nw.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
                              )
                        )
                        SELECT 
                            CAST(ROW_NUMBER() OVER(ORDER BY cd.ChemicalID) AS VARCHAR(10)) AS No,
                            cd.ChemicalID,
                            CAST(NULL AS VARCHAR(200)) AS ChemicalName,
                            CAST(REPLACE(LTRIM(RTRIM(cd.RawChemicalName)), NCHAR(8239), ' ') AS VARCHAR(200)) AS Name,
                            STUFF((
                                SELECT DISTINCT ', ' + CAST(REPLACE(LTRIM(RTRIM(sub.XFL)), NCHAR(8239), ' ') AS VARCHAR(50))
                                FROM ChemicalDetail sub
                                WHERE sub.ChemicalID = cd.ChemicalID
                                  AND ISNULL(sub.XFL, '') <> ''
                                FOR XML PATH('')
                            ), 1, 2, '') AS XFL,
                            cd.Stage, 
                            cd.ReportTime, 
                            cd.ReportDate, 
                            cd.Factory,CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0))) AS Total_DinhMuc,
                            CONVERT(DECIMAL(18, 3), ISNULL(ws.TotalWeight, 0)) AS Total_Weight,
                            CONVERT(DECIMAL(18, 3), ISNULL(ws.AvgPercentage, 0)) AS Total_Percentage,
                            CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0)) * (1.0 - ISNULL(ws.AvgPercentage, 0) / 100.0)) AS LowerLimit,
                            CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0)) * (1.0 + ISNULL(ws.AvgPercentage, 0) / 100.0)) AS UpperLimit,
                            CASE
                                WHEN ISNULL(ws.WeighedCount, 0) <= 0 THEN 0
                                WHEN ws.WeighedCount >= ISNULL((
                                    SELECT NULLIF(COUNT(DISTINCT g.CLBH_S), 0)
                                    FROM dbo.GLUES g
                                    WHERE g.CLBH COLLATE DATABASE_DEFAULT = cd.ChemicalID COLLATE DATABASE_DEFAULT
                                ), 1) THEN 1
                                ELSE 2
                            END AS Da_Can_Du,
                            ws.MaxUserDate AS UserDate,
                            ws.QrCode_Box,
                            ws.Agg_Temp AS Temp,
                            ws.Agg_Humidity AS Humidity
                        FROM ChemicalDetail cd
                        LEFT JOIN WeighSummary ws
                            ON ws.ChemicalID COLLATE DATABASE_DEFAULT = cd.ChemicalID COLLATE DATABASE_DEFAULT
                           AND ws.ReportDate = cd.ReportDate
                           AND ws.ReportTime COLLATE DATABASE_DEFAULT = cd.ReportTime COLLATE DATABASE_DEFAULT
                           AND ws.Factory    COLLATE DATABASE_DEFAULT = cd.Factory COLLATE DATABASE_DEFAULT
                        GROUP BY 
                            cd.ChemicalID,
                            cd.RawChemicalName,
                            cd.Stage, 
                            cd.ReportTime, 
                            cd.ReportDate, 
                            cd.Factory,
                            ws.TotalWeight, 
                            ws.WeighedCount,
                            ws.AvgPercentage, 
                            ws.MaxUserDate, 
                            ws.QrCode_Box, 
                            ws.Agg_Temp, 
                            ws.Agg_Humidity
                        ORDER BY CAST(ROW_NUMBER() OVER(ORDER BY cd.ChemicalID) AS INT);";
                        break;
                    case Info.Factory.LYY:
                    case Info.Factory.LHG:
                       

                        // New SQL 10/09
                        sql = $@"SET NOCOUNT ON;

                        DECLARE @ReportDate VARCHAR(20) = @ReportDates;
                        DECLARE @Factory    VARCHAR(20) = @Factorys;
                        DECLARE @ReportTime VARCHAR(20) = @ReportTimes;

                        IF OBJECT_ID('tempdb..#Temp_BaoBieu') IS NOT NULL DROP TABLE #Temp_BaoBieu;

                        SELECT 
                            ReportID, 
                            REPLACE(REPLACE(Stage, ' (CHINH)', ''), ' (PHU)', '') AS Stage, 
                            ReportTime, 
                            ReportDate, 
                            Factory
                        INTO #Temp_BaoBieu
                        FROM dbo.QIP_Chemical_report
                        WHERE ReportDate = @ReportDate
                          AND Factory    = @Factory
                          AND ReportTime = @ReportTime
                        GROUP BY ReportID, Stage, ReportTime, ReportDate, Factory;

                        -- Tổng hợp dữ liệu cân theo từng hóa chất
                        ;WITH WeighSummary AS (
                            SELECT 
                                we.ChemicalID,
                                we.ReportDate,
                                we.ReportTime,
                                we.Factory,
                                SUM(CASE WHEN UPPER(we.Unit) = 'G' THEN CONVERT(DECIMAL(18,3), ISNULL(we.Weight, 0) / 1000.0)
                                         ELSE CONVERT(DECIMAL(18,3), ISNULL(we.Weight, 0)) END) AS TotalWeight,
                                COUNT(DISTINCT CASE WHEN ISNULL(we.Weight, 0) > 0 THEN we.ChemicalID_S END) AS WeighedCount,
                                SUM(we.Percentage) AS AvgPercentage,
                                MAX(we.UserDate) AS MaxUserDate,
                                MAX(we.QrCode_Box) AS QrCode_Box,
                                -- Dùng STRING_AGG nếu SQL Server >= 2017 (hoặc giữ STUFF nếu dùng bản cũ)
                                STUFF((
                                    SELECT ';' + CAST(w2.Temp AS VARCHAR(50))
                                    FROM dbo.Weigh_Chemical w2
                                    WHERE w2.ChemicalID = we.ChemicalID
                                      AND w2.ReportDate = we.ReportDate
                                      AND w2.ReportTime = we.ReportTime
                                      AND w2.Factory    = we.Factory
                                      AND w2.Temp IS NOT NULL
                                    GROUP BY w2.Temp
                                    FOR XML PATH('')
                                ), 1, 1, '') AS Agg_Temp,
                                STUFF((
                                    SELECT ';' + CAST(w3.Humidity AS VARCHAR(50))
                                    FROM dbo.Weigh_Chemical w3
                                    WHERE w3.ChemicalID = we.ChemicalID
                                      AND w3.ReportDate = we.ReportDate
                                      AND w3.ReportTime = we.ReportTime
                                      AND w3.Factory    = we.Factory
                                      AND w3.Humidity IS NOT NULL
                                    GROUP BY w3.Humidity
                                    FOR XML PATH('')
                                ), 1, 1, '') AS Agg_Humidity
                            FROM dbo.Weigh_Chemical we
                            WHERE we.ReportDate = @ReportDate
                              AND we.ReportTime = @ReportTime
                              AND we.Factory    = @Factory
                            GROUP BY we.ChemicalID, we.ReportDate, we.ReportTime, we.Factory
                        ),
                        ChemicalDetail AS (
                            SELECT 
                                d.ChemicalID,
                                COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS RawChemicalName,
                                d.XFL,
                                d.NormQty,
                                bb.Stage,
                                bb.ReportTime,
                                bb.ReportDate,
                                bb.Factory
                            FROM dbo.QIP_Chemical_report_detail d
                            INNER JOIN #Temp_BaoBieu bb 
                                ON d.ReportID = bb.ReportID
                            LEFT JOIN dbo.QIP_Chemical_List b 
                                ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
                            LEFT JOIN [dbo].[clzl] c 
                                ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
                            WHERE d.ChemicalID LIKE 'WP%'
                              AND NOT EXISTS (
                                  SELECT 1 FROM dbo.We_Chemical_Not_Weigh nw 
                                  WHERE nw.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
                              )
                        )
                        SELECT 
                            CAST(ROW_NUMBER() OVER(ORDER BY cd.ChemicalID) AS VARCHAR(10)) AS No,
                            cd.ChemicalID,
                            CAST(NULL AS VARCHAR(200)) AS ChemicalName,
                            CAST(REPLACE(LTRIM(RTRIM(cd.RawChemicalName)), NCHAR(8239), ' ') AS VARCHAR(200)) AS Name,
                            STUFF((
                                SELECT DISTINCT ', ' + CAST(REPLACE(LTRIM(RTRIM(sub.XFL)), NCHAR(8239), ' ') AS VARCHAR(50))
                                FROM ChemicalDetail sub
                                WHERE sub.ChemicalID = cd.ChemicalID
                                  AND ISNULL(sub.XFL, '') <> ''
                                FOR XML PATH('')
                            ), 1, 2, '') AS XFL,
                            cd.Stage, 
                            cd.ReportTime, 
                            cd.ReportDate, 
                            cd.Factory,
                            CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0))) AS Total_DinhMuc,
                            CONVERT(DECIMAL(18, 3), ISNULL(ws.TotalWeight, 0)) AS Total_Weight,
                            CONVERT(DECIMAL(18, 3), ISNULL(ws.AvgPercentage, 0)) AS Total_Percentage,
                            CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0)) * (1.0 - ISNULL(ws.AvgPercentage, 0) / 100.0)) AS LowerLimit,
                            CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0)) * (1.0 + ISNULL(ws.AvgPercentage, 0) / 100.0)) AS UpperLimit,
                            CASE
                                WHEN ISNULL(ws.WeighedCount, 0) <= 0 THEN 0
                                WHEN ws.WeighedCount >= ISNULL((
                                    SELECT NULLIF(COUNT(DISTINCT g.CLBH_S), 0)
                                    FROM dbo.GLUES g
                                    WHERE g.CLBH COLLATE DATABASE_DEFAULT = cd.ChemicalID COLLATE DATABASE_DEFAULT
                                ), 1) THEN 1
                                ELSE 2
                            END AS Da_Can_Du,
                            ws.MaxUserDate AS UserDate,
                            ws.QrCode_Box,
                            ws.Agg_Temp AS Temp,
                            ws.Agg_Humidity AS Humidity
                        FROM ChemicalDetail cd
                        LEFT JOIN WeighSummary ws
                            ON ws.ChemicalID COLLATE DATABASE_DEFAULT = cd.ChemicalID COLLATE DATABASE_DEFAULT
                           AND ws.ReportDate = cd.ReportDate
                           AND ws.ReportTime COLLATE DATABASE_DEFAULT = cd.ReportTime COLLATE DATABASE_DEFAULT
                           AND ws.Factory    COLLATE DATABASE_DEFAULT = cd.Factory COLLATE DATABASE_DEFAULT
                        GROUP BY 
                            cd.ChemicalID,
                            cd.RawChemicalName,
                            cd.Stage, 
                            cd.ReportTime, 
                            cd.ReportDate, 
                            cd.Factory,
                            ws.TotalWeight, 
                            ws.WeighedCount,
                            ws.AvgPercentage, 
                            ws.MaxUserDate, 
                            ws.QrCode_Box, 
                            ws.Agg_Temp, 
                            ws.Agg_Humidity
                        ORDER BY CAST(ROW_NUMBER() OVER(ORDER BY cd.ChemicalID) AS INT);";
                        
                        break;
                    case Info.Factory.LYV:
                        sql = $@" DECLARE @ReportDate VARCHAR(20) = @ReportDates;
                        DECLARE @Factory    VARCHAR(20) = @Factorys;
                        DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
                                                        IF OBJECT_ID('tempdb..#Temp_BaoBieu') IS NOT NULL    
	                                                        BEGIN DROP TABLE #Temp_BaoBieu END 
                                                        SELECT ReportID ,REPLACE(REPLACE(Stage,' (CHINH)',''),' (PHU)','') Stage, ReportTime,ReportDate, Factory
                                                        INTO #Temp_BaoBieu
                                                        FROM QIP_Chemical_report 
                                                        WHERE 1=1 
                                                        AND ReportDate = @ReportDate AND Factory= @Factory 
                                                        AND ReportTime  = @ReportTime 
                                                        group by  ReportID ,Stage, ReportTime,ReportDate, Factory
                                                        --SELECT * FROM #Temp_BaoBieu
                                                        --------------------------------
	                                                        IF OBJECT_ID('tempdb..#Temp_Chemical') IS NOT NULL    
	                                                        BEGIN DROP TABLE #Temp_Chemical END  
	                                                        SELECT A.*,CASE WHEN ISNULL(ywpm ,'') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName 
	                                                        INTO #Temp_Chemical
	                                                        FROM (SELECT ReportID,DetailID,QIP_Chemical_report_detail.ChemicalID,ChemicalQty,DestroyQty,XFL,NormQty,Shipment,QIP_Chemical_2htimes.ChemicalID highlight--,MSL,MSL_CDC 
			                                                        FROM dbo.QIP_Chemical_report_detail 
			                                                        LEFT JOIN dbo.QIP_Chemical_2htimes 
			                                                        ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT
			                                                        WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieu)
		                                                            ) A 
	                                                        LEFT JOIN QIP_Chemical_List B ON A.ChemicalID  = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
	                                                        LEFT JOIN (SELECT cldh,ywpm 
				                                                        FROM clzl
				                                                        WHERE cldh COLLATE Chinese_Taiwan_Stroke_CI_AS  IN (SELECT ChemicalID COLLATE Chinese_Taiwan_Stroke_CI_AS  
								                                                        FROM QIP_Chemical_report_detail 
								                                                        WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieu) )
				                                                        ) C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                            WHERE left(a.ChemicalID,2) ='WP' 
                                                            AND A.ChemicalID NOT IN (select ChemicalID
						                                                            from We_Chemical_Not_Weigh
						                                                            group by ChemicalID)						                                                           	
	                                                        ORDER BY A.ChemicalID	
                                                         -------------------------------------------------------
                                                            IF OBJECT_ID('tempdb..#Temp_Chemical2') IS NOT NULL    
                                                                BEGIN DROP TABLE #Temp_Chemical2 END  
	                                                       select  CAST(ROW_NUMBER() OVER (ORDER BY chs.ChemicalID) AS VARCHAR(10)) AS No
		                                                            , chs.ChemicalID 
		                                                            , CAST(NULL AS VARCHAR(200)) AS ChemicalName
		                                                            , CAST( REPLACE(LTRIM(RTRIM(chs.ChemicalName)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT AS VARCHAR(200)) as  Name
		                                                            , CAST (REPLACE(LTRIM(RTRIM(chs.XFL)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT AS VARCHAR(200)) as XFL
		                                                            , bb.Stage,bb.ReportTime,bb.ReportDate, bb.Factory
		                                                            , convert(decimal(18,3), sum(isnull(chs.NormQty,0))) Total_DinhMuc
		                                                            , convert(decimal(18,3), isnull(wei.TotalWeight,0)) Total_Weight 
		                                                            , convert(decimal(18,3), isnull(wei.AvgPercentage,0)) Total_Percentage
                                                                    , CONVERT(decimal(18,3), SUM(ISNULL(chs.NormQty, 0)) * (1 - ISNULL(wei.AvgPercentage, 0) / 100.0)) AS LowerLimit
			                                                        , CONVERT(decimal(18,3), SUM(ISNULL(chs.NormQty, 0)) * (1 + ISNULL(wei.AvgPercentage, 0) / 100.0)) AS UpperLimit
                                                                    , CASE
                                                                        WHEN ISNULL(wei.WeighedCount, 0) <= 0 THEN 0
                                                                        WHEN wei.WeighedCount >= ISNULL((
                                                                            SELECT NULLIF(COUNT(DISTINCT g.CLBH_S), 0)
                                                                            FROM dbo.GLUES g
                                                                            WHERE g.CLBH COLLATE DATABASE_DEFAULT = chs.ChemicalID COLLATE DATABASE_DEFAULT
                                                                        ), 1) THEN 1
                                                                        ELSE 2 END AS Da_Can_Du
                                                                INTO  #Temp_Chemical2 
	                                                            from #Temp_Chemical chs 
	                                                            left join #Temp_BaoBieu bb on bb.ReportID = chs.ReportID
	                                                            left join (SELECT we.ChemicalID,we.ReportDate,we.ReportTime, we.Factory,
					                                                            SUM(CASE WHEN UPPER(we.Unit) = 'G' THEN convert(decimal(18,3),ISNULL(we.Weight, 0) / 1000.0000)
						                                                            ELSE convert(decimal(18,3),ISNULL(we.Weight, 0)) END) TotalWeight
                                                                            , COUNT(DISTINCT CASE WHEN ISNULL(we.Weight, 0) > 0 THEN we.ChemicalID_S END) AS WeighedCount
				                                                             --, SUM([Weight] * [Percentage]) / SUM([Weight])  AvgPercentage	
                                                                            , SUM(Percentage)	AvgPercentage	
				                                                            FROM Weigh_Chemical we
				                                                            GROUP BY we.ChemicalID, we.ReportDate, we.ReportTime, we.Factory)Wei 
				                                                            on Wei.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS = chs.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
				                                                            and  wei.ReportDate = bb.ReportDate 
				                                                            and wei.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS = bb.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS 
				                                                            and wei.Factory COLLATE SQL_Latin1_General_CP1_CI_AS = bb.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
	                                                            group by  chs.ChemicalID, REPLACE(LTRIM(RTRIM(chs.ChemicalName)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT , REPLACE(LTRIM(RTRIM(chs.XFL)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT  
	                                                            , bb.Stage,bb.ReportTime,bb.ReportDate, bb.Factory
	                                                            ,  wei.TotalWeight ,wei.WeighedCount ,wei.AvgPercentage
	                                                            order by ChemicalID
                                                           SELECT hc.*,  MAX(we.UserDate)UserDate ,we.QrCode_Box,
                                                                        STUFF((
                                                                            SELECT ';' + ISNULL(CAST(we2.Temp AS VARCHAR(250)), '')
                                                                            FROM (
                                                                                SELECT DISTINCT Temp
                                                                                FROM Weigh_Chemical
                                                                                WHERE ChemicalID = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                                  AND ReportDate = hc.ReportDate
                                                                                  AND ReportTime = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                                  AND Factory = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                            ) we2
                                                                            FOR XML PATH('')
                                                                        ), 1, 1, '') AS Temp,

                                                                          STUFF((
                                                                            SELECT ';' + ISNULL(CAST(we2.Humidity AS VARCHAR(250)), '')
                                                                            FROM (
                                                                                SELECT DISTINCT Humidity
                                                                                FROM Weigh_Chemical
                                                                                WHERE ChemicalID = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                                  AND ReportDate = hc.ReportDate
                                                                                  AND ReportTime = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                                  AND Factory = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                            ) we2
                                                                            FOR XML PATH('')
                                                                        ), 1, 1, '') AS Humidity
                                                            FROM #Temp_Chemical2 hc
                                                            LEFT JOIN Weigh_Chemical we  ON we.ChemicalID = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                    AND we.ReportDate = hc.ReportDate
                                                                    AND we.ReportTime = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                    AND we.Factory = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
                                                            GROUP BY hc.ChemicalID, hc.ChemicalName , hc.XFL 
                                                                , hc.Stage,hc.ReportTime,hc.ReportDate, hc.Factory, hc.No, hc.Name, hc.Total_DinhMuc, hc.Total_Weight, hc.Total_Percentage
                                                                , hc.LowerLimit, hc.UpperLimit, hc.Da_Can_Du ,we.QrCode_Box";
                        break;
                    case Info.Factory.LVL:
                        // sql = $@"declare @ReportDate varchar(20) = @ReportDates;
                        //                                 declare @Factory varchar(20)=@Factorys;
                        //                                 declare @ReportTime varchar(20)=@ReportTimes;
                        //                                 IF OBJECT_ID('tempdb..#Temp_BaoBieu') IS NOT NULL    
	                    //                                     BEGIN DROP TABLE #Temp_BaoBieu END 
                        //                                 SELECT ReportID,
                        //                                 CASE WHEN Factory='B1' AND Line LIKE 'B1-GCD%' THEN 'C+S' ELSE
                        //                                 REPLACE(REPLACE(Stage,' (CHINH)',''),' (PHU)','') END Stage,
                        //                                 ReportTime,ReportDate, Factory
                        //                                 INTO #Temp_BaoBieu
                        //                                 FROM QIP_Chemical_report 
                        //                                 WHERE 1=1 
                        //                                 AND ReportDate = @ReportDate AND Factory= @Factory 
                        //                                 AND ReportTime  = @ReportTime 
                        //                                 group by  ReportID ,Stage, ReportTime,ReportDate, Factory,line
                        //                                 --SELECT * FROM #Temp_BaoBieu
                        //                                 --------------------------------
	                    //                                     IF OBJECT_ID('tempdb..#Temp_Chemical') IS NOT NULL    
	                    //                                     BEGIN DROP TABLE #Temp_Chemical END  
	                    //                                     IF OBJECT_ID('tempdb..#Temp_ChemicalNames') IS NOT NULL DROP TABLE #Temp_ChemicalNames;
                        //                                     SELECT cldh, ywpm INTO #Temp_ChemicalNames
                        //                                     FROM clzl
                        //                                     WHERE cldh COLLATE Chinese_Taiwan_Stroke_CI_AS IN (
                        //                                         SELECT ChemicalID COLLATE Chinese_Taiwan_Stroke_CI_AS
                        //                                         FROM QIP_Chemical_report_detail
                        //                                         WHERE ReportID IN (SELECT ReportID FROM #Temp_BaoBieu));
                        //                                     SELECT A.*,CASE WHEN ISNULL(ywpm ,'') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName
	                    //                                     INTO #Temp_Chemical
	                    //                                     FROM (SELECT ReportID,DetailID,QIP_Chemical_report_detail.ChemicalID,ChemicalQty,DestroyQty,XFL,NormQty,Shipment,QIP_Chemical_2htimes.ChemicalID highlight,MSL,MSL_CDC 
			            //                                             FROM dbo.QIP_Chemical_report_detail 
			            //                                             LEFT JOIN dbo.QIP_Chemical_2htimes 
			            //                                             ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT
			            //                                             WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieu)
		                //                                             ) A 
	                    //                                     LEFT JOIN QIP_Chemical_List B ON A.ChemicalID  = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
	                    //                                     LEFT JOIN #Temp_ChemicalNames C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                     WHERE left(a.ChemicalID,2) ='WP' 
                        //                                     AND A.ChemicalID NOT IN (select ChemicalID
						//                                                             from We_Chemical_Not_Weigh
						//                                                             group by ChemicalID)						                                                           	
	                    //                                     ORDER BY A.ChemicalID	
                        //                                  -------------------------------------------------------
                        //                                     IF OBJECT_ID('tempdb..#Temp_Chemical2') IS NOT NULL    
                        //                                         BEGIN DROP TABLE #Temp_Chemical2 END  
	                    //                                    select  CAST(ROW_NUMBER() OVER (ORDER BY chs.ChemicalID) AS VARCHAR(10)) AS No
		                //                                             , chs.ChemicalID 
		                //                                             , CAST(NULL AS VARCHAR(200)) AS ChemicalName
		                //                                             , CAST( REPLACE(LTRIM(RTRIM(chs.ChemicalName)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT AS VARCHAR(200)) as  Name
		                //                                             , CAST (REPLACE(LTRIM(RTRIM(chs.XFL)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT AS VARCHAR(200)) as XFL
		                //                                             , bb.Stage,bb.ReportTime,bb.ReportDate, bb.Factory
		                //                                             , convert(decimal(18,3), sum(isnull(chs.NormQty,0))) Total_DinhMuc
		                //                                             , convert(decimal(18,3), isnull(wei.TotalWeight,0)) Total_Weight 
		                //                                             , convert(decimal(18,3), isnull(wei.AvgPercentage,0)) Total_Percentage
                        //                                             , CONVERT(decimal(18,3), SUM(ISNULL(chs.NormQty, 0)) * (1 - ISNULL(wei.AvgPercentage, 0) / 100.0)) AS LowerLimit
			            //                                             , CONVERT(decimal(18,3), SUM(ISNULL(chs.NormQty, 0)) * (1 + ISNULL(wei.AvgPercentage, 0) / 100.0)) AS UpperLimit
                        //                                             , CASE
                        //                                                 WHEN ISNULL(wei.WeighedCount, 0) <= 0 THEN 0
                        //                                                 WHEN wei.WeighedCount >= ISNULL((
                        //                                                     SELECT NULLIF(COUNT(DISTINCT g.CLBH_S), 0)
                        //                                                     FROM dbo.GLUES g
                        //                                                     WHERE g.CLBH COLLATE DATABASE_DEFAULT = chs.ChemicalID COLLATE DATABASE_DEFAULT
                        //                                                 ), 1) THEN 1
                        //                                                 ELSE 2 END AS Da_Can_Du
                        //                                         INTO  #Temp_Chemical2 
	                    //                                         from #Temp_Chemical chs 
	                    //                                         left join #Temp_BaoBieu bb on bb.ReportID = chs.ReportID
	                    //                                         left join (SELECT we.ChemicalID,we.ReportDate,we.ReportTime, we.Factory,
					    //                                                         SUM(CASE WHEN UPPER(we.Unit) = 'G' THEN convert(decimal(18,3),ISNULL(we.Weight, 0) / 1000.0000)
						//                                                             ELSE convert(decimal(18,3),ISNULL(we.Weight, 0)) END) TotalWeight
                        //                                                     , COUNT(DISTINCT CASE WHEN ISNULL(we.Weight, 0) > 0 THEN we.ChemicalID_S END) AS WeighedCount
				        //                                                      --, SUM([Weight] * [Percentage]) / SUM([Weight])  AvgPercentage	
                        //                                                     , SUM(Percentage)	AvgPercentage	
				        //                                                     FROM Weigh_Chemical we
				        //                                                     GROUP BY we.ChemicalID, we.ReportDate, we.ReportTime, we.Factory)Wei 
				        //                                                     on Wei.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS = chs.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
				        //                                                     and  wei.ReportDate = bb.ReportDate 
				        //                                                     and wei.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS = bb.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS 
				        //                                                     and wei.Factory COLLATE SQL_Latin1_General_CP1_CI_AS = bb.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
	                    //                                         group by  chs.ChemicalID, REPLACE(LTRIM(RTRIM(chs.ChemicalName)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT , REPLACE(LTRIM(RTRIM(chs.XFL)), NCHAR(8239), ' ') COLLATE DATABASE_DEFAULT  
	                    //                                         , bb.Stage,bb.ReportTime,bb.ReportDate, bb.Factory
	                    //                                         ,  wei.TotalWeight ,wei.WeighedCount ,wei.AvgPercentage
	                    //                                         order by ChemicalID
                        //                                    SELECT hc.*,  MAX(we.UserDate)UserDate ,we.QrCode_Box,
                        //                                                 STUFF((
                        //                                                     SELECT ';' + ISNULL(CAST(we2.Temp AS VARCHAR(250)), '')
                        //                                                     FROM (
                        //                                                         SELECT DISTINCT Temp
                        //                                                         FROM Weigh_Chemical
                        //                                                         WHERE ChemicalID = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                                           AND ReportDate = hc.ReportDate
                        //                                                           AND ReportTime = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                                           AND Factory = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                                     ) we2
                        //                                                     FOR XML PATH('')
                        //                                                 ), 1, 1, '') AS Temp,

                        //                                                   STUFF((
                        //                                                     SELECT ';' + ISNULL(CAST(we2.Humidity AS VARCHAR(250)), '')
                        //                                                     FROM (
                        //                                                         SELECT DISTINCT Humidity
                        //                                                         FROM Weigh_Chemical
                        //                                                         WHERE ChemicalID = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                                           AND ReportDate = hc.ReportDate
                        //                                                           AND ReportTime = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                                           AND Factory = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                                     ) we2
                        //                                                     FOR XML PATH('')
                        //                                                 ), 1, 1, '') AS Humidity
                        //                                     FROM #Temp_Chemical2 hc
                        //                                     LEFT JOIN Weigh_Chemical we  ON we.ChemicalID = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                             AND we.ReportDate = hc.ReportDate
                        //                                             AND we.ReportTime = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                             AND we.Factory = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
                        //                                     GROUP BY hc.ChemicalID, hc.ChemicalName , hc.XFL 
                        //                                         , hc.Stage,hc.ReportTime,hc.ReportDate, hc.Factory, hc.No, hc.Name, hc.Total_DinhMuc, hc.Total_Weight, hc.Total_Percentage
                        //                                         , hc.LowerLimit, hc.UpperLimit, hc.Da_Can_Du ,we.QrCode_Box";
                       
                       sql=$@"declare @ReportDate varchar(20) = @ReportDates;
                                                         declare @Factory varchar(20)=@Factorys;
                                                         declare @ReportTime varchar(20)=@ReportTimes;

------------------------------------------------------------
-- 1. Báo biểu
------------------------------------------------------------
IF OBJECT_ID('tempdb..#Temp_BaoBieu') IS NOT NULL
    DROP TABLE #Temp_BaoBieu;

SELECT
    ReportID,
    CASE
        WHEN Factory = 'B1' AND Line LIKE 'B1-GCD%'
            THEN 'C+S'
        ELSE REPLACE(REPLACE(Stage, ' (CHINH)', ''), ' (PHU)', '')
    END AS Stage,
    ReportTime,
    ReportDate,
    Factory
INTO #Temp_BaoBieu
FROM QIP_Chemical_report
WHERE ReportDate = @ReportDate
  AND Factory = @Factory
  AND ReportTime = @ReportTime
GROUP BY
    ReportID,
    Stage,
    ReportTime,
    ReportDate,
    Factory,
    Line;

------------------------------------------------------------
-- 2. Chi tiết hóa chất
------------------------------------------------------------
IF OBJECT_ID('tempdb..#Temp_Chemical') IS NOT NULL
    DROP TABLE #Temp_Chemical;

SELECT
    A.*,
    CASE
        WHEN ISNULL(C.ywpm, '') <> ''
            THEN C.ywpm
        ELSE B.ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS
    END AS ChemicalName
INTO #Temp_Chemical
FROM
(
    SELECT
        d.ReportID,
        d.DetailID,
        d.ChemicalID,
        d.ChemicalQty,
        d.DestroyQty,
        d.XFL,
        d.NormQty,
        d.Shipment,
        h.ChemicalID AS highlight,
        d.MSL,
        d.MSL_CDC
    FROM dbo.QIP_Chemical_report_detail d
    LEFT JOIN dbo.QIP_Chemical_2htimes h
        ON h.ChemicalID COLLATE DATABASE_DEFAULT
         = d.ChemicalID COLLATE DATABASE_DEFAULT
    WHERE d.ReportID IN
    (
        SELECT ReportID
        FROM #Temp_BaoBieu
    )
) A
LEFT JOIN QIP_Chemical_List B
    ON A.ChemicalID
     = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
LEFT JOIN
(
    SELECT
        cldh,
        ywpm
    FROM clzl
    WHERE cldh COLLATE Chinese_Taiwan_Stroke_CI_AS IN
    (
        SELECT ChemicalID COLLATE Chinese_Taiwan_Stroke_CI_AS
        FROM QIP_Chemical_report_detail
        WHERE ReportID IN
        (
            SELECT ReportID
            FROM #Temp_BaoBieu
        )
    )
) C
    ON C.cldh
     = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
WHERE LEFT(A.ChemicalID, 2) = 'WP'
  AND A.ChemicalID NOT IN
  (
      SELECT ChemicalID
      FROM We_Chemical_Not_Weigh
      GROUP BY ChemicalID
  );

------------------------------------------------------------
-- 3. Tổng định mức
--    Chỉ B1: chuẩn hóa O -> C trước khi SUM/GROUP BY.
--    Xưởng khác: giữ khóa XFL ban đầu.
------------------------------------------------------------
IF OBJECT_ID('tempdb..#Temp_Chemical2') IS NOT NULL
    DROP TABLE #Temp_Chemical2;

SELECT
    CAST(
        ROW_NUMBER() OVER (ORDER BY chs.ChemicalID)
        AS VARCHAR(10)
    ) AS [No],

    chs.ChemicalID,
    CAST(NULL AS VARCHAR(200)) AS ChemicalName,
    CAST(clean.CleanName AS VARCHAR(200)) AS [Name],
    CAST(grp.GroupXFL AS VARCHAR(200)) AS XFL,

    bb.Stage,
    bb.ReportTime,
    bb.ReportDate,
    bb.Factory,

    CONVERT(
        DECIMAL(18,3),
        SUM(ISNULL(chs.NormQty, 0))
    ) AS Total_DinhMuc,

    CONVERT(
        DECIMAL(18,3),
        ISNULL(wei.TotalWeight, 0)
    ) AS Total_Weight,

    CONVERT(
        DECIMAL(18,3),
        ISNULL(wei.AvgPercentage, 0)
    ) AS Total_Percentage,

    CONVERT(
        DECIMAL(18,3),
        SUM(ISNULL(chs.NormQty, 0))
        * (1 - ISNULL(wei.AvgPercentage, 0) / 100.0)
    ) AS LowerLimit,

    CONVERT(
        DECIMAL(18,3),
        SUM(ISNULL(chs.NormQty, 0))
        * (1 + ISNULL(wei.AvgPercentage, 0) / 100.0)
    ) AS UpperLimit,

    CASE
        WHEN ISNULL(wei.WeighedCount, 0) <= 0 THEN 0
        WHEN wei.WeighedCount >= ISNULL(
        (
            SELECT NULLIF(COUNT(DISTINCT g.CLBH_S), 0)
            FROM dbo.GLUES g
            WHERE g.CLBH COLLATE DATABASE_DEFAULT
                = chs.ChemicalID COLLATE DATABASE_DEFAULT
        ), 1) THEN 1
        ELSE 2
    END AS Da_Can_Du

INTO #Temp_Chemical2
FROM #Temp_Chemical chs
LEFT JOIN #Temp_BaoBieu bb
    ON bb.ReportID = chs.ReportID
LEFT JOIN
(
    SELECT
        we.ChemicalID,
        we.ReportDate,
        we.ReportTime,
        we.Factory,

        SUM(
            CASE
                WHEN UPPER(we.Unit) = 'G'
                    THEN CONVERT(
                        DECIMAL(18,3),
                        ISNULL(we.Weight, 0) / 1000.0000
                    )
                ELSE CONVERT(
                    DECIMAL(18,3),
                    ISNULL(we.Weight, 0)
                )
            END
        ) AS TotalWeight,

        COUNT(DISTINCT
            CASE
                WHEN ISNULL(we.Weight, 0) > 0
                    THEN we.ChemicalID_S
            END
        ) AS WeighedCount,

        SUM(we.Percentage) AS AvgPercentage

    FROM Weigh_Chemical we
    GROUP BY
        we.ChemicalID,
        we.ReportDate,
        we.ReportTime,
        we.Factory
) wei
    ON wei.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
     = chs.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
   AND wei.ReportDate = bb.ReportDate
   AND wei.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
     = bb.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
   AND wei.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
     = bb.Factory COLLATE SQL_Latin1_General_CP1_CI_AS

CROSS APPLY
(
    SELECT
        REPLACE(
            LTRIM(RTRIM(chs.ChemicalName)),
            NCHAR(8239),
            ' '
        ) COLLATE DATABASE_DEFAULT AS CleanName,

        REPLACE(
            LTRIM(RTRIM(chs.XFL)),
            NCHAR(8239),
            ' '
        ) COLLATE DATABASE_DEFAULT AS CleanXFL
) clean

CROSS APPLY
(
    SELECT
        CASE
            WHEN bb.Factory = 'B1'
             AND clean.CleanXFL = 'O'
                THEN 'C'
            ELSE clean.CleanXFL
        END AS GroupXFL
) grp

GROUP BY
    chs.ChemicalID,
    clean.CleanName,
    grp.GroupXFL,
    bb.Stage,
    bb.ReportTime,
    bb.ReportDate,
    bb.Factory,
    wei.TotalWeight,
    wei.WeighedCount,
    wei.AvgPercentage;

------------------------------------------------------------
-- 4. Kết quả
------------------------------------------------------------
SELECT
    hc.[No],
    hc.ChemicalID,
    hc.ChemicalName,
    hc.[Name],

    -- Giữ quy tắc hiển thị của SQL gốc.
    CASE
        WHEN hc.XFL = 'O' THEN 'C'
        ELSE hc.XFL
    END AS Xfl,

    hc.Stage,
    hc.ReportTime,
    hc.ReportDate,
    hc.Factory,
    hc.Total_DinhMuc,
    hc.Total_Weight,
    hc.Total_Percentage,
    hc.LowerLimit,
    hc.UpperLimit,
    hc.Da_Can_Du,

    MAX(we.UserDate) AS UserDate,
    we.QrCode_Box,

    STUFF(
    (
        SELECT ';' + ISNULL(CAST(we2.Temp AS VARCHAR(250)), '')
        FROM
        (
            SELECT DISTINCT Temp
            FROM Weigh_Chemical
            WHERE ChemicalID
                    = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
              AND ReportDate = hc.ReportDate
              AND ReportTime
                    = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
              AND Factory
                    = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
        ) we2
        FOR XML PATH('')
    ), 1, 1, '') AS Temp,

    STUFF(
    (
        SELECT ';' + ISNULL(CAST(we2.Humidity AS VARCHAR(250)), '')
        FROM
        (
            SELECT DISTINCT Humidity
            FROM Weigh_Chemical
            WHERE ChemicalID
                    = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
              AND ReportDate = hc.ReportDate
              AND ReportTime
                    = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
              AND Factory
                    = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS
        ) we2
        FOR XML PATH('')
    ), 1, 1, '') AS Humidity

FROM #Temp_Chemical2 hc
LEFT JOIN Weigh_Chemical we
    ON we.ChemicalID
     = hc.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
   AND we.ReportDate = hc.ReportDate
   AND we.ReportTime
     = hc.ReportTime COLLATE SQL_Latin1_General_CP1_CI_AS
   AND we.Factory
     = hc.Factory COLLATE SQL_Latin1_General_CP1_CI_AS

GROUP BY
    hc.[No],
    hc.ChemicalID,
    hc.ChemicalName,
    hc.[Name],
    CASE WHEN hc.XFL = 'O' THEN 'C' ELSE hc.XFL END,
    hc.Stage,
    hc.ReportTime,
    hc.ReportDate,
    hc.Factory,
    hc.Total_DinhMuc,
    hc.Total_Weight,
    hc.Total_Percentage,
    hc.LowerLimit,
    hc.UpperLimit,
    hc.Da_Can_Du,
    we.QrCode_Box

ORDER BY CONVERT(INT, hc.[No]); "   ;
                       
                        break;
                    case Info.Factory.JAZ:
                        break;
                    case
                    Info.Factory.JZS:
                        
                        sql = $@"DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory    VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
IF OBJECT_ID('tempdb..#Temp_BaoBieu') IS NOT NULL DROP TABLE #Temp_BaoBieu;

SELECT 
    ReportID, 
    REPLACE(REPLACE(Stage, ' (CHINH)', ''), ' (PHU)', '') AS Stage, 
    ReportTime, 
    ReportDate, 
    Factory
INTO #Temp_BaoBieu
FROM dbo.QIP_Chemical_report
WHERE ReportDate = @ReportDate
  AND Factory    = @Factory
  AND ReportTime = @ReportTime
GROUP BY ReportID, Stage, ReportTime, ReportDate, Factory;

-- Tổng hợp dữ liệu cân theo từng hóa chất
;WITH WeighSummary AS (
    SELECT 
        we.ChemicalID,
        we.ReportDate,
        we.ReportTime,
        we.Factory,
        SUM(CASE WHEN UPPER(we.Unit) = 'G' THEN CONVERT(DECIMAL(18,3), ISNULL(we.Weight, 0) / 1000.0)
                 ELSE CONVERT(DECIMAL(18,3), ISNULL(we.Weight, 0)) END) AS TotalWeight,
        COUNT(DISTINCT CASE WHEN ISNULL(we.Weight, 0) > 0 THEN we.ChemicalID_S END) AS WeighedCount,
        SUM(we.Percentage) AS AvgPercentage,
        MAX(we.UserDate) AS MaxUserDate,
        MAX(we.QrCode_Box) AS QrCode_Box,
        STUFF((
            SELECT ';' + CAST(w2.Temp AS VARCHAR(50))
            FROM dbo.Weigh_Chemical w2
            WHERE w2.ChemicalID = we.ChemicalID
              AND w2.ReportDate = we.ReportDate
              AND w2.ReportTime = we.ReportTime
              AND w2.Factory    = we.Factory
              AND w2.Temp IS NOT NULL
            GROUP BY w2.Temp
            FOR XML PATH('')
        ), 1, 1, '') AS Agg_Temp,
        STUFF((
            SELECT ';' + CAST(w3.Humidity AS VARCHAR(50))
            FROM dbo.Weigh_Chemical w3
            WHERE w3.ChemicalID = we.ChemicalID
              AND w3.ReportDate = we.ReportDate
              AND w3.ReportTime = we.ReportTime
              AND w3.Factory    = we.Factory
              AND w3.Humidity IS NOT NULL
            GROUP BY w3.Humidity
            FOR XML PATH('')
        ), 1, 1, '') AS Agg_Humidity
    FROM dbo.Weigh_Chemical we
    WHERE we.ReportDate = @ReportDate
      AND we.ReportTime = @ReportTime
      AND we.Factory    = @Factory
    GROUP BY we.ChemicalID, we.ReportDate, we.ReportTime, we.Factory
),
ChemicalDetail AS (
    SELECT 
        d.ChemicalID,
        COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS RawChemicalName,
        d.XFL,
        d.NormQty,
        bb.Stage,
        bb.ReportTime,
        bb.ReportDate,
        bb.Factory
    FROM dbo.QIP_Chemical_report_detail d
    INNER JOIN #Temp_BaoBieu bb 
        ON d.ReportID = bb.ReportID
    LEFT JOIN dbo.QIP_Chemical_List b 
        ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
    LEFT JOIN [clzl] c 
        ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
    WHERE d.ChemicalID LIKE 'WP%'
      AND NOT EXISTS (
          SELECT 1 FROM dbo.We_Chemical_Not_Weigh nw 
          WHERE nw.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
      )
)
SELECT 
    CAST(ROW_NUMBER() OVER(ORDER BY cd.ChemicalID) AS VARCHAR(10)) AS No,
    cd.ChemicalID,
    CAST(NULL AS VARCHAR(200)) AS ChemicalName,
    CAST(REPLACE(LTRIM(RTRIM(cd.RawChemicalName)), NCHAR(8239), ' ') AS VARCHAR(200)) AS Name,
    STUFF((
        SELECT DISTINCT ', ' + CAST(REPLACE(LTRIM(RTRIM(sub.XFL)), NCHAR(8239), ' ') AS VARCHAR(50))
        FROM ChemicalDetail sub
        WHERE sub.ChemicalID = cd.ChemicalID
          AND ISNULL(sub.XFL, '') <> ''
        FOR XML PATH('')
    ), 1, 2, '') AS XFL,
    cd.Stage, 
    cd.ReportTime, 
    cd.ReportDate, 
    cd.Factory,
    CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0))) AS Total_DinhMuc,
    CONVERT(DECIMAL(18, 3), ISNULL(ws.TotalWeight, 0)) AS Total_Weight,
    CONVERT(DECIMAL(18, 3), ISNULL(ws.AvgPercentage, 0)) AS Total_Percentage,
    CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0)) * (1.0 - ISNULL(ws.AvgPercentage, 0) / 100.0)) AS LowerLimit,
    CONVERT(DECIMAL(18, 3), SUM(ISNULL(cd.NormQty, 0)) * (1.0 + ISNULL(ws.AvgPercentage, 0) / 100.0)) AS UpperLimit,
    CASE 
        WHEN ISNULL(ws.WeighedCount, 0) <= 0 THEN 0
        WHEN ws.WeighedCount >= ISNULL((
            SELECT NULLIF(COUNT(DISTINCT g.CLBH_S), 0)
            FROM [dbo].[GLUES] g
            WHERE g.CLBH COLLATE DATABASE_DEFAULT = cd.ChemicalID COLLATE DATABASE_DEFAULT
        ), 1) THEN 1
        ELSE 2 
    END AS Da_Can_Du,
    ws.MaxUserDate AS UserDate,
    ws.QrCode_Box,
    ws.Agg_Temp AS Temp,
    ws.Agg_Humidity AS Humidity
FROM ChemicalDetail cd
LEFT JOIN WeighSummary ws
    ON ws.ChemicalID COLLATE DATABASE_DEFAULT = cd.ChemicalID COLLATE DATABASE_DEFAULT
   AND ws.ReportDate = cd.ReportDate
   AND ws.ReportTime COLLATE DATABASE_DEFAULT = cd.ReportTime COLLATE DATABASE_DEFAULT
   AND ws.Factory    COLLATE DATABASE_DEFAULT = cd.Factory COLLATE DATABASE_DEFAULT
GROUP BY 
    cd.ChemicalID,
    cd.RawChemicalName,
    cd.Stage, 
    cd.ReportTime, 
    cd.ReportDate, 
    cd.Factory,
    ws.TotalWeight, 
    ws.WeighedCount,
    ws.AvgPercentage, 
    ws.MaxUserDate, 
    ws.QrCode_Box, 
    ws.Agg_Temp, 
    ws.Agg_Humidity
ORDER BY CAST(ROW_NUMBER() OVER(ORDER BY cd.ChemicalID) AS INT);";
                        break;

               
                                                
                    default:
                        break;
                }





                await OpenConnect(con);

                sql = await PrepareWeighModeSqlAsync(sql);
                string[] formulaIds=null;
                if(Info.CurrentFactory==Info.Factory.LVL)
                {
                    using(var idsCommand=new SqlCommand("SELECT DISTINCT d.ChemicalID FROM dbo.QIP_Chemical_report r JOIN dbo.QIP_Chemical_report_detail d ON d.ReportID=r.ReportID WHERE r.ReportDate=@Date AND r.Factory=@Factory AND r.ReportTime=@Time",con))
                    {
                        idsCommand.Parameters.AddWithValue("@Date",Ngay.Date);idsCommand.Parameters.AddWithValue("@Factory",Xuong);idsCommand.Parameters.AddWithValue("@Time",Thoi_Gian);
                        var ids=new DataTable();await ReadTableAsync(idsCommand,ids).ConfigureAwait(false);
                        formulaIds=ids.Rows.Cast<DataRow>().Where(r=>r[0]!=DBNull.Value).Select(r=>Convert.ToString(r[0]).Trim()).Where(v=>v.Length>0).ToArray();
                    }
                }
                _summaryRecipe=Info.CurrentFactory==Info.Factory.LVL?new DataTable():null;
                using (SqlCommand cmd = new SqlCommand(RouteSummaryFormulaSources(sql,formulaIds)+(_summaryRecipe==null?"":"; SELECT LTRIM(RTRIM(CLBH)) CLBH,LTRIM(RTRIM(CLBH_S)) CLBH_S,ISNULL(ZhPercent,0) ZhPercent FROM #WCRecipe;"), this.con))
                {
                    cmd.Parameters.AddWithValue("@ReportDates", Ngay.Date);
                    cmd.Parameters.AddWithValue("@Factorys", Xuong);
                    cmd.Parameters.AddWithValue("@ReportTimes", Thoi_Gian);
                    await ReadTablesAsync(cmd, dataTable,_summaryRecipe).ConfigureAwait(false);
                }

                if(formulaIds!=null&&dataTable.Rows.Cast<DataRow>().Any(r=>!formulaIds.Contains(Convert.ToString(r["ChemicalID"]).Trim(),StringComparer.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("[WC-LOAD-PLAN-CHANGED] Danh sách kế hoạch vừa thay đổi trong lúc tải. Vui lòng tải lại; chưa áp dụng dữ liệu thiếu công thức.");
                await ExpandTareBatchesInSummaryAsync(dataTable, Xuong, Ngay, Thoi_Gian);
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"({err}): {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"({err}):\n{ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}:\n" + ex.Message + "");
            }
            finally
            {
                _summaryRecipe=null;
                if (con.State == ConnectionState.Open) con.Close();
            }
            return dataTable;
        }

        private static bool? _cachedHasBatchNo;
        private static DateTime _cachedHasBatchNoUtc = DateTime.MinValue;
        private static string _cachedBatchNoConnStr;
        private static string _cachedBatchColumn;
        private static Dictionary<string, (decimal KlTinh, decimal KlCaBaoBi)> _cachedTareMap;
        private static DateTime _cachedTareMapUtc = DateTime.MinValue;
        private static string _cachedTareConnStr;

        internal static string GetBatchColumnName()
        {
            // LVL retains its legacy physical column; grids continue using the BatchNo alias.
            return Info.CurrentFactory == Info.Factory.LVL ? "SplitBatchNo" : "BatchNo";
        }

        private async Task EnsureSplitBatchKeyAsync(int batchNo, bool hasBatchNo)
        {
            if (batchNo <= 1) return;
            string column = GetBatchColumnName();
            if (!hasBatchNo)
                throw new InvalidOperationException($"Không thể lưu mẻ {batchNo}: dữ liệu chưa có cột {column}. Vui lòng báo IT cập nhật cấu hình tách mẻ.");

            // An ID/identity key is valid. Only a unique key made entirely from the
            // old business fields prevents storing the same chemical in another batch.
            using (var cmd = new SqlCommand(@"SELECT TOP (1) i.name
                FROM sys.indexes i
                WHERE i.object_id = OBJECT_ID('dbo.Weigh_Chemical')
                  AND i.is_unique = 1 AND i.is_disabled = 0 AND i.is_hypothetical = 0
                  AND EXISTS (SELECT 1 FROM sys.index_columns ic
                              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0)
                  AND NOT EXISTS (
                      SELECT 1 FROM sys.index_columns ic
                      JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                      WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0
                        AND c.name NOT IN ('ReportDate','ReportTime','Factory','Stage','ChemicalID','ChemicalID_S'))", con))
            {
                object key = await cmd.ExecuteScalarAsync();
                if (key != null && key != DBNull.Value)
                    throw new InvalidOperationException($"Không thể lưu mẻ {batchNo}: khóa {key} chưa phân biệt số mẻ ({column}). Vui lòng báo IT cập nhật khóa lưu mẻ; dữ liệu mẻ trước vẫn được giữ nguyên.");
            }
        }

        private async Task<bool> HasBatchNoColumnAsync()
        {
            string connStr = this.con?.ConnectionString ?? string.Empty;
            string batchColumn = GetBatchColumnName();
            if (_cachedHasBatchNo.HasValue &&
                string.Equals(_cachedBatchColumn, batchColumn, StringComparison.Ordinal) &&
                string.Equals(_cachedBatchNoConnStr, connStr, StringComparison.OrdinalIgnoreCase) &&
                (_cachedHasBatchNo.Value || (DateTime.UtcNow - _cachedHasBatchNoUtc).TotalSeconds < 60))
            {
                return _cachedHasBatchNo.Value;
            }

            try
            {
                await OpenConnect(this.con);
                using (SqlCommand cmd = new SqlCommand("SELECT CASE WHEN COL_LENGTH('dbo.Weigh_Chemical', @BatchColumn) IS NOT NULL THEN 1 ELSE 0 END", this.con))
                {
                    cmd.Parameters.AddWithValue("@BatchColumn", batchColumn);
                    object result = await cmd.ExecuteScalarAsync();
                    bool exists = result != null && Convert.ToInt32(result) == 1;
                    _cachedHasBatchNo = exists;
                    _cachedHasBatchNoUtc = DateTime.UtcNow;
                    _cachedBatchNoConnStr = connStr;
                    _cachedBatchColumn = batchColumn;
                    return exists;
                }
            }
            catch
            {
                return false;
            }
        }

        private async Task<Dictionary<string, (decimal KlTinh, decimal KlCaBaoBi)>> GetTareConfigMapAsync()
        {
            string connStr = this.con?.ConnectionString ?? string.Empty;
            if (_cachedTareMap != null &&
                string.Equals(_cachedTareConnStr, connStr, StringComparison.OrdinalIgnoreCase) &&
                (DateTime.UtcNow - _cachedTareMapUtc).TotalSeconds < 60)
            {
                return _cachedTareMap;
            }

            var map = new Dictionary<string, (decimal KlTinh, decimal KlCaBaoBi)>(StringComparer.OrdinalIgnoreCase);
            await OpenConnect(this.con);
            var tareTable = new DataTable();
            using (SqlCommand cmd = new SqlCommand(
                "IF OBJECT_ID('dbo.Weigh_Chemical_Tru_Bi', 'U') IS NOT NULL " +
                "SELECT LTRIM(RTRIM(CLBH_S)) AS CLBH_S, ISNULL(KhoiLuongTinh, 0) AS KhoiLuongTinh, ISNULL(KhoiLuongCaBaoBi, 0) AS KhoiLuongCaBaoBi " +
                "FROM dbo.Weigh_Chemical_Tru_Bi WHERE ISNULL(KhoiLuongTinh, 0) > 0", this.con))
            await ReadTableAsync(cmd, tareTable).ConfigureAwait(false);

            foreach (DataRow r in tareTable.Rows)
            {
                string id = Convert.ToString(r["CLBH_S"])?.Trim();
                if (!string.IsNullOrEmpty(id) &&
                    decimal.TryParse(Convert.ToString(r["KhoiLuongTinh"]), out decimal klTinh) && klTinh > 0m)
                {
                    decimal.TryParse(Convert.ToString(r["KhoiLuongCaBaoBi"]), out decimal klCaBaoBi);
                    map[id] = (klTinh, klCaBaoBi);
                }
            }

            _cachedTareMap = map;
            _cachedTareMapUtc = DateTime.UtcNow;
            _cachedTareConnStr = connStr;
            return map;
        }

        private static string AppendBatchNoFilterToWl(string sql, bool hasBatchNo)
        {
            if (!hasBatchNo || string.IsNullOrEmpty(sql))
                return sql;

            return System.Text.RegularExpressions.Regex.Replace(
                sql,
                @"(?i)(LEFT\s+JOIN\s+(?:dbo\.)?Weigh_Chemical\s+wl\b[\s\S]*?\bwl\.Factory\s*=\s*@Factory(?:\s+and\s+wl\.ChemicalID\s*=\s*@ChemicalID)?)",
                $"$1 AND ISNULL(wl.[{GetBatchColumnName()}], 1) = @BatchNo");
        }

        internal async Task ExpandTareBatchesInSummaryAsync(DataTable dataTable, string xuong, DateTime ngay, string thoiGian, int batchOffset=0)
        {
            if (dataTable == null)
                return;

            if (!dataTable.Columns.Contains("BatchNo"))
                dataTable.Columns.Add("BatchNo", typeof(int));
            if (!dataTable.Columns.Contains("BatchLabel"))
                dataTable.Columns.Add("BatchLabel", typeof(string));
            if (!dataTable.Columns.Contains("IsFullBatch"))
                dataTable.Columns.Add("IsFullBatch", typeof(bool));

            foreach (DataRow row in dataTable.Rows)
            {
                row["BatchNo"] = 1+batchOffset;
                row["BatchLabel"] = string.Empty;
                row["IsFullBatch"] = false;
            }

            if (dataTable.Rows.Count == 0)
                return;

            await OpenConnect(this.con);

            bool hasBatchNoCol = await HasBatchNoColumnAsync();

            // Kiểm tra bảng Weigh_Chemical_Tru_Bi có tồn tại và có dữ liệu không
            var tareMap = await GetTareConfigMapAsync();
            if (tareMap.Count == 0)
                return;

            var tareLimits = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in tareMap)
            {
                if (kv.Value.KlTinh > 0m)
                    tareLimits[kv.Key] = kv.Value.KlTinh;
            }

            if (tareLimits.Count == 0)
                return;

            // Lấy định mức % từ GLUES
            var gluesTableData = _summaryRecipe ?? new DataTable();
            if(_summaryRecipe==null)
                using (SqlCommand cmd = new SqlCommand(
                    "SELECT LTRIM(RTRIM(CLBH)) AS CLBH, LTRIM(RTRIM(CLBH_S)) AS CLBH_S, ISNULL(ZhPercent, 0) AS ZhPercent FROM [dbo].[GLUES]", this.con))
                    await ReadTableAsync(cmd, gluesTableData).ConfigureAwait(false);

            var compoundRequiredCount = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var compoundTareComponents = new Dictionary<string, List<(string ChemicalIdS, decimal ZhPercent, decimal KlTinh)>>(StringComparer.OrdinalIgnoreCase);

            foreach (DataRow r in gluesTableData.Rows)
            {
                string clbh = Convert.ToString(r["CLBH"])?.Trim();
                string clbhS = Convert.ToString(r["CLBH_S"])?.Trim();
                if (string.IsNullOrEmpty(clbh) || string.IsNullOrEmpty(clbhS))
                    continue;

                if (!compoundRequiredCount.TryGetValue(clbh, out var set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    compoundRequiredCount[clbh] = set;
                }
                set.Add(clbhS);

                if (tareLimits.TryGetValue(clbhS, out decimal klTinh) &&
                    decimal.TryParse(Convert.ToString(r["ZhPercent"]), out decimal zhPercent) &&
                    zhPercent > 0m)
                {
                    if (!compoundTareComponents.TryGetValue(clbh, out var list))
                    {
                        list = new List<(string, decimal, decimal)>();
                        compoundTareComponents[clbh] = list;
                    }
                    list.Add((clbhS, zhPercent, klTinh));
                }
            }

            // Kiểm tra có hợp chất nào cần tách mẻ không
            bool anyNeedsSplit = false;
            foreach (DataRow row in dataTable.Rows)
            {
                string chemId = Convert.ToString(row["ChemicalID"])?.Trim();
                if (string.IsNullOrEmpty(chemId) || !compoundTareComponents.TryGetValue(chemId, out var comps))
                    continue;

                decimal totalDm = row["Total_DinhMuc"] != DBNull.Value ? Convert.ToDecimal(row["Total_DinhMuc"]) : 0m;
                foreach (var c in comps)
                {
                    if (totalDm * c.ZhPercent / 100m > c.KlTinh)
                    {
                        anyNeedsSplit = true;
                        break;
                    }
                }
                if (anyNeedsSplit) break;
            }

            if (!anyNeedsSplit)
                return;

            if (!hasBatchNoCol)
                throw new InvalidOperationException($"Không thể tách mẻ n-1/n-2: bảng Weigh_Chemical chưa có cột {GetBatchColumnName()} cho nhà máy {Info.CurrentFactory}. Vui lòng kiểm tra đúng phiên bản và cấu trúc CSDL; không đổi tên cột LVL.");

            // Tải tổng hợp Weigh_Chemical theo (ChemicalID, BatchNo) cho những hợp chất được tách
            var weighByBatch = new Dictionary<(string ChemicalID, int BatchNo), DataRow>();
            var weighDt = new DataTable();
            string weighSql = $@"
SELECT 
    LTRIM(RTRIM(we.ChemicalID)) AS ChemicalID,
    ISNULL(we.[{GetBatchColumnName()}], 1) AS BatchNo,
    CONVERT(DECIMAL(18, 3), SUM(CASE WHEN UPPER(we.Unit) = 'G' THEN ISNULL(we.Weight, 0) / 1000.0 ELSE ISNULL(we.Weight, 0) END)) AS TotalWeight,
    COUNT(DISTINCT CASE WHEN ISNULL(we.Weight, 0) > 0 THEN we.ChemicalID_S END) AS WeighedCount,
    CONVERT(DECIMAL(18, 3), SUM(ISNULL(we.Percentage, 0))) AS AvgPercentage,
    MAX(we.UserDate) AS MaxUserDate,
    MAX(we.QrCode_Box) AS QrCode_Box,
    STUFF((
        SELECT ';' + CAST(w2.Temp AS VARCHAR(50))
        FROM dbo.Weigh_Chemical w2
        WHERE w2.ChemicalID = we.ChemicalID
          AND CONVERT(VARCHAR(10), w2.ReportDate, 23) = CONVERT(VARCHAR(10), we.ReportDate, 23)
          AND w2.ReportTime = we.ReportTime
          AND w2.Factory    = we.Factory
          AND ISNULL(w2.[{GetBatchColumnName()}], 1) = ISNULL(we.[{GetBatchColumnName()}], 1)
          AND w2.Temp IS NOT NULL
        GROUP BY w2.Temp
        FOR XML PATH('')
    ), 1, 1, '') AS Agg_Temp,
    STUFF((
        SELECT ';' + CAST(w3.Humidity AS VARCHAR(50))
        FROM dbo.Weigh_Chemical w3
        WHERE w3.ChemicalID = we.ChemicalID
          AND CONVERT(VARCHAR(10), w3.ReportDate, 23) = CONVERT(VARCHAR(10), we.ReportDate, 23)
          AND w3.ReportTime = we.ReportTime
          AND w3.Factory    = we.Factory
          AND ISNULL(w3.[{GetBatchColumnName()}], 1) = ISNULL(we.[{GetBatchColumnName()}], 1)
          AND w3.Humidity IS NOT NULL
        GROUP BY w3.Humidity
        FOR XML PATH('')
    ), 1, 1, '') AS Agg_Humidity
FROM dbo.Weigh_Chemical we
WHERE CONVERT(VARCHAR(10), we.ReportDate, 23) = @ReportDateStr
  AND we.ReportTime = @ReportTime
  AND we.Factory    = @Factory
GROUP BY we.ChemicalID, CONVERT(VARCHAR(10), we.ReportDate, 23), we.ReportTime, we.Factory, ISNULL(we.[{GetBatchColumnName()}], 1)";

            weighSql = await PrepareWeighModeSqlAsync(weighSql);
            using (SqlCommand cmd = new SqlCommand(weighSql, this.con))
            {
                cmd.Parameters.AddWithValue("@ReportDateStr", ngay.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@ReportTime", thoiGian ?? string.Empty);
                cmd.Parameters.AddWithValue("@Factory", xuong ?? string.Empty);
                await ReadTableAsync(cmd, weighDt).ConfigureAwait(false);
            }

            foreach (DataRow wr in weighDt.Rows)
            {
                string cid = Convert.ToString(wr["ChemicalID"])?.Trim() ?? string.Empty;
                int bNo = wr["BatchNo"] != DBNull.Value ? Convert.ToInt32(wr["BatchNo"]) : 1;
                weighByBatch[(cid.ToUpperInvariant(), bNo)] = wr;
            }

            // Tách dòng vào bảng mới
            DataTable expanded = dataTable.Clone();
            int baseNo = 0;
            foreach (DataRow srcRow in dataTable.Rows)
            {
                baseNo++;
                string chemId = Convert.ToString(srcRow["ChemicalID"])?.Trim() ?? string.Empty;
                decimal totalDm = srcRow["Total_DinhMuc"] != DBNull.Value ? Convert.ToDecimal(srcRow["Total_DinhMuc"]) : 0m;

                decimal selectedZhPercent = 0m;
                decimal selectedKlTinh = 0m;
                decimal maxBatchRatio = 0m;

                if (compoundTareComponents.TryGetValue(chemId, out var comps))
                {
                    foreach (var c in comps)
                    {
                        decimal tareComponentQty = totalDm * c.ZhPercent / 100m;
                        decimal ratio = tareComponentQty / c.KlTinh;
                        if (tareComponentQty > c.KlTinh && ratio > maxBatchRatio)
                        {
                            maxBatchRatio = ratio;
                            selectedZhPercent = c.ZhPercent;
                            selectedKlTinh = c.KlTinh;
                        }
                    }
                }

                if (selectedKlTinh <= 0m || selectedZhPercent <= 0m)
                {
                    srcRow["No"] = baseNo.ToString();
                    expanded.ImportRow(srcRow);
                    continue;
                }

                decimal fullBatchDm = Math.Round(selectedKlTinh * 100m / selectedZhPercent, 3, MidpointRounding.AwayFromZero);

                if (fullBatchDm <= 0m || fullBatchDm >= totalDm)
                {
                    srcRow["No"] = baseNo.ToString();
                    expanded.ImportRow(srcRow);
                    continue;
                }

                // Count and final remainder must use the same rounded full-batch target.
                int batchCount = (int)Math.Ceiling(totalDm / fullBatchDm);

                int requiredCount = compoundRequiredCount.TryGetValue(chemId, out var reqSet) && reqSet.Count > 0
                    ? reqSet.Count
                    : 1;

                for (int b = 1; b <= batchCount; b++)
                {
                    decimal batchDm = (b < batchCount)
                        ? fullBatchDm
                        : totalDm - fullBatchDm * (batchCount - 1);

                    if (batchDm <= 0m)
                        continue;

                    DataRow dst = expanded.NewRow();
                    dst.ItemArray = (object[])srcRow.ItemArray.Clone();
                    dst["No"] = $"{baseNo}-{b}";
                    dst["BatchNo"] = b+batchOffset;
                    dst["BatchLabel"] = $"{b}/{batchCount}";
                    dst["IsFullBatch"] = (b < batchCount || batchDm >= fullBatchDm);
                    dst["Total_DinhMuc"] = batchDm;

                    if (weighByBatch.TryGetValue((chemId.ToUpperInvariant(), b+batchOffset), out DataRow wr))
                    {
                        decimal totalWeight = wr["TotalWeight"] != DBNull.Value ? Convert.ToDecimal(wr["TotalWeight"]) : 0m;
                        decimal avgPct = wr["AvgPercentage"] != DBNull.Value ? Convert.ToDecimal(wr["AvgPercentage"]) : 0m;
                        int weighedCount = wr["WeighedCount"] != DBNull.Value ? Convert.ToInt32(wr["WeighedCount"]) : 0;

                        dst["Total_Weight"] = Math.Round(totalWeight, 3);
                        dst["Total_Percentage"] = Math.Round(avgPct, 3);
                        if (dst.Table.Columns.Contains("LowerLimit"))
                            dst["LowerLimit"] = Math.Round(batchDm * (1.0m - avgPct / 100.0m), 3);
                        if (dst.Table.Columns.Contains("UpperLimit"))
                            dst["UpperLimit"] = Math.Round(batchDm * (1.0m + avgPct / 100.0m), 3);
                        dst["Da_Can_Du"] = weighedCount <= 0 ? 0 : (weighedCount >= requiredCount ? 1 : 2);
                        dst["UserDate"] = wr["MaxUserDate"];
                        dst["QrCode_Box"] = wr["QrCode_Box"];
                        dst["Temp"] = wr["Agg_Temp"];
                        dst["Humidity"] = wr["Agg_Humidity"];
                    }
                    else
                    {
                        dst["Total_Weight"] = 0m;
                        dst["Total_Percentage"] = 0m;
                        if (dst.Table.Columns.Contains("LowerLimit"))
                            dst["LowerLimit"] = batchDm;
                        if (dst.Table.Columns.Contains("UpperLimit"))
                            dst["UpperLimit"] = batchDm;
                        dst["Da_Can_Du"] = 0;
                        dst["UserDate"] = DBNull.Value;
                        dst["QrCode_Box"] = DBNull.Value;
                        dst["Temp"] = DBNull.Value;
                        dst["Humidity"] = DBNull.Value;
                    }

                    expanded.Rows.Add(dst);
                }
            }

            dataTable.Clear();
            foreach (DataRow r in expanded.Rows)
            {
                dataTable.ImportRow(r);
            }
        }

        public async Task<DataTable> _ChiTiet(string ReportDate, string ReportTime, string Factory, string ChemicalID)
        {
            DataTable dataTable = new DataTable();
            try
            {
               
                var sql = $@";WITH Filtered AS (
                                    SELECT ch.Line,
                                           ch.Article,
                                           ch.RY,
                                           CONVERT(decimal(18,3), ISNULL(chs.NormQty, 0)) AS Qty_DinhMuc,
                                           ch.Qty
                                    FROM dbo.QIP_Chemical_report ch
                                    INNER JOIN dbo.QIP_Chemical_report_detail chs ON chs.ReportID = ch.ReportID
                                    WHERE ch.ReportDate = @ReportDate
                                      AND ch.Factory    = @Factory
                                      AND ch.ReportTime = @ReportTime
                                      AND chs.ChemicalID = @ChemicalID
                                )
                                SELECT CAST(ROW_NUMBER() OVER (ORDER BY t.Line) AS VARCHAR(10)) AS No,
                                       t.Line,
                                       STUFF((
                                           SELECT '|' + t2.Article
                                           FROM Filtered t2
                                           WHERE t2.Line = t.Line
                                           FOR XML PATH(''), TYPE
                                       ).value('.', 'NVARCHAR(MAX)'), 1, 1, '') AS Article,
                                       STUFF((
                                           SELECT '|' + t2.RY
                                           FROM Filtered t2
                                           WHERE t2.Line = t.Line
                                           FOR XML PATH(''), TYPE
                                       ).value('.', 'NVARCHAR(MAX)'), 1, 1, '') AS RY,
                                       SUM(t.Qty_DinhMuc) AS Qty_DinhMuc,
                                       SUM(t.Qty) AS Qty
                                FROM Filtered t
                                GROUP BY t.Line
                                ORDER BY t.Line;";
                using (var connection = DB_SQL.ConnectDB.CreateEipReadConnection())
                using (var cmd = new SqlCommand(sql, connection))
                {
                    cmd.Parameters.AddWithValue("@ReportDate", ReportDate);
                    cmd.Parameters.AddWithValue("@Factory", Factory);
                    cmd.Parameters.AddWithValue("@ReportTime", ReportTime);
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    await connection.OpenAsync().ConfigureAwait(false);
                    await ReadTableAsync(cmd, dataTable).ConfigureAwait(false);
                }

                

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(_ChiTiet):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"SQL (_ChiTiet):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _ChiTiet:\n" + ex.Message);
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        public async Task<DataTable> _Hop_Chat_Don_Chat(string ReportDate, string ReportTime, string Factory, string ChemicalID, decimal Qty_DM, int batchNo = 1)
        {
            DataTable dataTable = new DataTable();
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);

                string sql = "";

                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.LYY:
                    case Info.Factory.POL:
                    case Info.Factory.LHG:
                    case Info.Factory.LYV:
                    case Info.Factory.LVL:
                        // Old sql
                      
                        // New sql 10/09
                        sql = $@"SET NOCOUNT ON;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory    VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @Qty_DM     DECIMAL(18,6) = @Qty_DMs;

IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

SELECT 
    g.CLBH COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    cz.YWPM COLLATE DATABASE_DEFAULT AS ChemicalName,
    CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)) AS Qty_DM,
    CONVERT(DECIMAL(18,3), g.ZhPercent) AS Per_DM,
    CASE WHEN cz.zwpm LIKE N'%硬化劑%' OR cz.YWPM LIKE '%Bot B%' THEN 1 ELSE 0 END AS IsHardener
INTO #Temp_Chat_HH2
FROM [dbo].[GLUES] g
LEFT JOIN [dbo].[CLZL] cz 
    ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        CAST(ROW_NUMBER() OVER (ORDER BY hh2.IsHardener ASC, hh2.Per_DM DESC, hh2.ChemicalIDs ASC) AS VARCHAR(10)) AS No,
        hh2.ChemicalID,
        hh2.ChemicalIDs,
        hh2.ChemicalName,
        hh2.Qty_DM,
        hh2.Per_DM,
        CONVERT(DECIMAL(18,1), ISNULL(wl.[Percentage], 0)) AS [Percentage],
        cw.ActualWeight AS [Weight],
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS LowerLimit,
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS UpperLimit,
        CASE 
            WHEN cw.ActualWeight > 0 
             AND cw.ActualWeight BETWEEN CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0))
                                     AND CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0))
            THEN 1 ELSE 0 
        END AS Da_Can_Du,
        wl.UserID, wl.UserDate, wl.ID, wl.Temp, wl.Humidity,
        CONVERT(DECIMAL(18,2), hh2.Qty_DM * ISNULL(wl.[Percentage], 0) * 10.0) AS do_chech_G,
        CONVERT(DECIMAL(18,3), hh2.Qty_DM * ISNULL(wl.[Percentage], 0) / 100.0) AS do_chech_KG,
        hh2.IsHardener
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID   = hh2.ChemicalID 
       AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
       AND wl.ReportDate   = @ReportDate 
       AND wl.ReportTime   = @ReportTime 
       AND wl.Factory      = @Factory
    CROSS APPLY (
        SELECT CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.[Weight], 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.[Weight], 0)) 
        END AS ActualWeight
    ) cw
    ORDER BY hh2.IsHardener ASC, hh2.Per_DM DESC, hh2.ChemicalIDs ASC;
END
ELSE
BEGIN
    ;WITH SingleChemical AS (
        SELECT 
            d.ChemicalID,
            d.ChemicalID AS ChemicalIDs,
            COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS ChemicalName,
            CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM,
            CAST(100.000 AS DECIMAL(18,3)) AS Per_DM
        FROM dbo.QIP_Chemical_report_detail d
        INNER JOIN dbo.QIP_Chemical_report r 
            ON d.ReportID = r.ReportID
        LEFT JOIN dbo.QIP_Chemical_List b 
            ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
        LEFT JOIN [dbo].[clzl] c 
            ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
        WHERE r.ReportDate = @ReportDate 
          AND r.Factory    = @Factory 
          AND r.ReportTime = @ReportTime
          AND d.ChemicalID = @ChemicalID
          AND d.ChemicalID LIKE 'WP%'
          AND NOT EXISTS (
              SELECT 1 FROM dbo.We_Chemical_Not_Weigh w 
              WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
          )
        GROUP BY d.ChemicalID, COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT)
    )
    SELECT 
        CAST(ROW_NUMBER() OVER (ORDER BY sc.ChemicalID) AS VARCHAR(10)) AS No,
        sc.ChemicalID,
        sc.ChemicalIDs,
        sc.ChemicalName,
        sc.Qty_DM,
        sc.Per_DM,
        CONVERT(DECIMAL(18,1), ISNULL(wl.[Percentage], 0)) AS [Percentage],
        cw.ActualWeight AS [Weight],
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS LowerLimit,
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS UpperLimit,
        CASE 
            WHEN cw.ActualWeight > 0 
             AND cw.ActualWeight BETWEEN CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0))
                                     AND CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0))
            THEN 1 ELSE 0 
        END AS Da_Can_Du,
        wl.UserID, wl.UserDate, wl.ID, wl.Temp, wl.Humidity,
        CONVERT(DECIMAL(18,2), sc.Qty_DM * ISNULL(wl.[Percentage], 0) * 10.0) AS do_chech_G,
        CONVERT(DECIMAL(18,3), sc.Qty_DM * ISNULL(wl.[Percentage], 0) / 100.0) AS do_chech_KG,
        0 AS IsHardener
    FROM SingleChemical sc
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID = sc.ChemicalID COLLATE DATABASE_DEFAULT
       AND wl.ReportDate = @ReportDate 
       AND wl.ReportTime = @ReportTime 
       AND wl.Factory    = @Factory
    CROSS APPLY (
        SELECT CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.[Weight], 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.[Weight], 0)) 
        END AS ActualWeight
    ) cw;
END;";
                        
                        break;
                    case Info.Factory.JAZ:
                        
                        break;
                    case Info.Factory.JZS:
                        sql = $@"IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
	                                                    BEGIN DROP TABLE #Temp_BaoBieus END 
	                                                    IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL 
	                                                    BEGIN DROP TABLE #Temp_Chemicals END 
	                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
	                                                    BEGIN DROP TABLE #Temp_Chat_HH END
	                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
	                                                    BEGIN DROP TABLE #Temp_Chat_HH2 END	

	                                                    declare @ReportDate varchar(20) = @ReportDates;
	                                                    declare @Factory varchar(20) =  @Factorys;
	                                                    declare @ReportTime varchar(20) = @ReportTimes;
	                                                    declare @ChemicalID varchar(20) = @ChemicalIDs;
	                                                    declare @Qty_DM decimal(18,3) = @Qty_DMs;
	
	                                                    IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
	                                                    BEGIN DROP TABLE #Temp_BaoBieus END 
	                                                    SELECT ReportID ,Stage, ReportTime,ReportDate, Factory
	                                                    INTO #Temp_BaoBieus
	                                                    FROM QIP_Chemical_report 
	                                                    WHERE 1=1 
	                                                    AND ReportDate = @ReportDate AND Factory= @Factory 
	                                                    AND ReportTime  = @ReportTime 
	                                                    group by  ReportID ,Stage, ReportTime,ReportDate, Factory
	                                                    --------------------------------
	                                                    IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL    
	                                                    BEGIN DROP TABLE #Temp_Chemicals END  
	                                                    SELECT A.*,CASE WHEN ISNULL(ywpm ,'') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName 
	                                                    INTO #Temp_Chemicals
	                                                    FROM (SELECT QIP_Chemical_report_detail.ChemicalID,NormQty 
			                                                    FROM dbo.QIP_Chemical_report_detail 
			                                                    LEFT JOIN dbo.QIP_Chemical_2htimes 
			                                                    ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT
			                                                    WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus)
			                                                    ) A 
	                                                    LEFT JOIN QIP_Chemical_List B ON A.ChemicalID  = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
	                                                    LEFT JOIN (SELECT cldh,ywpm 
				                                                    FROM  clzl
				                                                    WHERE cldh COLLATE SQL_Latin1_General_CP1_CI_AS IN (SELECT ChemicalID  COLLATE SQL_Latin1_General_CP1_CI_AS
								                                                    FROM QIP_Chemical_report_detail 
								                                                    WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus) )
				                                                    ) C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                        WHERE left(a.ChemicalID,2) ='WP' 
                                                        AND A.ChemicalID NOT IN (select ChemicalID
						                                                            from We_Chemical_Not_Weigh
						                                                            group by ChemicalID)						                                                           	
	                                                    ORDER BY A.ChemicalID	
	                                                    	

	                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
	                                                    BEGIN DROP TABLE #Temp_Chat_HH END
	                                                    select cha.ChemicalID ,  cha.ChemicalID ChemicalIDs ,cha.ChemicalName,convert(decimal(18,3),convert(decimal(18,3),sum(cha.NormQty)))Qty_DM, '100.000' Per_DM
	                                                    INTO #Temp_Chat_HH
	                                                    from #Temp_Chemicals cha
	                                                    where  ChemicalID = @ChemicalID
	                                                    group by  cha.ChemicalID ,cha.ChemicalName
	
	                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
	                                                    BEGIN DROP TABLE #Temp_Chat_HH2 END		
	                                                    select  [dbo].GLUES.CLBH  COLLATE DATABASE_DEFAULT ChemicalID 
		                                                    ,  [dbo].GLUES.CLBH_S  COLLATE DATABASE_DEFAULT ChemicalIDs
		                                                    , clzl.YWPM   COLLATE DATABASE_DEFAULT ChemicalName
		                                                    , CONVERT(VARCHAR(100), CAST(ISNULL( [dbo].GLUES.ZhPercent , 0) / 100.0 * @Qty_DM AS DECIMAL(18,3)))  COLLATE DATABASE_DEFAULT  Qty_DM	
		                                                    , convert(decimal(18,3), [dbo].GLUES.ZhPercent) Per_DM 
		                                                    INTO #Temp_Chat_HH2
	                                                    from  [dbo].GLUES 
	                                                    left join  clzl  on [dbo].GLUES.CLBH_S  COLLATE DATABASE_DEFAULT = clzl.CLDH  COLLATE DATABASE_DEFAULT
	                                                    where  [dbo].GLUES.CLBH  COLLATE DATABASE_DEFAULT = @ChemicalID

	                                                IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2 WHERE isnull(ChemicalID,'') <> '')
		                                            BEGIN
			                                        SELECT  CAST(ROW_NUMBER() OVER (ORDER BY hh2.ChemicalID) AS VARCHAR(10)) AS No
				                                        , hh2.ChemicalID, hh2.ChemicalIDs, hh2.ChemicalName, hh2.Qty_DM, hh2.Per_DM
				                                        , convert(decimal(18,1), isnull(wl.[Percentage],0)) AS [Percentage]
                                                        , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                    ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]
				                                        , case when  isnull(wl.[Weight], 0) <= 0 then '0.0000' 
					                                        else  convert(decimal(18,3),(hh2.Qty_DM) * (1 - ((hh2.Qty_DM * isnull(wl.[Percentage],0)) / (hh2.Qty_DM)) / 100.0)) end AS LowerLimit
				                                        , case when  isnull(wl.[Weight], 0) <= 0 then '0.0000' 
					                                        else  convert(decimal(18,3),(hh2.Qty_DM) * (1 + ((hh2.Qty_DM * isnull(wl.[Percentage],0)) / (hh2.Qty_DM)) / 100.0)) end AS UpperLimit
                                                       ,CASE WHEN (CASE
                                                                    WHEN UPPER(wl.Unit) = 'G'
                                                                        THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
                                                                    ELSE CONVERT(decimal(18,3), ISNULL(wl.Weight, 0))
                                                                  END) > 0
                                                             AND (CASE
                                                                    WHEN UPPER(wl.Unit) = 'G'
                                                                        THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
                                                                    ELSE CONVERT(decimal(18,3), ISNULL(wl.Weight, 0))
                                                                  END)
                                                                 BETWEEN
                                                                    CONVERT(decimal(18,3), hh2.Qty_DM * (1 - ISNULL(wl.[Percentage],0) / 100.0))
                                                                 AND
                                                                    CONVERT(decimal(18,3), hh2.Qty_DM * (1 + ISNULL(wl.[Percentage],0) / 100.0))
                                                            THEN 1
                                                            ELSE 0
                                                        END AS Da_Can_Du
                                                        , wl.UserID,wl.UserDate , wl.ID  , wl.Temp ,wl.Humidity
                                                        , convert(decimal(18,2), hh2.Qty_DM * isnull(wl.[Percentage],0) / 100.0 * 1000.0) as do_chech_G
                                                        , convert(decimal(18,3), hh2.Qty_DM * isnull(wl.[Percentage],0) / 100.0) as do_chech_KG
			                                        FROM #Temp_Chat_HH2 hh2
			                                        LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh2.ChemicalID and wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
			                                        and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory and wl.ChemicalID=@ChemicalID 
		                                        END
		                                        ELSE
		                                        BEGIN
			                                        SELECT CAST(ROW_NUMBER() OVER (ORDER BY hh1.ChemicalID) AS VARCHAR(10)) AS No
			                                        , hh1.ChemicalID , hh1.ChemicalIDs, hh1.ChemicalName, hh1.Qty_DM, hh1.Per_DM
			                                       	, convert(decimal(18,1), isnull( wl.[Percentage],0)) [Percentage]			                                      
                                                    , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                                    ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]
			                                        ,  case when  isnull(wl.[Weight], 0) <= 0 then '0.0000' 
				                                        else convert(decimal(18,3), (hh1.Qty_DM) * (1 - ((hh1.Qty_DM * isnull(wl.[Percentage],0)) / (hh1.Qty_DM)) / 100.0)) end AS LowerLimit
			                                        , case when  isnull(wl.[Weight], 0) <= 0 then '0.0000'  
				                                        else convert(decimal(18,3), (hh1.Qty_DM) * (1 + ((hh1.Qty_DM * isnull(wl.[Percentage],0)) / (hh1.Qty_DM)) / 100.0)) end AS UpperLimit
                                                   , CASE WHEN (CASE
                                                                WHEN UPPER(wl.Unit) = 'G'
                                                                    THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
                                                                ELSE CONVERT(decimal(18,3), ISNULL(wl.Weight, 0))
                                                                END) > 0
                                                            AND (CASE
                                                                WHEN UPPER(wl.Unit) = 'G'
                                                                    THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
                                                                ELSE CONVERT(decimal(18,3), ISNULL(wl.Weight, 0))
                                                                END)
                                                                BETWEEN
                                                                CONVERT(decimal(18,3), hh1.Qty_DM * (1 - ISNULL(wl.[Percentage],0) / 100.0))
                                                                AND
                                                                CONVERT(decimal(18,3), hh1.Qty_DM * (1 + ISNULL(wl.[Percentage],0) / 100.0))
                                                        THEN 1
                                                        ELSE 0
                                                    END AS Da_Can_Du
                                                    ,   wl.UserID,wl.UserDate , wl.ID  , wl.Temp ,wl.Humidity
                                                    , convert(decimal(18,2), hh1.Qty_DM * isnull(wl.[Percentage],0) / 100.0 * 1000.0) as do_chech_G
                                                    , convert(decimal(18,3), hh1.Qty_DM * isnull(wl.[Percentage],0) / 100.0) as do_chech_KG
			                                        FROM #Temp_Chat_HH hh1
			                                        LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh1.ChemicalID  COLLATE DATABASE_DEFAULT
			                                        and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory  and wl.ChemicalID=@ChemicalID 
		                                        END";


                        //AI Improve SQL
                        sql = $@"SET NOCOUNT ON;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory    VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @Qty_DM     DECIMAL(18,6) = @Qty_DMs;

IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

SELECT 
    g.CLBH COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    cz.YWPM COLLATE DATABASE_DEFAULT AS ChemicalName,
    CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)) AS Qty_DM,
    CONVERT(DECIMAL(18,3), g.ZhPercent) AS Per_DM,
    CASE WHEN cz.zwpm LIKE N'%硬化劑%' OR cz.YWPM LIKE '%Bot B%' THEN 1 ELSE 0 END AS IsHardener
INTO #Temp_Chat_HH2
FROM [dbo].[GLUES] g
LEFT JOIN [dbo].[CLZL] cz 
    ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        CAST(ROW_NUMBER() OVER (ORDER BY hh2.IsHardener ASC, hh2.Per_DM DESC, hh2.ChemicalIDs ASC) AS VARCHAR(10)) AS No,
        hh2.ChemicalID,
        hh2.ChemicalIDs,
        hh2.ChemicalName,
        hh2.Qty_DM,
        hh2.Per_DM,
        CONVERT(DECIMAL(18,1), ISNULL(wl.[Percentage], 0)) AS [Percentage],
        cw.ActualWeight AS [Weight],
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS LowerLimit,
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS UpperLimit,
        CASE 
            WHEN cw.ActualWeight > 0 
             AND cw.ActualWeight BETWEEN CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0))
                                     AND CONVERT(DECIMAL(18,3), hh2.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0))
            THEN 1 ELSE 0 
        END AS Da_Can_Du,
        wl.UserID, wl.UserDate, wl.ID, wl.Temp, wl.Humidity,
        CONVERT(DECIMAL(18,2), hh2.Qty_DM * ISNULL(wl.[Percentage], 0) * 10.0) AS do_chech_G,
        CONVERT(DECIMAL(18,3), hh2.Qty_DM * ISNULL(wl.[Percentage], 0) / 100.0) AS do_chech_KG,
        hh2.IsHardener
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID   = hh2.ChemicalID 
       AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
       AND wl.ReportDate   = @ReportDate 
       AND wl.ReportTime   = @ReportTime 
       AND wl.Factory      = @Factory
    CROSS APPLY (
        SELECT CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.[Weight], 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.[Weight], 0)) 
        END AS ActualWeight
    ) cw
    ORDER BY hh2.IsHardener ASC, hh2.Per_DM DESC, hh2.ChemicalIDs ASC;
END
ELSE
BEGIN
    ;WITH SingleChemical AS (
        SELECT 
            d.ChemicalID,
            d.ChemicalID AS ChemicalIDs,
            COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS ChemicalName,
            CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM,
            CAST(100.000 AS DECIMAL(18,3)) AS Per_DM
        FROM dbo.QIP_Chemical_report_detail d
        INNER JOIN dbo.QIP_Chemical_report r 
            ON d.ReportID = r.ReportID
        LEFT JOIN dbo.QIP_Chemical_List b 
            ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
        LEFT JOIN [dbo].[clzl] c 
            ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
        WHERE r.ReportDate = @ReportDate 
          AND r.Factory    = @Factory 
          AND r.ReportTime = @ReportTime
          AND d.ChemicalID = @ChemicalID
          AND d.ChemicalID LIKE 'WP%'
          AND NOT EXISTS (
              SELECT 1 FROM dbo.We_Chemical_Not_Weigh w 
              WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
          )
        GROUP BY d.ChemicalID, COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT)
    )
    SELECT 
        CAST(ROW_NUMBER() OVER (ORDER BY sc.ChemicalID) AS VARCHAR(10)) AS No,
        sc.ChemicalID,
        sc.ChemicalIDs,
        sc.ChemicalName,
        sc.Qty_DM,
        sc.Per_DM,
        CONVERT(DECIMAL(18,1), ISNULL(wl.[Percentage], 0)) AS [Percentage],
        cw.ActualWeight AS [Weight],
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS LowerLimit,
        CASE 
            WHEN ISNULL(wl.[Weight], 0) <= 0 THEN 0.000
            ELSE CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0)) 
        END AS UpperLimit,
        CASE 
            WHEN cw.ActualWeight > 0 
             AND cw.ActualWeight BETWEEN CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 - ISNULL(wl.[Percentage], 0) / 100.0))
                                     AND CONVERT(DECIMAL(18,3), sc.Qty_DM * (1.0 + ISNULL(wl.[Percentage], 0) / 100.0))
            THEN 1 ELSE 0 
        END AS Da_Can_Du,
        wl.UserID, wl.UserDate, wl.ID, wl.Temp, wl.Humidity,
        CONVERT(DECIMAL(18,2), sc.Qty_DM * ISNULL(wl.[Percentage], 0) * 10.0) AS do_chech_G,
        CONVERT(DECIMAL(18,3), sc.Qty_DM * ISNULL(wl.[Percentage], 0) / 100.0) AS do_chech_KG,
        0 AS IsHardener
    FROM SingleChemical sc
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID = sc.ChemicalID COLLATE DATABASE_DEFAULT
       AND wl.ReportDate = @ReportDate 
       AND wl.ReportTime = @ReportTime 
       AND wl.Factory    = @Factory
    CROSS APPLY (
        SELECT CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.[Weight], 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.[Weight], 0)) 
        END AS ActualWeight
    ) cw;
END;";

                        break;
            
                    default:
                        break;
                }
              
                bool hasBatchNo = await HasBatchNoColumnAsync();
                if(ExtraMode)return await ReadExtraDetailAsync(ReportDate,ReportTime,Factory,ChemicalID,Qty_DM,batchNo);
                sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                {
                    if (hasBatchNo)
                        cmd.Parameters.AddWithValue("@BatchNo", batchNo);
                    cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                    cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                    cmd.Parameters.AddWithValue("@Factorys", Factory);
                    cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                    cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                    cmd.CommandTimeout = 120;
                    await ReadTableAsync(cmd, dataTable).ConfigureAwait(false);
                }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(_Hop_Chat_Don_Chat):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"SQL (_Hop_Chat_Don_Chat)\n: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _Hop_Chat_Don_Chat:\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        public async Task<DataTable> _TenCan(string IP_Local_Machine, string Assets)
        {
            DataTable dataTable = new DataTable();
            try
            {
                //await CloseConnect(this.con);

                //await OpenConnect(con);
                //using (SqlCommand cmd = new SqlCommand(@" SELECT Name_Weigh
                //                                        FROM Weigh_Setup 
                //                                        WHERE IP_Local_Machine = @IP 
                //                                        AND Assets = @Assets", this.con))
                //{
                //    cmd.Parameters.AddWithValue("@IP", IP_Local_Machine);
                //    cmd.Parameters.AddWithValue("@Assets", Assets);

                //    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                //    {
                //        da.Fill(dataTable);
                //    }
                //}


                dataTable =await DB_SQL.ConnectDB.SelectData(@"SELECT Name_Weigh
                                                        FROM Weigh_Setup
                                                        WHERE (IP_Local_Machine = @IP
                                                        AND Assets = @Assets)", new string[] { IP_Local_Machine, Assets }, DB_SQL.Database.EIP);
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(_TenCan):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"SQL (_TenCan):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _TenCan:\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }


        public async Task<DataTable> _Data_Received(string IP_Local_Machine)
        {
            DataTable dataTable = new DataTable();
            try
            {
                //await CloseConnect(this.con);

                //await OpenConnect(con);
                //using (SqlCommand cmd = new SqlCommand(@"select isnull(Data_Received,'')Data_Received
                //                                        from Weigh_List_Data
                //                                        where IP_Local_Machine = @IP_Local_Machine
                //                                        group by  isnull(Data_Received,'')", this.con))
                //{
                //    cmd.Parameters.AddWithValue("@IP_Local_Machine", IP_Local_Machine);
                //    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                //    {
                //        da.Fill(dataTable);
                //    }
                //}


                string sql = @"select isnull(Data_Received,'')Data_Received
                                                        from Weigh_List_Data
                                                        where IP_Local_Machine = @IP_Local_Machine
                                                        group by  isnull(Data_Received,'')";
                dataTable = await DB_SQL.ConnectDB.SelectData(sql, new string[] { IP_Local_Machine }, DB_SQL.Database.EIP);


            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(_Data_Received):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"(_Data_Received):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _Data_Received: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }



        public async Task<bool> _Check_Qrcode_Box(string Qrcode, string Fac)
        {
            try
            {
                await OpenConnect(con);

                string selectQuery = "";
                if (Info.CurrentFactory != Info.Factory.POL) selectQuery = @"select case when EXISTS ( select 1 from Weigh_Code_Box r where  r.QrCode_Box = @QrCode_Box  and Fac = @Fac) then 1 else 0 END  QrCode_Box ";else
                    selectQuery = @"SELECT
                                            CASE
                                                WHEN EXISTS (
                                                    SELECT 1
                                                    FROM Weigh_Code_Box r
                                                    WHERE r.QrCode_Box = @QrCode_Box
                                                      AND REPLACE(r.Fac, '-', '') = @Fac
                                                )
                                                THEN 1
                                                ELSE 0
                                            END AS QrCode_Box;";

                string fac = Fac.Replace("-", "").Trim();

                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@QrCode_Box", Qrcode);
                    cmd.Parameters.AddWithValue("@Fac", Fac);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else
                        return false;

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"(_Check_Qrcode_Box):\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"(_Check_Qrcode_Box): {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_Qrcode_Box:\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }

        public async Task<bool> _Check_Weigh_ChemicalID(string ReportDate, string ReportTime, string ChemicalID, string ChemicalID_S, string Factory, int batchNo = 1)
        {
            string err = "_Check_Weigh";
            try
            {
                await OpenConnect(con);
                bool hasBatchNo = await HasBatchNoColumnAsync();
                string batchClause = hasBatchNo ? $"\r\n                                              AND ISNULL([{GetBatchColumnName()}], 1) = @BatchNo" : string.Empty;
                string selectQuery = $@"Select CASE 
                                        WHEN EXISTS (
                                            SELECT 1
                                            FROM Weigh_Chemical
                                            WHERE CONVERT(varchar(10), ReportDate, 23) =  @ReportDate
                                              AND ReportTime = @ReportTime
                                              AND ChemicalID = @ChemicalID
                                              AND ChemicalID_S = @ChemicalID_S
                                              AND Factory = @Factory{batchClause}
                                        )
                                        THEN 1
                                        ELSE 0
                                    END AS Checks";
                selectQuery = await PrepareWeighModeSqlAsync(selectQuery);
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@ReportDate", ReportDate);
                    cmd.Parameters.AddWithValue("@ReportTime", ReportTime);
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    cmd.Parameters.AddWithValue("@ChemicalID_S", ChemicalID_S);
                    cmd.Parameters.AddWithValue("@Factory", Factory);
                    if (hasBatchNo)
                        cmd.Parameters.AddWithValue("@BatchNo", batchNo);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else
                        return false;

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}:\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        private const bool EnableTareWeighing = false;

        public async Task<decimal> Weight_Chemical_Truoc_Tru_Bi(decimal weightKg, string ids, decimal qtyDmKg = 0m)
        {
            if (!EnableTareWeighing)
                return 0m;

            decimal Qtydm = 0m;
            string key = (ids ?? string.Empty).Trim();
            var tareMap = await GetTareConfigMapAsync();
            if (!string.IsNullOrEmpty(key) && tareMap.TryGetValue(key, out var tareCfg))
            {
                decimal KLtinh = tareCfg.KlTinh;
                decimal KLcabaobi = tareCfg.KlCaBaoBi;

                if (KLcabaobi > 0m)
                {
                    decimal basisWeight = qtyDmKg > 0m ? qtyDmKg : weightKg;

                    decimal solan = (basisWeight > KLcabaobi && basisWeight - KLcabaobi <= 0.005m)
                        ? 1m
                        : Math.Ceiling(Math.Round(basisWeight / KLcabaobi, 6));

                    Qtydm = Math.Round(weightKg - (KLcabaobi - KLtinh) * solan, 3);
                }
            }
            return Qtydm;
        }
        public async Task<(decimal newqty, string ids)> Weigh_Chemical_Tru_Bi(DataTable dataTable)
        {
            (decimal, string) trubi;
            trubi.Item1 = 0;
            trubi.Item2 = "";
            if (!EnableTareWeighing)
                return trubi;
            {

                System.Data.DataRow dataRow = null;

                if (dataTable != null && dataTable.Rows.Count > 0)
                {
                    for (int i = 0; i < dataTable.Rows.Count; i++)
                    {
                        string netKey = $"Qty_Net_{i}";
                        if (!dataTable.ExtendedProperties.ContainsKey(netKey))
                        {
                            dataTable.ExtendedProperties[netKey] = decimal.Parse(dataTable.Rows[i]["Qty_DM"].ToString());
                        }
                    }

                    //lay chat chinh can tru bi
                    var old_qty_dm = 0m;
                    int mainRowIndex = 0;
                    for (int i = 0; i < dataTable.Rows.Count; i++)
                    {
                        decimal netQty = Convert.ToDecimal(dataTable.ExtendedProperties[$"Qty_Net_{i}"]);
                        if (netQty >= old_qty_dm)
                        {
                            old_qty_dm = netQty;
                            dataRow = dataTable.Rows[i];
                            mainRowIndex = i;
                        }
                    }
                    trubi.Item2 = (dataRow["Chemicalids"]?.ToString() ?? "").Trim();
                    var tareMap = await GetTareConfigMapAsync();
                    if (tareMap.TryGetValue(trubi.Item2, out var tareCfg))
                    {
                        decimal _qty_dmuc = Convert.ToDecimal(dataTable.ExtendedProperties[$"Qty_Net_{mainRowIndex}"]);
                        decimal KLtinh = tareCfg.KlTinh;
                        decimal KLcabaobi = tareCfg.KlCaBaoBi;

                        decimal solan = (_qty_dmuc > KLtinh && _qty_dmuc - KLtinh <= 0.005m)
                            ? 1m
                            : Math.Ceiling(_qty_dmuc / KLtinh);

                        decimal tareWeight = (KLcabaobi - KLtinh) * solan;
                        decimal newQtyDM = tareWeight + _qty_dmuc;

                        dataTable.ExtendedProperties["Tare_Weight"] = tareWeight;
                        dataRow["Qty_DM"] = newQtyDM;

                        trubi.Item1 = decimal.Parse(newQtyDM.ToString());
                    }
                }
            }

            return trubi;
        }
        public async Task<DataTable> _Tim_Hoa_Chat_TheoTen(string ReportDate, string ReportTime, string Factory, string ChemicalID, string ChemicalName, decimal Qty_DM, int batchNo = 1)
        {
            DataTable dataTable = new DataTable();
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                bool hasBatchNo = await HasBatchNoColumnAsync();
                if(ExtraMode)return await ReadExtraScanAsync(ReportDate,ReportTime,Factory,ChemicalID,Qty_DM,batchNo,ChemicalName,true);


                string sql = "";
                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.LHG:
                    case Info.Factory.LYY:
                        // OLD HAU GIANG -INDO
                        sql = $@"IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL DROP TABLE #Temp_BaoBieus;
    IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL DROP TABLE #Temp_Chemicals;
IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL DROP TABLE #Temp_Chat_HH;
IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @ChemicalName NVARCHAR(250) = @ChemicalNames;
DECLARE @Qty_DM DECIMAL(18,6) = @Qty_DMs;

-- Tiền xử lý: Cắt bỏ sạch khoảng trắng, dấu % và các ký tự đặc biệt
DECLARE @Clean_ChemicalName NVARCHAR(250) = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@ChemicalName, '%', ''), ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '');

-- 1. Lọc danh sách ReportID hợp lệ
SELECT DISTINCT ReportID
INTO #Temp_BaoBieus
FROM QIP_Chemical_report 
WHERE ReportDate = @ReportDate 
  AND Factory = @Factory 
  AND ReportTime = @ReportTime;

-- 2. Gom thẳng thông tin của duy nhất @ChemicalID mục tiêu (Gộp bước 2 & 3 cũ)
SELECT 
    d.ChemicalID,
    d.ChemicalID AS ChemicalIDs,
    COALESCE(c.ywpm, b.ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS) AS ChemicalName,
    CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM
INTO #Temp_Target_Chemical
FROM dbo.QIP_Chemical_report_detail d
INNER JOIN #Temp_BaoBieus bb ON d.ReportID = bb.ReportID
LEFT JOIN QIP_Chemical_List b ON d.ChemicalID = b.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
LEFT JOIN clzl c ON c.cldh COLLATE SQL_Latin1_General_CP1_CI_AS = d.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
WHERE d.ChemicalID = @ChemicalID
  AND LEFT(d.ChemicalID, 2) = 'WP'
  AND NOT EXISTS (
      SELECT 1 
      FROM We_Chemical_Not_Weigh w 
      WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
  )
GROUP BY d.ChemicalID, c.ywpm, b.ChemicalName;

-- 3. Phân rã keo GLUES (Chỉ truy vấn nếu có cấu thành keo)
SELECT 
    g.CLBH COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    cz.YWPM COLLATE DATABASE_DEFAULT AS ChemicalName,
    CONVERT(VARCHAR(100), CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6))) COLLATE DATABASE_DEFAULT AS Qty_DM
INTO #Temp_Chat_HH2
FROM GLUES g
LEFT JOIN CLZL cz ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

-- 4. Trả về kết quả cuối cùng
IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        hh2.ChemicalID, 
        hh2.ChemicalIDs, 
        hh2.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        hh2.Qty_DM 
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN Weigh_Chemical wl 
        ON wl.ChemicalID = hh2.ChemicalID 
        AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
        AND wl.ReportDate = @ReportDate 
        AND wl.ReportTime = @ReportTime 
        AND wl.Factory = @Factory 
        AND wl.ChemicalID = @ChemicalID 
    WHERE REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(hh2.ChemicalName, ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '') 
          LIKE N'%' + @Clean_ChemicalName + N'%';
END
ELSE
BEGIN
    SELECT 
        hh1.ChemicalID, 
        hh1.ChemicalIDs, 
        hh1.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        hh1.Qty_DM 
    FROM #Temp_Target_Chemical hh1
    LEFT JOIN Weigh_Chemical wl 
        ON wl.ChemicalID = hh1.ChemicalID COLLATE DATABASE_DEFAULT
        AND wl.ReportDate = @ReportDate 
        AND wl.ReportTime = @ReportTime 
        AND wl.Factory = @Factory 
        AND wl.ChemicalID = @ChemicalID 
    WHERE REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(hh1.ChemicalName, ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '') 
          LIKE N'%' + @Clean_ChemicalName + N'%';
END;";
                        // New 10/09
                        sql = $@"SET NOCOUNT ON;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @ChemicalName NVARCHAR(250) = @ChemicalNames;
DECLARE @Qty_DM DECIMAL(18,6) = @Qty_DMs

DECLARE @Clean_ChemicalName NVARCHAR(250) = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@ChemicalName, '%', ''), ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '');

IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

SELECT 
    g.CLBH COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    COALESCE(map.SupplierChemicalName, cz.YWPM) COLLATE DATABASE_DEFAULT AS ChemicalName,
    CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)) AS Qty_DM
INTO #Temp_Chat_HH2
FROM [dbo].[GLUES] g
LEFT JOIN dbo.Weigh_Chemical_Mapping map 
    ON map.cldh COLLATE DATABASE_DEFAULT = g.CLBH_S COLLATE DATABASE_DEFAULT 
   AND map.IsActive = 1
LEFT JOIN [dbo].[CLZL] cz 
    ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        hh2.ChemicalID, 
        hh2.ChemicalIDs, 
        hh2.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        hh2.Qty_DM 
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID   = hh2.ChemicalID 
       AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
       AND wl.ReportDate   = @ReportDate 
       AND wl.ReportTime   = @ReportTime 
       AND wl.Factory      = @Factory 
    WHERE @Clean_ChemicalName = '' 
       OR REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(hh2.ChemicalName, ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '') 
          LIKE N'%' + @Clean_ChemicalName + N'%';
END
ELSE
BEGIN
    SELECT 
        d.ChemicalID,
        d.ChemicalID AS ChemicalIDs,
        COALESCE(map.SupplierChemicalName, c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM
    FROM dbo.QIP_Chemical_report_detail d
    INNER JOIN dbo.QIP_Chemical_report r
        ON d.ReportID = r.ReportID
    LEFT JOIN dbo.Weigh_Chemical_Mapping map 
        ON map.cldh COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT 
       AND map.IsActive = 1
    LEFT JOIN dbo.QIP_Chemical_List b 
        ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
    LEFT JOIN [dbo].[clzl] c 
        ON c.cldh COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID = d.ChemicalID COLLATE DATABASE_DEFAULT
       AND wl.ReportDate = @ReportDate 
       AND wl.ReportTime = @ReportTime 
       AND wl.Factory    = @Factory
    WHERE r.ReportDate = @ReportDate 
      AND r.Factory    = @Factory 
      AND r.ReportTime = @ReportTime
      AND d.ChemicalID = @ChemicalID
      AND d.ChemicalID LIKE 'WP%'
      AND NOT EXISTS (
          SELECT 1 FROM dbo.We_Chemical_Not_Weigh w 
          WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
      )
    GROUP BY 
        d.ChemicalID,
        COALESCE(map.SupplierChemicalName, c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT),
        wl.Unit, wl.Weight
    HAVING @Clean_ChemicalName = '' 
        OR REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
           COALESCE(map.SupplierChemicalName, c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT), ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '') 
           LIKE N'%' + @Clean_ChemicalName + N'%';
END;";

                        sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                        sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                        {
                            if (hasBatchNo)
                                cmd.Parameters.AddWithValue("@BatchNo", batchNo);

                            cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                            cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                            cmd.Parameters.AddWithValue("@Factorys", Factory);
                            cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                            cmd.Parameters.AddWithValue("@ChemicalNames", ChemicalName);
                            cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                            cmd.CommandTimeout = 120;
                            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                            {
                                da.Fill(dataTable);
                            }
                        }
                        var trubi = await Weigh_Chemical_Tru_Bi(dataTable);
                        if (trubi.newqty > 0)
                            foreach (System.Data.DataRow item in dataTable.Rows)
                            {
                                if (item["Chemicalids"].ToString() == trubi.ids)
                                {
                                    item["Qty_DM"] = trubi.newqty;
                                }
                            }
                        break;
                    case Info.Factory.LYV:
                    case Info.Factory.LVL:
                        sql = $@"IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
		                                                    BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                    IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL 
		                                                    BEGIN DROP TABLE #Temp_Chemicals END 
		                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
		                                                    BEGIN DROP TABLE #Temp_Chat_HH END
		                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
		                                                    BEGIN DROP TABLE #Temp_Chat_HH2 END	

		                                                    declare @ReportDate varchar(20) = @ReportDates;
		                                                    declare @Factory varchar(20) = @Factorys;
		                                                    declare @ReportTime varchar(20) = @ReportTimes;
		                                                    declare @ChemicalID varchar(20) = @ChemicalIDs;
		                                                    declare @ChemicalName Nvarchar(250) = @ChemicalNames;
                                                            declare @Qty_DM decimal(18,6) = @Qty_DMs;
		                                                     IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
		                                                    BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                    SELECT ReportID ,Stage, ReportTime,ReportDate, Factory
		                                                    INTO #Temp_BaoBieus
		                                                    FROM QIP_Chemical_report 
		                                                    WHERE 1=1 
		                                                    AND ReportDate = @ReportDate AND Factory= @Factory 
		                                                    AND ReportTime  = @ReportTime 
		                                                    group by  ReportID ,Stage, ReportTime,ReportDate, Factory
		                                                    --------------------------------
		                                                    IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL    
		                                                    BEGIN DROP TABLE #Temp_Chemicals END  
		                                                    SELECT A.*,CASE WHEN ISNULL(ywpm ,'') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName 
		                                                    INTO #Temp_Chemicals
		                                                    FROM (SELECT QIP_Chemical_report_detail.ChemicalID,NormQty 
				                                                    FROM dbo.QIP_Chemical_report_detail 
				                                                    LEFT JOIN dbo.QIP_Chemical_2htimes 
				                                                    ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT
				                                                    WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus)
				                                                    ) A 
		                                                    LEFT JOIN QIP_Chemical_List B ON A.ChemicalID  = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
		                                                    LEFT JOIN (SELECT cldh,ywpm 
					                                                    FROM clzl
					                                                    WHERE cldh COLLATE SQL_Latin1_General_CP1_CI_AS IN (SELECT ChemicalID  COLLATE SQL_Latin1_General_CP1_CI_AS
									                                                    FROM QIP_Chemical_report_detail 
									                                                    WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus) )
					                                                    ) C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                            WHERE left(a.ChemicalID,2) ='WP' 
                                                            AND A.ChemicalID NOT IN (select ChemicalID
						                                                                from We_Chemical_Not_Weigh
						                                                                group by ChemicalID)						                                                           	
	                                                        ORDER BY A.ChemicalID	
		                                            
		                                                    --------------------------------
		                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
		                                                    BEGIN DROP TABLE #Temp_Chat_HH END
		                                                    select cha.ChemicalID ,  cha.ChemicalID ChemicalIDs ,cha.ChemicalName, convert(decimal(18,6),sum(cha.NormQty))Qty_DM
		                                                    INTO #Temp_Chat_HH
		                                                    from #Temp_Chemicals cha
		                                                    where  ChemicalID = @ChemicalID  
		                                                    group by  cha.ChemicalID ,cha.ChemicalName
	                                                    --------------------------------
		                                                    IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
		                                                    BEGIN DROP TABLE #Temp_Chat_HH2 END		
		                                                    select GLUES.CLBH  COLLATE DATABASE_DEFAULT ChemicalID 
			                                                    , GLUES.CLBH_S  COLLATE DATABASE_DEFAULT ChemicalIDs
			                                                    , CLZL.YWPM   COLLATE DATABASE_DEFAULT ChemicalName
                                                                , CONVERT(VARCHAR(100), CAST(ISNULL(GLUES.ZhPercent , 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)))  COLLATE DATABASE_DEFAULT  Qty_DM
			                                                    INTO #Temp_Chat_HH2
		                                                    from GLUES 
		                                                    left join CLZL  on GLUES.CLBH_S  COLLATE DATABASE_DEFAULT = CLZL.CLDH  COLLATE DATABASE_DEFAULT
		                                                    where GLUES.CLBH  COLLATE DATABASE_DEFAULT = @ChemicalID 
		                                                    --------------------------------
		                                                    IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2 WHERE isnull(ChemicalID,'') <> '')
		                                                    BEGIN
			                                                    SELECT  hh2.ChemicalID, hh2.ChemicalIDs, hh2.ChemicalName
				                                                   , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                                ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]	

                                                                    , hh2.Qty_DM			
			                                                    FROM #Temp_Chat_HH2 hh2
			                                                    LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh2.ChemicalID and wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
			                                                    and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory and wl.ChemicalID=@ChemicalID 
			                                                   WHERE REPLACE(hh2.ChemicalName,'-','')  LIKE N'%' + REPLACE(@ChemicalName,'-','') + N'%'
			                                                   -- WHERE REPLACE(REPLACE(LTRIM(RTRIM(hh2.ChemicalName)), CHAR(160), ' '), CHAR(9), ' ') 
			                                                    --LIKE N'%' + REPLACE(REPLACE(LTRIM(RTRIM(@ChemicalName)), CHAR(160), ' '), CHAR(9), ' ') + '%'
		                                                    END
		                                                    ELSE
		                                                    BEGIN
			                                                    SELECT  hh1.ChemicalID , hh1.ChemicalIDs, hh1.ChemicalName		
			                                                    , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                            ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]
                                                            
                                                                , hh1.Qty_DM			
			                                                    FROM #Temp_Chat_HH hh1
			                                                    LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh1.ChemicalID  COLLATE DATABASE_DEFAULT
			                                                    and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory  and wl.ChemicalID=@ChemicalID 
			                                                   WHERE REPLACE(hh1.ChemicalName,'-','')  LIKE N'%' + REPLACE(@ChemicalName,'-','') + N'%'
			                                                  --  WHERE REPLACE(REPLACE(LTRIM(RTRIM(hh1.ChemicalName)), CHAR(160), ' '), CHAR(9), ' ') 
			                                                   -- LIKE N'%' + REPLACE(REPLACE(LTRIM(RTRIM(@ChemicalName)), CHAR(160), ' '), CHAR(9), ' ') + '%'
		                                                    END";
                        sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                        sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                        {
                            if (hasBatchNo)
                                cmd.Parameters.AddWithValue("@BatchNo", batchNo);

                            cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                            cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                            cmd.Parameters.AddWithValue("@Factorys", Factory);
                            cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                            cmd.Parameters.AddWithValue("@ChemicalNames", ChemicalName);
                            cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                            cmd.CommandTimeout = 120;
                            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                            {
                                da.Fill(dataTable);
                            }
                        }
                        var trubiLyv = await Weigh_Chemical_Tru_Bi(dataTable);
                        if (trubiLyv.newqty > 0)
                            foreach (System.Data.DataRow item in dataTable.Rows)
                            {
                                if (item["Chemicalids"].ToString() == trubiLyv.ids)
                                {
                                    item["Qty_DM"] = trubiLyv.newqty;
                                }
                            }
                        break;
                    case Info.Factory.JAZ:
                        break;
                    case Info.Factory.JZS:

                        //AI improve
                        sql = $@"SET NOCOUNT ON;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @ChemicalName NVARCHAR(250) = @ChemicalNames;
DECLARE @Qty_DM DECIMAL(18,6) = @Qty_DMs

DECLARE @Clean_ChemicalName NVARCHAR(250) = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@ChemicalName, '%', ''), ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '');

IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

SELECT 
    g.CLBH COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    COALESCE(map.SupplierChemicalName, cz.YWPM) COLLATE DATABASE_DEFAULT AS ChemicalName,
    CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)) AS Qty_DM
INTO #Temp_Chat_HH2
FROM [dbo].[GLUES] g
LEFT JOIN dbo.Weigh_Chemical_Mapping map 
    ON map.cldh COLLATE DATABASE_DEFAULT = g.CLBH_S COLLATE DATABASE_DEFAULT 
   AND map.IsActive = 1
LEFT JOIN [dbo].[CLZL] cz 
    ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        hh2.ChemicalID, 
        hh2.ChemicalIDs, 
        hh2.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        hh2.Qty_DM 
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID   = hh2.ChemicalID 
       AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
       AND wl.ReportDate   = @ReportDate 
       AND wl.ReportTime   = @ReportTime 
       AND wl.Factory      = @Factory 
    WHERE @Clean_ChemicalName = '' 
       OR REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(hh2.ChemicalName, ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '') 
          LIKE N'%' + @Clean_ChemicalName + N'%';
END
ELSE
BEGIN
    SELECT 
        d.ChemicalID,
        d.ChemicalID AS ChemicalIDs,
        COALESCE(map.SupplierChemicalName, c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM
    FROM dbo.QIP_Chemical_report_detail d
    INNER JOIN dbo.QIP_Chemical_report r
        ON d.ReportID = r.ReportID
    LEFT JOIN dbo.Weigh_Chemical_Mapping map 
        ON map.cldh COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT 
       AND map.IsActive = 1
    LEFT JOIN dbo.QIP_Chemical_List b 
        ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
    LEFT JOIN [dbo].[clzl] c 
        ON c.cldh COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID = d.ChemicalID COLLATE DATABASE_DEFAULT
       AND wl.ReportDate = @ReportDate 
       AND wl.ReportTime = @ReportTime 
       AND wl.Factory    = @Factory
    WHERE r.ReportDate = @ReportDate 
      AND r.Factory    = @Factory 
      AND r.ReportTime = @ReportTime
      AND d.ChemicalID = @ChemicalID
      AND d.ChemicalID LIKE 'WP%'
      AND NOT EXISTS (
          SELECT 1 FROM dbo.We_Chemical_Not_Weigh w 
          WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
      )
    GROUP BY 
        d.ChemicalID,
        COALESCE(map.SupplierChemicalName, c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT),
        wl.Unit, wl.Weight
    HAVING @Clean_ChemicalName = '' 
        OR REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
           COALESCE(map.SupplierChemicalName, c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT), ' ', ''), '-', ''), '_', ''), '/', ''), '(', ''), ')', '') 
           LIKE N'%' + @Clean_ChemicalName + N'%';
END;";

                        sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                        sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                        {
                            if (hasBatchNo)
                                cmd.Parameters.AddWithValue("@BatchNo", batchNo);

                            cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                            cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                            cmd.Parameters.AddWithValue("@Factorys", Factory);
                            cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                            cmd.Parameters.AddWithValue("@ChemicalNames", ChemicalName);
                            cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                            cmd.CommandTimeout = 120;
                            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                            {
                                da.Fill(dataTable);
                            }
                        }
                        var trubiJzs = await Weigh_Chemical_Tru_Bi(dataTable);
                        if (trubiJzs.newqty > 0)
                            foreach (System.Data.DataRow item in dataTable.Rows)
                            {
                                if (item["Chemicalids"].ToString() == trubiJzs.ids)
                                {
                                    item["Qty_DM"] = trubiJzs.newqty;
                                }
                            }
                        break;
                    case Info.Factory.POL:
                        break;
                    
                        
                    default:
                        break;
                }



               
               
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Tim_Hoa_Chat_HanKeo:\n{ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Tim_Hoa_Chat_HanKeo:\n{ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _Tim_Hoa_Chat_HanKeo: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }

            return dataTable;
        }
        public async Task<bool> isChatDongCung()
        {

            string sql = $@"SELECT * FROM (
                                                SELECT* FROM dbo.clzl WHERE cldh LIKE 'W%') clzl
                                        WHERE zwpm LIKE N'%硬化劑%' And cldh = '{Cls.Info.ChemicalID}'";
            var tb = await DB_SQL.ConnectDB.FillDataTable(RouteFormulaSources(sql), DB_SQL.Database.EIP);

            return tb.Rows.Count > 0;
        }
        public async Task<DataTable> _Tim_HC_TheoMa(string ReportDate, string ReportTime, string Factory, string ChemicalID, string ChemicalIDss, decimal Qty_DM, int batchNo = 1)
        {
            DataTable dataTable = new DataTable();
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                bool hasBatchNo = await HasBatchNoColumnAsync();
                if(ExtraMode)return await ReadExtraScanAsync(ReportDate,ReportTime,Factory,ChemicalID,Qty_DM,batchNo,ChemicalIDss,false);
                
                // Old sql
                string sql = $@"IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    

                                                        BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL
                                                        BEGIN DROP TABLE #Temp_Chemicals END 
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL
                                                        BEGIN DROP TABLE #Temp_Chat_HH END
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL
                                                        BEGIN DROP TABLE #Temp_Chat_HH2 END	


                                                        declare @ReportDate varchar(20) = @ReportDates;
                declare @Factory varchar(20) = @Factorys;
                declare @ReportTime varchar(20) = @ReportTimes;
                declare @ChemicalID varchar(20) = @ChemicalIDs;
                declare @ChemicalIDss Nvarchar(250) = @ChemicalIDsss;
                declare @Qty_DM decimal(18, 6) = @Qty_DMs;
                IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL
                BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                SELECT ReportID, Stage, ReportTime, ReportDate, Factory

                                                        INTO #Temp_BaoBieus
		                                                FROM QIP_Chemical_report
                                                        WHERE 1 = 1

                                                        AND ReportDate = @ReportDate AND Factory = @Factory

                                                        AND ReportTime = @ReportTime

                                                        group by  ReportID ,Stage, ReportTime,ReportDate, Factory
                                                        --------------------------------

                                                        IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL
                                                        BEGIN DROP TABLE #Temp_Chemicals END  
		                                                SELECT A.*,CASE WHEN ISNULL(ywpm, '') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName
                                                        INTO #Temp_Chemicals
		                                                FROM(SELECT QIP_Chemical_report_detail.ChemicalID, NormQty

                                                                FROM dbo.QIP_Chemical_report_detail

                                                                LEFT JOIN dbo.QIP_Chemical_2htimes

                                                                ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT

                                                                WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus)
				                                                ) A
                                                        LEFT JOIN QIP_Chemical_List B ON A.ChemicalID = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS

                                                        LEFT JOIN(SELECT cldh, ywpm
                                                                    FROM clzl
                                                                    WHERE cldh COLLATE SQL_Latin1_General_CP1_CI_AS IN (SELECT ChemicalID  COLLATE SQL_Latin1_General_CP1_CI_AS
                                                                                    FROM QIP_Chemical_report_detail
                                                                                    WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus) )
					                                                ) C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                        WHERE left(a.ChemicalID,2) = 'WP'

                                                       AND A.ChemicalID NOT IN(select ChemicalID

                                                                                    from We_Chemical_Not_Weigh

                                                                                    group by ChemicalID)

                                                            ORDER BY A.ChemicalID

                                                        --------------------------------

                                                        IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL
                                                        BEGIN DROP TABLE #Temp_Chat_HH END
		                                                select cha.ChemicalID ,  cha.ChemicalID ChemicalIDs, cha.ChemicalName, convert(decimal(18, 6), sum(cha.NormQty))Qty_DM
                                                          INTO #Temp_Chat_HH
		                                                from #Temp_Chemicals cha
		                                                where ChemicalID = @ChemicalID
                                                        group by cha.ChemicalID ,cha.ChemicalName
                                                   --------------------------------

                                                        IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL
                                                        BEGIN DROP TABLE #Temp_Chat_HH2 END		
		                                                select GLUES.CLBH COLLATE DATABASE_DEFAULT ChemicalID
                                                           , GLUES.CLBH_S COLLATE DATABASE_DEFAULT ChemicalIDs
                                                          , CLZL.YWPM COLLATE DATABASE_DEFAULT ChemicalName
                                                        , CONVERT(VARCHAR(100), CAST(ISNULL(GLUES.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)))  COLLATE DATABASE_DEFAULT  Qty_DM
                                                        INTO #Temp_Chat_HH2
		                                                from GLUES
                                                        left join CLZL  on GLUES.CLBH_S  COLLATE DATABASE_DEFAULT = CLZL.CLDH  COLLATE DATABASE_DEFAULT

                                                        where GLUES.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID
                                                      --------------------------------

                                                        IF EXISTS(SELECT 1 FROM #Temp_Chat_HH2 WHERE isnull(ChemicalID,'') <> '')
		                                                BEGIN

                                                            SELECT hh2.ChemicalID, hh2.ChemicalIDs, hh2.ChemicalName
				                                               , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                            ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END[Weight]

                                                                , hh2.Qty_DM
                                                            FROM #Temp_Chat_HH2 hh2
			                                                LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh2.ChemicalID and wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT

                                                            and wl.ReportDate = @ReportDate and wl.ReportTime = @ReportTime and wl.Factory = @Factory and wl.ChemicalID = @ChemicalID

                                                            WHERE hh2.ChemicalIDs = @ChemicalIDss

                                                        END
                                                        ELSE

                                                        BEGIN
                                                            SELECT  hh1.ChemicalID , hh1.ChemicalIDs, hh1.ChemicalName
			                                                , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                        ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END[Weight]
                                                            
                                                            , hh1.Qty_DM
                                                            FROM #Temp_Chat_HH hh1
			                                                LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh1.ChemicalID  COLLATE DATABASE_DEFAULT

                                                            and wl.ReportDate = @ReportDate and wl.ReportTime = @ReportTime and wl.Factory = @Factory  and wl.ChemicalID = @ChemicalID

                                                           WHERE hh1.ChemicalIDs = @ChemicalIDss

                                                        END";

                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.LYY:
                    case Info.Factory.LHG:
                        // New SQL 10/09
                        sql = $@"SET NOCOUNT ON;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory    VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @ChemicalIDss NVARCHAR(250) = @ChemicalIDsss;
DECLARE @Qty_DM     DECIMAL(18,6) = @Qty_DMs;

IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

-- 1. Tách cấu trúc hợp chất GLUES
SELECT 
    g.CLBH  COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    cz.YWPM  COLLATE DATABASE_DEFAULT AS ChemicalName,
    CONVERT(VARCHAR(100), CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6))) COLLATE DATABASE_DEFAULT AS Qty_DM
INTO #Temp_Chat_HH2
FROM [dbo].[GLUES] g
LEFT JOIN [dbo].[CLZL] cz 
    ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

-- 2. Kiểm tra và trả về kết quả
IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        hh2.ChemicalID, 
        hh2.ChemicalIDs, 
        hh2.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        hh2.Qty_DM
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID   = hh2.ChemicalID 
       AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
       AND wl.ReportDate   = @ReportDate 
       AND wl.ReportTime   = @ReportTime 
       AND wl.Factory      = @Factory
    WHERE hh2.ChemicalIDs = @ChemicalIDss;
END
ELSE
BEGIN
    -- Lọc trực tiếp mã @ChemicalID, không quét toàn bộ bảng chi tiết
    ;WITH SingleChemical AS (
        SELECT 
            d.ChemicalID,
            COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS ChemicalName,
            CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM
        FROM dbo.QIP_Chemical_report_detail d
        INNER JOIN dbo.QIP_Chemical_report r 
            ON d.ReportID = r.ReportID
        LEFT JOIN dbo.QIP_Chemical_List b 
            ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
        LEFT JOIN [dbo].[clzl] c 
            ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
        WHERE r.ReportDate = @ReportDate 
          AND r.Factory    = @Factory 
          AND r.ReportTime = @ReportTime
          AND d.ChemicalID = @ChemicalID
          AND d.ChemicalID LIKE 'WP%'
          AND NOT EXISTS (
              SELECT 1 FROM dbo.We_Chemical_Not_Weigh w 
              WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
          )
        GROUP BY d.ChemicalID, COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT)
    )
    SELECT 
        sc.ChemicalID, 
        sc.ChemicalID AS ChemicalIDs, 
        sc.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        sc.Qty_DM
    FROM SingleChemical sc
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID = sc.ChemicalID COLLATE DATABASE_DEFAULT
       AND wl.ReportDate = @ReportDate 
       AND wl.ReportTime = @ReportTime 
       AND wl.Factory    = @Factory
    WHERE sc.ChemicalID = @ChemicalIDss;
END;";
                        sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                        sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                        {
                            if (hasBatchNo)
                                cmd.Parameters.AddWithValue("@BatchNo", batchNo);

                            cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                            cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                            cmd.Parameters.AddWithValue("@Factorys", Factory);
                            cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                            cmd.Parameters.AddWithValue("@ChemicalIDsss", ChemicalIDss);
                            cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                            cmd.CommandTimeout = 120;
                            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                            {
                                da.Fill(dataTable);
                                var trubi = await Weigh_Chemical_Tru_Bi(dataTable);
                                if (trubi.newqty > 0)
                                    foreach (System.Data.DataRow item in dataTable.Rows)
                                    {
                                        if (item["Chemicalids"].ToString() == trubi.ids)
                                        {
                                            item["Qty_DM"] = trubi.newqty;
                                        }
                                    }
                            }
                        }
                        break;
                    case Info.Factory.LYV:
                    case Info.Factory.LVL:
                        
                        sql = $@"IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL 
		                                                BEGIN DROP TABLE #Temp_Chemicals END 
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_Chat_HH END
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
		                                                BEGIN DROP TABLE #Temp_Chat_HH2 END	

		                                                declare @ReportDate varchar(20) = @ReportDates;
		                                                declare @Factory varchar(20) = @Factorys;
		                                                declare @ReportTime varchar(20) = @ReportTimes;
		                                                declare @ChemicalID varchar(20) = @ChemicalIDs;
		                                                declare @ChemicalIDss Nvarchar(250) = @ChemicalIDsss;
                                                        declare @Qty_DM decimal(18,6) = @Qty_DMs;
		                                                IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                SELECT ReportID ,Stage, ReportTime,ReportDate, Factory
		                                                INTO #Temp_BaoBieus
		                                                FROM QIP_Chemical_report 
		                                                WHERE 1=1 
		                                                AND ReportDate = @ReportDate AND Factory= @Factory 
		                                                AND ReportTime  = @ReportTime 
		                                                group by  ReportID ,Stage, ReportTime,ReportDate, Factory
		                                                --------------------------------
		                                                IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_Chemicals END  
		                                                SELECT A.*,CASE WHEN ISNULL(ywpm ,'') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName 
		                                                INTO #Temp_Chemicals
		                                                FROM (SELECT QIP_Chemical_report_detail.ChemicalID,NormQty 
				                                                FROM dbo.QIP_Chemical_report_detail 
				                                                LEFT JOIN dbo.QIP_Chemical_2htimes 
				                                                ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT
				                                                WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus)
				                                                ) A 
		                                                LEFT JOIN QIP_Chemical_List B ON A.ChemicalID  = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
		                                                LEFT JOIN (SELECT cldh,ywpm 
					                                                FROM clzl
					                                                WHERE cldh COLLATE SQL_Latin1_General_CP1_CI_AS IN (SELECT ChemicalID  COLLATE SQL_Latin1_General_CP1_CI_AS
									                                                FROM QIP_Chemical_report_detail 
									                                                WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus) )
					                                                ) C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                        WHERE left(a.ChemicalID,2) ='WP' 
		                                               AND A.ChemicalID NOT IN (select ChemicalID
						                                                            from We_Chemical_Not_Weigh
						                                                            group by ChemicalID)						                                                           	
	                                                        ORDER BY A.ChemicalID	
                                                         
		                                                --------------------------------
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_Chat_HH END
		                                                select cha.ChemicalID ,  cha.ChemicalID ChemicalIDs ,cha.ChemicalName, convert(decimal(18,6),sum(cha.NormQty))Qty_DM
		                                                INTO #Temp_Chat_HH
		                                                from #Temp_Chemicals cha
		                                                where  ChemicalID = @ChemicalID  
		                                                group by  cha.ChemicalID ,cha.ChemicalName
	                                                --------------------------------
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
		                                                BEGIN DROP TABLE #Temp_Chat_HH2 END		
		                                                select GLUES.CLBH  COLLATE DATABASE_DEFAULT ChemicalID 
			                                                , GLUES.CLBH_S  COLLATE DATABASE_DEFAULT ChemicalIDs
			                                                , CLZL.YWPM   COLLATE DATABASE_DEFAULT ChemicalName
                                                            , CONVERT(VARCHAR(100), CAST(ISNULL(GLUES.ZhPercent , 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)))  COLLATE DATABASE_DEFAULT  Qty_DM
			                                                INTO #Temp_Chat_HH2
		                                                from GLUES 
		                                                left join CLZL  on GLUES.CLBH_S  COLLATE DATABASE_DEFAULT = CLZL.CLDH  COLLATE DATABASE_DEFAULT
		                                                where  GLUES.CLBH  COLLATE DATABASE_DEFAULT = @ChemicalID 
		                                                --------------------------------
		                                                IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2 WHERE isnull(ChemicalID,'') <> '')
		                                                BEGIN
			                                                SELECT  hh2.ChemicalID, hh2.ChemicalIDs, hh2.ChemicalName
				                                               , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                            ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]	

                                                                , hh2.Qty_DM			
			                                                FROM #Temp_Chat_HH2 hh2
			                                                LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh2.ChemicalID and wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
			                                                and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory and wl.ChemicalID=@ChemicalID 
			                                                WHERE hh2.ChemicalIDs = @ChemicalIDss
		                                                END
		                                                ELSE
		                                                BEGIN
			                                                SELECT  hh1.ChemicalID , hh1.ChemicalIDs, hh1.ChemicalName		
			                                                , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                        ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]
                                                            
                                                            , hh1.Qty_DM			
			                                                FROM #Temp_Chat_HH hh1
			                                                LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh1.ChemicalID  COLLATE DATABASE_DEFAULT
			                                                and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory  and wl.ChemicalID=@ChemicalID 
			                                               WHERE hh1.ChemicalIDs = @ChemicalIDss
		                                                END";
                        sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                        sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                        {
                            if (hasBatchNo)
                                cmd.Parameters.AddWithValue("@BatchNo", batchNo);

                            cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                            cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                            cmd.Parameters.AddWithValue("@Factorys", Factory);
                            cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                            cmd.Parameters.AddWithValue("@ChemicalIDsss", ChemicalIDss.Replace("-",""));
                            cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                            cmd.CommandTimeout = 120;
                            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                            {
                                da.Fill(dataTable);
                                var trubi = await Weigh_Chemical_Tru_Bi(dataTable);
                                if (trubi.newqty > 0)
                                    foreach (System.Data.DataRow item in dataTable.Rows)
                                    {
                                        if (item["Chemicalids"].ToString() == trubi.ids)
                                        {
                                            item["Qty_DM"] = trubi.newqty;
                                        }
                                    }
                            }
                        }
                        break;
                 
                    case Info.Factory.JZS:
                        //old sql 
                        sql = $@"IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL 
		                                                BEGIN DROP TABLE #Temp_Chemicals END 
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_Chat_HH END
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
		                                                BEGIN DROP TABLE #Temp_Chat_HH2 END	

		                                                declare @ReportDate varchar(20) = @ReportDates;
		                                                declare @Factory varchar(20) = @Factorys;
		                                                declare @ReportTime varchar(20) = @ReportTimes;
		                                                declare @ChemicalID varchar(20) = @ChemicalIDs;
		                                                declare @ChemicalIDss Nvarchar(250) = @ChemicalIDsss;
                                                        declare @Qty_DM decimal(18,6) = @Qty_DMs;
		                                                IF OBJECT_ID('tempdb..#Temp_BaoBieus') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_BaoBieus END 
		                                                SELECT ReportID ,Stage, ReportTime,ReportDate, Factory
		                                                INTO #Temp_BaoBieus
		                                                FROM QIP_Chemical_report 
		                                                WHERE 1=1 
		                                                AND ReportDate = @ReportDate AND Factory= @Factory 
		                                                AND ReportTime  = @ReportTime 
		                                                group by  ReportID ,Stage, ReportTime,ReportDate, Factory
		                                                --------------------------------
		                                                IF OBJECT_ID('tempdb..#Temp_Chemicals') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_Chemicals END  
		                                                SELECT A.*,CASE WHEN ISNULL(ywpm ,'') <> '' THEN ywpm ELSE ChemicalName COLLATE SQL_Latin1_General_CP1_CI_AS END AS ChemicalName 
		                                                INTO #Temp_Chemicals
		                                                FROM (SELECT QIP_Chemical_report_detail.ChemicalID,NormQty 
				                                                FROM dbo.QIP_Chemical_report_detail 
				                                                LEFT JOIN dbo.QIP_Chemical_2htimes 
				                                                ON QIP_Chemical_2htimes.ChemicalID COLLATE DATABASE_DEFAULT = QIP_Chemical_report_detail.ChemicalID COLLATE DATABASE_DEFAULT
				                                                WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus)
				                                                ) A 
		                                                LEFT JOIN QIP_Chemical_List B ON A.ChemicalID  = B.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
		                                                LEFT JOIN (SELECT cldh,ywpm 
					                                                FROM clzl
					                                                WHERE cldh COLLATE SQL_Latin1_General_CP1_CI_AS IN (SELECT ChemicalID  COLLATE SQL_Latin1_General_CP1_CI_AS
									                                                FROM QIP_Chemical_report_detail 
									                                                WHERE ReportID in (SELECT ReportID FROM #Temp_BaoBieus) )
					                                                ) C ON C.cldh = A.ChemicalID COLLATE SQL_Latin1_General_CP1_CI_AS
                                                        WHERE left(a.ChemicalID,2) ='WP' 
		                                               AND A.ChemicalID NOT IN (select ChemicalID
						                                                            from We_Chemical_Not_Weigh
						                                                            group by ChemicalID)						                                                           	
	                                                        ORDER BY A.ChemicalID	
                                                         
		                                                --------------------------------
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH') IS NOT NULL    
		                                                BEGIN DROP TABLE #Temp_Chat_HH END
		                                                select cha.ChemicalID ,  cha.ChemicalID ChemicalIDs ,cha.ChemicalName, convert(decimal(18,6),sum(cha.NormQty))Qty_DM
		                                                INTO #Temp_Chat_HH
		                                                from #Temp_Chemicals cha
		                                                where  ChemicalID = @ChemicalID  
		                                                group by  cha.ChemicalID ,cha.ChemicalName
	                                                --------------------------------
		                                                IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL   
		                                                BEGIN DROP TABLE #Temp_Chat_HH2 END		
		                                                select [dbo].GLUES.CLBH  COLLATE DATABASE_DEFAULT ChemicalID 
			                                                , [dbo].GLUES.CLBH_S  COLLATE DATABASE_DEFAULT ChemicalIDs
			                                                , clzl.YWPM   COLLATE DATABASE_DEFAULT ChemicalName
                                                            , CONVERT(VARCHAR(100), CAST(ISNULL([dbo].GLUES.ZhPercent , 0) / 100.0 * @Qty_DM AS DECIMAL(18,6)))  COLLATE DATABASE_DEFAULT  Qty_DM
			                                                INTO #Temp_Chat_HH2
		                                                from [dbo].GLUES 
		                                                left join clzl  on [dbo].GLUES.CLBH_S  COLLATE DATABASE_DEFAULT = clzl.CLDH  COLLATE DATABASE_DEFAULT
		                                                where  [dbo].GLUES.CLBH  COLLATE DATABASE_DEFAULT = @ChemicalID 
		                                                --------------------------------
		                                                IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2 WHERE isnull(ChemicalID,'') <> '')
		                                                BEGIN
			                                                SELECT  hh2.ChemicalID, hh2.ChemicalIDs, hh2.ChemicalName
				                                               , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                            ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]	

                                                                , hh2.Qty_DM			
			                                                FROM #Temp_Chat_HH2 hh2
			                                                LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh2.ChemicalID and wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
			                                                and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory and wl.ChemicalID=@ChemicalID 
			                                                WHERE hh2.ChemicalIDs = @ChemicalIDss
		                                                END
		                                                ELSE
		                                                BEGIN
			                                                SELECT  hh1.ChemicalID , hh1.ChemicalIDs, hh1.ChemicalName		
			                                                , CASE WHEN UPPER(wl.Unit) = 'G' THEN convert(DECIMAL(18,6),ISNULL(wl.Weight, 0) / 1000.0)
						                                        ELSE convert(decimal(18,3),ISNULL(wl.Weight, 0)) END [Weight]
                                                            
                                                            , hh1.Qty_DM			
			                                                FROM #Temp_Chat_HH hh1
			                                                LEFT JOIN Weigh_Chemical wl on wl.ChemicalID = hh1.ChemicalID  COLLATE DATABASE_DEFAULT
			                                                and wl.ReportDate=@ReportDate and wl.ReportTime=@ReportTime and wl.Factory=@Factory  and wl.ChemicalID=@ChemicalID 
			                                               WHERE hh1.ChemicalIDs = @ChemicalIDss
		                                                END";
                        //AI improve sql

                        sql = $@"SET NOCOUNT ON;

DECLARE @ReportDate VARCHAR(20) = @ReportDates;
DECLARE @Factory    VARCHAR(20) = @Factorys;
DECLARE @ReportTime VARCHAR(20) = @ReportTimes;
DECLARE @ChemicalID VARCHAR(20) = @ChemicalIDs;
DECLARE @ChemicalIDss NVARCHAR(250) = @ChemicalIDsss;
DECLARE @Qty_DM     DECIMAL(18,6) = @Qty_DMs;

IF OBJECT_ID('tempdb..#Temp_Chat_HH2') IS NOT NULL DROP TABLE #Temp_Chat_HH2;

-- 1. Tách cấu trúc hợp chất GLUES
SELECT 
    g.CLBH  COLLATE DATABASE_DEFAULT AS ChemicalID,
    g.CLBH_S COLLATE DATABASE_DEFAULT AS ChemicalIDs,
    cz.YWPM  COLLATE DATABASE_DEFAULT AS ChemicalName,
    CONVERT(VARCHAR(100), CAST(ISNULL(g.ZhPercent, 0) / 100.0 * @Qty_DM AS DECIMAL(18,6))) COLLATE DATABASE_DEFAULT AS Qty_DM
INTO #Temp_Chat_HH2
FROM [dbo].[GLUES] g
LEFT JOIN [dbo].[CLZL] cz 
    ON g.CLBH_S COLLATE DATABASE_DEFAULT = cz.CLDH COLLATE DATABASE_DEFAULT
WHERE g.CLBH COLLATE DATABASE_DEFAULT = @ChemicalID;

-- 2. Kiểm tra và trả về kết quả
IF EXISTS (SELECT 1 FROM #Temp_Chat_HH2)
BEGIN
    SELECT 
        hh2.ChemicalID, 
        hh2.ChemicalIDs, 
        hh2.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        hh2.Qty_DM
    FROM #Temp_Chat_HH2 hh2
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID   = hh2.ChemicalID 
       AND wl.ChemicalID_S = hh2.ChemicalIDs COLLATE DATABASE_DEFAULT
       AND wl.ReportDate   = @ReportDate 
       AND wl.ReportTime   = @ReportTime 
       AND wl.Factory      = @Factory
    WHERE hh2.ChemicalIDs = @ChemicalIDss;
END
ELSE
BEGIN
    -- Lọc trực tiếp mã @ChemicalID, không quét toàn bộ bảng chi tiết
    ;WITH SingleChemical AS (
        SELECT 
            d.ChemicalID,
            COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT) AS ChemicalName,
            CONVERT(DECIMAL(18,6), SUM(d.NormQty)) AS Qty_DM
        FROM dbo.QIP_Chemical_report_detail d
        INNER JOIN dbo.QIP_Chemical_report r 
            ON d.ReportID = r.ReportID
        LEFT JOIN dbo.QIP_Chemical_List b 
            ON d.ChemicalID = b.ChemicalID COLLATE DATABASE_DEFAULT
        LEFT JOIN [dbo].[clzl] c 
            ON d.ChemicalID = c.cldh COLLATE DATABASE_DEFAULT
        WHERE r.ReportDate = @ReportDate 
          AND r.Factory    = @Factory 
          AND r.ReportTime = @ReportTime
          AND d.ChemicalID = @ChemicalID
          AND d.ChemicalID LIKE 'WP%'
          AND NOT EXISTS (
              SELECT 1 FROM dbo.We_Chemical_Not_Weigh w 
              WHERE w.ChemicalID COLLATE DATABASE_DEFAULT = d.ChemicalID COLLATE DATABASE_DEFAULT
          )
        GROUP BY d.ChemicalID, COALESCE(c.ywpm, b.ChemicalName COLLATE DATABASE_DEFAULT)
    )
    SELECT 
        sc.ChemicalID, 
        sc.ChemicalID AS ChemicalIDs, 
        sc.ChemicalName,
        CASE 
            WHEN UPPER(wl.Unit) = 'G' THEN CONVERT(DECIMAL(18,6), ISNULL(wl.Weight, 0) / 1000.0)
            ELSE CONVERT(DECIMAL(18,3), ISNULL(wl.Weight, 0)) 
        END AS [Weight],
        sc.Qty_DM
    FROM SingleChemical sc
    LEFT JOIN dbo.Weigh_Chemical wl 
        ON wl.ChemicalID = sc.ChemicalID COLLATE DATABASE_DEFAULT
       AND wl.ReportDate = @ReportDate 
       AND wl.ReportTime = @ReportTime 
       AND wl.Factory    = @Factory
    WHERE sc.ChemicalID = @ChemicalIDss;
END;";
                        sql = AppendBatchNoFilterToWl(sql, hasBatchNo);
                        sql = await PrepareWeighModeSqlAsync(sql);
                using (SqlCommand cmd = new SqlCommand(RouteFormulaSources(sql), this.con))
                        {
                            if (hasBatchNo)
                                cmd.Parameters.AddWithValue("@BatchNo", batchNo);

                            cmd.Parameters.AddWithValue("@ReportDates", ReportDate);
                            cmd.Parameters.AddWithValue("@ReportTimes", ReportTime);
                            cmd.Parameters.AddWithValue("@Factorys", Factory);
                            cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalID);
                            cmd.Parameters.AddWithValue("@ChemicalIDsss", ChemicalIDss);
                            cmd.Parameters.AddWithValue("@Qty_DMs", Qty_DM);
                            cmd.CommandTimeout = 120;
                            using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                            {
                                da.Fill(dataTable);
                                var trubi = await Weigh_Chemical_Tru_Bi(dataTable);
                                if (trubi.newqty > 0)
                                    foreach (System.Data.DataRow item in dataTable.Rows)
                                    {
                                        if (item["Chemicalids"].ToString() == trubi.ids)
                                        {
                                            item["Qty_DM"] = trubi.newqty;
                                        }
                                    }
                            }
                        }
                        break;
               
                    default:
                        break;
                }


               

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($" _Tim_Hoa_Chat_HanBao: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" _Tim_Hoa_Chat_HanBao: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _Tim_Hoa_Chat_HanBao: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }

            return dataTable;
        }
        public List<Cls.InfoScanner> LastInsertedScanLocks { get; private set; } = new List<Cls.InfoScanner>();

        public async Task _Insert_ScanLock()
        {
            bool kq = false;
            var inserted = new List<Cls.InfoScanner>();
            LastInsertedScanLocks = inserted;

            try
            {
                string sql = @"INSERT INTO QIP_Chemical_ScanLock
                                                                (
                                                                    ImportDate,
                                                                    Timework,
                                                                    RY,
                                                                    Lean
                                                                )
                                                                VALUES
                                                                (
                                                                    @Today,
                                                                    @Timework,
                                                                    @RY,
                                                                    @Lean
                                                                )";
                var lstLock = Cls.Info.LockScanner;
                
                if (lstLock != null && lstLock.Any()) //AI modified: Danh sách khóa có thể chưa được khởi tạo.
                    foreach (var item in lstLock)
                    {
                        string select = $@"SELECT * FROM QIP_Chemical_ScanLock 
                                                Where ImportDate = '{item.ImportDate}'
                                                        and Timework = '{item.WorkTime}' 
                                                        and Ry = '{item.RY}' 
                                                        and Lean = '{item.Lean}'";
                        var ta = await DB_SQL.ConnectDB.FillDataTable(select, DB_SQL.Database.EIP);

                        if (ta.Rows.Count == 0)
                        {
                            kq = await DB_SQL.ConnectDB.Update_Parameter(sql, new string[] { item.ImportDate, item.WorkTime, item.RY, item.Lean }, DB_SQL.Database.EIP);
                            if (kq)
                            {
                                inserted.Add(new Cls.InfoScanner
                                {
                                    ImportDate = item.ImportDate,
                                    WorkTime = item.WorkTime,
                                    RY = item.RY,
                                    Lean = item.Lean
                                });
                            }
                            Debug.WriteLine($"Insert {item.Lean}-{item.RY}-{item.WorkTime}");
                        }

                    }
            }
            catch (Exception)
            {
                throw;
            }
            // DB_SQL owns the connections above. Never close this.con from this operation.
        }

        //AI modified: Trả Task để luồng hủy chờ xóa khóa và bắt được lỗi bất đồng bộ.
        public Task _Delete_ScanLock()
        {
            return _Delete_ScanLock(Cls.Info.LockScanner);
        }

        public async Task _Delete_ScanLock(IEnumerable<Cls.InfoScanner> items)
        {
            var sql = @"DELETE FROM QIP_Chemical_ScanLock where (ImportDate = @Today and Timework =@timework and ry = @ry and Lean = @lean)";
            var lstLock = items == null ? null : items.ToList();
            try
            {
                if (lstLock != null && lstLock.Any()) //AI modified: Danh sách khóa có thể chưa được khởi tạo.
                    foreach (var item in lstLock)
                    {

                        var kq = await DB_SQL.ConnectDB.Update_Parameter(sql, new string[] { item.ImportDate, item.WorkTime, item.RY, item.Lean }, DB_SQL.Database.EIP);
                        Debug.WriteLine($"Delete {item.Lean}-{item.RY}-{item.WorkTime}");

                    }
            }
            catch (Exception)
            {
                throw;
            }
            // DB_SQL owns the connections above. Never close this.con from this operation.
        }

        public async Task<bool> _Insert_Can(string ReportDate, string ReportTime
            , string Factory, string Stage, string ChemicalID, decimal Weight
            , string Unit, string UserID, string ChemicalID_S, string Percentage, string IPLocal_Machine
            , decimal _So_Can, decimal _Max, decimal _Min, string QrCode_Box, string Temp, string Humidity, int batchNo = 1)
        {
            if (batchNo < 1) throw new ArgumentOutOfRangeException(nameof(batchNo), "Số mẻ phải lớn hơn hoặc bằng 1.");
            try
            {

                if (_So_Can < _Min || _So_Can > _Max)
                {
                    throw new Exception($"Số cân ({_So_Can} kg) không đúng định mức [{_Min} - {_Max}]!");
                }

                await CloseConnect(this.con);

                await OpenConnect(con);
                bool hasBatchNo = await HasBatchNoColumnAsync();
                await EnsureSplitBatchKeyAsync(batchNo, hasBatchNo);
                bool hasExtra = await HasExtraColumnAsync();
                if(ExtraMode)await EnsureExtraSupportedAsync();
                string sql = hasBatchNo
                    ? $@"INSERT INTO Weigh_Chemical (ReportDate, ReportTime, Factory, Stage, ChemicalID, Weight, Unit, UserID, UserDate, YN, ChemicalID_S, Percentage,IPLocal_Machine, QrCode_Box, Temp, Humidity, [{GetBatchColumnName()}])
                               VALUES (@ReportDate, @ReportTime, @Factory, @Stage, @ChemicalID, @Weight, @Unit, @UserID, GETDATE(), '1', @ChemicalID_S, @Percentage, @IPLocal_Machine ,@QrCode_Box, @Temp, @Humidity, @BatchNo)"
                    : @"INSERT INTO Weigh_Chemical (ReportDate, ReportTime, Factory, Stage, ChemicalID, Weight, Unit, UserID, UserDate, YN, ChemicalID_S, Percentage,IPLocal_Machine, QrCode_Box, Temp, Humidity)
                               VALUES (@ReportDate, @ReportTime, @Factory, @Stage, @ChemicalID, @Weight, @Unit, @UserID, GETDATE(), '1', @ChemicalID_S, @Percentage, @IPLocal_Machine ,@QrCode_Box, @Temp, @Humidity)";

                if(hasExtra)
                {
                    int valuesAt=sql.IndexOf("VALUES",StringComparison.Ordinal);
                    sql=sql.Substring(0,valuesAt).Replace(", Humidity",", Humidity, Is_Extra")
                        +sql.Substring(valuesAt).Replace("@Humidity","@Humidity, @IsExtra");
                }
                // The ID-only primary key does not prevent duplicate business batches.
                // Keep the locked existence check and insert in one serializable transaction.
                string modeFilter = hasExtra ? (ExtraMode ? " AND ISNULL(Is_Extra,0)=1" : " AND ISNULL(Is_Extra,0)<>1") : "";
                string batchFilter = hasBatchNo ? $" AND ISNULL([{GetBatchColumnName()}], 1) = @BatchNo" : string.Empty;
                sql = @"IF EXISTS (SELECT 1 FROM dbo.Weigh_Chemical WITH (UPDLOCK, HOLDLOCK)
                    WHERE ReportDate=@ReportDate AND ReportTime=@ReportTime AND Factory=@Factory
                      AND ChemicalID=@ChemicalID AND ChemicalID_S=@ChemicalID_S" + batchFilter + modeFilter + @")
                    RAISERROR(N'Mẻ %d đã có dữ liệu cân. Vui lòng tải lại và kiểm tra trước khi cân lại.',16,1,@BatchNo);
                    ELSE " + sql;

                if(ExtraMode)
                    sql=@"IF EXISTS(SELECT 1 FROM dbo.Weigh_Chemical WITH(UPDLOCK,HOLDLOCK) WHERE ReportDate=@ReportDate AND ReportTime=@ReportTime AND Factory=@Factory
                        AND ChemicalID=@ChemicalID AND ISNULL(["+GetBatchColumnName()+@"],1)=@BatchNo AND Is_Extra=1
                        AND ISNULL(QrCode_Box,'')<>ISNULL(@QrCode_Box,''))
                        RAISERROR(N'Lượt cân thêm đã được thùng khác sử dụng. Chưa lưu; vui lòng tải lại.',16,1);
                        ELSE "+sql;
                var cleanPer = (Percentage ?? string.Empty).Trim().TrimEnd('%').Trim();
                var per = decimal.TryParse(cleanPer, out decimal a) ? a : 0.0m;
                Percentage = per.ToString();
                var _weight = decimal.TryParse(Weight.ToString(), out decimal w)? w:0.0m;

               

                using (var transaction = con.BeginTransaction(IsolationLevel.Serializable))
                using (SqlCommand cmd = new SqlCommand(sql, con, transaction))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@ReportDate", ReportDate);
                    cmd.Parameters.AddWithValue("@ReportTime", ReportTime);
                    cmd.Parameters.AddWithValue("@Factory", Factory);
                    cmd.Parameters.AddWithValue("@Stage", ExtraMode ? (object)DBNull.Value : ((object)Stage ?? DBNull.Value));
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    cmd.Parameters.AddWithValue("@Weight", _weight);
                    cmd.Parameters.AddWithValue("@Unit", Unit);
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    cmd.Parameters.AddWithValue("@ChemicalID_S", ChemicalID_S);
                    cmd.Parameters.AddWithValue("@Percentage", Percentage);
                    cmd.Parameters.AddWithValue("@IPLocal_Machine", IPLocal_Machine);
                    cmd.Parameters.AddWithValue("@QrCode_Box", QrCode_Box);
                    cmd.Parameters.AddWithValue("@Temp", Temp);
                    cmd.Parameters.AddWithValue("@Humidity", Humidity);
                    cmd.Parameters.AddWithValue("@BatchNo", batchNo);
                    if(hasExtra)cmd.Parameters.AddWithValue("@IsExtra",ExtraMode?1:0);
                    if(ActiveSaveAttempt?.IsCancellationRequested?.Invoke()==true){transaction.Rollback();return false;}
                    if(ActiveSaveAttempt!=null)ActiveSaveAttempt.WriteStarted=true;
                   var ddd = await cmd.ExecuteNonQueryAsync();
                    if (ddd > 0)
                    {
                        transaction.Commit();
                        if(ActiveSaveAttempt!=null)ActiveSaveAttempt.Committed=true;
                        return true;
                    }
                    transaction.Rollback();
                    return false;
                }
               
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2627 || ex.Number == 2601)
                    throw new InvalidOperationException($"Mẻ {batchNo} của đơn chất {ChemicalID_S} đã có dữ liệu cân hoặc bị trùng khóa lưu. Vui lòng tải lại dữ liệu và kiểm tra trước khi cân lại. (ErrID: {ex.Number})", ex);

                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Insert_Can:\n{ex.Message} \n(ErrID: {ex.Number})",ex);
                }
                else
                {
                    throw new Exception($"_Insert_Can: {ex.Message} \n(ErrID: {ex.Number})",ex);
                }

            }
            //catch (Exception ex)
            //{
            //    throw new Exception("Error _Insert_Can: \n" + ex.Message + "");
            //}
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Check_Admin(string UserID)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string selectQuery = @"select case when exists (select 1 from Weigh_Limit where userid = @UserIDs  and Admin =1 ) then 1 else 0 end Limit";
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@UserIDs", UserID);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else
                        return false;

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Check_Admin: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Check_Admin: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_Admin: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Check_Limit_Weigh(string UserID)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string selectQuery = @"select case when exists (select 1 from Weigh_Limit where userid = @UserIDs ) then 1 else 0 end Limit";
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@UserIDs", UserID);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                    {
                        
                         throw new Exception($"This Account is not been permission weigh! (_Check_Limit_Weigh)");
                    }
                    else throw new Exception($"Chưa được cấp quyền cân hóa chất! (_Check_Limit_Weigh)");

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Check_Limit_Weigh:\n {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Check_Limit_Weigh:\n{ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_Limit_Weigh: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Check_Limit_IP(string IP_local)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string selectQuery = @"select case when exists (select 1 from Weigh_Setup where IP_Local_Machine = @IP_locals) then 1 else 0 end Limit_IP";
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@IP_locals", IP_local);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else 
                        if (Cls.Info.CurrentFactory == Info.Factory.LYY)
                        {
                            throw new Exception($"Your IP: {IP_local} is not installed the weigh! (_Check_Limit_IP)");                        
                        }
                        else throw new Exception($"Máy tính của bạn IP: {IP_local} chưa cài đặt cân! (_Check_Limit_IP)");

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Check_Limit_IP:\n{ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Check_Limit_IP:\n{ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_Limit_IP: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }

        public async Task<DataTable> Ds_IP_Can(string IP)
        {
            DataTable dataTable = new DataTable();
            try
            {
                //using (SqlConnection conn = new SqlConnection(ReadConnection))
                //{ 
                await CloseConnect(this.con);

                await OpenConnect(this.con);
                //await this.con.OpenAsync();
                using (SqlCommand cmd = new SqlCommand(@" select No,	IP_Local_Machine IP,	Assets, 	Name_Weigh ,UserID, UserDate
                                                        from Weigh_Setup 
                                                        where (@IP_Local_Machine IS NULL  OR LTRIM(RTRIM(@IP_Local_Machine)) = ''  OR IP_Local_Machine = @IP_Local_Machine)   ORDER by no desc;", this.con))
                {
                    cmd.Parameters.AddWithValue("@IP_Local_Machine", IP);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }
                // }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"Ds_IP_Can:\n{ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"Ds_IP_Can:\n{ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("(Ds_IP_Can)\n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }


        public async Task<DataTable> DanhSachFielSystem()
        {
            await OpenConnectUp(this.con2);
            DataTable dataTable = new DataTable();
            new SqlDataAdapter(new SqlCommand(@"select  CONVERT(bit, 0) as Chon, up.ID, up.UpdateFile,up.UserID,up.UserDate,up.Fileversion , up.Versions
                                                from Upload_File_Weigh_Chemical up
                                                where 1=1                          
                                                order by up.ID desc", this.con2)).Fill(dataTable);
            CloseConnectUp(con2);
            return dataTable;
        }


        public async Task<string> _vsr_new()
        {
            await OpenConnectUp(this.con2);

            string version = null;

            using (SqlCommand cmd = new SqlCommand(@" SELECT TOP 1 up.Versions
                                                    FROM Upload_File_Weigh_Chemical up
                                                    WHERE UpdateFile = 'Weigh_Chemical_LVL.dll'
                                                      AND ISNULL(up.Versions,'') <> ''
                                                    ORDER BY up.ID DESC ", this.con2))
            {
                var result = await cmd.ExecuteScalarAsync();
                if (result != null && result != DBNull.Value)
                    version = result.ToString();
            }

            CloseConnectUp(con2);
            return version;
        }
        public async Task<DataTable> Ds_Limit_User(string UserID)
        {
            DataTable dataTable = new DataTable();
            try
            {
                //{
                await CloseConnect(this.con);

                await OpenConnect(this.con);
                using (SqlCommand cmd = new SqlCommand(@" select No,	UserID,	UserDate,	Admin, Factory
		                                                    from Weigh_Limit
		                                                    where (@UserID IS NULL  OR LTRIM(RTRIM(@UserID)) = ''  OR UserID = @UserID)   ORDER by no desc", this.con))
                {
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }
                // }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"Ds_Limit_User: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" Ds_Limit_User: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Lỗi:(Ds_Limit_User) " + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }

        public async Task<bool> _Insert_IP_Can(string IP_Local_Machine, string Assets
         , string Name_Weigh, string UserID)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"insert into Weigh_Setup(IP_Local_Machine,	Assets, 	Name_Weigh ,UserID)
                                values( @IP_Local_Machine
                                ,@Assets
                                ,@Name_Weigh
                                ,@UserID)";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@IP_Local_Machine", IP_Local_Machine);
                    cmd.Parameters.AddWithValue("@Assets", Assets);
                    cmd.Parameters.AddWithValue("@Name_Weigh", Name_Weigh);
                    cmd.Parameters.AddWithValue("@UserID", UserID);


                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Insert_IP_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" _Insert_IP_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Insert_IP_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }


        public async Task<bool> UploadFile(string varFilePath, string version, string FileName1, string UserID, string Versionss)
        {
            try
            {
                byte[] file;
                string fileHash;
                using (var stream = new FileStream(varFilePath, FileMode.Open, FileAccess.Read))
                using (var sha256 = System.Security.Cryptography.SHA256.Create())
                {
                    file = new BinaryReader(stream).ReadBytes((int)stream.Length);
                    fileHash = BitConverter.ToString(sha256.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                }
                await OpenConnectUp(con2);
                SqlCommand cmd = new SqlCommand(@"Insert into Upload_File_Weigh_Chemical (UpdateFile,FileData,UserId,UserDate,Fileversion,YN,Versions,FileHash) 
                                                        values(@UpdateFile,@datafile,@userid,Getdate(),@version,@YN,@Versions,@FileHash) ", con2);
                cmd.Parameters.AddWithValue("@UpdateFile", FileName1);
                cmd.Parameters.AddWithValue("@userid", UserID);
                cmd.Parameters.AddWithValue("@version", version);
                cmd.Parameters.AddWithValue("@YN", 1);
                cmd.Parameters.AddWithValue("@Versions", Versionss);
                cmd.Parameters.AddWithValue("@FileHash", fileHash);
                cmd.Parameters.Add("datafile", SqlDbType.VarBinary, file.Length).Value = file;
                cmd.CommandType = CommandType.Text;
                cmd.ExecuteNonQuery();
                cmd.Dispose();
                return true;
            }
            catch (Exception ex)
            {
                throw new Exception("Update file error! \nDetail:" + ex.Message);
            }
            finally
            {
                CloseConnectUp(con2);
            }
        }

        public async Task<bool> DeleteFileSystem(int ID, string UpdateFile)
        {
            try
            {
                await OpenConnectUp(con2);
                string SQL = @"Delete From Upload_File_Weigh_Chemical Where ID = @ID and UpdateFile = @UpdateFile ";
                using (SqlCommand cmd = new SqlCommand(SQL, con2))
                {
                    cmd.Parameters.AddWithValue("@ID", ID);
                    cmd.Parameters.AddWithValue("@UpdateFile", UpdateFile);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = SQL;
                    cmd.ExecuteNonQuery();
                    cmd.Dispose();
                }

                return true;
            }
            catch (Exception ex)
            {

                throw new Exception("Error: DeleteFileSystem. " + ex.Message + "");

            }
            finally
            {
                CloseConnectUp(con2);
            }
        }

        public async Task<bool> _Update_IP_Can(string IP_Local_Machine, string Assets
      , string Name_Weigh, string UserID, string No)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"update Weigh_Setup set IP_Local_Machine = @IP_Local_Machine , Assets = @Assets , Name_Weigh = @Name_Weigh, UserID = @UserID
                                where No = @No";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@IP_Local_Machine", IP_Local_Machine);
                    cmd.Parameters.AddWithValue("@Assets", Assets);
                    cmd.Parameters.AddWithValue("@Name_Weigh", Name_Weigh);
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    cmd.Parameters.AddWithValue("@No", No);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Update_IP_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Update_IP_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Update_IP_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Delete_IP_Can(string No)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"delete Weigh_Setup where No = @No";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@No", No);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Delete_IP_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Delete_IP_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Delete_IP_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }

        }
        public async Task<bool> _Insert_User(string UserID, bool Admin, string Fac)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"insert into Weigh_Limit(UserID,	Admin, Factory) values( @UserID,@Admin,@Factory)";
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    cmd.Parameters.AddWithValue("@Factory", Fac);
                    cmd.Parameters.Add("@Admin", SqlDbType.Bit).Value = Admin ? 1 : 0;


                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Insert_User: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Insert_User: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Insert_User: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Update_User_Can(string UserID, string No, bool Admin, string Factory)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"update Weigh_Limit set UserID = @UserID , Admin = @Admin , Factory = @Factory
                                where No = @No";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    cmd.Parameters.Add("@Admin", SqlDbType.Bit).Value = Admin ? 1 : 0;
                    cmd.Parameters.AddWithValue("@No", No);
                    cmd.Parameters.AddWithValue("@Factory", Factory);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Update_User_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Update_User_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Update_User_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Delete_User_Can(string No)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"delete Weigh_Limit where No = @No";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@No", No);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Delete_User_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Delete_User_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Delete_User_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }

        }
        public async Task<bool> _Check_Weight(string ReportDate, string ReportTime
            , string Factory, string ChemicalIDs, string ChemicalID, int batchNo = 1)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                bool hasBatchNo = await HasBatchNoColumnAsync();
                string batchClause = hasBatchNo ? $"\r\n                                        and ISNULL([{GetBatchColumnName()}], 1) = @BatchNo" : string.Empty;
                string selectQuery = $@"select 1 
                                        from Weigh_Chemical 
		                                where  isnull(Weight,0)>0 
                                        and  ReportDate = @ReportDate
		                                and ReportTime  = @ReportTime
		                                and Factory= @Factory
		                                and ChemicalID = @ChemicalID
		                                and ChemicalID_S = @ChemicalIDs{batchClause}";
                selectQuery = await PrepareWeighModeSqlAsync(selectQuery);
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@ReportDate", ReportDate);
                    cmd.Parameters.AddWithValue("@ReportTime", ReportTime);
                    cmd.Parameters.AddWithValue("@Factory", Factory);
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    cmd.Parameters.AddWithValue("@ChemicalIDs", ChemicalIDs);
                    if (hasBatchNo)
                        cmd.Parameters.AddWithValue("@BatchNo", batchNo);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return false;
                    else
                        return true;

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Check_Weight: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Check_Weight: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_Weight: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Delete_Can(string ID)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"delete Weigh_Chemical where ID = @ID";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@ID", ID);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Delete_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Delete_Can: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Delete_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }

        }
        public async Task<DataTable> _Thoi_Gian(string IP)
        {
            DataTable dataTable = new DataTable();
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                using (SqlCommand cmd = new SqlCommand(@"select isnull(time,0)time from Weigh_Chemical_Time where IP_Local=@IP", this.con))
                {
                    cmd.Parameters.AddWithValue("@IP", IP);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Thoi_Gian: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Thoi_Gian: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error _Thoi_Gian: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        public async Task<bool> _Check_TG(string IP_local)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string selectQuery = @"select case when exists (select 1 from Weigh_Chemical_Time where IP_Local = @IP_locals) then 1 else 0 end IP_Local";
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@IP_locals", IP_local);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else
                        return false;

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Check_TG: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Check_TG: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_TG: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Update_TG(string IP, int TG)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @" update Weigh_Chemical_Time set Time = @times where IP_Local = @IP";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@IP", IP);
                    cmd.Parameters.AddWithValue("@times", TG);
                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Update_TG: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Update_TG: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Update_TG: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Insert_TG(string IP, int TG)
        {
            try
            {
                await CloseConnect(this.con);
                await OpenConnect(con);
                string sql = @"insert into Weigh_Chemical_Time(IP_Local,Time) values( @IP_Local,@Times)";
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@IP_Local", IP);
                    cmd.Parameters.AddWithValue("@Times", TG);
                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Insert_TG: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Insert_TG: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Insert_TG: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Check_UserID(string userid)
        {
            try
            {
                if (Cls.Info.CurrentFactory == Info.Factory.LHG || Cls.Info.CurrentFactory == Info.Factory.LVL)
                    await OpenConnect(con);
                else
                    await OpenConnect3(con);

                
                string selectQuery = "";

                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.LHG:
                        selectQuery = @"select case when EXISTS ( select 1 from LHG_HR.HRIS.dbo.Data_Person r where  r.Person_ID = @Person_ID and isnull(r.Person_Status,0)=1) then 1 else 0 END  users  ";
                        break;
                    case Info.Factory.LVL:
                        selectQuery = @"select case when EXISTS ( select 1 from LVL_HR.HRIS_TX2.dbo.Data_Person r where  r.Person_ID = @Person_ID and isnull(r.Person_Status,0)=1) then 1 else 0 END  users ";
                        break;
                    case Info.Factory.JAZ:
                        break;
                    case Info.Factory.LYY:
                    case Info.Factory.LYV:
                    case Info.Factory.JZS:
                    case Info.Factory.POL:
                        selectQuery = @"select case when EXISTS (SELECT 1 FROM Busers where userid = @userid and isnull(lock,'n')= 'n') then 1 else 0 END users";
                        break;                                            
                        
                    default:
                        break;
                }

                if (Cls.Info.CurrentFactory == Info.Factory.LHG || Cls.Info.CurrentFactory == Info.Factory.LVL)

                    using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                    {
                        cmd.Parameters.AddWithValue("@Person_ID", userid);
                        cmd.CommandType = CommandType.Text;
                        cmd.CommandText = selectQuery;
                        object result = await cmd.ExecuteScalarAsync();
                        int rowCount = result != null ? Convert.ToInt32(result) : 0;
                        cmd.Dispose();
                        if (rowCount > 0)
                            return true;
                        else
                            return false;

                    }
                else
                {

                    using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                    {
                        cmd.Parameters.AddWithValue("@userid", userid);
                        cmd.CommandType = CommandType.Text;
                        cmd.CommandText = selectQuery;
                        object result = await cmd.ExecuteScalarAsync();
                        int rowCount = result != null ? Convert.ToInt32(result) : 0;
                        cmd.Dispose();
                        if (rowCount > 0)
                            return true;
                        else
                            return false;
                    }

                    

                }


            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456,-2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Check_UserID: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Check_UserID: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Check_UserID: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Insert_Ipdata(string IP_Local_Machine, string Data_Received, string UserID)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"INSERT INTO [dbo].[Weigh_List_Data]
                                ( [IP_Local_Machine], [Data_Received], [UserID])
                                VALUES(@IP_Local_Machine, @Data_Received, @UserID)";
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@IP_Local_Machine", IP_Local_Machine);
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    cmd.Parameters.AddWithValue("@Data_Received", Data_Received);
                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($" _Insert_Ipdata: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" _Insert_Ipdata: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Insert_Ipdata: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Update_Ip_data(string IP_Local_Machine, string Data_Received, string No, string UserID)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"update Weigh_List_Data set IP_Local_Machine = @IP_Local_Machine , Data_Received = @Data_Received , UserID = @UserID
                                where No = @No";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@IP_Local_Machine", IP_Local_Machine);
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    cmd.Parameters.AddWithValue("@No", No);
                    cmd.Parameters.AddWithValue("@Data_Received", Data_Received);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($" _Update_Ip_data: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($" _Update_Ip_data: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Update_User_Can: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Delete_IPdata(string No)
        {
            try
            {
                await CloseConnect(this.con);

                await OpenConnect(con);
                string sql = @"delete Weigh_List_Data where No = @No";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@No", No);

                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456,-2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"_Delete_IPdata: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"_Delete_IPdata: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception("Error _Delete_IPdata: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }

        }
        public async Task<DataTable> Ds_TimIPData(string UserID)
        {
            DataTable dataTable = new DataTable();
            try
            {
                //{
                await CloseConnect(this.con);

                await OpenConnect(this.con);
                using (SqlCommand cmd = new SqlCommand(@" select No,	IP_Local_Machine,	Data_Received,	UserID, UserDate
		                                                    from Weigh_List_Data
		                                                    where (@UserID IS NULL  OR LTRIM(RTRIM(@UserID)) = ''  OR UserID = @UserID)
                                                             ORDER by no desc", this.con))
                {
                    cmd.Parameters.AddWithValue("@UserID", UserID);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dataTable);
                    }
                }
                // }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 ,-2};

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"Ds_Limit_User: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"Ds_Limit_User: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Lỗi:(Ds_Limit_User) " + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }
        //public async Task<DataTable> HonHopTruBaoBi(string chemicalID)
        //{
        //    return null;
        //}
        public async Task<DataTable> Ds_Temp_Humidity(string building)
        {
            string Err = "Ds_Temp_Humidity";
            DataTable dataTable = new DataTable();

          
            try
            {
                //{
                // await CloseConnect(this.con);

                // await OpenConnect(this.con);




                using (var connection = DB_SQL.ConnectDB.CreateEipReadConnection())
                using (var cmd = new SqlCommand(@"SELECT TOP (1) g.Temp, g.Humidity, g.[Hours], g.Position
                    FROM QIP_Report_TemHumGlue g
                    WHERE g.Position = @Position
                    ORDER BY g.[date] DESC;", connection))
                {
                    cmd.Parameters.AddWithValue("@Position", $"KEO{building}");
                    await connection.OpenAsync().ConfigureAwait(false);
                    await ReadTableAsync(cmd, dataTable).ConfigureAwait(false);
                }

            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456 ,-2};

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{Err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{Err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"({Err}) " + ex.Message + "");
            }
            finally
            {
                await CloseConnect(this.con);
            }
            return dataTable;
        }


        public async Task<bool> _check_acc(string _AccountID)
        {
            try
            {
                await OpenConnect3(this.con);
                string selectQuery = @" SELECT IIF(
                                            EXISTS (
                                                SELECT 1
                                                FROM AccountLinks
                                                WHERE AccountID = @AccountID
                                                  AND TypeSystem = 'Mixing Room'
                                                --  AND AccountActual = '50589'
                                                  AND Factory = 'LHG'
                                            ),
                                            1,
                                            0
                                        ) AS Result;
                                        ";
                using (SqlCommand cmds = new SqlCommand(selectQuery, con))
                {
                    cmds.Parameters.AddWithValue("@AccountID", _AccountID);

                    cmds.CommandType = CommandType.Text;
                    cmds.CommandText = selectQuery;
                    object result = cmds.ExecuteScalar();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmds.Dispose();
                    if (rowCount > 0)
                        return true;
                    else
                        return false;

                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error: check_acc: \n" + ex.Message + "");
            }
            finally
            {
                CloseConnect3(con);
            }

        }
        public async Task<DataTable> tim_AccountActual(string _AccountID)
        {
            DataTable dataTable = new DataTable();
            string err = "tim_AccountActual";
            try
            {
                await OpenConnect3(this.con);
                var cmd = new SqlCommand(@"select  AccountActual
                                            from AccountLinks 
                                            where AccountID = @AccountID 
                                            and Factory ='LHG'
                                            and TypeSystem='Mixing Room'", con);
                cmd.CommandTimeout = 180;
                cmd.Parameters.AddWithValue("@AccountID", (object)_AccountID ?? DBNull.Value);
                //cmd.Parameters.AddWithValue("@tungay", new DateTime(tungay.Year, tungay.Month, tungay.Day));
                //cmd.Parameters.AddWithValue("@denngay", new DateTime(denngay.Year, denngay.Month, denngay.Day));

                new SqlDataAdapter(cmd).Fill(dataTable);
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}: \n" + ex.Message + "");
            }
            finally
            {
                CloseConnect3(con);
            }
            return dataTable;


        }

        public async Task<DataTable> _tim_user_tren_Weigh_Chemical(string _AccountActual)
        {
            DataTable dataTable = new DataTable();
            string err = "_tim_user_tren_Weigh_Chemical";
            try
            {
                await OpenConnect(this.con);
                var cmd = new SqlCommand(@"	Select UserID
                                            from Weigh_Limit where UserID = @UserID", con);
                cmd.CommandTimeout = 180;
                cmd.Parameters.AddWithValue("@UserID", (object)_AccountActual ?? DBNull.Value);
                //cmd.Parameters.AddWithValue("@tungay", new DateTime(tungay.Year, tungay.Month, tungay.Day));
                //cmd.Parameters.AddWithValue("@denngay", new DateTime(denngay.Year, denngay.Month, denngay.Day));

                new SqlDataAdapter(cmd).Fill(dataTable);
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
            return dataTable;

        }
        public async Task<DataTable> tim_hoachat (string Ma, string Ten)
        {
            DataTable dataTable = new DataTable();
            string err = "tim_hoachat";
            try
            {
                await OpenConnect(con);
                string sql = "";
                switch (Cls.Info.CurrentFactory)
                {
                    case Info.Factory.POL:
                        
                    case Info.Factory.LYV:
                        
                    case Info.Factory.LYY:
                        
                    case Info.Factory.LHG:
                    case Info.Factory.JAZ:
                       
                    case Info.Factory.LVL:
                        sql = @"DECLARE @cldh varchar(50) = @ma;
                                    DECLARE @ywpm varchar(250) = @ten;

                                    SELECT convert(bit,0)cheks, cl.cldh, cl.ywpm
                                    FROM clzl cl
                                    WHERE (NULLIF(@cldh, '') IS NULL OR cl.cldh LIKE '%' + @cldh + '%')
                                      AND (NULLIF(@ywpm, '') IS NULL  OR cl.ywpm LIKE '%' + @ywpm + '%')
                                      AND left(cl.cldh,2) = 'WP' AND ISNULL(cl.ywpm,'')<>''
                                    ORDER BY cl.cldh DESC";
                        break;
                        
                    case Info.Factory.JZS:
                        sql = @"DECLARE @cldh varchar(50) = @ma;
                                    DECLARE @ywpm varchar(250) = @ten;

                                    SELECT convert(bit,0)cheks, cl.cldh, cl.ywpm
                                    FROM clzl cl
                                    WHERE (NULLIF(@cldh, '') IS NULL OR cl.cldh LIKE '%' + @cldh + '%')
                                      AND (NULLIF(@ywpm, '') IS NULL  OR cl.ywpm LIKE '%' + @ywpm + '%')
                                      AND left(cl.cldh,2) = 'WP' AND ISNULL(cl.ywpm,'')<>''
                                    ORDER BY cl.cldh DESC";
                        break;
                   
                    default:
                        break;
                }
                var cmd = new SqlCommand(sql, con);
                cmd.CommandTimeout = 180;
                //cmd.Parameters.AddWithValue("@So", (object)so ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ma", Ma);
                cmd.Parameters.AddWithValue("@ten", Ten);

                new SqlDataAdapter(cmd).Fill(dataTable);
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
            return dataTable;


        }
        public async Task<DataTable> tim_hoa_chat_khong_can(string Ma, string Ten)
        {
            DataTable dataTable = new DataTable();
            string err = "tim_hoa_chat_khong_can";
            try
            {

                await OpenConnect(con);

                var cmd = new SqlCommand($@"DECLARE @ChemicalID varchar(50) = NULL;
                                           DECLARE @ChemicalName varchar(250) = NULL;

                                        SELECT convert(bit,0)cheks, cl.ChemicalID, cl.ChemicalName, cl.UserID, cl.UserDate
                                        FROM We_Chemical_Not_Weigh cl
                                        WHERE (NULLIF(@ChemicalID, '') IS NULL OR cl.ChemicalID LIKE '%' + @ChemicalID + '%')
                                            AND (NULLIF(@ChemicalName, '') IS NULL  OR cl.ChemicalName LIKE '%' + @ChemicalName + '%')
                                        ORDER BY cl.ChemicalID DESC", con);
                cmd.CommandTimeout = 180;
                //cmd.Parameters.AddWithValue("@So", (object)so ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ma", Ma);
                cmd.Parameters.AddWithValue("@ten", Ten);

                new SqlDataAdapter(cmd).Fill(dataTable);






            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
            return dataTable;


        }

        public async Task<bool> _Insert_Not_Chemical(string ChemicalID, string ChemicalName, string UserID)
        {
            string err = "_Insert_Not_Chemical";
            try
            {
                await OpenConnect(con);
                string sql = $@"INSERT INTO dbo.We_Chemical_Not_Weigh
                                (
                                    ChemicalID,
                                    ChemicalName,
                                    UserID
                                )
                                VALUES
                                (
                                    @ChemicalID,
                                    @ChemicalName,
                                    @UserID                                  
                                );";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    cmd.Parameters.AddWithValue("@ChemicalName", ChemicalName);
                    cmd.Parameters.AddWithValue("@UserID", UserID);                  
                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"({err}) " + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
        public async Task<bool> _Delete_Not_Chemical(string ChemicalID)
        {
            string err = "_Delete_Not_Chemical";
            try
            {
                await OpenConnect(con);
                string sql = $@"delete We_Chemical_Not_Weigh where ChemicalID = @ChemicalID";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    await cmd.ExecuteNonQueryAsync();
                }
                return true;
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"({err}) " + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }

        public async Task<bool> _Check_Exists_Not_Chemical(string ChemicalID)
        {
            string err = "_Check_Exists_Not_Chemical";
            try
            {
                await OpenConnect(con);
                string selectQuery = $@"select case when EXISTS 
                                        (select 1 from We_Chemical_Not_Weigh r where  r.ChemicalID = @ChemicalID A )
                                        then 1 else 0 END ChemicalID";
                using (SqlCommand cmd = new SqlCommand(selectQuery, con))
                {
                    cmd.Parameters.AddWithValue("@ChemicalID", ChemicalID);
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = selectQuery;
                    object result = await cmd.ExecuteScalarAsync();
                    int rowCount = result != null ? Convert.ToInt32(result) : 0;
                    cmd.Dispose();
                    if (rowCount > 0)
                        return true;
                    else
                        return false;

                }
            }
            catch (SqlException ex)
            {
                int[] networkErrorCodes = { 2, 53, 258, 10054, 10060, 4060, 18456, -2 };

                if (Array.Exists(networkErrorCodes, code => code == ex.Number))
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }
                else
                {
                    throw new Exception($"{err}: {ex.Message} \n(ErrID: {ex.Number})");
                }

            }
            catch (Exception ex)
            {
                throw new Exception($"Error {err}: \n" + ex.Message + "");
            }
            finally
            {
                await CloseConnect(con);
            }
        }
    }

}

