namespace NeoXR.Diagnostics
{
    // App-side admission only. ARCore controls its own native depth processing.
    public sealed class PerceptionSchedule
    {
        public enum Phase { Paused, Scan, Interact }
        public Phase Current { get; private set; }
        public bool AllowHand { get; private set; }
        public bool AllowDepth { get; private set; }
        double scanEnd, nextDepth, resume;

        public void Step(double now, bool tracked, bool handBusy, float frameSeconds)
        {
            AllowHand = AllowDepth = false;
            if (!tracked)
            {
                Current = Phase.Paused;
                resume = 0;
                return;
            }
            if (Current == Phase.Paused)
            {
                Current = Phase.Scan;
                scanEnd = now + 5;
            }
            if (Current == Phase.Scan)
            {
                if (now < scanEnd) return;
                Current = Phase.Interact;
                nextDepth = now + .3;
                return; // let native session configuration settle before submitting work
            }
            if (frameSeconds > .040f) resume = now + .15;
            if (handBusy || now < resume) return;
            if (now >= nextDepth)
            {
                AllowDepth = true;
                nextDepth = now + .4;
            }
            else AllowHand = true;
        }
    }
}
