using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    public class Cls_Translate
    {
        public string _Language = null;

        public string ViewCaption1()
        {
            switch (_Language?.ToLower())
            {
                case "vn":
                    return "BẢNG TỔNG CHI TIẾT HÓA CHẤT PHA KEO HÀNG NGÀY";
                case "en":
                    return "DAILY MIXING ROOM RECORD";
                case "cn":
                    return "每日混合记录";
                default:
                    return "DAILY MIXING ROOM RECORD";
            }
        }
        public string ViewCaption2()
        {
            switch (_Language?.ToLower())
            {
                case "vn":
                    return "BẢNG CHI TIẾT HÓA CHẤT PHA";
                case "en":
                    return "CHEMICAL MIXING RECORD";
                case "cn":
                    return "";
                default:
                    return "CHEMICAL MIXING RECORD";
            }
        }
        public string View2_Columns_Caption_Total_DinhMuc_KG()
        {
            switch (_Language?.ToLower())
            {
                case "vn":
                    return "Tổng Định Mức\n(Kg)";
                case "en":
                    return "Usage norm/pair\n(Kg)";
                case "cn":
                    return "";
                default:
                    return "CHEMICAL MIXING RECORD";
            }
        }

    }
}
