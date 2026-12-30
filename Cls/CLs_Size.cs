using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Cls
{
    public static class CLs_Size
    {
        private static int _Size_ViewCaption;

        public static int Size_ViewCaption
        {
            get { return _Size_ViewCaption; }
            set { _Size_ViewCaption = value; }
        }
        private static int _FocusedRow;

        public static int Size_FocusedRow
        {
            get { return _FocusedRow; }
            set { _FocusedRow = value; }
        }

        private static int _Header;

        public static int Size_Header
        {
            get { return _Header; }
            set { _Header = value; }
        }
        private static int  _Cell;

        public static int  Size_Cell
        {
            get { return _Cell; }
            set { _Cell = value; }
        }
        private static int _Footer;

        public static int Size_Footer
        {
            get { return _Footer; }
            set { _Footer = value; }
        }
        public static void _Set_Size_Thong_Tin(Control ctrl, float newSize)
        {
            ctrl.Font = new Font(ctrl.Font.FontFamily, newSize, ctrl.Font.Style);

        }
    }
}
