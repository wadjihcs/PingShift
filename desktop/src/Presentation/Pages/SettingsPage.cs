using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using Skippr.Domain;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Pages
{
    /// <summary>The switches for what the app does by itself.</summary>
    public class SettingsPage : IPage
    {
        readonly Theme theme;
        readonly View view;
        readonly StackPanel rows;

        public SettingsPage(Theme theme, IPreferences preferences, IAutoStart autoStart)
        {
            this.theme = theme;
            view = theme.Load("Settings.xaml");
            rows = view.Get<StackPanel>("Rows");
            Add("Open when Windows starts", Product.Name + " waits in the tray, next to the clock.", () => autoStart.On, on => autoStart.On = on);
            Add("Tell me when League opens", "A small message in the corner, before the match and never during it.", () => preferences.Notify, on => preferences.Notify = on);
            Add("Keep running when I close the window", "To close it fully, right-click its icon in the tray and choose Quit.", () => preferences.Tray, on => preferences.Tray = on);
        }

        public string Title { get { return "Settings"; } }
        public string Icon { get { return "IcoSet"; } }
        public FrameworkElement View { get { return view.Root; } }
        public void Draw(Status status) { }             // each switch shows its own state

        void Add(string name, string about, Func<bool> get, Action<bool> set)
        {
            var on = new CheckBox { Style = theme.Find<Style>("Switch"), IsChecked = get() };
            AutomationProperties.SetName(on, name);
            on.Click += (o, e) =>
            {
                set(on.IsChecked == true);
                on.IsChecked = get();                   // Windows may not have allowed it
            };
            DockPanel.SetDock(on, Dock.Right);
            var row = new DockPanel { Margin = new Thickness(18, 15, 18, 15) };
            row.Children.Add(on);
            row.Children.Add(Drawing.Stack(new TextBlock { Text = name }, theme.Note(about)));
            if (rows.Children.Count > 0) rows.Children.Add(new Rectangle { Height = 1, Fill = theme.Paint(Tone.Edge) });
            rows.Children.Add(row);
        }
    }
}
