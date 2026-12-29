using System.Windows;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>Asks with Windows' own message box, on top of the app's window if that is open. "No" is the default.</summary>
    public class Prompt : IPrompt
    {
        public bool Ask(string question)
        {
            const MessageBoxButton Buttons = MessageBoxButton.YesNo;
            const MessageBoxImage Image = MessageBoxImage.Question;
            const MessageBoxResult No = MessageBoxResult.No;
            Window window = Application.Current.MainWindow;
            MessageBoxResult answer = window != null && window.IsVisible ? MessageBox.Show(window, question, Product.Name, Buttons, Image, No) : MessageBox.Show(question, Product.Name, Buttons, Image, No);
            return answer == MessageBoxResult.Yes;
        }
    }
}
