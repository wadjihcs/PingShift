using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Presentation;
using Skippr.Presentation.Steel;

namespace Skippr.Setup
{
    /// <summary>The installer's only window. It shows one question or result at a time, with one or two buttons.</summary>
    public class SetupWindow
    {
        const string Name = Product.Name;
        readonly AppInstaller installer;
        readonly Action openApp;
        readonly TextBlock heading, text, problem;
        readonly UIElement keyPart, forgetPart, problemPart;
        readonly TextBox key;
        readonly CheckBox forget;
        readonly Button main, second, close;
        readonly Emblem emblem = new Emblem();
        readonly BackPlate back;
        Action onMain, onSecond;
        bool busy;

        public readonly Window Window;

        /// <summary>openApp: what the last button after installing does.</summary>
        public SetupWindow(Theme theme, AppInstaller installer, Action openApp)
        {
            this.installer = installer;
            this.openApp = openApp;
            View view = theme.Load("Setup.xaml");
            Window = (Window)view.Root;
            Window.FontFamily = theme.Text;
            Window.Title = Name;
            view.Get<TextBlock>("Version").Text = "Version " + Versions.App;
            view.Get<Viewbox>("Emblem").Child = emblem;
            back = view.Get<BackPlate>("Back");
            heading = view.Get<TextBlock>("Heading");
            text = view.Get<TextBlock>("Text");
            problem = view.Get<TextBlock>("Problem");
            keyPart = view.Get<UIElement>("KeyPart");
            forgetPart = view.Get<UIElement>("ForgetPart");
            problemPart = view.Get<UIElement>("ProblemPart");
            key = view.Get<TextBox>("Key");
            forget = view.Get<CheckBox>("Forget");
            main = view.Get<Button>("Main");
            second = view.Get<Button>("Second");
            close = view.Get<Button>("Close");
            main.Click += (o, e) => onMain();
            second.Click += (o, e) => onSecond();
            close.Click += (o, e) => Window.Close();
            view.Get<PlateBox>("Ground").MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) Window.DragMove(); };
            Window.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) Window.Close(); };
            Window.Closing += (o, e) => e.Cancel = busy;        // half an installation helps nobody
            AskToInstall();
        }

        public void AskToInstall()
        {
            if (installer.IsInstalled)
                Say(Name + " is already installed", "Update it with this file, or remove it. An update keeps your key and your settings.",
                    "Update", Update, "Remove", AskToRemove);
            else
                Say("Install " + Name, "It takes a few seconds. You can remove it any time in Windows' settings, under Installed apps.",
                    "Install", () => Work("Installing", "It takes a few seconds", Install, Installed, AskToInstall), "Cancel", Window.Close);
            if (!installer.NeedsKey) return;
            Show(keyPart, true);
            Focus(key);
        }

        /// <summary>Updates at once, for a user who has already said yes in the app.</summary>
        public void Update() { if (installer.IsInstalled) Work("Updating", "It takes a few seconds", Install, Updated, AskToInstall); }

        public void AskToRemove()
        {
            Say("Remove " + Name + "?", "Windows may ask for permission",
                "Keep it", Window.Close, "Remove", () => { if (forget.IsChecked == true && !installer.NeedsKey) AskToForget(); else Remove(forget.IsChecked == true); });
            Show(forgetPart, true);
        }

        // Without the key the server doesn't answer this PC any more, and nobody notices that before the next lag.
        void AskToForget()
        {
            Say("Delete your key too?", "If you install " + Name + " again, it only works with this key. Whoever runs the Skippr server would have to send it to you. Your settings and the notes about your matches go too.",
                "Keep my key", () => Remove(false), "Delete it", () => Remove(true));
        }

        void Remove(bool everything) { Work("Removing", "Say yes if Windows asks for permission", () => installer.Remove(everything), () => Removed(everything), AskToRemove); }

        Task<string> Install() { return installer.Install(key.Text); }

        void Installed() { Finish(Name + " is installed", "Turn it on before champion select. The first time, Windows asks for permission."); }

        void Updated() { Finish(Name + " is updated", "Your key and your settings are still here"); }

        void Finish(string title, string more)
        {
            Say(title, more, "Open " + Name, () =>
            {
                openApp();
                Window.Close();
            }, "Close", Window.Close);
            Picture(Look.Installed);
        }

        void Removed(bool everything)
        {
            Say(Name + " is removed", everything ? "Your key and your settings are gone too" : "Your key and your settings are still here, in case you install it again", "Close", Window.Close);
            Picture(Look.Removed);
        }

        void Say(string title, string more, string mainText, Action mainAction, string secondText = null, Action secondAction = null)
        {
            heading.Text = title;
            text.Text = more;
            main.Content = mainText;
            onMain = mainAction;
            second.Content = secondText;
            onSecond = secondAction;
            Show(second, secondText != null);
            foreach (UIElement part in new[] { keyPart, forgetPart, problemPart }) Show(part, false);
            Picture(Look.Waiting);
            Focus(main);
            Announce(heading);
        }

        // again: asks the same question once more, if it didn't work.
        async void Work(string doing, string more, Func<Task<string>> step, Action done, Action again)
        {
            Say(doing + " " + Name, more, doing, null);
            Picture(Look.Working);
            Busy(true);
            string wrong = await step();
            Busy(false);
            if (wrong == null) { done(); return; }
            again();
            problem.Text = Wording.Plain(wrong);
            Show(problemPart, true);
            Announce(problem);
        }

        void Busy(bool now)
        {
            busy = now;
            main.IsEnabled = !now;
            close.Visibility = now ? Visibility.Hidden : Visibility.Visible;
        }

        void Picture(Look look)
        {
            emblem.Show(look);
            back.On = look == Look.Installed;
        }

        void Focus(UIElement part) { FocusManager.SetFocusedElement(Window, part); }

        // A screen reader doesn't notice by itself that a text has changed.
        static void Announce(UIElement changed)
        {
            AutomationPeer reader = UIElementAutomationPeer.FromElement(changed);
            if (reader != null) reader.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        static void Show(UIElement part, bool visible) { part.Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }
    }
}
