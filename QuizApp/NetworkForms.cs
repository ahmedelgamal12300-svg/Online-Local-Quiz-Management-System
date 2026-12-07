using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Windows.Forms;

namespace QuizApp
{
    public sealed class QuizServerForm : Form
    {
        readonly TextBox portBox;
        readonly Button startButton, stopButton, broadcastButton;
        readonly TextBox broadcastBox, logBox;
        readonly ListBox clientsList;
        readonly Label statusLabel;
        readonly QuizTcpServer server;
        bool allowClose;
        bool closing;

        public QuizServerForm()
        {
            Text = "Quiz Network - Server";
            ClientSize = new Size(800, 570);
            MinimumSize = new Size(700, 500);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);
            UI.ApplyStudyBackground(this);

            var progress = new Progress<NetworkUpdate>(ApplyUpdate);
            server = new QuizTcpServer(progress);
            portBox = UI.MakeText(95, 18, 90);
            portBox.Text = "5055";
            startButton = UI.MakeButton("Start server", 200, 15, 120, async (s, e) => await StartServerAsync());
            stopButton = UI.MakeButton("Stop server", 330, 15, 120, async (s, e) => await StopServerAsync());
            stopButton.Enabled = false;
            statusLabel = UI.MakeLabel("Ready - server is stopped.", 470, 24);
            clientsList = new ListBox { Left = 15, Top = 70, Width = 280, Height = 410, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left };
            logBox = new TextBox
            {
                Left = 310, Top = 70, Width = 465, Height = 365, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Vertical, WordWrap = true, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            broadcastBox = UI.MakeText(310, 460, 350);
            broadcastButton = UI.MakeButton("Broadcast update", 670, 457, 105, async (s, e) => await BroadcastAsync());
            broadcastButton.Enabled = false;
            Controls.AddRange(new Control[] {
                UI.MakeLabel("Port", 15, 22), portBox, startButton, stopButton, statusLabel,
                UI.MakeLabel("CONNECTED CLIENTS", 15, 50), UI.MakeLabel("SERVER ACTIVITY", 310, 50),
                clientsList, logBox, UI.MakeLabel("Quiz update", 310, 440), broadcastBox, broadcastButton
            });
            FormClosing += ServerFormClosing;
        }

        async System.Threading.Tasks.Task StartServerAsync()
        {
            if (!TryPort(out int port)) return;
            startButton.Enabled = false;
            try
            {
                server.Start(port);
                stopButton.Enabled = true;
                broadcastButton.Enabled = true;
                statusLabel.Text = "Listening on port " + port + ".";
            }
            catch (SocketException ex)
            {
                startButton.Enabled = true;
                statusLabel.Text = "Server failed to start.";
                UI.Warn("Could not start the TCP server. Check whether the port is already in use.\n\n" + ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                startButton.Enabled = true;
                UI.Warn(ex.Message);
            }
        }

        async System.Threading.Tasks.Task StopServerAsync()
        {
            stopButton.Enabled = false;
            broadcastButton.Enabled = false;
            try
            {
                await server.StopAsync();
                statusLabel.Text = "Server stopped.";
                startButton.Enabled = true;
            }
            catch (Exception ex)
            {
                startButton.Enabled = true;
                statusLabel.Text = "Server stopped with an error.";
                UI.Warn("The server did not shut down cleanly: " + ex.Message);
            }
        }

        async System.Threading.Tasks.Task BroadcastAsync()
        {
            string message = broadcastBox.Text.Trim();
            if (message.Length == 0)
            {
                UI.Warn("Enter a quiz update before broadcasting.");
                return;
            }

            broadcastButton.Enabled = false;
            try
            {
                await server.BroadcastAsync("TEACHER_UPDATE|" + message, System.Threading.CancellationToken.None);
                broadcastBox.Clear();
            }
            catch (InvalidOperationException ex)
            {
                UI.Warn(ex.Message);
            }
            catch (IOException ex)
            {
                UI.Warn("The quiz update could not be sent: " + ex.Message);
            }
            catch (SocketException ex)
            {
                UI.Warn("The quiz update could not be sent: " + ex.Message);
            }
            finally
            {
                broadcastButton.Enabled = server.IsRunning;
            }
        }

        void ApplyUpdate(NetworkUpdate update)
        {
            if (IsDisposed || update == null) return;
            if (update.Message != null)
            {
                logBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + update.Message + Environment.NewLine);
                statusLabel.Text = update.Message;
                if (update.Message == "Server stopped.")
                {
                    startButton.Enabled = true;
                    stopButton.Enabled = false;
                    broadcastButton.Enabled = false;
                }
            }
            if (update.Clients != null)
            {
                clientsList.BeginUpdate();
                try
                {
                    clientsList.Items.Clear();
                    clientsList.Items.AddRange(update.Clients);
                }
                finally
                {
                    clientsList.EndUpdate();
                }
            }
        }

