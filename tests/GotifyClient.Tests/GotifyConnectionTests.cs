using System;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Xunit;

namespace GotifyClient.Tests
{
    public sealed class GotifyConnectionTests : IAsyncLifetime
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private readonly GotifyConnection connection = new();
        private readonly Channel<GotifyMessage> received = Channel.CreateUnbounded<GotifyMessage>();
        private FakeGotifyServer server;
        private WebSocket serverSocket;
        private Task<bool> receiving;

        private static CancellationToken TestToken => TestContext.Current.CancellationToken;

        public async ValueTask InitializeAsync()
        {
            server = await FakeGotifyServer.StartAsync();
            await connection.ConnectAsync(server.Url, "test-token");
            serverSocket = await server.AcceptAsync();
            receiving = connection.ReceiveAsync(message => received.Writer.TryWrite(message));
        }

        public async ValueTask DisposeAsync()
        {
            connection.Dispose();
            await server.DisposeAsync();
        }

        [Fact]
        public void Sends_token_as_header_and_not_in_the_url()
        {
            Assert.Equal("test-token", server.TokenHeader);
            Assert.Equal("", server.QueryString);
        }

        [Fact]
        public async Task Receives_short_message()
        {
            await SendAsync(Json("hello"));

            Assert.Equal("hello", (await NextMessageAsync()).Message);
        }

        [Fact]
        public async Task Receives_message_larger_than_the_receive_buffer()
        {
            var text = new string('x', 20_000);

            await SendAsync(Json(text));

            Assert.Equal(text, (await NextMessageAsync()).Message);
        }

        [Fact]
        public async Task Joins_fragments_split_inside_a_character()
        {
            var bytes = Encoding.UTF8.GetBytes("""{ "id": 1, "message": "Grüsse" }""");
            var split = Array.IndexOf(bytes, (byte)0xC3) + 1;

            await SendAsync(bytes[..split], endOfMessage: false);
            await SendAsync(bytes[split..]);

            Assert.Equal("Grüsse", (await NextMessageAsync()).Message);
        }

        [Fact]
        public async Task Skips_oversized_message_and_keeps_receiving()
        {
            await SendAsync(Json(new string('x', GotifyConnection.MaxMessageBytes)));
            await SendAsync(Json("next"));

            Assert.Equal("next", (await NextMessageAsync()).Message);
        }

        [Fact]
        public async Task Skips_malformed_message_and_keeps_receiving()
        {
            await SendAsync(Encoding.UTF8.GetBytes("{ not json"));
            await SendAsync(Json("next"));

            Assert.Equal("next", (await NextMessageAsync()).Message);
        }

        [Fact]
        public async Task Reports_lost_connection_when_server_closes()
        {
            await serverSocket.CloseOutputAsync(WebSocketCloseStatus.EndpointUnavailable, null, TestToken);

            Assert.True(await receiving.WaitAsync(Timeout, TestToken));
        }

        [Fact]
        public async Task Reports_lost_connection_when_it_breaks()
        {
            serverSocket.Abort();

            Assert.True(await receiving.WaitAsync(Timeout, TestToken));
        }

        [Fact]
        public async Task Dispose_does_not_count_as_lost_connection()
        {
            connection.Dispose();

            Assert.False(await receiving.WaitAsync(Timeout, TestToken));
        }

        private static byte[] Json(string message) =>
            JsonSerializer.SerializeToUtf8Bytes(new { id = 1, appid = 1, message, title = "Test", priority = 5 });

        // Without the timeout a send blocks forever once the client stops reading
        private Task SendAsync(byte[] payload, bool endOfMessage = true) =>
            serverSocket.SendAsync(payload, WebSocketMessageType.Text, endOfMessage, TestToken).WaitAsync(Timeout, TestToken);

        private Task<GotifyMessage> NextMessageAsync() =>
            received.Reader.ReadAsync(TestToken).AsTask().WaitAsync(Timeout, TestToken);
    }
}
