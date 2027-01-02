using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Skippr.Domain;

namespace Skippr.Infrastructure.Relay
{
    /// <summary>The line pathrelay prints every second. Its report.rs writes it, so both have to change together.</summary>
    public static class StatusLine
    {
        static readonly string[] Names = { "in_use=", "all=", "open=", "received=" };

        /// <summary>Returns null for any other line.</summary>
        public static PathStatus Parse(string line)
        {
            string[] p = (line ?? "").Split(' ');
            if (p.Length != 1 + Names.Length || p[0] != "status" || !Names.Zip(p.Skip(1), (name, part) => part.StartsWith(name, StringComparison.Ordinal)).All(fits => fits)) return null;
            string[] values = Names.Zip(p.Skip(1), (name, part) => part.Substring(name.Length)).ToArray();
            int open;
            long received;
            if (!int.TryParse(values[2], out open) || !long.TryParse(values[3], out received)) return null;
            return new PathStatus { InUse = Times(values[0]), All = Times(values[1]), Detours = values[0].Split(',').Select(x => x.EndsWith("d", StringComparison.Ordinal)).ToArray(), Open = open, Received = received };
        }

        static List<double?> Times(string text)
        {
            return text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x =>
            {
                double v;
                return double.TryParse(x.Split(':')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : (double?)null;
            }).ToList();
        }
    }
}