        bool TryPort(out int port)
        {
            if (!int.TryParse(portBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                UI.Warn("Enter a valid TCP port from 1 to 65535.");
                return false;
            }
            return true;
        }

        void ServerFormClosing(object sender, FormClosingEventArgs e)
        {
            if (allowClose || !server.IsRunning) return;
            e.Cancel = true;
            if (closing) return;
            closing = true;
            Enabled = false;
            CloseServerAndFormAsync();
        }

        async void CloseServerAndFormAsync()
        {
            await StopServerAsync();
            allowClose = true;
            Close();
        }
    }

    public sealed class QuizClientForm : Form
    {
        readonly TextBox hostBox, portBox, messageBox, historyBox;
        readonly Button connectButton, disconnectButton, sendButton;
        readonly Label statusLabel;
        readonly QuizTcpClient client;
        System.Threading.CancellationTokenSource connectCancellation;
        bool allowClose;
        bool closeAfterOperation;

        public QuizClientForm()
        {
            Text = "Quiz Network - Client";
            ClientSize = new Size(700, 520);
            MinimumSize = new Size(620, 450);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);
            UI.ApplyStudyBackground(this);

            var progress = new Progress<NetworkUpdate>(ApplyUpdate);
            client = new QuizTcpClient(progress);
            hostBox = UI.MakeText(90, 18, 220);
            hostBox.Text = "127.0.0.1";
            portBox = UI.MakeText(365, 18, 90);
            portBox.Text = "5055";
            connectButton = UI.MakeButton("Connect", 470, 15, 90, async (s, e) => await ConnectAsync());
            disconnectButton = UI.MakeButton("Disconnect", 565, 15, 110, async (s, e) => await DisconnectAsync());
            disconnectButton.Enabled = false;
            statusLabel = UI.MakeLabel("Disconnected", 15, 60);
            historyBox = new TextBox
            {
                Left = 15, Top = 90, Width = 660, Height = 330, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Vertical, WordWrap = true, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            messageBox = UI.MakeText(15, 455, 520);
            sendButton = UI.MakeButton("Send quiz update", 545, 452, 130, async (s, e) => await SendAsync());
            sendButton.Enabled = false;
            Controls.AddRange(new Control[] {
                UI.MakeLabel("Server address", 15, 22), hostBox, UI.MakeLabel("Port", 325, 22), portBox,
                connectButton, disconnectButton, statusLabel,
                UI.MakeLabel("QUIZ COMMUNICATION HISTORY", 15, 70), historyBox,
                UI.MakeLabel("Message / quiz update", 15, 430), messageBox, sendButton
            });
            FormClosing += ClientFormClosing;
        }

