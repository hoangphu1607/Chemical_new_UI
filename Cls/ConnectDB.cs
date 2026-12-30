using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using System.Data.SqlClient;
using System.IO;
using System.Threading.Tasks;
using CameraID.Cls;
using Weigh_Chemical_LVL.Cls;

namespace DB_SQL
{
    public enum Database
    {
       EIP,
       ERP
    }
    public static  class ConnectDB
    {
        // Retain the existing factory routing, with one connection per asynchronous read.
        internal static SqlConnection CreateEipReadConnection()
        {
            return new SqlConnection(StringCnn_EIP);
        }

        static System.Data.SqlClient.SqlConnection con = new SqlConnection();
        static SqlCommand cmd = new SqlCommand();       
        private static string strCnn ;
        private static string _error ="";
        
        static int  _effect=0;
        private static bool checkconnection = false;

       
        public static string ShowError
        {
            get
            {
                return _error;
            }
            set
            {
                _error = value;
            }
}
        public static int Effected
        {
            get { return _effect; }
        }
       
        static string StringCnn_EIP
        {
            get
            {
                switch (Info.CurrentFactory)
                {
                    case Info.Factory.LHG:
                        return @"Server=192.168.30.19;Database=EIP;User Id=lacty;Password=lacty;MultipleActiveResultSets=True;";
                    case Info.Factory.LVL:
                        return @"Server=192.168.60.15;Database=EIP;User=lacty;Password=lacty;MultipleActiveResultSets=True;";
                    case Info.Factory.JZS:
                        return @"Server=192.168.211.1;Database=EIP;User=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";
                    case Info.Factory.POL:
                        return @"Server=192.168.55.229;Database=EIP;User=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";
                 
                    case Info.Factory.LYY: 
                        return @"Server=192.168.100.8;Database=EIP;User=lacty;Password=lacty;MultipleActiveResultSets=True;";       
                    case Info.Factory.LYV: 
                        return @"Server=192.168.0.96;Database=EIP;User Id=test;Password=test123;MultipleActiveResultSets=True;";   
                    
                    default:
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Company not support"); return "";
                }
            }
        }
        static string StringCnn_ERP
        {
            get
            {
                switch (Info.CurrentFactory)
                {
                    case Info.Factory.LHG:
                        return @"Server=192.168.30.1;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                    case Info.Factory.LVL:
                        return @"Server=192.168.60.9;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";
                  
                    case Info.Factory.JZS:
                        return @"Server=192.168.211.1;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";
                                        
                    case Info.Factory.POL:
                      return @"Server=192.168.55.12;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                    case Info.Factory.LYY: 
                        return @"Server=192.168.100.7;Database=LIY_ERP;User=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";  
                    case Info.Factory.LYV: 
                        return @"Server=192.168.0.1;Database=LIY_ERP;User=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";



                        

                    default:
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Company not support"); return "";
                }                               
            }
        }
        static bool OpenConnection(Database database)
        {
            try
            {
                
                if (con.State == ConnectionState.Closed)
                {


                    con.ConnectionString = database == Database.EIP? StringCnn_EIP : StringCnn_ERP;
                    con.Open();
                    checkconnection = true;
                    ShowError = "";
                }


            }
            catch (Exception xx )
            {
                ShowError = "Can't Open to Server";
                checkconnection = false;
            }
            return checkconnection;
        }
        static void CloseConnection()
        {
            try
            {
                if (con.State == ConnectionState.Open)
                {
                    con.Close();
                    checkconnection = false;
                    ShowError = "";
                }
            }
            catch (Exception ex)
            {
                ShowError = "Can't Close Conection";
                return;

            }
        }
     
        
        //public static DataTable ExeStoreProcedure(string Storeprocedure, string RY,string strcnn)
        //{
        //    OpenConnection();
        //    //cmd = con.CreateCommand();
        //    //cmd.CommandText = Storeprocedure;
        //    //cmd.CommandType = CommandType.StoredProcedure;
        //    cmd = new SqlCommand(Storeprocedure, con);
        //    cmd.CommandType = CommandType.StoredProcedure;
            
        //    cmd.Parameters.Add("@RY", SqlDbType.VarChar, 100).Value = RY;

        //    SqlDataAdapter DA = new SqlDataAdapter();


        //    //cmd.Connection = con;
        //    DataTable dt = new DataTable();
        //    DA.SelectCommand = cmd;
        //    DA.Fill(dt);
        //    ShowError = string.Empty;
        //    CloseConnection();
        //    return dt;
        //}
        //public static DataTable ExeStoreProcedure2(string Storeprocedure, string DepID,string Upc, string strcnn)
        //{
        //    OpenConnection();
        //    //cmd = con.CreateCommand();
        //    //cmd.CommandText = Storeprocedure;
        //    //cmd.CommandType = CommandType.StoredProcedure;
        //    cmd = new SqlCommand(Storeprocedure, con);
        //    cmd.CommandType = CommandType.StoredProcedure;

