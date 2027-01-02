using System.Windows;
using Skippr.UseCases;

namespace Skippr.Presentation
{
    /// <summary>One page of the window. The menu is made from the list of pages, so a new one only has to be added there.</summary>
    public interface IPage
    {
        /// <summary>Its name in the menu.</summary>
        string Title { get; }
        /// <summary>742 wide and 526 high, which is the size of the window's screen.</summary>
        FrameworkElement View { get; }
        void Draw(Status status);
    }

    /// <summary>A page whose content comes in one piece after the other when it is opened.</summary>
    public interface IArrives
    {
        /// <summary>forward: whether the page is further right in the menu than the one before it.</summary>
        void Arrive(bool forward);
    }

    /// <summary>Something that moves all the time. It stands still while nobody looks, because the PC then belongs to the game.</summary>
    public interface IMoves
    {
        bool Moving { set; }
    }
}
