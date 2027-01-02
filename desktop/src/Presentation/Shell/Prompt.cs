using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>
    /// Asks in a window of its own, on top of the app's window if that is open. Nothing changes unless the user presses the button that
    /// says so. That button is the blue one only for a suggestion.
    /// </summary>
    public class Prompt : IPrompt
    {
        readonly Theme theme;
        Window open;

        public Prompt(Theme theme) { this.theme = theme; }

        /// <summary>yes and no: what happens, as words for the two buttons. Esc means "no", and so does Enter at first.</summary>
        public bool Ask(string question, string yes, string no) { return Show(question, yes, no, false); }

        /// <summary>The same, but Enter means "yes" at first.</summary>
        public bool Offer(string suggestion, string yes, string no) { return Show(suggestion, yes, no, true); }

        bool Show(string question, string yes, string no, bool suggested)
        {
            // The icon next to the clock still works while a question is open.
            if (open != null) { open.Activate(); return false; }
            open = Make(question, yes, no, suggested);
            try { return open.ShowDialog() == true; }
            finally { open = null; }
        }

        Window Make(string question, string yes, string no, bool suggested)
        {
            View view = theme.Load("Prompt.xaml");
            var window = (Window)view.Root;
            window.FontFamily = theme.Text;
            window.Title = Product.Name;
            // The first sentence says what is going on, the rest what it means.
            int end = question.Contains(". ") ? question.IndexOf(". ") + 1 : question.Length;
            view.Get<TextBlock>("Title").Text = Wording.Plain(question.Substring(0, end));
            view.Get<TextBlock>("Text").Text = question.Substring(end).Trim();
            Button left = view.Get<Button>("Left"), blue = view.Get<Button>("Blue"), agree = suggested ? blue : left, keep = suggested ? left : blue;
            agree.Content = yes;
            keep.Content = no;
            keep.IsCancel = true;
            agree.Click += (o, e) => window.DialogResult = true;
            window.Loaded += (o, e) => blue.Focus();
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
