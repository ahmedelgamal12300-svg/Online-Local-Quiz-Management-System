using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QuizApp
{
    internal sealed class NetworkUpdate
    {
        public string Message { get; set; }
        public string[] Clients { get; set; }
        public bool? Connected { get; set; }
    }

    internal static class QuizLineProtocol
    {
        const int MaximumMessageBytes = 65536;

        public static async Task ReadMessagesAsync(NetworkStream stream, Func<string, Task> onMessage, CancellationToken token)
        {
            byte[] buffer = new byte[4096];
            var message = new List<byte>();
            while (true)
            {
                int count = await stream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                if (count == 0) return;

                for (int i = 0; i < count; i++)
                {
                    byte value = buffer[i];
                    if (value == (byte)'\n')
                    {
                        if (message.Count > 0 && message[message.Count - 1] == (byte)'\r') message.RemoveAt(message.Count - 1);
                        string text = Encoding.UTF8.GetString(message.ToArray());
                        message.Clear();
                        await onMessage(text).ConfigureAwait(false);
                    }
                    else
                    {
                        if (message.Count >= MaximumMessageBytes)
                            throw new InvalidDataException("A network message exceeded the 64 KB limit.");
                        message.Add(value);
                    }
                }
            }
        }

        public static async Task WriteMessageAsync(NetworkStream stream, string message, SemaphoreSlim writeGate, CancellationToken token)
        {
            if (message.IndexOf('\n') >= 0 || message.IndexOf('\r') >= 0)
                throw new InvalidDataException("Network messages cannot contain line breaks.");

            byte[] bytes = Encoding.UTF8.GetBytes(message + "\n");
            if (bytes.Length > MaximumMessageBytes)
                throw new InvalidDataException("A network message cannot exceed 64 KB.");

            await writeGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await stream.WriteAsync(bytes, 0, bytes.Length, token).ConfigureAwait(false);
                await stream.FlushAsync(token).ConfigureAwait(false);
            }
            finally
            {
                writeGate.Release();
            }
        }
    }

    internal sealed class QuizTcpServer
    {
        sealed class ClientSession
        {
            public int Id;
            public TcpClient Client;
            public string RemoteEndPoint;
            public SemaphoreSlim WriteGate = new SemaphoreSlim(1, 1);
        }

        readonly object clientsLock = new object();
        readonly Dictionary<int, ClientSession> clients = new Dictionary<int, ClientSession>();
        readonly List<Task> clientTasks = new List<Task>();
        readonly IProgress<NetworkUpdate> progress;
        TcpListener listener;
        CancellationTokenSource cancellation;
        Task acceptTask;
        int nextClientId;
        bool stopping;

        public QuizTcpServer(IProgress<NetworkUpdate> progress)
        {
            this.progress = progress;
        }

        public bool IsRunning
        {
            get { return listener != null && !stopping; }
        }

        public void Start(int port)
        {
            if (IsRunning) throw new InvalidOperationException("The server is already running.");

            var newListener = new TcpListener(IPAddress.Any, port);
            newListener.Start();
            listener = newListener;
            cancellation = new CancellationTokenSource();
            stopping = false;
            lock (clientsLock) clientTasks.Clear();
            Report("Server listening on port " + port + ".");
            acceptTask = AcceptClientsAsync(newListener, cancellation.Token);
        }

        async Task AcceptClientsAsync(TcpListener activeListener, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient client = await activeListener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                    int id;
                    ClientSession session;
                    string remoteEndPoint = client.Client.RemoteEndPoint == null ? "unknown endpoint" : client.Client.RemoteEndPoint.ToString();
                    lock (clientsLock)
                    {
                        id = ++nextClientId;
                        session = new ClientSession { Id = id, Client = client, RemoteEndPoint = remoteEndPoint };
                        clients.Add(id, session);
                        ReportClientsLocked();
                    }

                    Report("Client #" + id + " connected from " + remoteEndPoint + ".");
                    Task task = HandleClientAsync(session, token);
                    lock (clientsLock) clientTasks.Add(task);
                    _ = task.ContinueWith(completed =>
                    {
                        lock (clientsLock) clientTasks.Remove(completed);
                    }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (ObjectDisposedException) when (token.IsCancellationRequested)
            {
            }
            catch (SocketException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Report("Server accept error: " + ex.Message);
                _ = Task.Run(async () =>
                {
                    try { await StopAsync().ConfigureAwait(false); }
                    catch (Exception shutdownError) { Report("Server shutdown error: " + shutdownError.Message); }
                });
            }
        }

        async Task HandleClientAsync(ClientSession session, CancellationToken token)
        {
            try
            {
                await QuizLineProtocol.WriteMessageAsync(session.Client.GetStream(),
                    "WELCOME|Connected to the quiz coordination server as client #" + session.Id + ".", session.WriteGate, token).ConfigureAwait(false);
                await QuizLineProtocol.ReadMessagesAsync(session.Client.GetStream(), async message =>
                {
                    if (string.IsNullOrWhiteSpace(message)) return;
                    Report("Client #" + session.Id + " sent a quiz update: " + message);
                    await BroadcastAsync("QUIZ_UPDATE|Client #" + session.Id + "|" + message, token).ConfigureAwait(false);
                }, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (IOException ex)
            {
                if (!token.IsCancellationRequested) Report("Client #" + session.Id + " network error: " + ex.Message);
            }
            catch (SocketException ex)
            {
                if (!token.IsCancellationRequested) Report("Client #" + session.Id + " socket error: " + ex.Message);
            }
            catch (ObjectDisposedException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Report("Client #" + session.Id + " processing failed: " + ex.Message);
            }
            finally
            {
                lock (clientsLock)
                {
                    clients.Remove(session.Id);
                    ReportClientsLocked();
                }
                session.Client.Dispose();
                session.WriteGate.Dispose();
                Report("Client #" + session.Id + " disconnected.");
            }
        }

        public async Task BroadcastAsync(string message, CancellationToken token)
        {
            ClientSession[] current;
            lock (clientsLock) current = clients.Values.ToArray();
            if (current.Length == 0) throw new InvalidOperationException("There are no connected clients to receive the update.");

            Task[] sends = current.Select(session => SendToClientAsync(session, message, token)).ToArray();
            await Task.WhenAll(sends).ConfigureAwait(false);
            Report("Broadcast sent to " + current.Length + " connected client(s).");
        }

        async Task SendToClientAsync(ClientSession session, string message, CancellationToken token)
        {
            try
            {
                await QuizLineProtocol.WriteMessageAsync(session.Client.GetStream(), message, session.WriteGate, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (IOException ex)
            {
                Report("Could not send to client #" + session.Id + ": " + ex.Message);
            }
            catch (SocketException ex)
            {
                Report("Could not send to client #" + session.Id + ": " + ex.Message);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        public async Task StopAsync()
        {
            TcpListener activeListener = listener;
            CancellationTokenSource activeCancellation = cancellation;
            if (activeListener == null) return;

            stopping = true;
            listener = null;
            cancellation = null;
            activeCancellation.Cancel();
            activeListener.Stop();

            ClientSession[] activeClients;
            lock (clientsLock) activeClients = clients.Values.ToArray();
            foreach (ClientSession client in activeClients) client.Client.Dispose();

            try
            {
                if (acceptTask != null) await acceptTask.ConfigureAwait(false);
                Task[] activeTasks;
                lock (clientsLock) activeTasks = clientTasks.ToArray();
                if (activeTasks.Length > 0) await Task.WhenAll(activeTasks).ConfigureAwait(false);
            }
            finally
            {
                lock (clientsLock)
                {
                    clients.Clear();
                    clientTasks.Clear();
                    ReportClientsLocked();
                }
                activeCancellation.Dispose();
                acceptTask = null;
                stopping = false;
                Report("Server stopped.");
            }
        }

        void ReportClientsLocked()
        {
            progress.Report(new NetworkUpdate
            {
                Clients = clients.Values.OrderBy(client => client.Id)
                    .Select(client => "Client #" + client.Id + " - " + client.RemoteEndPoint).ToArray()
            });
        }

        void Report(string message)
        {
            progress.Report(new NetworkUpdate { Message = message });
        }
    }

    internal sealed class QuizTcpClient
    {
        readonly IProgress<NetworkUpdate> progress;
        readonly SemaphoreSlim writeGate = new SemaphoreSlim(1, 1);
        readonly object connectionLock = new object();
        TcpClient client;
        CancellationTokenSource cancellation;
        Task receiveTask;
        NetworkStream stream;

        public QuizTcpClient(IProgress<NetworkUpdate> progress)
        {
            this.progress = progress;
        }

        public bool IsConnected
        {
            get { lock (connectionLock) return client != null; }
        }

        public async Task ConnectAsync(string host, int port, CancellationToken token)
        {
            lock (connectionLock)
                if (client != null) throw new InvalidOperationException("The client is already connected.");

            var newClient = new TcpClient();
            try
            {
                await newClient.ConnectAsync(host, port, token).ConfigureAwait(false);
                var newCancellation = new CancellationTokenSource();
                NetworkStream newStream = newClient.GetStream();
                lock (connectionLock)
                {
                    client = newClient;
                    stream = newStream;
                    cancellation = newCancellation;
                }
                progress.Report(new NetworkUpdate { Message = "Connected to " + host + ":" + port + ".", Connected = true });
                Task newReceiveTask = ReceiveAsync(newClient, newStream, newCancellation);
                lock (connectionLock)
                    if (ReferenceEquals(client, newClient)) receiveTask = newReceiveTask;
            }
            catch
            {
                newClient.Dispose();
                throw;
            }
        }

        public async Task SendAsync(string message)
        {
            NetworkStream activeStream;
            CancellationTokenSource activeCancellation;
            lock (connectionLock)
            {
                activeStream = stream;
                activeCancellation = cancellation;
            }
            if (activeStream == null || activeCancellation == null)
                throw new InvalidOperationException("Connect to a server before sending a quiz update.");
            await QuizLineProtocol.WriteMessageAsync(activeStream, message, writeGate, activeCancellation.Token).ConfigureAwait(false);
            progress.Report(new NetworkUpdate { Message = "You: " + message });
        }

        async Task ReceiveAsync(TcpClient activeClient, NetworkStream activeStream, CancellationTokenSource activeCancellation)
        {
            CancellationToken token = activeCancellation.Token;
            try
            {
                await QuizLineProtocol.ReadMessagesAsync(activeStream, message =>
                {
                    progress.Report(new NetworkUpdate { Message = "Server: " + message });
                    return Task.CompletedTask;
                }, token).ConfigureAwait(false);
                if (!token.IsCancellationRequested) progress.Report(new NetworkUpdate { Message = "The server closed the connection." });
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (IOException ex)
            {
                if (!token.IsCancellationRequested) progress.Report(new NetworkUpdate { Message = "Network receive error: " + ex.Message });
            }
            catch (SocketException ex)
            {
                if (!token.IsCancellationRequested) progress.Report(new NetworkUpdate { Message = "Socket receive error: " + ex.Message });
            }
            catch (ObjectDisposedException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                progress.Report(new NetworkUpdate { Message = "Message processing failed: " + ex.Message });
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    bool wasActive;
                    lock (connectionLock)
                    {
                        wasActive = ReferenceEquals(client, activeClient);
                        if (wasActive)
                        {
                            client = null;
                            stream = null;
                            cancellation = null;
                            receiveTask = null;
                        }
                    }
                    if (wasActive)
                    {
                        activeClient.Dispose();
                        activeCancellation.Dispose();
                        progress.Report(new NetworkUpdate { Message = "Disconnected from server.", Connected = false });
                    }
                }
            }
        }

        public async Task DisconnectAsync()
        {
            TcpClient activeClient;
            CancellationTokenSource activeCancellation;
            Task activeReceiveTask;
            lock (connectionLock)
            {
                activeClient = client;
                activeCancellation = cancellation;
                activeReceiveTask = receiveTask;
                if (activeClient == null) return;
                client = null;
                stream = null;
                cancellation = null;
                receiveTask = null;
            }

            activeCancellation.Cancel();
            activeClient.Dispose();
            try
            {
                if (activeReceiveTask != null) await activeReceiveTask.ConfigureAwait(false);
            }
            finally
            {
                activeCancellation.Dispose();
                progress.Report(new NetworkUpdate { Message = "Disconnected from server.", Connected = false });
            }
        }
    }
}
