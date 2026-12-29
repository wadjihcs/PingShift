using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PingShift.UseCases;
using PingShift.UseCases.Ports;

namespace PingShift.Presentation.Dashboard
{
    /// <summary>The first page: the map, the power button and the four cards with numbers.</summary>
    public class DashboardPage : IPage
    {
        readonly View view;
        readonly MapView map;
        readonly PowerButton power;
        readonly NumberCards cards;

        public event Action PowerPressed = delegate { };

        public DashboardPage(Theme theme, IAssets assets)
        {
            view = theme.Load("Dashboard.xaml");
            map = new MapView(theme, assets);
            power = new PowerButton(theme);
            cards = new NumberCards(theme);
            view.Get<Border>("Map").Child = map.Root;
            view.Get<Border>("Power").Child = power.Root;
            foreach (UIElement card in cards.All) view.Get<UniformGrid>("Cards").Children.Add(card);
            power.Pressed += () => PowerPressed();
        }

        public string Title { get { return "Dashboard"; } }
        public string Icon { get { return "IcoDash"; } }
        public FrameworkElement View { get { return view.Root; } }

        /// <summary>Whether the map shows the world, or only the part around this PC and the match server.</summary>
        public bool World { set { map.World = value; } }

        public void Draw(Status status)
        {
            map.Draw(status);
            power.Draw(status);
            cards.Draw(status);
        }
    }
}
