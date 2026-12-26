using System;
using System.IO;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GotifyClient
{
    // One WebSocket connection to the Gotify message stream. Create a new instance to reconnect.
    public sealed class GotifyConnection : IDisposable
    {
        public const int MaxMessageBytes = 1024 * 1024;

        private readonly ClientWebSocket webSocket = new ClientWebSocket();
        private readonly CancellationTokenSource cts = new CancellationTokenSource();

        public Task ConnectAsync(string serverUrl, string clientToken)
        {
            var wsUrl = serverUrl.Replace("https://", "wss://").Replace("http://", "ws://");
            // Unlike the URL, headers do not end up in server and proxy logs
            webSocket.Options.SetRequestHeader("X-Gotify-Key", clientToken);
            return webSocket.ConnectAsync(new Uri($"{wsUrl}/stream"), cts.Token);
        }

        // Runs until the connection ends. Returns true if it was lost, false if it was disposed.
        public async Task<bool> ReceiveAsync(Action<GotifyMessage> onMessage)
        {
            var token = cts.Token;
            var buffer = new byte[1024 * 4];
            using var payload = new MemoryStream();

            try
            {
                while (true)
                {
                    var result = await webSocket.ReceiveAsync(buffer.AsMemory(), token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return !token.IsCancellationRequested;
                    }

                    // Past the limit the rest is read but not stored, so the next message starts clean
                    if (payload.Length <= MaxMessageBytes)
                    {
                        payload.Write(buffer, 0, result.Count);
                    }

                    if (!result.EndOfMessage)
                    {
                        continue;
                    }

                    if (result.MessageType == WebSocketMessageType.Text && payload.Length <= MaxMessageBytes)
                    {
                        var message = ParseMessage(payload);
                        if (message != null)
                        {
                            onMessage(message);
                        }
                    }

                    payload.SetLength(0);
                }
            }
            catch
            {
                return !token.IsCancellationRequested;
            }
        }

        private static GotifyMessage ParseMessage(MemoryStream payload)
        {
            try
            {
                return JsonSerializer.Deserialize<GotifyMessage>(payload.GetBuffer().AsSpan(0, (int)payload.Length));
            }
            catch (JsonException)
            {
                // One malformed message is no reason to drop the connection
                return null;
            }
        }

        public void Dispose()
        {
            cts.Cancel();
            webSocket.Dispose();
        }
    }
}
