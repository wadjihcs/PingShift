namespace Skippr.Domain
{
    /// <summary>One line of the lag test.</summary>
    public class Finding
    {
        const string Unknown = "–";

        public readonly string Ping, Loss, Text;
        public readonly Grade Grade;
        /// <summary>The loss in words.</summary>
        public string Lost { get { return Loss == Unknown ? Unknown : Loss + " lost"; } }

        public Finding(Grade grade, string text, string ping = Unknown, string loss = Unknown)
        {
            Grade = grade;
            Text = text;
            Ping = ping;
            Loss = loss;
        }
    }
}
