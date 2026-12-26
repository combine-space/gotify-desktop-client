using System;
using System.Threading;
using System.Threading.Tasks;

namespace GotifyClient
{
    // Retries with growing delays until connecting succeeds or the loop is stopped.
    public sealed class ReconnectLoop
    {
        private static readonly int[] DelaysSeconds = { 3, 6, 12, 30, 60 };

        private readonly Func<Task> connect;
        private readonly Action<string> onStatus;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private CancellationTokenSource cts;

        // Tests replace the delay so that they do not have to wait
        public ReconnectLoop(Func<Task> connect, Action<string> onStatus, Func<TimeSpan, CancellationToken, Task> delay = null)
        {
            this.connect = connect;
            this.onStatus = onStatus;
            this.delay = delay ?? Task.Delay;
        }

        // Replaces a running loop
        public Task Start(bool immediately = false)
        {
            Stop();
            cts = new CancellationTokenSource();
            var token = cts.Token;
            return Task.Run(() => Run(immediately, token));
        }

        public void Stop()
        {
            cts?.Cancel();
            cts?.Dispose();
            cts = null;
        }

        private async Task Run(bool immediately, CancellationToken token)
        {
            int attempt = 0;

            while (!token.IsCancellationRequested)
            {
                if (!immediately)
                {
                    int delaySeconds = DelaysSeconds[Math.Min(attempt, DelaysSeconds.Length - 1)];
                    onStatus($"Reconnecting in {delaySeconds}s...");

                    try
                    {
                        await delay(TimeSpan.FromSeconds(delaySeconds), token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }

                    attempt++;
                }
                immediately = false;

                if (token.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    onStatus("Reconnecting...");
                    await connect();
                    return;
                }
                catch
                {
                    // Try again after the next delay
                }
            }
        }
    }
}
