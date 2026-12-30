using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Weigh_Chemical_LVL;

namespace Weigh_Chemical_LVL.Cls
{

    public class Cls_String_Connect
    {
    
        public static string ReadConnection { get;private set; }
        public static string ReadConnection2 { get; private set; }
        public static string ReadConnection3 { get; private set; }

        public static bool string_Connect(string factory)
        {
            try
            {
                switch (factory)
                {
                    case "LVL":
                        ReadConnection = @"Server=192.168.60.15;Database=EIP;User=lacty;Password=lacty;MultipleActiveResultSets=True;";

                        ReadConnection2 = @"Server=192.168.60.15;Database=SoftBank;User Id=lacty;Password=lacty;";
                       
                        ReadConnection3 = @"Server=192.168.60.9;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        return true;
                   
                    case "LYM":
                        ReadConnection = @"Server=192.168.55.229;Database=EIP;User=lacty;Password=Su@gor_pet88;MultipleActiveResultSets=True;";
                       
                        ReadConnection2 = @"Server=192.168.55.229;Database=SoftBank;User Id=lacty;Password=Su@gor_pet88;";
                       
                        ReadConnection3 = @"Server=192.168.55.229;Database=LIY_ERP;User Id=lacty;Password=Su@gor_pet88;MultipleActiveResultSets=True;";

                        return true;
                  
                    case "JZS":
                        ReadConnection = @"Server=192.168.211.1;Database=EIP;User=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";
                        
                        ReadConnection2 = @"Server=192.168.211.1;Database=SoftBank;User Id=lacty;Password=wu0g3tp6;";
                       
                        ReadConnection3 = @"Server=192.168.211.1;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        return true;

                    case "LHG":
                        ReadConnection = @"Server=192.168.30.19;Database=EIP;User Id=lacty;Password=lacty;MultipleActiveResultSets=True;";

                        ReadConnection2 = @"Server=192.168.30.19;Database=SoftBank;User Id=lacty;Password=lacty;";

                        ReadConnection3 = @"Server=192.168.30.1;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        return true;

                    case "LYY":
                        ReadConnection = @"Server=192.168.100.8;Database=EIP;User Id=lacty;Password=lacty;MultipleActiveResultSets=True;";

                        ReadConnection2 = @"Server=192.168.30.19;Database=SoftBank;User Id=lacty;Password=lacty;";

                        ReadConnection3 = @"Server=192.168.100.7;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        return true;
                    
                    case "LYV":
                        ReadConnection = @"Server=192.168.0.96;Database=EIP;User Id=test;Password=test123;MultipleActiveResultSets=True;";

                        ReadConnection2 = @"Server=192.168.30.19;Database=SoftBank;User Id=lacty;Password=lacty;";

                        ReadConnection3 = @"Server=192.168.0.1;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        return true;

                    case "POL":
                        ReadConnection = @"Server=192.168.55.229;Database=EIP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        ReadConnection2 = @"Server=192.168.30.19;Database=SoftBank;User Id=lacty;Password=lacty;";

                        ReadConnection3 = @"Server=192.168.55.12;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

                        return true;
                    default:
                        Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show("Company not support"); return false;
                }

             

            }
            catch (Exception ex)
            {
                throw new Exception("Error: string_Connect\n" + ex.Message);
            }
        }

        //public static string ReadConnection = @"Server=192.168.30.19;Database=EIP;User Id=lacty;Password=lacty;MultipleActiveResultSets=True;";
        ////readonly string ReadConnection = @"Server=192.168.30.19;Database=EIP;User Id=lacty;Password=lacty;MultipleActiveResultSets=True";
        //public static string ReadConnection2 = @"Server=192.168.30.19;Database=SoftBank;User Id=lacty;Password=lacty;";
        //public static string ReadConnection301 = @"Server=192.168.30.1;Database=LIY_ERP;User Id=lacty;Password=wu0g3tp6;MultipleActiveResultSets=True;";

    }
}
