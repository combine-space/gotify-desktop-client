using System;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Documents;
using System.Windows.Media;
using Emoji.Wpf;
using Xunit;

namespace GotifyClient.Tests
{
    public class EmojiTextTests
    {
        [Theory]
        [InlineData("no emoji 1 2 3 # *", 0)]
        [InlineData("🔔", 1)]
        [InlineData("✅✅ 12 ✅", 3)]
        [InlineData("1🔔2🔔3", 2)]
        [InlineData("line 1 ⏱\nline 2 ✅ 10%\n3", 2)]
        [InlineData("⚠️ 1 🇨🇭 2 👨‍👩‍👧 3", 3)]
        [InlineData("™ 1 © 2 ↔ 3", 0)]
        [InlineData("", 0)]
        public void Keeps_the_text_and_replaces_only_emoji(string text, int expectedEmoji)
        {
            RunInSta(() =>
            {
                var paragraph = new Paragraph(new Run(text));

                EmojiText.Colorize(new FlowDocument(paragraph));

                Assert.Equal(text, string.Concat(paragraph.Inlines.Select(i => i is EmojiInline e ? e.Text : ((Run)i).Text)));
                Assert.Equal(expectedEmoji, paragraph.Inlines.OfType<EmojiInline>().Count());
            });
        }

        [Fact]
        public void Finds_emoji_in_nested_elements()
        {
            RunInSta(() =>
            {
                var bold = new Bold(new Run("done ✅"));
                var document = new FlowDocument(new List(new ListItem(new Paragraph(bold))));

                EmojiText.Colorize(document);

                Assert.Single(bold.Inlines.OfType<EmojiInline>());
            });
        }

        [Fact]
        public void Keeps_inline_code_tag_and_font_size()
        {
            RunInSta(() =>
            {
                var paragraph = new Paragraph(new Run("a 🔔 b") { Tag = "CodeSpan" }) { FontSize = 20 };

                EmojiText.Colorize(new FlowDocument(paragraph));

                Assert.All(paragraph.Inlines.OfType<Run>(), run => Assert.Equal("CodeSpan", run.Tag));
                Assert.All(paragraph.Inlines, inline => Assert.Equal(20, inline.FontSize));
            });
        }

        [Fact]
        public void Emoji_are_not_tinted_with_the_text_color()
        {
            RunInSta(() =>
            {
                var paragraph = new Paragraph(new Run("🔔")) { Foreground = Brushes.LightGray };

                EmojiText.Colorize(new FlowDocument(paragraph));

                Assert.Null(Assert.Single(paragraph.Inlines.OfType<EmojiInline>()).Child.Effect);
            });
        }

        // WPF elements can only be created on an STA thread
        private static void RunInSta(Action action)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (error != null)
            {
                ExceptionDispatchInfo.Capture(error).Throw();
            }
        }
    }
}
