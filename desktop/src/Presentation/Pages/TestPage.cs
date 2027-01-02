using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Skippr.Domain;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Pages
{
    /// <summary>The lag test: a button, one row for each place between the PC and the server, and what the results mean.</summary>
    public class TestPage : IPage, IArrives, IMoves
    {
        const int NotRunning = -1;
        const string CopyReport = "Copy report";
        static readonly TimeSpan Said = TimeSpan.FromSeconds(2);
        readonly Diagnosis diagnosis;
        readonly Report report;
        readonly IClipboard clipboard;
        readonly View view;
        readonly Button run, copy;
        readonly TextBlock heading, text;
        readonly TestRow[] rows;
        readonly TestTrack track = new TestTrack();
        readonly Finding[] found;               // null where nothing was measured yet
        int running = NotRunning, copies;
        string results;                         // the finished test, for the report
        bool failed, wasOn, moving = true;
        Status now;

        public TestPage(Theme theme, Diagnosis diagnosis, Report report, IClipboard clipboard)
        {
            this.diagnosis = diagnosis;
            this.report = report;
            this.clipboard = clipboard;
            view = theme.Load("Test.xaml");
            run = view.Get<Button>("Run");
            copy = view.Get<Button>("Copy");
            copy.Content = CopyReport;
            heading = view.Get<TextBlock>("Heading");
            text = view.Get<TextBlock>("Text");
            rows = diagnosis.Steps.Select(s => new TestRow(theme, s.Name)).ToArray();
            found = new Finding[rows.Length];
            foreach (TestRow row in rows) view.Get<Panel>("Rows").Children.Add(row);
            view.Get<Grid>("Results").Children.Insert(0, track);
            run.Click += async (o, e) => await Run();
            copy.Click += async (o, e) => await Copy();
        }

        public string Title { get { return "Test"; } }
        public FrameworkElement View { get { return view.Root; } }
        public void Arrive(bool forward) { rows.Cast<UIElement>().ComeAsRows(forward); }

        public bool Moving
        {
            set
            {
                moving = value;
                foreach (TestRow row in rows) row.Moving = value;
            }
        }

        /// <summary>What the results mean depends on whether Skippr is on. They themselves stay until the next test.</summary>
        public void Draw(Status status)
        {
            now = status;
            if (running == NotRunning) Show();
        }

        public async Task Run()
        {
            if (running != NotRunning) return;
            bool focused = run.IsKeyboardFocused;
            run.IsEnabled = false;
            Array.Clear(found, 0, found.Length);
            wasOn = now.TurnedOn;
            failed = false;
            try
            {
                for (running = 0; running < rows.Length; running++)
                {
                    Show();
                    found[running] = await diagnosis.Steps[running].Run();
                }
            }
            // Whatever goes wrong while measuring, the next try has to be possible.
            catch (Exception) { failed = true; }
            running = NotRunning;
            run.IsEnabled = true;
            if (focused) run.Focus();           // a button that is off loses it
            results = report.Test(Answer().Heading, diagnosis.Steps.Select(s => s.Name), found);
            Show();
        }

        // The button itself says whether it worked, and goes back to its own words after a moment.
        async Task Copy()
        {
            copy.Content = clipboard.Copy(report.Of(now, results)) ? "Copied" : "Couldn't copy";
            Announce(copy);
            int mine = ++copies;
            await Task.Delay(Said);
            if (mine == copies) copy.Content = CopyReport;
        }

        TestAnswer Answer() { return running != NotRunning ? TestAnswer.Running : failed ? TestAnswer.Failed : found.Contains(null) ? TestAnswer.Before : TestAnswer.Of(found, now); }

        void Show()
        {
            TestAnswer answer = Answer();
            copy.Visibility = running != NotRunning || results == null ? Visibility.Collapsed : Visibility.Visible;
            track.Stops = rows.Select((r, i) => StopOf(i, answer)).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                if (i == running) { rows[i].Measure(); rows[i].Moving = moving; }
                else if (found[i] == null) rows[i].Say(running != NotRunning ? "Waiting" : failed ? "Not tested yet" : "");
                else rows[i].Show(Current(found[i]), answer.Faults.Contains(i));
            }
            if (heading.Text == answer.Heading && text.Text == answer.Text) return;
            heading.Text = answer.Heading;
            text.Text = answer.Text;
            foreach (TextBlock t in new[] { heading, text }) Announce(t);
        }

        // What the Skippr server needs to be tested depends on whether Skippr is on now.
        Finding Current(Finding f)
        {
            if (f.Grade != Grade.None || !now.Ready || now.TurnedOn == wasOn) return f;
            return new Finding(Grade.None, now.TurnedOn ? "Not tested yet" : "Turn Skippr on to test it");
        }

        Stop StopOf(int place, TestAnswer answer)
        {
            if (place == running) return Stop.Measuring;
            if (answer.Faults.Contains(place)) return place == answer.Faults[0] ? Stop.Worst : Stop.Slow;
            return found[place] == null || found[place].Grade == Grade.None ? Stop.Waiting : Stop.Done;
        }

        // A screen reader says it without being asked.
        static void Announce(UIElement said)
        {
            AutomationPeer peer = UIElementAutomationPeer.FromElement(said);
            if (peer != null) peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
