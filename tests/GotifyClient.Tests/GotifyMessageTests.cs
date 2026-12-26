using System;
using System.Collections.Generic;
using System.Text.Json;
using Xunit;

namespace GotifyClient.Tests
{
    public class GotifyMessageTests
    {
        [Fact]
        public void Deserializes_stream_message()
        {
            const string json = """
                {
                  "id": 25,
                  "appid": 5,
                  "message": "**Backup** finished",
                  "title": "Backup",
                  "priority": 2,
                  "extras": { "client::display": { "contentType": "text/markdown" } },
                  "date": "2026-02-27T19:36:10.5045044+01:00"
                }
                """;

            var message = JsonSerializer.Deserialize<GotifyMessage>(json);

            Assert.Equal(25, message.id);
            Assert.Equal(5, message.appid);
            Assert.Equal("**Backup** finished", message.Message);
            Assert.Equal("Backup", message.Title);
            Assert.Equal(2, message.priority);
            Assert.Equal(new DateTime(2026, 2, 27, 18, 36, 10, DateTimeKind.Utc), message.date.ToUniversalTime(), TimeSpan.FromSeconds(1));
        }

        [Fact]
        public void Missing_texts_fall_back_to_defaults()
        {
            var message = JsonSerializer.Deserialize<GotifyMessage>("""{ "id": 1, "appid": 7 }""");

            Assert.Equal("No title", message.Title);
            Assert.Equal("", message.Message);
            Assert.Equal("App #7", message.AppId);
        }

        [Theory]
        [InlineData("""{ "extras": { "client::display": { "contentType": "text/markdown" } } }""", true)]
        [InlineData("""{ "extras": { "client::display": { "contentType": "text/plain" } } }""", false)]
        [InlineData("""{ "extras": { "client::display": { "contentType": 1 } } }""", false)]
        [InlineData("""{ "extras": { "client::display": "text/markdown" } }""", false)]
        [InlineData("""{ "extras": { "client::notification": { "click": {} } } }""", false)]
        [InlineData("""{ "extras": null }""", false)]
        [InlineData("{}", false)]
        public void Only_marked_messages_are_markdown(string json, bool expected)
        {
            var message = JsonSerializer.Deserialize<GotifyMessage>(json);

            Assert.Equal(expected, message.IsMarkdown);
            Assert.Equal(!expected, message.IsPlainText);
        }

        [Fact]
        public void Application_name_replaces_id()
        {
            var message = new GotifyMessage { appid = 7, ApplicationName = "Backup" };

            Assert.Equal("Backup", message.AppId);
        }

        [Theory]
        [InlineData(null, true)]
        [InlineData("", true)]
        [InlineData("https://gotify.example.com/image/app.png", false)]
        public void Priority_icon_is_shown_only_without_application_image(string imageUrl, bool expected)
        {
            var message = new GotifyMessage { ApplicationImageUrl = imageUrl };

            Assert.Equal(expected, message.ShowPriorityIcon);
        }

        [Theory]
        [InlineData(0, "#6B7280")]
        [InlineData(1, "#6B7280")]
        [InlineData(2, "#3B82F6")]
        [InlineData(3, "#3B82F6")]
        [InlineData(4, "#F59E0B")]
        [InlineData(7, "#F59E0B")]
        [InlineData(8, "#EF4444")]
        [InlineData(10, "#EF4444")]
        public void Priority_maps_to_color(int priority, string expected)
        {
            Assert.Equal(expected, new GotifyMessage { priority = priority }.PriorityColor);
        }

        [Theory]
        [InlineData(3, false)]
        [InlineData(4, true)]
        [InlineData(8, true)]
        public void Only_higher_priorities_are_important(int priority, bool expected)
        {
            Assert.Equal(expected, new GotifyMessage { priority = priority }.IsImportant);
        }

        [Theory]
        [InlineData("Home Assistant", false)]
        [InlineData("home assistant", false)]
        [InlineData("Doorbell", true)]
        public void Application_name_is_hidden_when_it_repeats_the_title(string title, bool expected)
        {
            var message = new GotifyMessage { title = title, ApplicationName = "Home Assistant" };

            Assert.Equal(expected, message.ShowAppName);
        }

        [Fact]
        public void Short_date_of_today_is_only_the_time()
        {
            var date = DateTime.Today.AddHours(12);

            Assert.Equal(date.ToString("HH:mm"), new GotifyMessage { date = date }.ShortDate);
        }

        [Fact]
        public void Short_date_of_an_earlier_day_includes_the_day()
        {
            var date = DateTime.Today.AddDays(-2).AddHours(12);

            Assert.Equal(date.ToString("dd/MM HH:mm"), new GotifyMessage { date = date }.ShortDate);
        }

        [Fact]
        public void Date_without_timezone_is_treated_as_utc()
        {
            var utc = DateTime.UtcNow;
            var message = new GotifyMessage { date = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) };

            Assert.Equal(new GotifyMessage { date = utc }.Details, message.Details);
        }

        [Fact]
        public void Refreshing_the_short_date_notifies_the_ui()
        {
            var message = new GotifyMessage();
            var changed = new List<string>();
            message.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            message.RefreshShortDate();

            Assert.Equal([nameof(GotifyMessage.ShortDate)], changed);
        }
    }
}
