using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.Presentation
{
    /// <summary>The colours by name. Theme.xaml says what they look like.</summary>
    public enum Tone { Base, Card, Edge, Raised, Rim, Ink, Dim, Cyan, Good, Mid, Bad, Dots, Black }

    /// <summary>What everything on the screen looks like. Making it gives the look to all windows of the program.</summary>
    public class Theme
    {
        const string MonoKey = "Mono";
        readonly ResourceDictionary look;
        readonly IAssets assets;
        public readonly FontFamily Text, Mono;

        /// <summary>app: the folder that holds the fonts.</summary>
        public Theme(IAssets assets, string app)
        {
            this.assets = assets;
            var fonts = new Uri(Path.Combine(Path.GetFullPath(app), "fonts") + "\\");
            Text = new FontFamily(fonts, "./#Space Grotesk, Segoe UI");
            Mono = new FontFamily(fonts, "./#JetBrains Mono, Consolas");
            using (Stream s = assets.Open("Theme.xaml")) look = (ResourceDictionary)XamlReader.Load(s);
            look[MonoKey] = Mono;
            Application.Current.Resources = look;
        }

        /// <summary>Loads a part of the screen from its file.</summary>
        public View Load(string name) { return new View(assets, name); }

        public Brush Paint(Tone tone) { return (Brush)look[tone.ToString()]; }

        public static Tone ToneOf(Grade grade) { return grade == Grade.Good ? Tone.Good : grade == Grade.Fair ? Tone.Mid : grade == Grade.Bad ? Tone.Bad : Tone.Dim; }

        public Brush Paint(Grade grade) { return Paint(ToneOf(grade)); }

        public T Find<T>(string name) where T : class { return (T)look[name]; }

        /// <summary>A line of text that stands out.</summary>
        public TextBlock Strong(string text, double size = 14) { return new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, FontSize = size }; }

        /// <summary>A smaller text that explains something.</summary>
        public TextBlock Note(string text, Tone tone = Tone.Dim) { return new TextBlock { Text = text, Style = Find<Style>("Note"), Foreground = Paint(tone) }; }
    }

    /// <summary>A part of the screen that was loaded from a file.</summary>
    public class View
    {
        readonly string name;
        public readonly FrameworkElement Root;

        public View(IAssets assets, string name)
        {
            this.name = name;
            using (Stream s = assets.Open(name)) Root = (FrameworkElement)XamlReader.Load(s);
        }

        /// <summary>The element with this name in the file.</summary>
        public T Get<T>(string part) where T : class
        {
            var found = Root.FindName(part) as T;
            if (found == null) throw new InvalidOperationException(name + " has no " + part);
            return found;
        }
    }
}
