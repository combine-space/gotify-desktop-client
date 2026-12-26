using System;
using System.IO;
using System.Text.Json;
using Xunit;

namespace GotifyClient.Tests
{
    public sealed class ConfigStoreTests : IDisposable
    {
        private const string Url = "https://gotify.example.com";
        private const string Token = "test-client-token";

        private readonly string root = Directory.CreateTempSubdirectory("gotify-client-tests-").FullName;

        private string ConfigPath => Path.Combine(root, "appdata", "config.json");
        private string LegacyPath => Path.Combine(root, "gotify_config.json");
        private string OtherLegacyPath => Path.Combine(root, "other_config.json");

        public void Dispose() => Directory.Delete(root, recursive: true);

        [Fact]
        public void Load_returns_null_without_any_file()
        {
            var store = CreateStore();

            Assert.Null(store.Load());
            Assert.Null(store.Warning);
        }

        [Fact]
        public void Saved_config_can_be_loaded_again()
        {
            CreateStore().Save(new ConfigData { ServerUrl = "https://old.example.com", Token = "old" });
            CreateStore().Save(new ConfigData { ServerUrl = Url, Token = Token });

            AssertConfig(CreateStore().Load());
            Assert.Equal([ConfigPath], Directory.GetFiles(Path.GetDirectoryName(ConfigPath)));
        }

        [Fact]
        public void Token_is_not_stored_in_plain_text()
        {
            CreateStore().Save(new ConfigData { ServerUrl = Url, Token = Token });

            var content = File.ReadAllText(ConfigPath);
            Assert.DoesNotContain(Token, content);
            Assert.DoesNotContain(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Token)), content);
        }

        [Fact]
        public void Legacy_config_is_taken_over_and_deleted()
        {
            WriteLegacy(LegacyPath, Url, Token);
            var store = CreateStore();

            AssertConfig(store.Load());

            Assert.Null(store.Warning);
            Assert.False(File.Exists(LegacyPath));
            AssertConfig(CreateStore().Load());
        }

        [Fact]
        public void Identical_leftover_legacy_configs_are_deleted()
        {
            WriteLegacy(LegacyPath, Url, Token);
            WriteLegacy(OtherLegacyPath, Url, Token);

            AssertConfig(CreateStore().Load());

            Assert.False(File.Exists(LegacyPath));
            Assert.False(File.Exists(OtherLegacyPath));
        }

        [Fact]
        public void Different_legacy_config_is_kept_and_ignored()
        {
            CreateStore().Save(new ConfigData { ServerUrl = Url, Token = Token });
            WriteLegacy(LegacyPath, "https://other.example.com", "other");

            AssertConfig(CreateStore().Load());

            Assert.True(File.Exists(LegacyPath));
        }

        [Fact]
        public void Legacy_config_that_cannot_be_deleted_is_still_used()
        {
            WriteLegacy(LegacyPath, Url, Token);
            var store = CreateStore();

            using (new FileStream(LegacyPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                AssertConfig(store.Load());
            }

            Assert.Contains(LegacyPath, store.Warning);
            Assert.True(File.Exists(LegacyPath));
        }

        [Fact]
        public void Legacy_config_survives_a_failed_save()
        {
            WriteLegacy(LegacyPath, Url, Token);
            // A file in place of the target folder makes saving fail
            File.WriteAllText(Path.GetDirectoryName(ConfigPath), "");
            var store = CreateStore();

            AssertConfig(store.Load());

            Assert.Contains(LegacyPath, store.Warning);
            Assert.True(File.Exists(LegacyPath));
        }

        [Fact]
        public void Undecryptable_token_keeps_server_url_and_warns()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(new { ServerUrl = Url, ProtectedToken = new byte[] { 1, 2, 3 } }));
            var store = CreateStore();

            var config = store.Load();

            Assert.Equal(Url, config.ServerUrl);
            Assert.Null(config.Token);
            Assert.NotNull(store.Warning);
        }

        [Theory]
        [InlineData("")]
        [InlineData("null")]
        [InlineData("{ \"ServerUrl\": ")]
        [InlineData("""{ "ServerUrl": "https://gotify.example.com", "ProtectedToken": "not base64!" }""")]
        public void Damaged_config_warns_and_can_be_replaced(string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
            File.WriteAllText(ConfigPath, content);
            var store = CreateStore();

            Assert.Null(store.Load());
            Assert.NotNull(store.Warning);

            store.Save(new ConfigData { ServerUrl = Url, Token = Token });
            AssertConfig(store.Load());
            Assert.Null(store.Warning);
        }

        [Theory]
        [InlineData(Url, null)]
        [InlineData("", Token)]
        public void Incomplete_legacy_config_is_kept_and_ignored(string serverUrl, string token)
        {
            WriteLegacy(LegacyPath, serverUrl, token);

            Assert.Null(CreateStore().Load());

            Assert.True(File.Exists(LegacyPath));
            Assert.False(File.Exists(ConfigPath));
        }

        private ConfigStore CreateStore() => new(ConfigPath, [LegacyPath, OtherLegacyPath]);

        private static void WriteLegacy(string path, string serverUrl, string token) =>
            File.WriteAllText(path, JsonSerializer.Serialize(new { ServerUrl = serverUrl, Token = token }));

        private static void AssertConfig(ConfigData config)
        {
            Assert.Equal(Url, config.ServerUrl);
            Assert.Equal(Token, config.Token);
        }
    }
}
