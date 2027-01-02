using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Skippr.Domain;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>One game in the list: its picture in a frame, its name, and whether Skippr works with it.</summary>
    class GameCard : StackPanel
    {
        const double Wide = 210, High = 112, Frame = 2, Icon = 82;
        const double Missing = 0.75;            // how strong the picture of a game is that isn't on this PC
        static readonly Brush Ground = new LinearGradientBrush(Draw.Colour("#22252D"), Draw.Colour("#15171D"), 90).Frozen();

        /// <summary>The game, or null for a card that only keeps the place of one while the PC is searched.</summary>
        public readonly Game Game;

        public GameCard(Theme theme, Game game, GamePicture picture)
        {
            Game = game;
            Width = Wide;
            Height = High + 51;
            Margin = new Thickness(0, 0, 16, 22);
            Background = Brushes.Transparent;   // the mouse counts between the words too
            bool works = game != null && game.Supported;
            var inside = new Grid();
            var art = new Grid { Height = High };
            art.Children.Add(new CutBox { Corner = 14, Rim = theme.Paint(works ? Tone.Lit : Tone.Rest), Wide = Frame, Fill = Ground, Child = inside });
            Children.Add(art);
            if (game == null) return;

            if (!game.Installed) inside.Opacity = Missing;
            var marks = new Canvas { Opacity = works ? 1 : 0 };
            Mark(marks, theme, works, Wide - 4, -4);
            Mark(marks, theme, works, -4, High - 4);
            art.Children.Add(marks);
            if (!works) ShowUnderMouse(marks, 0.15);
            if (picture == null) inside.Children.Add(Words(theme, "Heading", game.Name, new Thickness(14, 0, 14, 0)));
            else
            {
                if (picture.Grey != null) inside.Children.Add(Surface(picture.Grey, game.Icon));
                CutBox colour = Surface(picture.Colour, game.Icon);
                inside.Children.Add(colour);
                if (picture.Grey != null) ShowUnderMouse(colour, 0.25);
            }

            TextBlock name = Words(theme, "Note", game.Name, new Thickness(0, 9, 0, 0)), note = Words(theme, "Small", Note(game), new Thickness());
            name.FontWeight = FontWeights.SemiBold;
            name.Foreground = theme.Paint(Tone.White);
            name.TextWrapping = TextWrapping.NoWrap;
            if (works) { note.FontWeight = FontWeights.SemiBold; note.Foreground = theme.Paint(Tone.White); }
            Children.Add(name);
            Children.Add(note);
        }

        /// <summary>What there is to say about a game.</summary>
        public static string Note(Game g) { return !g.Supported ? "Not added yet" : g.Installed ? "Works with Skippr" : "Works with Skippr, not installed"; }

        static void Mark(Canvas on, Theme theme, bool works, double x, double y)
        {
            var mark = new Rectangle { Width = 9, Height = 9, Fill = theme.Paint(works ? Tone.Lit : Tone.Silver), Stroke = theme.Paint(Tone.Black) };
            Canvas.SetLeft(mark, x);
            Canvas.SetTop(mark, y);
            on.Children.Add(mark);
        }

        // A banner fills the frame, and what is too much is cut off evenly. An icon stays whole.
        static CutBox Surface(ImageSource picture, bool icon)
        {
            var box = new CutBox { Corner = icon ? 0 : 13, Fill = new ImageBrush(picture) { Stretch = icon ? Stretch.Uniform : Stretch.UniformToFill }.Frozen() };
            if (icon) box.Width = box.Height = Icon;
            RenderOptions.SetBitmapScalingMode(box, BitmapScalingMode.HighQuality);
            return box;
        }

        static TextBlock Words(Theme theme, string style, string text, Thickness margin)
        {
            bool large = style == "Heading";
            var words = new TextBlock { Style = theme.Find<Style>(style), Text = text, Margin = margin, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            if (large) { words.FontSize = 20; words.LineHeight = 26; words.MaxHeight = 78; words.TextAlignment = TextAlignment.Center; }
            return words;
        }

        void ShowUnderMouse(UIElement what, double seconds)
        {
            what.Opacity = 0;
            MouseEnter += (o, e) => what.Glide(OpacityProperty, 1, seconds, Motion.Ease);
            MouseLeave += (o, e) => what.Glide(OpacityProperty, 0, seconds, Motion.Ease);
        }
    }
}