        //    cmd.Parameters.Add("@depid", SqlDbType.VarChar, 100).Value = DepID;
        //    cmd.Parameters.Add("@upc", SqlDbType.VarChar, 100).Value = Upc;

        //    SqlDataAdapter DA = new SqlDataAdapter();


        //    //cmd.Connection = con;
        //    DataTable dt = new DataTable();
        //    DA.SelectCommand = cmd;
        //    DA.Fill(dt);
        //    ShowError = string.Empty;
        //    CloseConnection();
        //    return dt;
        //}
        //public static DataTable ExecuteStoredProcedure(string procedureName, Dictionary<string, string> array, string strcnn)
        //{
        //    OpenConnection();
        //    try
        //    {

        //        SqlCommand command = new SqlCommand(procedureName, con);
        //        foreach (var item in array)
        //        {
        //            command.Parameters.Add("@" + item.Key, SqlDbType.NVarChar);
        //            command.Parameters["@" + item.Key].Value = item.Value;
        //        }

        //        DataTable dt = new DataTable();
        //        using (var da = new SqlDataAdapter(command))
        //        {
        //            command.CommandType = CommandType.StoredProcedure;
        //            da.Fill(dt);
        //        }

        //        return dt;
        //    }
        //    catch (Exception ex)
        //    {
        //        return null;
        //    }
        //    finally
        //    {
        //        CloseConnection();
        //    }
        //}
        //public static int ExecuteQuery(string mSQL, string strcnn) //Insert, udate, delete
        //{
        //    OpenConnection();
        //    if (!checkconnection)
        //    {
        //        return 0;
        //    }
        //    try
        //    {
        //        cmd = con.CreateCommand();
        //        cmd.CommandText = mSQL;
        //        ShowError = string.Empty;
        //        return cmd.ExecuteNonQuery();                               
        //    }
        //    catch(Exception ex)
        //    {
        //        ShowError = "Can't Execute a Query";
        //        return 0;
        //    }
        //    finally { CloseConnection(); }
            
        //}
        //public static SqlDataReader ExeStoreProcedure(string Storeprocedure, string strcnn) 
        //{
        //    OpenConnection();
        //    //cmd = con.CreateCommand();
        //    //cmd.CommandText = Storeprocedure;
        //    //cmd.CommandType = CommandType.StoredProcedure;
        //    cmd = new SqlCommand(Storeprocedure, con);
        //    cmd.CommandType = CommandType.StoredProcedure;
        //    SqlDataReader reader= cmd.ExecuteReader();
        //    CloseConnection();
        //    return reader;
        //}
        //public static DataSet FillDataSet(string mSQL, string strcnn)
        //{
        //    DataSet dtaSet = new DataSet();

        //    SqlDataAdapter dtaRef;
        //    SqlCommandBuilder cbdRef;
        //    OpenConnection();
        //    if (checkconnection)
        //    {
        //        try
        //        {
        //            dtaRef = new SqlDataAdapter(mSQL, con);
        //            cbdRef = new SqlCommandBuilder(dtaRef);
        //            dtaRef.Fill(dtaSet);
        //            ShowError = string.Empty;

        //        }
        //        catch (Exception)
        //        {
        //            ShowError = "Can not fill dataset";
        //            CloseConnection();
                   
        //            dtaSet = null;
        //            return dtaSet;
                   
        //        }
                
        //        CloseConnection();
                
        //    }
        //    return dtaSet;

        //}
        //public static DataSet FillDataSet(string tableName, string mSQL, string strcnn)
        //{
        //    DataSet dtaSet = new DataSet();
        //    SqlDataAdapter dtaRef;
        //    SqlCommandBuilder cbdRef;
        //    OpenConnection();
        //    if (checkconnection)
        //    {
        //        try
        //        {
        //            dtaRef = new SqlDataAdapter(mSQL, con);
        //            cbdRef = new SqlCommandBuilder(dtaRef);
        //            dtaRef.Fill(dtaSet, tableName);
        //            ShowError = string.Empty;
        //        }
        //        catch (Exception)
        //        {
        //            ShowError = "Can not fill dataset";
        //            CloseConnection();                    
        //            dtaSet = null;
        //            return dtaSet;
        //        }
                
        //    }
           
        //    CloseConnection();
        //    return dtaSet;
        //}
      
