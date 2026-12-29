using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PingShift.Domain;
using PingShift.UseCases;
using PingShift.UseCases.Ports;

namespace PingShift.Presentation.Pages
{
    /// <summary>The online games on this PC, and which of them the relay works with.</summary>
    public class GamesPage : IPage, ISearchable
    {
        class Card { public Game Game; public ImageSource Picture; }

        readonly Theme theme;
        readonly IGameFinder finder;
        readonly View view;
        readonly Panel panel;
        List<Card> cards;                               // null until the page is opened for the first time
        string wanted = "";

        public GamesPage(Theme theme, IGameFinder finder)
        {
            this.theme = theme;
            this.finder = finder;
            view = theme.Load("Games.xaml");
            panel = view.Get<WrapPanel>("Cards");
            view.Root.IsVisibleChanged += async (o, e) => { if (view.Root.IsVisible && cards == null) await Load(); };
        }

        public string Title { get { return "Games"; } }
        public string Icon { get { return "IcoGames"; } }
        public FrameworkElement View { get { return view.Root; } }
        public void Draw(Status status) { }             // the list doesn't depend on the match or the relay

        /// <summary>Looks for the games and their pictures, away from the window's thread.</summary>
        public async Task Load()
        {
            cards = new List<Card>();
            cards = await Task.Run(() => finder.Find().Select(g => new Card { Game = g, Picture = g.Art == null ? null : Picture(g) }).ToList());
            Show();
        }

        public void Search(string text)
        {
            wanted = text.Trim();
            if (cards != null) Show();
        }

        void Show()
        {
            panel.Children.Clear();
            foreach (Card c in cards.Where(c => c.Game.Name.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0)) panel.Children.Add(Draw(c));
            if (panel.Children.Count == 0 && cards.Count > 0) panel.Children.Add(theme.Note("No game with that name here."));
        }

        UIElement Draw(Card c)
        {
            Game g = c.Game;
            FrameworkElement picture = c.Picture == null ? (FrameworkElement)theme.Strong(g.Name, 18)
                : new Image { Source = c.Picture, Stretch = g.Icon ? Stretch.Uniform : Stretch.UniformToFill, Height = g.Icon ? 84 : double.NaN };
            picture.HorizontalAlignment = HorizontalAlignment.Center;
            picture.VerticalAlignment = VerticalAlignment.Center;
            var art = new Grid { Height = 118, Background = theme.Paint(Tone.Raised), Opacity = g.Installed ? 1 : 0.55 };
            art.Children.Add(picture);
            TextBlock works = theme.Note(g.Supported ? "Works with the relay" : "Relay not added yet", g.Supported ? Tone.Good : Tone.Mid);
            works.Margin = new Thickness(0, 2, 0, 0);
            StackPanel words = Drawing.Stack(theme.Strong(g.Name, 15), works, theme.Note(g.Installed ? "Installed" : "Not installed"));
            words.Margin = new Thickness(14, 10, 14, 12);
            StackPanel all = Drawing.Stack(art, words);
            all.Clip = new RectangleGeometry(new Rect(0, 0, 268, 400), 9, 9);
            return new Border { Style = theme.Find<Style>("CardBox"), Width = 270, Margin = new Thickness(0, 0, 12, 12), Child = all };
        }

        static ImageSource Picture(Game g)
        {
            try { return g.Icon ? Biggest(g.Art) : Banner(g.Art); }
            catch (IOException) { return null; }
            catch (NotSupportedException) { return null; }      // a damaged picture
            catch (UnauthorizedAccessException) { return null; }
        }

        // An icon file holds the same picture in several sizes.
        static ImageSource Biggest(string file)
        {
            using (Stream s = File.OpenRead(file))
            {
                BitmapFrame biggest = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
                biggest.Freeze();
                return biggest;
            }
        }

        static ImageSource Banner(string file)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.DecodePixelWidth = 540;
            b.UriSource = new Uri(file);
            b.EndInit();
            b.Freeze();
            return b;
        }
    }
}
