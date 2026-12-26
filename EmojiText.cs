using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using Emoji.Wpf;

namespace GotifyClient
{
    // Shows emoji in color. SubstituteGlyphs() and RichTextBox of Emoji.Wpf 0.3.4 do
    // the same, but lose digits when a text contains more than one emoji.
    public static class EmojiText
    {
        public static void Colorize(FlowDocument document)
        {
            foreach (var run in FindRuns(document).ToList())
            {
                Colorize(run);
            }
        }

        private static IEnumerable<Run> FindRuns(DependencyObject parent)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<TextElement>())
            {
                if (child is Run run)
                {
                    yield return run;
                }
                else
                {
                    foreach (var nested in FindRuns(child))
                    {
                        yield return nested;
                    }
                }
            }
        }

        private static void Colorize(Run run)
        {
            string text = run.Text;
            int position = 0;
            foreach (var match in EmojiData.MatchOne.Matches(text).Where(IsPicture))
            {
                InsertText(run, text[position..match.Index]);
                run.SiblingInlines.InsertBefore(run, new EmojiInline
                {
                    FontSize = run.FontSize,
                    // Any other color tints the emoji
                    Foreground = Brushes.Black,
                    Text = match.Value
                });
                position = match.Index + match.Length;
            }

            if (position > 0)
            {
                run.Text = text[position..];
            }
        }

        // Signs like (c), (tm) and arrows count as emoji too, but belong to the text
        private static bool IsPicture(Match match) => match.Length > 1 || match.Value[0] >= '\u2300';

        private static void InsertText(Run run, string text)
        {
            if (text.Length > 0)
            {
                // The tag marks inline code
                run.SiblingInlines.InsertBefore(run, new Run(text) { Tag = run.Tag });
            }
        }
    }

    public class PlainTextDocumentConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => new FlowDocument(new Paragraph(new Run(value as string)));

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
