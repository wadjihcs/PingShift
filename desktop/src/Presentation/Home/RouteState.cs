using System;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Home
{
    /// <summary>What the map says about a status: which way the match takes, and the times that were really measured on it.</summary>
    class RouteState
    {
        /// <summary>The match goes through Skippr.</summary>
        public readonly bool Carries;
        /// <summary>Skippr is on, so its route is on the map. Without "Carries" it waits there.</summary>
        public readonly bool Ready;
        /// <summary>The match takes the normal route.</summary>
        public readonly bool Normal;
        /// <summary>The game goes another way, so the normal route steps back.</summary>
        public readonly bool Dimmed;
        /// <summary>What the chip on the normal route says, or null.</summary>
        public readonly string NormalChip;
        /// <summary>That chip shows what is usual there, not what is measured right now.</summary>
        public readonly bool Usual;
        /// <summary>The ping through Skippr, or null.</summary>
        public readonly string SkipprChip;
        /// <summary>The time to the Skippr server, and the rest from there to the match server. Null if they aren't known, or if the match goes another way.</summary>
        public readonly string First, Last;
        /// <summary>The same in one sentence, for a screen reader.</summary>
        public readonly string Spoken;

        public RouteState(Status s)
        {
            bool other = s.Other != null && !s.State.Carries();
            Carries = s.Carries && s.Live;
            Ready = s.State == RelayState.On || (s.State == RelayState.Standby && !s.NoAnswer) || (s.State.IsWaiting() && s.TurnedOn);
            Normal = s.Live && !other && (s.Silent || !s.State.Carries());
            Dimmed = Carries || other || s.State == RelayState.NoReply;

            bool now = Normal && s.IsCurrent;
            Usual = !other && !now;
            NormalChip = other ? Wording.Way(s) : now ? Wording.Ms(s.Match.Last.Ping) : (Normal || Carries) && s.Normal > 0 ? Wording.Ms(s.Normal) : null;
            SkipprChip = Carries && s.IsCurrent ? Wording.Ms(s.Match.Last.Ping) : null;

            double? first = Carries && s.Paths != null ? s.Paths.Fastest : null;
            if (first != null) First = Wording.Ms(first.Value);
            // Made from the two rounded times, so that what is on the map adds up.
            double rest = first != null && SkipprChip != null ? Math.Round(s.Match.Last.Ping) - Math.Round(first.Value) : 0;
            if (rest >= 1) Last = Wording.Ms(rest);
            Spoken = "Map: " + Say(s, other, now);
        }

        string Say(Status s, bool other, bool now)
        {
            if (!s.Live) return "no match is running" + (Ready ? ", and " + Product.Name + " is ready for the next one" : "");
            string ping = now || other || SkipprChip != null ? ", with a ping of " + Wording.Ms(s.Match.Last.Ping) : "";
            if (s.State == RelayState.NoReply) return "your match gets no answer from the " + Product.Name + " server";
            if (other) return "your match goes through " + s.Other + ping;
            string city = s.Access.Server.City;
            return "your match goes from your PC " + (Carries ? "through the " + Product.Name + " server" + (city == "" ? "" : " in " + city) : "over your normal route") + " to the match server" + ping;
        }
    }
}
