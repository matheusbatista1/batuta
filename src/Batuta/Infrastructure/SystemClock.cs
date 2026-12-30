using System.Diagnostics;
using System.Threading;
using Batuta.Application;

namespace Batuta.Infrastructure
{
    public sealed class SystemClock : IClock
    {
        private readonly Stopwatch _watch = Stopwatch.StartNew();

        public double NowMs
        {
            get { return _watch.Elapsed.TotalMilliseconds; }
        }

        public void Sleep(int milliseconds)
        {
            Thread.Sleep(milliseconds);
        }

        public void Spin()
        {
            Thread.SpinWait(50);
        }

        // Windows wakes sleeping threads about every 15 ms unless a program asks for more.
        public void Begin()
        {
            Native.timeBeginPeriod(1);
        }

        public void End()
        {
            Native.timeEndPeriod(1);
        }
    }
}
