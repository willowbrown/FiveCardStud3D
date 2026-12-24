using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Stud.Core
{
    /// <summary>One TCP connection carrying length-prefixed text messages, read and written off the main thread.</summary>
    public sealed class Link : IDisposable
    {
        private readonly TcpClient client;
        private readonly BlockingCollection<byte[]> outgoing = new BlockingCollection<byte[]>(2000);
        private readonly int maxBytes;
        private volatile bool closed;

        public Link(TcpClient client, int maxBytes, Action<string> received, Action closedHandler)
        {
            this.client = client;
            this.maxBytes = maxBytes;
            client.NoDelay = true;
            client.SendTimeout = 10000;
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            var stream = client.GetStream();

            new Thread(() =>
            {
                try
                {
                    var header = new byte[4];
                    while (!closed)
                    {
                        Read(stream, header);
                        int length = header[0] << 24 | header[1] << 16 | header[2] << 8 | header[3];
                        if (length <= 0 || length > this.maxBytes) break;
                        var body = new byte[length];
                        Read(stream, body);
                        received(Encoding.UTF8.GetString(body));
                    }
                }
                catch (IOException) { }
                catch (ObjectDisposedException) { }
                catch (SocketException) { }
                Dispose();
                closedHandler();
            }) { IsBackground = true }.Start();

            new Thread(() =>
            {
                try
                {
                    foreach (var frame in outgoing.GetConsumingEnumerable()) stream.Write(frame, 0, frame.Length);
                }
                catch (IOException) { }
                catch (ObjectDisposedException) { }
                Dispose();
            }) { IsBackground = true }.Start();
        }

        private static void Read(Stream stream, byte[] buffer)
        {
            int done = 0;
            while (done < buffer.Length)
            {
                int n = stream.Read(buffer, done, buffer.Length - done);
                if (n <= 0) throw new IOException("Connection closed.");
                done += n;
            }
        }

        public void Send(string text)
        {
            if (closed) return;
            var body = Encoding.UTF8.GetBytes(text);
            var frame = new byte[body.Length + 4];
            for (int i = 0; i < 4; i++) frame[i] = (byte)(body.Length >> (24 - 8 * i));
            Array.Copy(body, 0, frame, 4, body.Length);
            try
            {
                if (!outgoing.TryAdd(frame)) Dispose();
            }
            catch (InvalidOperationException) { }
        }

        /// <summary>Closes once everything already queued has been written.</summary>
        public void Finish() => outgoing.CompleteAdding();

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            outgoing.CompleteAdding();
            client.Close();
        }
    }

    /// <summary>Listens for players. Call Poll from the game loop.</summary>
    public sealed class NetHost : IDisposable
    {
        public const int DefaultPort = 27515;
        private const int MaxConnections = 10;

        private readonly TcpListener listener;
        private readonly ConcurrentDictionary<int, Link> links = new ConcurrentDictionary<int, Link>();
        private readonly ConcurrentQueue<(int id, string text)> inbox = new ConcurrentQueue<(int, string)>();
        private int nextId;
        private volatile bool closed;

        public NetHost(int port = DefaultPort)
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            new Thread(() =>
            {
                while (!closed)
                {
                    try
                    {
                        var client = listener.AcceptTcpClient();
                        if (links.Count >= MaxConnections) { client.Close(); continue; }
                        int id = Interlocked.Increment(ref nextId);
                        links[id] = new Link(client, 2048, text => inbox.Enqueue((id, text)), () => inbox.Enqueue((id, null)));
                    }
                    catch (SocketException) { }
                    catch (InvalidOperationException) { }
                    catch (IOException) { }
                }
            }) { IsBackground = true }.Start();
        }

        /// <summary>Delivers received messages; a null text means that player disconnected.</summary>
        public void Poll(Action<int, string> handle)
        {
            while (inbox.TryDequeue(out var item))
            {
                if (item.text == null) links.TryRemove(item.id, out _);
                handle(item.id, item.text);
            }
        }

        public void Send(int id, string text)
        {
            if (links.TryGetValue(id, out var link)) link.Send(text);
        }

        public void Close(int id)
        {
            if (links.TryGetValue(id, out var link)) link.Finish();
        }

        /// <summary>This computer's addresses on the local network.</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var properties = card.GetIPProperties();
                    if (properties.GatewayAddresses.Count == 0) continue;
                    foreach (var a in properties.UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork) list.Add(a.Address.ToString());
                }
            }
            catch (NetworkInformationException) { }
            catch (NotImplementedException) { }
            catch (PlatformNotSupportedException) { }
            return list;
        }

        public void Dispose()
        {
            closed = true;
            listener.Stop();
            foreach (var link in links.Values) link.Dispose();
            links.Clear();
        }
    }

    /// <summary>A connection to someone else's table. Call Poll from the game loop.</summary>
    public sealed class NetClient : IDisposable
    {
        private readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        private readonly TcpClient client = new TcpClient(AddressFamily.InterNetwork);
        private Link link;
        private volatile bool connected, lost, closed;

        /// <param name="address">A host name or IP address, optionally followed by :port.</param>
        public NetClient(string address)
        {
            string host = (address ?? "").Trim();
            int port = NetHost.DefaultPort, colon = host.LastIndexOf(':');
            if (colon > 0 && int.TryParse(host.Substring(colon + 1), out var p) && p > 0 && p < 65536)
            {
                port = p;
                host = host.Substring(0, colon);
            }

            new Thread(() =>
            {
                try
                {
                    if (!client.ConnectAsync(host, port).Wait(8000) || closed) { lost = true; client.Close(); return; }
                    link = new Link(client, 16384, inbox.Enqueue, () => lost = true);
                    connected = true;
                }
                catch (Exception e) when (e is AggregateException || e is SocketException || e is ObjectDisposedException
                                          || e is ArgumentException || e is IOException || e is InvalidOperationException)
                {
                    lost = true;
                }
            }) { IsBackground = true }.Start();
        }

        public bool Connected => connected;
        public bool Lost => lost;

        public void Send(string text) => link?.Send(text);

        public bool TryReceive(out string text) => inbox.TryDequeue(out text);

        public void Dispose()
        {
            closed = true;
            if (link != null) link.Dispose();
            else client.Close();
        }
    }
}
