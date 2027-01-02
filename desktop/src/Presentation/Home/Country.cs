using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>A country, and what Windows knows about it.</summary>
    class Country
    {
        const int Nation = 16, Latitude = 2, Longitude = 3, Letters = 4;

        [DllImport("kernel32.dll")]
        static extern int GetUserGeoID(int kind);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetGeoInfo(int country, int what, StringBuilder text, int room, ushort language);

        /// <summary>Its two letters, for example DZ.</summary>
        public readonly string Code;
        /// <summary>In English.</summary>
        public readonly string Name;
        /// <summary>The longitude and latitude of its middle, or null if Windows doesn't know them.</summary>
        public readonly Point? Middle;

        /// <summary>Throws an ArgumentException if there is no such country.</summary>
        public Country(string code)
        {
            var region = new RegionInfo(code);
            Code = region.TwoLetterISORegionName;
            Name = region.EnglishName;
            double x, y;
            if (Number(Tell(region.GeoId, Longitude), out x) && Number(Tell(region.GeoId, Latitude), out y)) Middle = new Point(x, y);
        }

        /// <summary>
        /// The one that is set as the PC's country. RegionInfo.CurrentRegion is only the second choice: it goes by how dates and numbers
        /// are written, and that is often the style of another country.
        /// </summary>
        public static Country Here
        {
            get
            {
                try { return new Country(Tell(GetUserGeoID(Nation), Letters)); }
                catch (ArgumentException) { return new Country(RegionInfo.CurrentRegion.TwoLetterISORegionName); }
            }
        }

        static string Tell(int country, int what)
        {
            var text = new StringBuilder(100);
            GetGeoInfo(country, what, text, text.Capacity, 0);
            return text.ToString();
        }

        static bool Number(string text, out double number) { return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number); }
    }
}
