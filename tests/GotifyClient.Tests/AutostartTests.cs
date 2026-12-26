using System;
using Microsoft.Win32;
using Xunit;

namespace GotifyClient.Tests
{
    public sealed class AutostartTests : IDisposable
    {
        private const string ExePath = @"C:\Some Folder\GotifyClient.exe";

        // A key of its own, the real Run key must stay untouched
        private readonly string keyPath = $@"Software\GotifyClient.Tests.{Guid.NewGuid():N}";

        public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);

        [Fact]
        public void Is_disabled_by_default()
        {
            Assert.False(new Autostart(ExePath, keyPath).IsEnabled);
        }

        [Fact]
        public void Enabling_registers_quoted_path_with_minimized_argument()
        {
            var autostart = new Autostart(ExePath, keyPath);

            autostart.SetEnabled(true);

            Assert.True(autostart.IsEnabled);
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            Assert.Equal($"\"{ExePath}\" --minimized", key.GetValue("GotifyClient"));
        }

        [Fact]
        public void Can_be_disabled_repeatedly()
        {
            var autostart = new Autostart(ExePath, keyPath);
            autostart.SetEnabled(true);

            autostart.SetEnabled(false);
            autostart.SetEnabled(false);

            Assert.False(autostart.IsEnabled);
        }

        [Fact]
        public void Entry_of_another_copy_counts_as_disabled_until_replaced()
        {
            new Autostart(@"C:\Old\GotifyClient.exe", keyPath).SetEnabled(true);
            var autostart = new Autostart(ExePath, keyPath);

            Assert.False(autostart.IsEnabled);
            autostart.SetEnabled(true);
            Assert.True(autostart.IsEnabled);
        }
    }
}
