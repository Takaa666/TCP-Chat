// MainWindow.xaml.cs di proyek ChatClient
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
//using SimpleTcpChat.Protocols;
using TcpSimpleChat1.Protocols;

namespace ChatClient
{
    public partial class MainWindow : Window
    {
        private TcpClient? _client;
        private NetworkStream? _stream;
        private CancellationTokenSource _cancellationTokenSource = new();

        public MainWindow()
        {
            InitializeComponent();
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (_client?.Connected ?? false)
            {
                AddMessageToChat("System", "Sudah terhubung.");
                return;
            }

            string ip = IpAddressTextBox.Text;
            if (!int.TryParse(PortTextBox.Text, out int port))
            {
                MessageBox.Show("Port tidak valid.");
                return;
            }
            string username = UsernameTextBox.Text;
            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show("Username tidak boleh kosong.");
                return;
            }

            try
            {
                _client = new TcpClient();
                await _client.ConnectAsync(ip, port);
                _stream = _client.GetStream();
                _cancellationTokenSource = new CancellationTokenSource();

                // Kirim pesan "Join" ke server
                var joinMessage = new ChatMessage
                {
                    Type = MessageType.Join,
                    From = username,
                    Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                await SendMessageAsync(joinMessage);

                // Mulai mendengarkan pesan dari server di background
                _ = ListenForMessagesAsync(_cancellationTokenSource.Token);

                UpdateUiOnConnection(true, username);
                AddMessageToChat("System", "Berhasil terhubung ke server.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal terhubung: {ex.Message}");
                _client?.Close();
            }
        }

        private async Task ListenForMessagesAsync(CancellationToken token)
        {
            if (_stream == null) return;
            var buffer = new byte[4096];

            try
            {
                while (!token.IsCancellationRequested)
                {
                    int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length, token);
                    if (bytesRead == 0)
                    {
                        // Server menutup koneksi
                        break;
                    }
                    string jsonString = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    var message = JsonSerializer.Deserialize<ChatMessage>(jsonString);

                    if (message != null)
                    {
                        // Update UI dari thread yang benar
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            if (message.Type == MessageType.System)
                            {
                                AddMessageToChat("System", message.Text!);
                            }
                            else
                            {
                                AddMessageToChat(message.From!, message.Text!);
                            }
                        });
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Ini normal terjadi saat disconnect, abaikan saja.
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    AddMessageToChat("System", $"Koneksi terputus: {ex.Message}");
                    UpdateUiOnConnection(false, "");
                });
            }
            finally
            {
                // Cleanup
                Application.Current.Dispatcher.Invoke(() =>
                {
                    AddMessageToChat("System", "Koneksi telah ditutup.");
                    Disconnect();
                });
            }
        }

        private async void SendButton_Click(object sender, RoutedEventArgs e)
        {
            await SendChatMessage();
        }

        private async void MessageTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await SendChatMessage();
            }
        }

        private async Task SendChatMessage()
        {
            if (string.IsNullOrWhiteSpace(MessageTextBox.Text) || _client == null || !_client.Connected)
                return;

            var message = new ChatMessage
            {
                Type = MessageType.Message,
                From = UsernameTextBox.Text,
                Text = MessageTextBox.Text,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };

            await SendMessageAsync(message);
            MessageTextBox.Clear();
        }

        private async Task SendMessageAsync(ChatMessage message)
        {
            if (_stream == null) return;
            try
            {
                string jsonString = JsonSerializer.Serialize(message);
                byte[] messageBytes = Encoding.UTF8.GetBytes(jsonString);
                await _stream.WriteAsync(messageBytes, 0, messageBytes.Length);
            }
            catch (Exception ex)
            {
                AddMessageToChat("System", $"Gagal mengirim pesan: {ex.Message}");
            }
        }

        private void DisconnectButton_Click(object sender, RoutedEventArgs e)
        {
            Disconnect();
        }

        private void Disconnect()
        {
            _cancellationTokenSource.Cancel();
            _stream?.Close();
            _client?.Close();
            UpdateUiOnConnection(false, UsernameTextBox.Text);
            AddMessageToChat("System", "Anda telah disconnect.");
        }

        // Helper untuk update UI
        private void AddMessageToChat(string sender, string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            // Cek untuk memastikan pesan tidak mengandung karakter aneh/null
            string cleanMessage = new string(message.Where(c => !char.IsControl(c)).ToArray());
            ChatListBox.Items.Add($"[{timestamp}] {sender}: {cleanMessage}");
            ChatListBox.ScrollIntoView(ChatListBox.Items[ChatListBox.Items.Count - 1]);
        }

        private void UpdateUiOnConnection(bool isConnected, string username)
        {
            IpAddressTextBox.IsEnabled = !isConnected;
            PortTextBox.IsEnabled = !isConnected;
            UsernameTextBox.IsEnabled = !isConnected;
            ConnectButton.IsEnabled = !isConnected;

            DisconnectButton.IsEnabled = isConnected;
            SendButton.IsEnabled = isConnected;
            MessageTextBox.IsEnabled = isConnected;

            Title = isConnected ? $"Chat Client - {username}" : "Simple TCP Chat Client";
        }
    }
}