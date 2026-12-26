using System;
using Microsoft.Win32;

namespace GotifyClient
{
    // Starts the app minimized at logon through the Run key of the current user.
    public class Autostart
    {
        public const string MinimizedArgument = "--minimized";

        private const string ValueName = "GotifyClient";

        private readonly string keyPath;
        private readonly string command;

        public Autostart(string exePath, string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
        {
            this.keyPath = keyPath;
            command = $"\"{exePath}\" {MinimizedArgument}";
        }

        // An entry for a copy in another folder does not count
        public bool IsEnabled
        {
            get
            {
                using var key = Registry.CurrentUser.OpenSubKey(keyPath);
                return string.Equals(key?.GetValue(ValueName) as string, command, StringComparison.OrdinalIgnoreCase);
            }
        }

        public void SetEnabled(bool enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath);
            if (enabled)
            {
                key.SetValue(ValueName, command);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
    }
}
