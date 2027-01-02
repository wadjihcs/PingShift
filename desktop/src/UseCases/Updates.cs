using System;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>
    /// Keeps the app up to date, and ends it once Skippr's maker says so. It gets an update before it says a word, so that the update
    /// starts at once. During a match it does nothing at all.
    /// </summary>
    public class Updates
    {
        static readonly TimeSpan Often = TimeSpan.FromHours(6), AfterAProblem = TimeSpan.FromMinutes(30), AfterAQuestion = TimeSpan.FromDays(1), AtTheStart = TimeSpan.FromSeconds(8);
        readonly INoticeBoard board;
        readonly ISetup setup;
        readonly ILeague league;
        readonly IPrompt prompt;
        readonly INotifier notifier;
        readonly IClock clock;
        readonly Version own;
        DateTime nextLook, nextQuestion;
        bool busy, told;

        /// <summary>own: the version that runs here.</summary>
        public Updates(INoticeBoard board, ISetup setup, ILeague league, IPrompt prompt, INotifier notifier, IClock clock, Version own)
        {
            this.board = board;
            this.setup = setup;
            this.league = league;
            this.prompt = prompt;
            this.notifier = notifier;
            this.clock = clock;
            this.own = own;
            nextQuestion = clock.Now + AtTheStart;      // not over the start animation
        }

        bool Ended { get { return board.Last != null && board.Last.Ended; } }

        /// <summary>For the start of the app: whether Skippr has ended for good. Asks once more if it had, because it may have begun again.</summary>
        public async Task<bool> StillEnded()
        {
            if (!Ended) return false;
            await board.Ask();
            return Ended;
        }

        /// <summary>
        /// Looks for a notice every few hours, and offers an update. Returns whether the app has to end now. visible: whether the app's
        /// window is open, which is where a question belongs. turnedOn: whether the user has Skippr on, which an update ends.
        /// </summary>
        public async Task<bool> Look(bool visible, bool turnedOn)
        {
            if (busy) return false;
            busy = true;
            try
            {
                if (clock.Now >= nextLook && !await Playing()) nextLook = clock.Now + (await board.Ask() ? Often : AfterAProblem);
                if (Ended) return !await Playing();
                if (!HasNews(visible) || await Playing()) return false;
                if (!await setup.Fetch(board.Last)) nextQuestion = clock.Now + AfterAProblem;
                // Fetching takes a moment, in which a match can begin.
                else if (!await Playing()) Offer(board.Last, visible, turnedOn);
                return false;
            }
            finally { busy = false; }
        }

        bool HasNews(bool visible) { return board.Last != null && board.Last.Newest > own && clock.Now >= nextQuestion && (visible || !told); }

        void Offer(Notice update, bool visible, bool turnedOn)
        {
            string ready = Product.Name + " " + update.Newest + " is ready";
            if (!visible)
            {
                told = true;
                notifier.Tell(ready, "Open " + Product.Name + " to update it.");
                return;
            }
            nextQuestion = clock.Now + AfterAQuestion;
            string after = turnedOn ? "Turn " + Product.Name + " on again afterwards." : "Your key and your settings stay.";
            if (prompt.Offer(ready + ". It installs in a few seconds. " + after, "Update now", "Later") && !setup.Update(update))
                notifier.Tell(Product.Name + " wasn't updated", "Windows didn't let the new version start.");
        }

        /// <summary>The last thing the user sees of Skippr.</summary>
        public void SayGoodbye()
        {
            if (prompt.Ask(Product.Name + " has ended. Thank you for using it. Your game keeps its normal route, so you can remove " + Product.Name + ".", "Remove " + Product.Name, "Close")) setup.Remove();
        }

        // Looking through Windows' list of programs takes a few milliseconds.
        Task<bool> Playing() { return Task.Run(() => league.InMatch); }
    }
}
