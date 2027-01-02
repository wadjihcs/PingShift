using System.Threading.Tasks;
using Skippr.Domain;

namespace Skippr.UseCases.Ports
{
    /// <summary>Where Skippr's maker puts the notice for every PC.</summary>
    public interface INoticeBoard
    {
        /// <summary>The newest notice this PC has ever seen, or null.</summary>
        Notice Last { get; }
        /// <summary>Looks for a newer one. Returns false if the board can't be reached, or if what is there isn't from Skippr's maker.</summary>
        Task<bool> Ask();
    }

    /// <summary>The installer, which also updates and removes the app.</summary>
    public interface ISetup
    {
        /// <summary>Gets the update this notice is about. Returns false if it can't be had now, or if it isn't the right one.</summary>
        Task<bool> Fetch(Notice notice);
        /// <summary>Starts the update that was fetched. It closes the app itself. Returns false if that didn't work.</summary>
        bool Update(Notice notice);
        /// <summary>Starts the removal, which asks the user once more.</summary>
        void Remove();
    }
}