        public async static Task<DataTable> FillDataTable(string mSQL, Database database)
        {
            var dt = new System.Data.DataTable();
            using(var connection=new SqlConnection(database==Database.EIP?StringCnn_EIP:StringCnn_ERP))
            using(var command=new SqlCommand(mSQL,connection))
            {
                await connection.OpenAsync().ConfigureAwait(false);
                await Weigh_Chemical_LVL.Cls.ClsExecuteSQL.ReadTableAsync(command,dt).ConfigureAwait(false);
            }
            return dt;
        }
       


        public async static Task<DataTable>SelectData(string sql, string[] para,Database database)
        {
            try
            {
                int star = 0;
                List<string> list = new List<string>();
                foreach (char c in sql)
                {
                    string val = "";
                    star++;

                    if (c == 64)
                    {
                        for (int i = star - 1; i < sql.Length; i++)
                        {

                            char ch = Convert.ToChar(sql.Substring(i, 1));
                            if (ch != 44)//,
                            {
                                if (ch != 41)//)
                                {
                                    if (ch != 32)// ' '
                                    {
                                        val += sql.Substring(i, 1).Trim();
                                    }
                                    else
                                    {
                                        list.Add(val);
                                        break;
                                    }

                                }
                                else
                                {
                                    list.Add(val);

                                }

                            }
                            else
                            {
                                list.Add(val);

                            }
                            if (i == sql.Length - 1)
                            {
                                list.Add(val);
                            }
                        }
                    }
                }
                //con = cnn;
                //OpenConnection();

                //cmd = new SqlCommand(sql, con);             
                //for (int i = 0; i < para.Length; i++)
                //{
                //    cmd.Parameters.AddWithValue(list[i], para[i]);
                //}
                //SqlDataAdapter DA = new SqlDataAdapter();

                //cmd.CommandType = CommandType.Text;
                //cmd.Connection = con;
                //DataTable dt = new DataTable();
                //DA.SelectCommand = cmd;
                //DA.Fill(dt);
                //ShowError = string.Empty;
                //return dt;
                using(var connection=new SqlConnection(database==Database.EIP?StringCnn_EIP:StringCnn_ERP))
                using(var command=new SqlCommand(sql,connection))
                {
                    for(int i=0;i<para.Length;i++)command.Parameters.AddWithValue(list[i],para[i]);
                    var result=new DataTable();
                    await connection.OpenAsync().ConfigureAwait(false);
                    await Weigh_Chemical_LVL.Cls.ClsExecuteSQL.ReadTableAsync(command,result).ConfigureAwait(false);
                    return result;
                }
            }
            catch (Exception ex)
            {
                ShowError = "Can not Select Data";
                throw new InvalidOperationException("[WC-QUERY-SETUP] Không đọc được cấu hình máy/cân. Kiểm tra kết nối trước khi thử lại.\n"+ex.Message,ex);
            }
        }
       
        
        //public static void CreateTable(string sql, string tablename, SqlConnection cnn)
        //{
        //    con = cnn;
        //    var commandStr = $"If not exists(select name from sysobjects where name = '{ tablename }')" + sql;
        //    OpenConnection();
        //    try
        //    {
        //        using (cmd = new SqlCommand(commandStr, con))
        //            cmd.ExecuteNonQuery();

        //    }
        //    catch (Exception)
        //    {

        //        throw;
        //    }
        //    finally
        //    {

        //        CloseConnection();
        //    }
        //}
        //public static void CreateTable(string tablename, SqlConnection cnn)
        //{
        //    con = cnn;
        //    var commandStr = $"If not exists (select name from sysobjects where name = 'Adidas_Barcode') {tablename}";
        //    try
        //    {
        //        OpenConnection();
        //        using (SqlCommand command = new SqlCommand(commandStr, con))
        //            command.ExecuteNonQuery();
        //    }
        //    catch (Exception cc)
        //    {

        //        throw;
        //    }
        //    finally
        //    {

