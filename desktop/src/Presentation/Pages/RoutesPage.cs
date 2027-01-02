using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Pages
{
    /// <summary>How fast each route to the server is, and which two carry the game.</summary>
    public class RoutesPage : IPage
    {
        readonly View view;
        readonly TextBlock heading, text, foot;
        readonly RouteChart chart;

        public RoutesPage(Theme theme)
        {
            view = theme.Load("Routes.xaml");
            heading = view.Get<TextBlock>("Heading");
            text = view.Get<TextBlock>("Text");
            foot = view.Get<TextBlock>("Foot");
            chart = new RouteChart(theme);
            view.Get<Border>("Chart").Child = chart;
        }

        public string Title { get { return "Routes"; } }
        public FrameworkElement View { get { return view.Root; } }

        public void Draw(Status s)
        {
            RouteWords words = RouteWords.Of(s);
            heading.Text = words.Heading;
            text.Text = words.Text;
            foot.Text = words.Foot;
            // While it connects, the routes that are measured already are shown. Once it's off, old times would mean nothing.
            bool shown = s.Paths != null && (s.TurnedOn || s.State == RelayState.Starting);
            chart.Show(shown ? Route.Sorted(s.Paths) : new List<Route>());
            AutomationProperties.SetName(chart, "Time of each route: " + (shown && s.Paths.All.Any() ? chart.InWords : "not measured yet"));
        }
    }
}
