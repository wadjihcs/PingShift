using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Shell;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Shell
{
    /// <summary>The window around the pages: the top bar and the menu.</summary>
    public class MainWindow
    {
        const double BarHeight = 48, Height = 680;
        readonly Dictionary<IPage, RadioButton> menu = new Dictionary<IPage, RadioButton>();
        readonly TextBlock badge;
        readonly Ellipse badgeDot;
        readonly Theme theme;

        public readonly Window Window;

        /// <summary>The first page is shown first. The last one stands at the bottom of the menu.</summary>
        public MainWindow(Theme theme, params IPage[] pages)
        {
            this.theme = theme;
            View view = theme.Load("Window.xaml");
            Window = (Window)view.Root;
            Window.FontFamily = theme.Text;
            Window.Title = view.Get<TextBlock>("Brand").Text = Product.Name;
            badge = view.Get<TextBlock>("Badge");
            badgeDot = view.Get<Ellipse>("BadgeDot");
            foreach (IPage page in pages) Add(view, page, page == pages.Last());
            MakeSearch(view.Get<TextBox>("Search"), view.Get<TextBlock>("SearchHint"));
            MakeFrame(view);
            Show(pages[0]);
        }

        void Add(View view, IPage page, bool last)
        {
            var button = new RadioButton { Style = theme.Find<Style>("Nav"), Tag = theme.Find<object>(page.Icon), Content = page.Title };
            DockPanel.SetDock(button, last ? Dock.Bottom : Dock.Top);
            button.Checked += (o, e) => Show(page);
            page.View.ShowIf(false);
            view.Get<DockPanel>("Menu").Children.Add(button);
            view.Get<Grid>("Pages").Children.Add(page.View);
            menu[page] = button;
        }

        void MakeSearch(TextBox box, TextBlock hint)
        {
            IPage page = menu.Keys.First(p => p is ISearchable);
            box.TextChanged += (o, e) =>
            {
                hint.ShowIf(box.Text == "");
                if (box.Text != "") Show(page);
                ((ISearchable)page).Search(box.Text);
            };
        }

        void MakeFrame(View view)
        {
            var fit = view.Get<Viewbox>("Fit");
            view.Get<Button>("Minimize").Click += (o, e) => Window.WindowState = WindowState.Minimized;
            view.Get<Button>("Maximize").Click += (o, e) => Window.WindowState = Window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            view.Get<Button>("Close").Click += (o, e) => Window.Close();
            // A maximized window without a normal frame reaches a few pixels past the screen's edges.
            Window.StateChanged += (o, e) => fit.Margin = new Thickness(Window.WindowState == WindowState.Maximized ? 7 : 0);
            // The part that drags the window has to grow and shrink with the top bar, or it would cover the menu.
            fit.SizeChanged += (o, e) => WindowChrome.GetWindowChrome(Window).CaptionHeight = BarHeight * fit.ActualHeight / Height;
            Window.SourceInitialized += (o, e) => RoundCorners();
        }

        /// <summary>Whether the user can see it.</summary>
        public bool IsSeen { get { return Window.IsVisible && Window.WindowState != WindowState.Minimized; } }

        /// <summary>Brings the window to the front.</summary>
        public void Open()
        {
            Window.Show();
            if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
            Window.Activate();
        }

        public void Show(IPage page)
        {
            foreach (IPage p in menu.Keys) p.View.ShowIf(p == page);
            menu[page].IsChecked = true;
        }

        public void Draw(Status status)
        {
            badge.Text = Wording.Badge(status);
            badgeDot.Fill = theme.Paint(status.Live ? Tone.Good : Tone.Rim);
            foreach (IPage page in menu.Keys) page.Draw(status);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        // Asks Windows 11 for rounded corners. Windows 10 ignores it, which is fine.
        void RoundCorners()
        {
            int round = 2;
            DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle, 33, ref round, 4);
        }
    }
}