        //        CloseConnection();
        //    }
        //}
        public async static Task<bool> Update_Parameter(string sql, string[] para, Database database)
        {
            bool result = false;
            int star=0;
            List<string> list = new List<string>();
            foreach ( char c in sql)
            {
                string val = "";
                star++;

                 if (c == 64)
                {
                    for (int i = star - 1; i < sql.Length; i++)
                    {
                        char ch = Convert.ToChar(sql.Substring(i, 1));
                        if (ch != 44)//,
                        {
                            if (ch != 41)//)
                            {
                                if (ch != 32)// ' '
                                {
                                    val += sql.Substring(i, 1).Trim();
                                    
                                }
                                else 
                                {
                                    list.Add(val);
                                    break;
                                }

                            }
                            else
                            {
                                list.Add(val);
                                //goto tiep;
                            }

                        }
                        else
                        {
                            list.Add(val);
                            break;
                        }

                    }
                 }
            }
            //con = cnn;
            //OpenConnection();

            //cmd = new SqlCommand(sql, cnn);
            //for (int i = 0; i < para.Length; i++)
            //{
            //    cmd.Parameters.AddWithValue(list[i], para[i]);
            //}
            //try
            //{
            //    result = cmd.ExecuteNonQuery() > 0;

            //}
            //catch (Exception xx)
            //{

            //   CloseConnection();
            //}
            //finally
            //{


            //    CloseConnection();
            //}
            OpenConnection(database);
            return await Run_ExecuteNonQuery(sql,list,para)>0;

           
        }
        private static async Task<int> Run_ExecuteNonQuery (string sql, List<string> parameter,string []values)
        {
          
            int result = 0;
            try
            {
                using (var c = new SqlCommand(sql, con))
                {
                    for (int i = 0; i < values.Length; i++)
                    {
                        c.Parameters.AddWithValue(parameter[i], values[i]);
                    }
                    result = c.ExecuteNonQuery();
                }
            }
            catch (Exception xx)
            {

                throw;
            }
            finally
            {
                CloseConnection();
            }
            return result;
        }
        // static void Insert_Parameter(string SQL, string[] Para, string strcnn)
        //{
        //    string sql = SQL;
        //    OpenConnection();
        //    if (!checkconnection)
        //    {
        //        return;
        //    }
        //    //cmd = con.CreateCommand();
        //    //cmd.CommandText = sql;
        //    //cmd.Connection = con;
        //    cmd = new SqlCommand(sql, con);
        //    int star = 0;            
        //    List<string> list = new List<string>();
        //    foreach (char c in sql)
        //    {
        //        string val = "";
        //        star++;
        //        if (c == 64)
        //        {
        //            for (int i = star - 1; i < sql.Length; i++)
        //            {
        //                char ch = Convert.ToChar(sql.Substring(i, 1));
        //                if (ch != 44)
        //                {
        //                    if (ch != 41)
        //                    {
        //                        val += sql.Substring(i, 1).Trim();
        //                    }
        //                    else
        //                    {
        //                        list.Add(val);
        //                        goto tiep;
        //                    }

        //                }
        //                else
        //                {
        //                    list.Add(val);
        //                    break;
        //                }

        //            }
        //        }
        //    }

        //    tiep: for (int i = 0; i < list.Count; i++)
        //    {
        //        cmd.Parameters.AddWithValue(list[i], Para[i]);
        //        ShowError = string.Empty;
        //    }
        //    try
        //    {

        //        _effect = cmd.ExecuteNonQuery();
        //    }
        //    catch (Exception xx)
        //    {
        //        ShowError = xx.Message.ToString();

        //       // Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(xx.ToString());
        //        CloseConnection();// Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(string.Format("{0}", xx));
        //    }
            
        //    CloseConnection();
        //}
        // static bool Run_Paramenter(string Sql, string[] ColVal, string strcnn)
        //{
        //    string sql = Sql;
        //    OpenConnection();
        //    if (!checkconnection)
        //    {
        //        return false;
        //    }
        //    try
        //    {
        //        cmd = con.CreateCommand();
        //        cmd.CommandText = sql;
        //        cmd.Connection = con;
        //        int j = 0;
        //        int k = 0;
        //        SqlParameter para;
        //        string[] cot=new string[ColVal.Length/2];
        //        string[] val=new string[ColVal.Length / 2]; ;
        //        for (int i = 0; i < ColVal.Length; i++)
        //        {
        //            foreach (char c in ColVal[i].Substring(0,1))
        //            {
        //                if (c==64)
        //                {
        //                    cot[j] = ColVal[i];
        //                    j++;
        //                }
        //                else { val[k]=ColVal[i];k++; }
        //            }
                   
        //        }
        //        for (int i = 0; i < cot.Length ; i++)
        //        {
        //            para = new SqlParameter();
        //            para.ParameterName = cot[i];
        //            para.Value = val[i];
        //            cmd.Parameters.Add(para);
        //        }
        //        SqlDataReader reader = cmd.ExecuteReader();
        //        while (reader .Read())
        //        {
        //            if (ShowError!=string.Empty)
        //            {
        //                ShowError = string.Empty;
        //            }
        //            return true;
        //        }
        //        return false;
        //    }
        //    catch (Exception ex)
        //    {
        //        ShowError = "Can not Run Paramenter";
        //        CloseConnection();
        //        return false;
        //    }
        //    finally { CloseConnection(); }
        //    // "select userid,username from Busers where userid=?";

        //}
      

        //public static string GetLocalIPAddress()
        //{
        //    var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
        //    foreach (var ip in host.AddressList)
        //    {
        //        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        //        {
        //            ShowError = string.Empty;
        //            return ip.ToString();
        //        }
        //    }
        //    throw new Exception(ShowError="No network adapters with an IPv4 address in the system!");

        //}
    }
}
