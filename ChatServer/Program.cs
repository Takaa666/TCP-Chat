using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

public class ChatServer
{
    // Menyimpan semua klien yang terhubung dengan format <username, TcpClient>
    private static readonly Dictionary<string, TcpClient> connectedClients = new Dictionary<string, TcpClient>();
    private static readonly object lockObject = new object(); // Untuk thread-safety

    public static void Main(string[] args)
    {
        // Gunakan IPAddress.Any agar bisa diakses dari komputer lain di jaringan yang sama
        int port = 13000;
        TcpListener server = new TcpListener(IPAddress.Any, port);
        server.Start();
        Console.WriteLine($"Server started on port {port}. Waiting for connections...");
        LogToFile("Server started.");

        while (true)
        {
            TcpClient client = server.AcceptTcpClient();
            // Setiap klien akan ditangani oleh thread terpisah
            Thread clientThread = new Thread(() => HandleClient(client));
            clientThread.Start();
        }
    }

    private static void HandleClient(TcpClient tcpClient)
    {
        NetworkStream stream = tcpClient.GetStream();
        StreamReader reader = new StreamReader(stream);
        StreamWriter writer = new StreamWriter(stream) { AutoFlush = true };
        string username = null;

        try
        {
            // 1. Proses validasi username unik
            username = reader.ReadLine();
            lock (lockObject)
            {
                while (string.IsNullOrEmpty(username) || connectedClients.ContainsKey(username))
                {
                    writer.WriteLine("SYSTEM_ERROR:Username is invalid or already taken.");
                    username = reader.ReadLine();
                }
                connectedClients.Add(username, tcpClient);
            }

            // 2. Kirim notifikasi join dan update daftar user ke semua klien
            string connectMsg = $"{username} has connected.";
            Console.WriteLine(connectMsg);
            LogToFile(connectMsg);
            BroadcastMessage($"SYSTEM_MSG:{username} has joined the chat.", username);
            BroadcastUserList();

            // 3. Loop untuk membaca pesan dari klien
            string message;
            while ((message = reader.ReadLine()) != null)
            {
                if (message.StartsWith("PRIVATE_MSG:"))
                {
                    HandlePrivateMessage(message, username);
                }
                else
                {
                    string publicMsg = $"{username}: {message}";
                    Console.WriteLine(publicMsg);
                    LogToFile($"Broadcast from {username}: {message}");
                    BroadcastMessage(publicMsg, null);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error with client {username ?? "UNKNOWN"}: {ex.Message}");
            LogToFile($"ERROR with client {username ?? "UNKNOWN"}: {ex.Message}");
        }
        finally
        {
            // 4. Proses disconnect: hapus user dan kirim notifikasi leave
            if (username != null)
            {
                lock (lockObject)
                {
                    connectedClients.Remove(username);
                }
                string disconnectMsg = $"{username} has disconnected.";
                Console.WriteLine(disconnectMsg);
                LogToFile(disconnectMsg);
                BroadcastMessage($"SYSTEM_MSG:{username} has left the chat.", null);
                BroadcastUserList();
            }
            tcpClient.Close();
        }
    }

    private static void BroadcastMessage(string message, string excludeUsername)
    {
        lock (lockObject)
        {
            foreach (var client in connectedClients)
            {
                if (client.Key != excludeUsername)
                {
                    try
                    {
                        StreamWriter writer = new StreamWriter(client.Value.GetStream()) { AutoFlush = true };
                        writer.WriteLine(message);
                    }
                    catch { /* Jika client sudah disconnect, abaikan */ }
                }
            }
        }
    }

    private static void BroadcastUserList()
    {
        lock (lockObject)
        {
            string userListPayload = "USER_LIST:" + string.Join(",", connectedClients.Keys);
            BroadcastMessage(userListPayload, null);
        }
    }

    private static void HandlePrivateMessage(string message, string sender)
    {
        try
        {
            string[] parts = message.Split(new char[] { ':' }, 3);
            string recipient = parts[1];
            string privateContent = parts[2];

            LogToFile($"Private message from {sender} to {recipient}: {privateContent}");

            lock (lockObject)
            {
                // Kirim ke penerima
                if (connectedClients.ContainsKey(recipient))
                {
                    var recipientClient = connectedClients[recipient];
                    StreamWriter writer = new StreamWriter(recipientClient.GetStream()) { AutoFlush = true };
                    writer.WriteLine($"PRIVATE_FROM:{sender}:{privateContent}");
                }

                // Kirim konfirmasi balik ke pengirim
                var senderClient = connectedClients[sender];
                StreamWriter senderWriter = new StreamWriter(senderClient.GetStream()) { AutoFlush = true };
                senderWriter.WriteLine($"PM_TO:{recipient}:{privateContent}");
            }
        }
        catch (Exception ex)
        {
            LogToFile($"ERROR handling private message: {ex.Message}");
        }
    }

    private static void LogToFile(string logMessage)
    {
        try
        {
            File.AppendAllText("server_log.txt", $"[{DateTime.Now:G}] {logMessage}{Environment.NewLine}");
        }
        catch { /* Abaikan jika gagal logging */ }
    }
}