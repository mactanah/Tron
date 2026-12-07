using Android.Content;
using Android.Net.Wifi.P2p;

namespace Tron.Platforms.Android;

public class WifiDirectReceiver : BroadcastReceiver
{
    private readonly WifiP2pManager _manager;
    private readonly WifiP2pManager.Channel _channel;
    private readonly WifiDirectService _service;

    public WifiDirectReceiver(
        WifiP2pManager manager,
        WifiP2pManager.Channel channel,
        WifiDirectService service)
    {
        _manager = manager;
        _channel = channel;
        _service = service;
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent?.Action == null)
            return;

        switch (intent.Action)
        {
            case WifiP2pManager.WifiP2pPeersChangedAction:
                _manager.RequestPeers(_channel, new PeerListener(_service));
                break;

            case WifiP2pManager.WifiP2pConnectionChangedAction:
                _manager.RequestConnectionInfo(_channel, new ConnectionInfoListener(_service));
                break;
        }
    }

    private class PeerListener : Java.Lang.Object, WifiP2pManager.IPeerListListener
    {
        private readonly WifiDirectService _service;

        public PeerListener(WifiDirectService service)
        {
            _service = service;
        }

        public void OnPeersAvailable(WifiP2pDeviceList peers)
        {
            _service.OnPeersAvailable(peers);
        }
    }

    private class ConnectionInfoListener : Java.Lang.Object, WifiP2pManager.IConnectionInfoListener
    {
        private readonly WifiDirectService _service;

        public ConnectionInfoListener(WifiDirectService service)
        {
            _service = service;
        }

        public void OnConnectionInfoAvailable(WifiP2pInfo info)
        {
            _service.OnConnectionInfo(info);
        }
    }
}
