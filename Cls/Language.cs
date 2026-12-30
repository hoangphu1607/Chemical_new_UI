using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    public static class Language
    {
        public static bool GroupENG
        {
            get
            {
                return Info.CurrentFactory == Info.Factory.POL || Info.CurrentFactory ==  Info.Factory.LYY;
            }
        }
    }
}
