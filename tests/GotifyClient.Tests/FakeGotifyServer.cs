using System;
using System.Net.WebSockets;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GotifyClient.Tests
{
    // Accepts stream connections like a Gotify server and hands the server side to the test.
    internal sealed class FakeGotifyServer : IAsyncDisposable
    {
        private readonly WebApplication app;
        private readonly Channel<WebSocket> connections = Channel.CreateUnbounded<WebSocket>();
        private readonly TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private FakeGotifyServer()
        {
            // The other builders watch config files, which hangs when run from a WSL path
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.WebHost.UseKestrelCore();
            builder.Services.AddRoutingCore();
            app = builder.Build();
            app.Urls.Add("http://127.0.0.1:0");
            app.UseWebSockets();
            app.Map("/stream", async (HttpContext context) =>
            {
                TokenHeader = context.Request.Headers["X-Gotify-Key"];
                QueryString = context.Request.QueryString.Value;
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                connections.Writer.TryWrite(socket);
                // The socket closes as soon as the request handler returns
                await stopped.Task;
            });
        }

        public string Url { get; private set; }
        public string TokenHeader { get; private set; }
        public string QueryString { get; private set; }

        public static async Task<FakeGotifyServer> StartAsync()
        {
            var server = new FakeGotifyServer();
            await server.app.StartAsync(TestContext.Current.CancellationToken);
            foreach (var url in server.app.Urls)
            {
                server.Url = url;
            }
            return server;
        }

        public Task<WebSocket> AcceptAsync() =>
            connections.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        public async ValueTask DisposeAsync()
        {
            stopped.TrySetResult();
            await app.DisposeAsync();
        }
    }
}
