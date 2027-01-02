using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Pages
{
    /// <summary>The switches for what the app does by itself.</summary>
    public class SettingsPage : IPage, IArrives
    {
        readonly View view;
        readonly SettingRow[] rows;

        public SettingsPage(Theme theme, IPreferences preferences, IAutoStart autoStart)
        {
            view = theme.Load("Settings.xaml");
            rows = new[]
            {
                new SettingRow(theme, "Open when Windows starts", "Skippr waits next to the clock. It stays off until you turn it on.", () => autoStart.On, on => autoStart.On = on, false),
                new SettingRow(theme, "Tell me when League opens", "A small message before the match, never during it", () => preferences.Notify, on => preferences.Notify = on, false),
                new SettingRow(theme, "Keep running when I close the window", "To close it fully, right-click its icon next to the clock", () => preferences.Tray, on => preferences.Tray = on, true)
            };
            foreach (SettingRow row in rows) view.Get<Panel>("Rows").Children.Add(row);
            view.Root.IsVisibleChanged += (o, e) => { if (view.Root.IsVisible) Array.ForEach(rows, r => r.Show()); };
        }

        public string Title { get { return "Settings"; } }
        public FrameworkElement View { get { return view.Root; } }
        public void Draw(Status status) { }             // each switch shows its own state
        public void Arrive(bool forward) { rows.Cast<UIElement>().ComeAsRows(forward); }
    }
}
