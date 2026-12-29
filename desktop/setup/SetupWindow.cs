using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Skippr.Domain;
using Skippr.Presentation;

namespace Skippr.Setup
{
    /// <summary>The installer's only window. It shows one question or result at a time, with one or two buttons.</summary>
    public class SetupWindow
    {
        const string Name = Product.Name;
        readonly AppInstaller installer;
        readonly Action openApp;
        readonly TextBlock heading, text, problem;
        readonly UIElement keyPart, forgetPart;
        readonly TextBox key;
        readonly CheckBox forget;
        readonly Button main, second;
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
            Window.Title = view.Get<TextBlock>("Brand").Text = Name;
            heading = view.Get<TextBlock>("Heading");
            text = view.Get<TextBlock>("Text");
            problem = view.Get<TextBlock>("Problem");
            keyPart = view.Get<UIElement>("KeyPart");
            forgetPart = view.Get<UIElement>("ForgetPart");
            key = view.Get<TextBox>("Key");
            forget = view.Get<CheckBox>("Forget");
            main = view.Get<Button>("Main");
            second = view.Get<Button>("Second");
            main.Click += (o, e) => onMain();
            second.Click += (o, e) => onSecond();
            view.Get<Button>("Close").Click += (o, e) => Window.Close();
            view.Get<DockPanel>("Bar").MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) Window.DragMove(); };
            Window.Closing += (o, e) => e.Cancel = busy;        // half an installation helps nobody
            AskToInstall();
        }

        public void AskToInstall()
        {
            if (installer.IsInstalled)
                Say(Name + " is already installed", "Update it with this file, or remove it. An update keeps your key and your settings.",
                    "Update", () => Work("Updating", Install, Installed), "Remove", AskToRemove);
            else
                Say("Install " + Name, "It takes a few seconds. You can remove it any time in Windows' settings, under Installed apps.",
                    "Install", () => Work("Installing", Install, Installed), "Cancel", Window.Close);
            keyPart.ShowIf(installer.NeedsKey);
        }

        public void AskToRemove()
        {
            Say("Remove " + Name + "?", "This also removes its Windows service, so Windows may ask for permission.",
                "Remove", () => Work("Removing", () => installer.Remove(forget.IsChecked == true), Removed), "Cancel", Window.Close);
            forgetPart.ShowIf(true);
        }

        Task<string> Install() { return installer.Install(key.Text); }

        void Installed()
        {
            Say(Name + " is installed", "Press its power button before champion select. The first time, Windows asks for permission.", "Open " + Name, () =>
            {
                openApp();
                Window.Close();
            }, "Close", Window.Close);
        }

        void Removed()
        {
            Say(Name + " is removed", forget.IsChecked == true ? "Your key and your settings are gone too." : "Your key and your settings are still here, in case you install it again.", "Close", Window.Close);
        }

        void Say(string title, string more, string mainText, Action mainAction, string secondText = null, Action secondAction = null)
        {
            heading.Text = title;
            text.Text = more;
            main.Content = mainText;
            onMain = mainAction;
            second.Content = secondText;
            onSecond = secondAction;
            second.ShowIf(secondText != null);
            foreach (UIElement part in new[] { keyPart, forgetPart, problem }) part.ShowIf(false);
        }

        async void Work(string saying, Func<Task<string>> step, Action done)
        {
            object before = main.Content;
            problem.ShowIf(false);
            Busy(true, saying);
            string wrong = await step();
            Busy(false, before);
            if (wrong == null) { done(); return; }
            problem.Text = wrong;
            problem.ShowIf(true);
        }

        void Busy(bool now, object saying)
        {
            busy = now;
            main.Content = saying;
            main.IsEnabled = second.IsEnabled = key.IsEnabled = forget.IsEnabled = !now;
        }
    }
}
