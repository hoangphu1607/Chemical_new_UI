using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Weigh_Chemical_LVL.Cls
{
    public class Cls_Audio
    {
        public SoundPlayer _Audio_Save;
        public SoundPlayer _Audio_Success;
        public SoundPlayer _LoadSound(string fileName)
        {
            string soundPath = Path.Combine(Application.StartupPath, fileName);
            if (File.Exists(soundPath))
            {
                try
                {
                    SoundPlayer p = new SoundPlayer(soundPath);
                    p.Load();
                    return p;
                }
                catch
                {
                    return null; // file không đúng định dạng WAV
                }
            }
            return null;
        }

        public void _PlayAudio()
        {
            _Audio_Save = _LoadSound("Save.wav");
            _Audio_Success = _LoadSound("Success.wav");
        }
    }
}
