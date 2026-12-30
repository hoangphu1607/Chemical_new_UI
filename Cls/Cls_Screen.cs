using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    public class Cls_Screen
    {
        public void GetScreenSize(out int width, out int height)
        {
            try
            {
                width = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width;
                height = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height;
            }
            catch (Exception ex)
            {
                throw new Exception("Screen: " + ex.Message);
            }
        }
    }
}
