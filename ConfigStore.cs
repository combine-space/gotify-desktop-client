using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GotifyClient
{
    public class ConfigData
    {
        public string ServerUrl { get; set; }
        public string Token { get; set; }
    }

    // Stores the settings per Windows user, with the token encrypted by DPAPI.
    public class ConfigStore
    {
        private const string LegacyFileName = "gotify_config.json";

        private readonly string path;
        private readonly string[] legacyPaths;

        public ConfigStore(string path, IEnumerable<string> legacyPaths)
        {
            this.path = path;
            this.legacyPaths = legacyPaths.ToArray();
        }

        // Set when loading worked only partly and the user has to act
        public string Warning { get; private set; }

        public static ConfigStore CreateDefault()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            // Versions up to 1.2.2 used the working directory, usually the folder of the exe
            var legacyPaths = new[] { Path.GetFullPath(LegacyFileName), Path.Combine(AppContext.BaseDirectory, LegacyFileName) };
            return new ConfigStore(
                Path.Combine(appData, "GotifyClient", "config.json"),
                legacyPaths.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        // Returns null if nothing usable has been saved yet
        public ConfigData Load()
        {
            Warning = null;
            var config = File.Exists(path) ? Read() : null;
            if (config == null && File.Exists(path))
            {
                Warning = "The saved settings are damaged. Please enter the server URL and token again.";
            }
            else if (config != null && config.Token == null)
            {
                Warning = "The saved token could not be decrypted. Please enter it again in the settings.";
            }

            foreach (var legacyPath in legacyPaths.Where(File.Exists))
            {
                try
                {
                    TakeOver(legacyPath, ref config);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or CryptographicException)
                {
                    Warning = $"The old configuration file could not be taken over and removed:\n{legacyPath}\n\n" +
                              $"{ex.Message}\n\nIt may still contain the token in plain text.";
                }
            }

            return config;
        }

        public void Save(ConfigData config)
        {
            var stored = new StoredConfig
            {
                ServerUrl = config.ServerUrl,
                ProtectedToken = ProtectedData.Protect(Encoding.UTF8.GetBytes(config.Token), null, DataProtectionScope.CurrentUser)
            };

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // A crash while writing must not damage the existing file
            var tempPath = path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(stored));
            File.Move(tempPath, path, overwrite: true);
        }

        private void TakeOver(string legacyPath, ref ConfigData config)
        {
            var legacy = JsonSerializer.Deserialize<ConfigData>(File.ReadAllText(legacyPath));
            if (string.IsNullOrEmpty(legacy?.ServerUrl) || string.IsNullOrEmpty(legacy.Token))
            {
                return;
            }

            if (config == null)
            {
                // Assigned first so that the app still works if saving fails
                config = legacy;
                Save(legacy);
                config = Read();
            }

            // Different values are kept, they exist nowhere else
            if (config.ServerUrl == legacy.ServerUrl && config.Token == legacy.Token)
            {
                File.Delete(legacyPath);
            }
        }

        private ConfigData Read()
        {
            try
            {
                var stored = JsonSerializer.Deserialize<StoredConfig>(File.ReadAllText(path));
                return stored == null ? null : new ConfigData { ServerUrl = stored.ServerUrl, Token = Unprotect(stored.ProtectedToken) };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string Unprotect(byte[] protectedToken)
        {
            try
            {
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(protectedToken ?? [], null, DataProtectionScope.CurrentUser));
            }
            catch (CryptographicException)
            {
                // Encrypted by another Windows user or on another PC
                return null;
            }
        }

        private class StoredConfig
        {
            public string ServerUrl { get; set; }
            public byte[] ProtectedToken { get; set; }
        }
    }
}
