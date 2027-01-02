using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Skippr.Domain;
using Skippr.Presentation.Instruments;
using Skippr.Presentation.Start;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>The window: the metal, the menu, the screen with the pages, and the instruments.</summary>
    public class MainWindow
    {
        readonly List<IPage> pages;
        readonly Machine machine;
        readonly Screen screen;
        readonly Menu menu;
        readonly InstrumentPanel instruments;
        readonly StartAnimation start;

        public readonly Window Window;

        /// <summary>The dial was pressed.</summary>
        public event Action PowerPressed = delegate { };

        /// <summary>The first page is shown first.</summary>
        public MainWindow(Theme theme, IAssets assets, params IPage[] pages)
        {
            this.pages = pages.ToList();
            View view = theme.Load("Window.xaml");
            Window = (Window)view.Root;
            Window.FontFamily = theme.Text;
            Window.Title = Product.Name;
            view.Get<Canvas>("Metal").Children.Add(machine = new Machine(assets));
            view.Get<Canvas>("Screen").Children.Add(screen = new Screen(pages));
            view.Get<Canvas>("Instruments").Children.Add((instruments = new InstrumentPanel(theme)).View);
            view.Get<Grid>("Menu").Children.Add(menu = new Menu(theme, pages));
            view.Get<Canvas>("Start").Children.Add((start = new StartAnimation(theme)).View);
            start.Behind = view.Get<Canvas>("Under");
            start.Ended += () => { machine.Named = true; Move(); };
            instruments.Pressed += () => PowerPressed();
            menu.Chosen += page => screen.Show(page, !IsSeen);
            menu.Choose(pages[0]);
            MakeFrame(view);
        }

        void MakeFrame(View view)
        {
            new WindowShape(Window, view.Get<Canvas>("All"));
            // A small screen gets a smaller window.
            double fits = Math.Min(1, 0.96 * Math.Min(SystemParameters.WorkArea.Width / Machine.Wide, SystemParameters.WorkArea.Height / Machine.High));
            Window.Width = fits * Machine.Wide;
            Window.Height = fits * Machine.High;
            view.Get<Button>("Minimize").Click += (o, e) => Window.WindowState = WindowState.Minimized;
            view.Get<Button>("Maximize").Click += (o, e) => Window.WindowState = Window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            view.Get<Button>("Close").Click += (o, e) => Window.Close();
            var fit = view.Get<Viewbox>("Fit");
            // A maximized window without a normal frame reaches a few pixels past the screen's edges.
            Window.StateChanged += (o, e) => { fit.Margin = new Thickness(Window.WindowState == WindowState.Maximized ? 7 : 0); Move(); };
            Window.Activated += (o, e) => Move();
            Window.Deactivated += (o, e) => Move();
            Window.IsVisibleChanged += (o, e) => Move();
        }

        // Things only move while the user looks at them. Otherwise the PC belongs to the game, or to the start animation.
        void Move() { screen.Moving = IsSeen && Window.IsActive && !start.Playing; }

        /// <summary>Whether the user can see it.</summary>
        public bool IsSeen { get { return Window.IsVisible && Window.WindowState != WindowState.Minimized; } }

        /// <summary>Brings the window to the front.</summary>
        public void Open()
        {
            Window.Show();
            if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
            Window.Activate();
        }

        /// <summary>Plays the start animation. first: the long one, for a new installation.</summary>
        public void Greet(bool first)
        {
            machine.Named = false;
            start.Play(first);
            Move();
        }

        public void Show(IPage page) { menu.Choose(page); }

        public void Draw(Status status)
        {
            machine.On = status.Works;
            instruments.Draw(status);
            foreach (IPage page in pages) page.Draw(status);
        }
    }
}
