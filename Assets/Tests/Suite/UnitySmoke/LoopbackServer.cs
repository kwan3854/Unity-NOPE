#if UNITY_5_3_OR_NEWER && NOPE_WEBREQUEST_SUPPORT
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace NOPE.Tests.Suite.UnitySmoke
{
    /// <summary>
    /// A one-connection HTTP server on 127.0.0.1 for the request smoke tests (#147): it answers with a fixed
    /// response, or never. No test uses the internet.
    /// </summary>
    internal sealed class LoopbackServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly Thread _thread;
        private readonly string _response;
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private volatile bool _accepted;

        /// <param name="response">The full HTTP response, or null to accept the connection and never answer.</param>
        public LoopbackServer(string response)
        {
            _response = response;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Url = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + "/nope";
            _thread = new Thread(Serve) { IsBackground = true, Name = "NOPE loopback server" };
            _thread.Start();
        }

        public string Url { get; }

        /// <summary>True once the request's connection has been accepted (and its headers read).</summary>
        public bool Accepted => _accepted;

        /// <summary>A URL on 127.0.0.1 whose port nothing listens on: the connection is refused.</summary>
        public static string ClosedPortUrl()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return "http://127.0.0.1:" + port + "/nope";
        }

        public void Dispose()
        {
            _stop.Set();
            _listener.Stop();
            _thread.Join(5000);
            _stop.Close();
        }

        private void Serve()
        {
            try
            {
                using (var client = _listener.AcceptTcpClient())
                {
                    var stream = client.GetStream();
                    ReadHeaders(stream);
                    _accepted = true;
                    if (_response == null)
                    {
                        _stop.WaitOne();
                        return;
                    }

                    var bytes = Encoding.ASCII.GetBytes(_response);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();
                }
            }
            catch (Exception e) when (e is SocketException || e is IOException || e is ObjectDisposedException || e is InvalidOperationException)
            {
                // The test ended (Dispose stops the listener) or the client went away (an aborted request).
            }
        }

        private static void ReadHeaders(Stream stream)
        {
            var last = new byte[4];
            var one = new byte[1];
            while (stream.Read(one, 0, 1) == 1)
            {
                last[0] = last[1];
                last[1] = last[2];
                last[2] = last[3];
                last[3] = one[0];
                if (last[0] == '\r' && last[1] == '\n' && last[2] == '\r' && last[3] == '\n') return;
            }
        }
    }
}
#endif
