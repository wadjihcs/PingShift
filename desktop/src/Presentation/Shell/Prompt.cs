using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>Asks in a window of its own, on top of the app's window if that is open. Nothing changes unless the user presses the button that says so.</summary>
    public class Prompt : IPrompt
    {
        readonly Theme theme;
        Window open;

        public Prompt(Theme theme) { this.theme = theme; }

        /// <summary>yes and no: what happens, as words for the two buttons. Esc means "no", and so does Enter at first.</summary>
        public bool Ask(string question, string yes, string no)
        {
            // The icon next to the clock still works while a question is open.
            if (open != null) { open.Activate(); return false; }
            open = Make(question, yes, no);
            try { return open.ShowDialog() == true; }
            finally { open = null; }
        }

        Window Make(string question, string yes, string no)
        {
            View view = theme.Load("Prompt.xaml");
            var window = (Window)view.Root;
            window.FontFamily = theme.Text;
            window.Title = Product.Name;
            // The first sentence says what is going on, the rest what it means.
            int end = question.Contains(". ") ? question.IndexOf(". ") + 1 : question.Length;
            view.Get<TextBlock>("Title").Text = Wording.Plain(question.Substring(0, end));
            view.Get<TextBlock>("Text").Text = question.Substring(end).Trim();
            Button agree = view.Get<Button>("Yes"), keep = view.Get<Button>("No");
            agree.Content = yes;
            keep.Content = no;
            agree.Click += (o, e) => window.DialogResult = true;
            window.Loaded += (o, e) => keep.Focus();
            window.MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) window.DragMove(); };
            Place(window, Application.Current.MainWindow);
            return window;
        }

        static void Place(Window window, Window main)
        {
            bool seen = main != null && main.IsVisible && main.WindowState != WindowState.Minimized;
            if (seen) window.Owner = main;
            window.WindowStartupLocation = seen ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            window.Topmost = !seen;
        }
    }
}
