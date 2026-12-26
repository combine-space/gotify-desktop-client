using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace GotifyClient.Tests
{
    public class ReconnectLoopTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private readonly List<string> statuses = [];
        private readonly List<double> delays = [];
        private int attempts;

        private static CancellationToken TestToken => TestContext.Current.CancellationToken;

        [Fact]
        public async Task Waits_longer_after_each_failure_and_stops_after_success()
        {
            var loop = CreateLoop(failures: 6);

            await loop.Start().WaitAsync(Timeout, TestToken);

            Assert.Equal([3, 6, 12, 30, 60, 60, 60], delays);
            Assert.Equal(7, attempts);
        }

        [Fact]
        public async Task Immediate_start_skips_only_the_first_delay()
        {
            var loop = CreateLoop(failures: 1);

            await loop.Start(immediately: true).WaitAsync(Timeout, TestToken);

            Assert.Equal([3], delays);
            Assert.Equal(["Reconnecting...", "Reconnecting in 3s...", "Reconnecting..."], statuses);
        }

        [Fact]
        public async Task Stop_during_the_delay_prevents_the_attempt()
        {
            var waiting = new TaskCompletionSource();
            var loop = CreateLoop(failures: 0, WaitUntilCanceled(waiting));

            var running = loop.Start();
            await waiting.Task.WaitAsync(Timeout, TestToken);
            loop.Stop();
            await running.WaitAsync(Timeout, TestToken);

            Assert.Equal(0, attempts);
        }

        [Fact]
        public async Task Stop_during_an_attempt_prevents_further_attempts()
        {
            ReconnectLoop loop = null;
            loop = new ReconnectLoop(
                () =>
                {
                    attempts++;
                    loop.Stop();
                    throw new InvalidOperationException();
                },
                statuses.Add,
                (_, _) => Task.CompletedTask);

            await loop.Start().WaitAsync(Timeout, TestToken);

            Assert.Equal(1, attempts);
        }

        [Fact]
        public async Task Starting_again_replaces_the_running_loop()
        {
            var waiting = new TaskCompletionSource();
            var loop = CreateLoop(failures: 0, WaitUntilCanceled(waiting));

            var first = loop.Start();
            await waiting.Task.WaitAsync(Timeout, TestToken);
            await loop.Start(immediately: true).WaitAsync(Timeout, TestToken);
            await first.WaitAsync(Timeout, TestToken);

            Assert.Equal(1, attempts);
        }

        private ReconnectLoop CreateLoop(int failures, Func<TimeSpan, CancellationToken, Task> delay = null) => new(
            () => ++attempts <= failures ? throw new InvalidOperationException() : Task.CompletedTask,
            statuses.Add,
            delay ?? ((time, _) =>
            {
                delays.Add(time.TotalSeconds);
                return Task.CompletedTask;
            }));

        private static Func<TimeSpan, CancellationToken, Task> WaitUntilCanceled(TaskCompletionSource waiting) => (_, token) =>
        {
            var delay = Task.Delay(System.Threading.Timeout.Infinite, token);
            waiting.TrySetResult();
            return delay;
        };
    }
}
