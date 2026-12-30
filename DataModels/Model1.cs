using SQLite;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.DataModels
{
//AI Edit: Mỗi dòng là một lần cân thuộc cùng một BatchKey.
    public class TempSaveScale
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public string BatchKey { get; set; }
        public string ReportDate { get; set; }
        public string ReportTime { get; set; }
        public string Factory { get; set; }
        public string Stage { get; set; }
        public string ChemicalID { get; set; }
        public string ChemicalID_S { get; set; }
        public decimal QtyDM { get; set; }
        public decimal TargetWeight { get; set; }
        public decimal Weight { get; set; }
        public string Unit { get; set; }
        public int SoLanCan { get; set; }
        public int LanCanHienTai { get; set; }
        public string UserID { get; set; }
        public string Percentage { get; set; }
        public string IPLocalMachine { get; set; }
        public string QrCodeBox { get; set; }
        public string Temp { get; set; }
        public string Humidity { get; set; }
        public DateTime CreatedAt { get; set; }

    }
}
