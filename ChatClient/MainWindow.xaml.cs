using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace WpfChatClient // SESUAIKAN DENGAN NAMESPACE PROYEK ANDA
{
    public partial class MainWindow : Window
    {
        private TcpClient client;
        private StreamReader reader;
        private StreamWriter writer;
        public ObservableCollection<string> OnlineUsers { get; set; }
        private bool isDarkMode = false;

        public MainWindow()
        {
            InitializeComponent();
            OnlineUsers = new ObservableCollection<string>();
            onlineUsersListView.ItemsSource = OnlineUsers;
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (client == null || !client.Connected)
            {
                try
                {
                    string username = usernameTextBox.Text;
                    string serverIp = serverIpTextBox.Text;
                    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(serverIp))
                    {
                        MessageBox.Show("Server IP and Username cannot be empty.");
                        return;
                    }

                    client = new TcpClient();
                    await client.ConnectAsync(serverIp, 13000);

                    var stream = client.GetStream();
                    reader = new StreamReader(stream);
                    writer = new StreamWriter(stream) { AutoFlush = true };

                    Task.Run(() => ListenForMessages());

                    await writer.WriteLineAsync(username);

                    connectButton.Content = "Disconnect";
                    serverIpTextBox.IsEnabled = false;
                    usernameTextBox.IsEnabled = false;
                    messageTextBox.IsEnabled = true;
                    sendButton.IsEnabled = true;
                }
                catch (Exception ex)
                {
                    AppendMessageToChatLog("Failed to connect: " + ex.Message);
                    client = null;
                }
            }
            else
            {
                Disconnect();
            }
        }

        private async Task ListenForMessages()
        {
            try
            {
                string serverMessage;
                while ((serverMessage = await reader.ReadLineAsync()) != null)
                {
                    Application.Current.Dispatcher.Invoke(() => ProcessServerMessage(serverMessage));
                }
            }
            catch
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    AppendMessageToChatLog("Server connection lost.");
                    Disconnect();
                });
            }
        }

        private void ProcessServerMessage(string message)
        {
            if (message.StartsWith("USER_LIST:"))
            {
                string[] users = message.Substring(10).Split(',');
                OnlineUsers.Clear();
                foreach (var user in users) { OnlineUsers.Add(user); }
            }
            else if (message.StartsWith("SYSTEM_MSG:"))
            {
                AppendMessageToChatLog($"[System]: {message.Substring(11)}");
            }
            else if (message.StartsWith("SYSTEM_ERROR:"))
            {
                MessageBox.Show(message.Substring(13));
                Disconnect();
            }
            else if (message.StartsWith("PRIVATE_FROM:"))
            {
                var parts = message.Split(new[] { ':' }, 3);
                AppendMessageToChatLog($"[PM from {parts[1]}]: {parts[2]}");
            }
            else if (message.StartsWith("PM_TO:"))
            {
                var parts = message.Split(new[] { ':' }, 3);
                AppendMessageToChatLog($"[You -> {parts[1]}]: {parts[2]}");
            }
            else
            {
                AppendMessageToChatLog(message);
            }
        }

        private async void SendButton_Click(object sender, RoutedEventArgs e) => await SendMessage();
        private async void MessageTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) await SendMessage();
        }

        private async Task SendMessage()
        {
            if (client == null || !client.Connected || string.IsNullOrWhiteSpace(messageTextBox.Text)) return;

            string message = messageTextBox.Text;
            if (message.StartsWith("/w "))
            {
                string[] parts = message.Split(new char[] { ' ' }, 3);
                if (parts.Length == 3)
                {
                    await writer.WriteLineAsync($"PRIVATE_MSG:{parts[1]}:{parts[2]}");
                }
                else
                {
                    AppendMessageToChatLog("[System]: Invalid PM format. Use: /w <username> <message>");
                }
            }
            else
            {
                await writer.WriteLineAsync(message);
            }
            messageTextBox.Clear();
        }

        private void OnlineUsersListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            string selectedUser = onlineUsersListView.SelectedItem as string;

            if (!string.IsNullOrEmpty(selectedUser) && selectedUser != usernameTextBox.Text)
            {
                messageTextBox.Text = $"/w {selectedUser} ";
                messageTextBox.Focus();
                messageTextBox.CaretIndex = messageTextBox.Text.Length;
            }
        }

        private void Disconnect()
        {
            client?.Close();
            client = null;
            reader = null;
            writer = null;
            OnlineUsers.Clear();

            connectButton.Content = "Connect";
            serverIpTextBox.IsEnabled = true;
            usernameTextBox.IsEnabled = true;
            messageTextBox.IsEnabled = false;
            sendButton.IsEnabled = false;
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e) => Disconnect();

        private void AppendMessageToChatLog(string message)
        {
            chatLogRichTextBox.AppendText(message + Environment.NewLine);
            chatLogRichTextBox.ScrollToEnd();
            try
            {
                File.AppendAllText("chat_history.log", $"[{DateTime.Now:G}] {message}{Environment.NewLine}");
            }
            catch { /* Abaikan jika gagal logging */ }
        }

        private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
        {
            isDarkMode = !isDarkMode;
            if (isDarkMode)
            {
                ApplyDarkMode();
            }
            else
            {
                ApplyLightMode();
            }
        }

        private void ApplyDarkMode()
        {
            var background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF2D2D30"));
            var foreground = new SolidColorBrush(Colors.White);
            var lighterBackground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF3F3F46"));

            MainGrid.Background = background;
            chatLogRichTextBox.Background = lighterBackground;
            chatLogRichTextBox.Foreground = foreground;
            onlineUsersListView.Background = lighterBackground;
            onlineUsersListView.Foreground = foreground;
            ServerIpLabel.Foreground = foreground;
            UsernameLabel.Foreground = foreground;
            OnlineUsersLabel.Foreground = foreground;

            ThemeToggleButton.Content = "☀️";
        }

        private void ApplyLightMode()
        {
            MainGrid.Background = new SolidColorBrush(Colors.White);
            chatLogRichTextBox.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFE8E8E8"));
            chatLogRichTextBox.Foreground = new SolidColorBrush(Colors.Black);
            onlineUsersListView.Background = new SolidColorBrush(Colors.White);
            onlineUsersListView.Foreground = new SolidColorBrush(Colors.Black);
            ServerIpLabel.Foreground = new SolidColorBrush(Colors.Black);
            UsernameLabel.Foreground = new SolidColorBrush(Colors.Black);
            OnlineUsersLabel.Foreground = new SolidColorBrush(Colors.Black);

            ThemeToggleButton.Content = "🌙";
        }
    }
}