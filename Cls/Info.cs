using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    public static class Info
    {
        public enum Factory
        {
            LHG,
            LVL,
            JAZ,
            JZS,
            POL,
            LYV,
            LYY
        }
        public static Factory CurrentFactory { get; set; }
        public static string User { get; set; }

        public static string WorkTime{ set; get; }
        public static string ImportDate { set; get; }

        public static List<InfoScanner> LockScanner { set; get; }
        public static string Building { get; set; }
        public static string ChemicalName { set; get; }
        public static string ChemicalID { set; get; }

        public static string Temp { set; get; }
        public static string Hum{ set; get; }
        //public static decimal WeightingDecemal { get; set; }

    }
    public class InfoScanner
    {
        public string ImportDate { get; set; }
        public string Lean{ get; set; }
        public string WorkTime { set; get; }

        public string RY { set; get; }
    }
}
