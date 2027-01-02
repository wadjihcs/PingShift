using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Skippr.Presentation.Steel;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation
{
    /// <summary>The colours by name. Theme.xaml says what they look like.</summary>
    public enum Tone { Page, Black, Dark, DarkSoft, Gun, Rest, Steel, Quiet, Silver, White, PureWhite, Blue, Lit, BlueHover }

    /// <summary>What everything on the screen looks like. Making it gives the look to all windows of the program.</summary>
    public class Theme
    {
        readonly ResourceDictionary look;
        readonly IAssets assets;
        /// <summary>A font of Windows 10 and 11.</summary>
        public readonly FontFamily Text = new FontFamily("Bahnschrift, Segoe UI");

        public Theme(IAssets assets)
        {
            this.assets = assets;
            look = (ResourceDictionary)Read("Theme.xaml");
            Application.Current.Resources = look;
        }

        /// <summary>Loads a part of the screen from its file.</summary>
        public View Load(string name) { return new View(name, (FrameworkElement)Read(name)); }

        // In the files, "steel" stands for the parts in Steel. They are in whichever program this was built into.
        object Read(string name)
        {
            var context = new ParserContext { XamlTypeMapper = new XamlTypeMapper(new string[0]) };
            context.XamlTypeMapper.AddMappingProcessingInstruction("steel", typeof(Metal).Namespace, Assembly.GetExecutingAssembly().GetName().Name);
            using (Stream s = assets.Open(name)) return XamlReader.Load(s, context);
        }

        public Brush Paint(Tone tone) { return (Brush)look[tone.ToString()]; }

        public T Find<T>(string name) where T : class { return (T)look[name]; }
    }

    /// <summary>A part of the screen that was loaded from a file.</summary>
    public class View
    {
        readonly string name;
        public readonly FrameworkElement Root;

        public View(string name, FrameworkElement root)
        {
            this.name = name;
            Root = root;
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
