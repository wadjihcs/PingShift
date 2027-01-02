using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Skippr.Domain;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Pages
{
    /// <summary>The online games on this PC, and which of them Skippr works with.</summary>
    public class GamesPage : IPage, IArrives
    {
        class Found { public Game Game; public GamePicture Picture; }

        // Until the page has come in. Putting in the cards meanwhile would make it stutter.
        static readonly TimeSpan Coming = TimeSpan.FromSeconds(0.5);
        const int Places = 6, MovingCards = 20;

        readonly Theme theme;
        readonly IGameFinder finder;
        readonly View view;
        readonly TextBox find;
        readonly TextBlock intro, none;
        readonly ScrollViewer list;
        readonly UniformGrid panel;
        bool looked;

        public GamesPage(Theme theme, IGameFinder finder)
        {
            this.theme = theme;
            this.finder = finder;
            view = theme.Load("Games.xaml");
            find = view.Get<TextBox>("Find");
            intro = view.Get<TextBlock>("Intro");
            none = view.Get<TextBlock>("None");
            list = view.Get<ScrollViewer>("List");
            panel = view.Get<UniformGrid>("Cards");
            find.TextChanged += (o, e) => Filter();
            view.Root.IsVisibleChanged += async (o, e) => { if (view.Root.IsVisible && !looked) await Load(); };
            ShowPlaces();
        }

        public string Title { get { return "Games"; } }
        public FrameworkElement View { get { return view.Root; } }
        public void Draw(Status status) { }             // the list doesn't depend on the match or on Skippr

        public void Arrive(bool forward) { Cards.Take(MovingCards).Come(0, 22, 0.2, 0.022); }

        IEnumerable<GameCard> Cards { get { return panel.Children.Cast<GameCard>().Where(c => c.Visibility == Visibility.Visible); } }

        /// <summary>Looks for the games and their pictures, away from the window's thread.</summary>
        public async Task Load()
        {
            looked = true;
            ShowPlaces();
            Task<List<Found>> search = Task.Run(() => Search());
            await Task.WhenAll(search, Task.Delay(Coming));
            List<Found> found = search.Result;
            if (found == null)
            {
                looked = false;
                Show(new GameCard[0]);
                intro.Text = "Your games couldn't be read";
                none.Text = "Open this page again to try once more";
                return;
            }
            Show(found.Select(f => new GameCard(theme, f.Game, f.Picture)));
            intro.Text = "Skippr works with League of Legends for now. The others aren't added yet.";
            Filter();
            Cards.Take(MovingCards).Come(0, 22, 0, 0.022);
        }

        // Returns null if it didn't work. The files of other programs can hold anything, and the app has to go on whatever that is.
        List<Found> Search()
        {
            try { return finder.Find().Select(g => new Found { Game = g, Picture = GamePicture.Of(g) }).ToList(); }
            catch (Exception) { return null; }
        }

        // Empty frames where the games will be.
        void ShowPlaces()
        {
            Show(Enumerable.Range(0, Places).Select(i => new GameCard(theme, null, null)));
            intro.Text = "Looking for your games";
            none.Text = "";
        }

        void Show(IEnumerable<GameCard> cards)
        {
            panel.Children.Clear();
            foreach (GameCard c in cards) panel.Children.Add(c);
        }

        void Filter()
        {
            if (!looked || panel.Children.Cast<GameCard>().Any(c => c.Game == null)) return;    // there are no games yet
            string wanted = find.Text.Trim();
            foreach (GameCard c in panel.Children) c.Visibility = c.Game.Name.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0 ? Visibility.Visible : Visibility.Collapsed;
            int shown = Cards.Count();
            none.Text = shown > 0 ? "" : panel.Children.Count > 0 ? "No game with that name here" : "No games were found on this PC";
            AutomationProperties.SetName(list, "Games, " + shown + " shown");
            list.ScrollToTop();
        }
    }
}
