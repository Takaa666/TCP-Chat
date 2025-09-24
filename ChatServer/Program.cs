// Program.cs di proyek ChatServer
using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
//using TcpSimpleChat1.Protocols;
using TcpSimpleChat1.Protocols;

class Server
{
    // Koleksi thread-safe untuk menyimpan client yang terhubung (Username -> TcpClient)
    private static readonly ConcurrentDictionary<string, TcpClient> clients = new();

    static async Task Main(string[] args)
    {
        IPAddress ipAddress = IPAddress.Any; // Menerima koneksi dari IP manapun
        int port = 5000;
        var listener = new TcpListener(ipAddress, port);
        listener.Start();
        Console.WriteLine($"Server dimulai di port {port}. Menunggu koneksi...");

        while (true)
        {
            // Menerima koneksi client secara asynchronous
            TcpClient client = await listener.AcceptTcpClientAsync();

            // Setiap client akan ditangani oleh Task-nya sendiri
            _ = HandleClientAsync(client);
        }
    }

    static async Task HandleClientAsync(TcpClient tcpClient)
    {
        Console.WriteLine("Client baru terhubung.");
        NetworkStream stream = tcpClient.GetStream();
        string clientUsername = string.Empty;

        try
        {
            var buffer = new byte[4096];
            int bytesRead;

            // Loop untuk terus membaca data dari client
            while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                string jsonString = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                // Coba deserialisasi pesan
                var message = JsonSerializer.Deserialize<ChatMessage>(jsonString);

                if (message == null) continue;

                if (message.Type == MessageType.Join)
                {
                    // Jika client baru bergabung, simpan username dan koneksinya
                    clientUsername = message.From!;
                    clients.TryAdd(clientUsername, tcpClient);
                    Console.WriteLine($"{clientUsername} telah bergabung.");

                    // Broadcast pesan join ke semua client
                    var joinMessage = new ChatMessage
                    {
                        Type = MessageType.System,
                        Text = $"{clientUsername} telah bergabung.",
                        Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    };
                    await BroadcastMessageAsync(joinMessage);
                }
                else if (message.Type == MessageType.Message)
                {
                    // Jika ini adalah pesan biasa, broadcast ke semua client
                    Console.WriteLine($"Pesan dari {message.From}: {message.Text}");
                    await BroadcastMessageAsync(message);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
        finally
        {
            // Jika client terputus
            if (!string.IsNullOrEmpty(clientUsername))
            {
                clients.TryRemove(clientUsername, out _);
                Console.WriteLine($"{clientUsername} telah keluar.");

                // Broadcast pesan keluar ke semua client yang tersisa
                var leaveMessage = new ChatMessage
                {
                    Type = MessageType.System,
                    Text = $"{clientUsername} telah keluar.",
                    Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                await BroadcastMessageAsync(leaveMessage);
            }
            tcpClient.Close();
        }
    }

    static async Task BroadcastMessageAsync(ChatMessage message)
    {
        string jsonString = JsonSerializer.Serialize(message);
        byte[] messageBytes = Encoding.UTF8.GetBytes(jsonString);

        // Kirim pesan ke setiap client yang terhubung
        foreach (var client in clients.Values)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                await stream.WriteAsync(messageBytes, 0, messageBytes.Length);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Gagal mengirim ke client: {ex.Message}");
                // (Di sini bisa ditambahkan logika untuk menghapus client yang error)
            }
        }
    }
}