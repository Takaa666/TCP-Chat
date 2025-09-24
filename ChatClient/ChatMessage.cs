// ChatMessage.cs
// File ini harus ada di KEDUA proyek (ChatServer dan ChatClient)

using System.Text.Json.Serialization;

namespace TcpSimpleChat1.Protocols
{
    // Enum untuk mendefinisikan tipe pesan
    public enum MessageType
    {
        Message,
        Join,
        Leave,
        PrivateMessage,
        System
    }

    public class ChatMessage
    {
        [JsonPropertyName("type")]
        public MessageType Type { get; set; }

        [JsonPropertyName("from")]
        public string? From { get; set; } 

        [JsonPropertyName("to")]
        public string? To { get; set; } 

        [JsonPropertyName("text")]
        public string? Text { get; set; } 

        [JsonPropertyName("ts")]
        public long Timestamp { get; set; } 
    }
}