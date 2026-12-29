using System;
using System.Threading.Tasks;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure
{
    public class SystemClock : IClock
    {
        public DateTime Now { get { return DateTime.UtcNow; } }
        public Task Wait(TimeSpan time) { return Task.Delay(time); }
    }
}
