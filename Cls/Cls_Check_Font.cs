using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Cls
{
    public class Cls_Check_Font
    {
        public void _Check_Font_lbl_Can(Control ctrl, int _W, int _H)
        {
            if (_W == 1366 && _H == 768)
            {
                if (IsFontInstalled("Digital-7"))
                {

                    ctrl.Font = new Font("Digital-7", 60, FontStyle.Bold);
                }
                else if (IsFontInstalled("Arial"))
                {

                    ctrl.Font = new Font("Arial", 50, FontStyle.Bold);
                }
                else
                {
                    ctrl.Font = new Font("Segoe UI", 55, FontStyle.Bold);
                }
            }
            else
            {
                if (IsFontInstalled("Digital-7"))
                {

                    ctrl.Font = new Font("Digital-7", 75, FontStyle.Bold);
                }
                else if (IsFontInstalled("Arial"))
                {

                    ctrl.Font = new Font("Arial", 58, FontStyle.Bold);
                }
                else
                {
                    ctrl.Font = new Font("Segoe UI", 65, FontStyle.Bold);
                }
            }
        }
        private bool IsFontInstalled(string fontName)
        {
            using (InstalledFontCollection ifc = new InstalledFontCollection())
            {
                return ifc.Families.Any(f => string.Equals(f.Name, fontName, StringComparison.OrdinalIgnoreCase));
            }
        }
        public bool _Check_Font(string _Font)
        {
            using (InstalledFontCollection ifc = new InstalledFontCollection())
            {
                return ifc.Families.Any(f => string.Equals(f.Name, _Font, StringComparison.OrdinalIgnoreCase));
            }
        }
      
    }
}
