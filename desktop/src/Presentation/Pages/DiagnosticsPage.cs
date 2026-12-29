using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using PingShift.Domain;
using PingShift.UseCases;

namespace PingShift.Presentation.Pages
{
    /// <summary>The lag test: a button, and a table with one row for each step.</summary>
    public class DiagnosticsPage : IPage
    {
        static readonly string[] Heads = { "Step", "Ping", "Loss", "Result" };
        readonly Theme theme;
        readonly Diagnosis diagnosis;
        readonly View view;
        readonly Button run;
        readonly Grid table;

        public DiagnosticsPage(Theme theme, Diagnosis diagnosis)
        {
            this.theme = theme;
            this.diagnosis = diagnosis;
            view = theme.Load("Diagnostics.xaml");
            run = view.Get<Button>("Run");
            table = view.Get<Grid>("Results");
            run.Click += async (o, e) => await Run();
            for (int row = 0; row <= diagnosis.Steps.Count; row++) table.RowDefinitions.Add(new RowDefinition { Height = new GridLength(row == 0 ? 40 : 50) });
            for (int column = 0; column < Heads.Length; column++) Cell(0, column, theme.Note(Heads[column]));
            for (int step = 0; step < diagnosis.Steps.Count; step++)
            {
                Cell(step + 1, 0, new TextBlock { Text = diagnosis.Steps[step].Name });
                Show(step, new Finding(Grade.None, "Not tested yet"));
            }
        }

        public string Title { get { return "Diagnostics"; } }
        public string Icon { get { return "IcoTest"; } }
        public FrameworkElement View { get { return view.Root; } }
        public void Draw(Status status) { }             // it only changes when the test runs

        async Task Run()
        {
            run.IsEnabled = false;
            for (int step = 0; step < diagnosis.Steps.Count; step++) ShowWaiting(step);
            try { for (int step = 0; step < diagnosis.Steps.Count; step++) Show(step, await diagnosis.Steps[step].Run()); }
            finally { run.IsEnabled = true; }
        }

        void Show(int step, Finding f)
        {
            Results(step, new TextBlock { Text = f.Ping, FontFamily = theme.Mono }, new TextBlock { Text = f.Loss, FontFamily = theme.Mono }, new TextBlock { Text = f.Text, Foreground = theme.Paint(f.Grade) });
        }

        /// <summary>Draws grey bars that pulse while a step is measured.</summary>
        public void ShowWaiting(int step) { Results(step, Bar(), Bar(), Bar()); }

        FrameworkElement Bar()
        {
            var bar = new Rectangle { Width = 70, Height = 12, RadiusX = 4, RadiusY = 4, Fill = theme.Paint(Tone.Raised) };
            if (SystemParameters.ClientAreaAnimation)
                bar.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromSeconds(0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            return bar;
        }

        void Results(int step, params FrameworkElement[] cells)
        {
            foreach (UIElement old in table.Children.Cast<UIElement>().Where(c => Grid.GetRow(c) == step + 1 && Grid.GetColumn(c) > 0).ToList()) table.Children.Remove(old);
            for (int i = 0; i < cells.Length; i++) Cell(step + 1, i + 1, cells[i]);
        }

        void Cell(int row, int column, FrameworkElement content)
        {
            content.Margin = new Thickness(18, 0, 0, 0);
            content.VerticalAlignment = VerticalAlignment.Center;
            content.HorizontalAlignment = HorizontalAlignment.Left;
            var box = new Border { Child = content, BorderBrush = theme.Paint(Tone.Edge), BorderThickness = new Thickness(0, row == 0 ? 0 : 1, 0, 0) };
            Grid.SetRow(box, row);
            Grid.SetColumn(box, column);
            table.Children.Add(box);
        }
    }
}
