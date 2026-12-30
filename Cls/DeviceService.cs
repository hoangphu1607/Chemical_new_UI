using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RSNetDevice;
using RSNetDevice.Data;
using RSNetDevice.Model;
namespace Weigh_Chemical_LVL.Cls
{
   public class DeviceService
    {
        private RSServer _rsServer;
        private readonly string _ip;
        private readonly int _port;
        private readonly int _nodeId;
        // Các event gửi ra ngoài
        public event Action<LoginData> LoginReceived;
        public event Action<TimmingAck> TimingAckReceived;
        public event Action<NodeData> NodeDataReceived;   // chỉ bắn khi đúng NodeID cần theo dõi


        public DeviceService(string ip, int port, int nodeId = 1)
        {
            _ip = ip;
            _port = port;
            _nodeId = nodeId;
        }
        public void Start()
        {
            _rsServer = RSServer.Initiate(_ip, _port);

            // Đăng ký hết event TRƯỚC khi Start để không bị lỡ data
            _rsServer.OnReceiveLoginData += RsServer_OnReceiveLoginData;
            _rsServer.OnTimmingAck += RsServer_OnTimmingAck;
            _rsServer.OnReceiveRealtimeData += RsServer_OnReceiveRealtimeData;

            _rsServer.Start();
        }

        public void Stop()
        {
            if (_rsServer == null) return;

            _rsServer.OnReceiveLoginData -= RsServer_OnReceiveLoginData;
            _rsServer.OnTimmingAck -= RsServer_OnTimmingAck;
            _rsServer.OnReceiveRealtimeData -= RsServer_OnReceiveRealtimeData;

            // Nếu RSServer có hàm Stop()/Close() thì gọi ở đây
            // _rsServer.Stop();
            _rsServer = null;
        }
        private void RsServer_OnReceiveLoginData(RSServer server, LoginData data)
        {
            LoginReceived?.Invoke(data);
        }

        private void RsServer_OnTimmingAck(RSServer server, TimmingAck ack)
        {
            TimingAckReceived?.Invoke(ack);
        }

        private void RsServer_OnReceiveRealtimeData(RSServer server, RealTimeData data)
        {
            foreach (NodeData ndata in data.NodeList)
            {
                if (ndata.NodeID == _nodeId)
                {
                    NodeDataReceived?.Invoke(ndata);
                }
            }
        }

    }
}