        async System.Threading.Tasks.Task ConnectAsync()
        {
            string host = hostBox.Text.Trim();
            if (host.Length == 0)
            {
                UI.Warn("Enter the server address or localhost (127.0.0.1).");
                return;
            }
            if (!int.TryParse(portBox.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                UI.Warn("Enter a valid TCP port from 1 to 65535.");
                return;
            }

            var pendingConnection = new System.Threading.CancellationTokenSource();
            connectCancellation = pendingConnection;
            connectButton.Enabled = false;
            disconnectButton.Text = "Cancel";
            disconnectButton.Enabled = true;
            statusLabel.Text = "Connecting...";
            try
            {
                await client.ConnectAsync(host, port, pendingConnection.Token);
                disconnectButton.Text = "Disconnect";
                sendButton.Enabled = true;
                hostBox.Enabled = portBox.Enabled = false;
                statusLabel.Text = "Connected to " + host + ":" + port;
            }
            catch (OperationCanceledException)
            {
                statusLabel.Text = "Connection cancelled.";
            }
            catch (SocketException ex)
            {
                statusLabel.Text = "Connection failed.";
                UI.Warn("Could not connect to the quiz server. Check the address, port, and server status.\n\n" + ex.Message);
            }
            catch (ArgumentException ex)
            {
                UI.Warn("The server address is invalid: " + ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                UI.Warn(ex.Message);
            }
            finally
            {
                if (ReferenceEquals(connectCancellation, pendingConnection)) connectCancellation = null;
                pendingConnection.Dispose();
                if (!client.IsConnected)
                {
                    disconnectButton.Text = "Disconnect";
                    disconnectButton.Enabled = false;
                    connectButton.Enabled = true;
                    hostBox.Enabled = portBox.Enabled = true;
                }
                CompleteCloseIfRequested();
            }
        }

        async System.Threading.Tasks.Task DisconnectAsync()
        {
            if (connectCancellation != null)
            {
                connectCancellation.Cancel();
                return;
            }

            disconnectButton.Enabled = false;
            sendButton.Enabled = false;
            try
            {
                await client.DisconnectAsync();
            }
            catch (Exception ex)
            {
                UI.Warn("The client could not disconnect cleanly: " + ex.Message);
            }
            finally
            {
                connectButton.Enabled = true;
                hostBox.Enabled = portBox.Enabled = true;
                statusLabel.Text = "Disconnected";
                CompleteCloseIfRequested();
            }
        }

        async System.Threading.Tasks.Task SendAsync()
        {
            string message = messageBox.Text.Trim();
            if (message.Length == 0)
            {
                UI.Warn("Enter a quiz message or update to send.");
                return;
            }
            if (message.IndexOf('\n') >= 0 || message.IndexOf('\r') >= 0 || System.Text.Encoding.UTF8.GetByteCount(message) > 65520)
            {
                UI.Warn("The message must be a single line and no more than 64 KB.");
                return;
            }

            sendButton.Enabled = false;
            try
            {
                await client.SendAsync(message);
                messageBox.Clear();
            }
            catch (ObjectDisposedException ex)
            {
                UI.Warn("The connection closed before the message was sent: " + ex.Message);
                await DisconnectAsync();
            }
            catch (InvalidOperationException ex)
            {
                UI.Warn(ex.Message);
            }
            catch (IOException ex)
            {
                UI.Warn("The message could not be sent: " + ex.Message);
                await DisconnectAsync();
            }
            catch (SocketException ex)
            {
                UI.Warn("The message could not be sent: " + ex.Message);
                await DisconnectAsync();
            }
            catch (OperationCanceledException)
            {
                statusLabel.Text = "Send cancelled because the connection was closed.";
            }
            finally
            {
                sendButton.Enabled = client.IsConnected;
            }
        }

        void ClientFormClosing(object sender, FormClosingEventArgs e)
        {
            if (allowClose) return;
            if (connectCancellation != null)
            {
                e.Cancel = true;
                closeAfterOperation = true;
                connectCancellation.Cancel();
                return;
            }
            if (client.IsConnected)
            {
                e.Cancel = true;
                closeAfterOperation = true;
                _ = DisconnectAsync();
            }
        }

        void CompleteCloseIfRequested()
        {
            if (!closeAfterOperation || connectCancellation != null || client.IsConnected || IsDisposed) return;
            allowClose = true;
            Close();
        }

        void ApplyUpdate(NetworkUpdate update)
        {
            if (IsDisposed || update == null) return;
            if (update.Message != null)
                historyBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + update.Message + Environment.NewLine);
            if (update.Connected == true)
            {
                if (connectCancellation != null) connectCancellation.Cancel();
                statusLabel.Text = update.Message;
                disconnectButton.Text = "Disconnect";
                disconnectButton.Enabled = true;
                sendButton.Enabled = true;
                connectButton.Enabled = false;
                hostBox.Enabled = portBox.Enabled = false;
            }
            else if (update.Connected == false)
            {
                statusLabel.Text = "Disconnected";
                connectButton.Enabled = true;
                disconnectButton.Text = "Disconnect";
                disconnectButton.Enabled = false;
                sendButton.Enabled = false;
                hostBox.Enabled = portBox.Enabled = true;
                CompleteCloseIfRequested();
            }
        }
    }
}
