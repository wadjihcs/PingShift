using System.Windows;
using PingShift.UseCases;

namespace PingShift.Presentation
{
    /// <summary>One page of the window. The menu is made from the list of pages, so a new one only has to be added there.</summary>
    public interface IPage
    {
        /// <summary>Its name in the menu.</summary>
        string Title { get; }
        /// <summary>The name of its icon in Theme.xaml.</summary>
        string Icon { get; }
        FrameworkElement View { get; }
        void Draw(Status status);
    }

    /// <summary>A page that can be searched with the box in the top bar.</summary>
    public interface ISearchable { void Search(string text); }
}
