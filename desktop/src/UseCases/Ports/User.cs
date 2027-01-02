namespace Skippr.UseCases.Ports
{
    public interface IPrompt
    {
        /// <summary>Asks something that can be answered with yes or no.</summary>
        bool Ask(string question, string yes, string no);
        /// <summary>Suggests something good for the user, who can still say no.</summary>
        bool Offer(string suggestion, string yes, string no);
    }

    public interface INotifier
    {
        /// <summary>Tells something the user didn't ask for, in a way that can be ignored.</summary>
        void Tell(string title, string text);
    }
}
