using System;
using System.Threading.Tasks;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure
{
    public class SystemClock : IClock
    {
        public DateTime Now { get { return DateTime.UtcNow; } }
        public Task Wait(TimeSpan time) { return Task.Delay(time); }
    }
}
