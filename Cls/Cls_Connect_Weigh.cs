using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    public class Cls_Connect_Weigh
    {
        public SerialPort serialPort1 = new SerialPort();
        public SerialPort serialPort2 = new SerialPort();
        public string _PortName1;
        public string _PortName2;
        public bool Serial_DataReceived()
        {
            // true; // cân thật 
            // false; // cân giả lập
            return true;
        }

        public async Task<string[]> Check_PortName()
        {
            return await Task.Run(() =>
            {
                List<string> availablePorts = new List<string>();
                string[] ports = SerialPort.GetPortNames();

                foreach (string port in ports)
                {
                    bool isAvailable = true;

                    try
                    {
                        using (SerialPort sp = new SerialPort(port))
                        {
                            //if (sp.PortName.StartsWith("COM"))
                            //{

                            //}
                            sp.Open();
                            sp.Close();
                        }
                    }
                    catch
                    {
                        isAvailable = false; // COM này đang mở 
                    }

                    if (isAvailable)
                        availablePorts.Add(port);
                }

                return availablePorts.ToArray();
            });
        }
        private void ConfigureSerialPort(SerialPort sp, string portName)
        {
            sp.PortName = portName; // COM test COM4 , COM chạy COM1
            sp.BaudRate = int.Parse("9600");
            sp.Parity = (Parity)System.Enum.Parse(typeof(Parity), "None");
            sp.DataBits = int.Parse("8");
            sp.StopBits = (StopBits)System.Enum.Parse(typeof(StopBits), "1");
            sp.Handshake = Handshake.None;
            sp.ReadTimeout = 500;
            sp.WriteTimeout = 500;
            sp.RtsEnable = true;
            sp.DtrEnable = true;

            // sp.Encoding = Encoding.UTF8;            // hoặc UTF8
            sp.DiscardNull = true;                   // bỏ qua ký tự rác NULL
            sp.NewLine = "\r\n";                     // quy ước xuống dòng
            sp.ReceivedBytesThreshold = 1;
        }
        public async Task<bool> ConnectCom1()
        {
            if (!serialPort1.IsOpen)
            {
                ConfigureSerialPort(serialPort1, _PortName1);
                try
                {
                    await Task.Run(() => serialPort1.Open());

                    return true;
                }
                catch
                {
                    return false;
                }
            }
            else
            {
                return true;
            }
        }
        public async Task<bool> ConnectCom2()
        {
           // if (!_PortName2.StartsWith("COM")) return false;

            if (!serialPort2.IsOpen)
            {
             
                ConfigureSerialPort(serialPort2, _PortName2);
                try
                {
                    await Task.Run(() => serialPort2.Open());
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            else
            {
                return true;
            }
        }



        //public async Task<decimal> Chuyen_Doi1(string input)
        //{
        //    try
        //    {
        //        return await Task.Run(() =>
        //        {
        //            // Nếu chuỗi có dấu '-' ở bất kỳ đâu → coi là âm
        //            bool isNegative = input.Contains("-");

        //            // Regex lấy số đầu tiên trong chuỗi
        //            string pattern = @"\d+(\.\d+)?";
        //            Match match = Regex.Match(input, pattern);

        //            if (match.Success)
        //            {
        //                string numberStr = match.Value;

        //                if (decimal.TryParse(numberStr, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal result))
        //                {
        //                    // Nếu có dấu '-' trong chuỗi thì trả âm
        //                    return isNegative ? -result : result;
        //                }
        //            }

        //            return 0m;
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        throw new Exception($"Err Chuyen_Doi1:\n{ex.Message}");
        //    }
        //}

        public decimal Chuyen_Doi1(string input)
        {

            if (string.IsNullOrWhiteSpace(input))
                return 0m;

            bool isNegative = input.IndexOf('-') >= 0;
            int i = 0;
            int len = input.Length;

            // Tìm số đầu tiên
            while (i < len && !char.IsDigit(input[i])) i++;
            if (i >= len) return 0m;

            int start = i;
            while (i < len && (char.IsDigit(input[i]) || input[i] == '.')) i++;

            string numberStr = input.Substring(start, i - start);

            if (!decimal.TryParse(numberStr, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal value))
                return 0m;

            return isNegative ? -value : value;
        }

        public Task<decimal> Chuyen_Doi1Async(string input)
        {
            decimal value = Chuyen_Doi1(input); // hàm đồng bộ
            return Task.FromResult(value);
        }

    }
}
