using System.Windows;
using System.Windows.Controls;
using PingShift.Domain;

namespace PingShift.Presentation.Dashboard
{
    /// <summary>A card with a name, one big value and a note.</summary>
    class NumberCard
    {
        const string Unknown = "–";
        readonly Theme theme;
        readonly View view;
        readonly TextBlock title, value, note;

        public NumberCard(Theme theme, string name, string unit = "", double gap = 7)
        {
            this.theme = theme;
            view = theme.Load("NumberCard.xaml");
            title = view.Get<TextBlock>("Title");
            value = view.Get<TextBlock>("Value");
            note = view.Get<TextBlock>("Note");
            title.Text = name;
            var after = view.Get<TextBlock>("Unit");
            after.Text = unit;
            after.Margin = new Thickness(gap, 0, 0, 6);
        }

        public UIElement Root { get { return view.Root; } }
        public string Title { set { title.Text = value; } }
        public string Note { set { note.Text = value; } }
        /// <summary>The big text. The first card's is a number, the last one's a name.</summary>
        public TextBlock Value { get { return value; } }

        /// <summary>A drawing that fills the bottom of the card, behind the texts.</summary>
        public UIElement Behind { set { view.Get<Grid>("Behind").Children.Add(value); } }
        public UIElement AboveNote { set { view.Get<Grid>("AboveNote").Children.Add(value); } }

        /// <summary>Shows a value in the colour of its grade.</summary>
        public void Show(string text, Grade grade)
        {
            value.Text = text;
            value.Foreground = theme.Paint(grade);
        }

        public void ShowNothing(string why)
        {
            Show(Unknown, Grade.None);
            Note = why;
        }
    }
}
