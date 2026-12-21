using System;
using System.Drawing;

namespace GuoGuo
{
    // A successful click consumes both observations. All deadlines are
    // relative to real samples or clicks, so a late timer never builds a queue.
    internal sealed class DialogCadence
    {
        internal const int AdvanceMs = 70, OptionMs = 400;
        private const int ConfirmMs = 24, IdleMs = 100, MaxAgeMs = 160;
        private readonly int tolerance;
        private long sampleAt, clickAt, optionAt, observedAt;
        private DialogKind previous;
        private Point candidate, selected;
        private bool optionHeld;
        private int missing;

        internal DialogCadence(int height)
        {
            tolerance = Math.Max(5, height / 85);
        }

        internal bool Due(long now) { return now >= sampleAt; }

        private bool Near(Point a, Point b)
        {
            return Math.Abs(a.X - b.X) <= tolerance && Math.Abs(a.Y - b.Y) <= tolerance;
        }

        internal void Interrupt(long now)
        {
            previous = DialogKind.None;
            missing = 0;
            sampleAt = now + ConfirmMs;
        }

        internal bool Observe(long now, DialogKind kind, Point point)
        {
            if (!Due(now)) return false;
            // Keep a selected speech bubble latched across one missed frame.
            // The next line of normal dialogue has its own, shorter deadline.
            if (kind == DialogKind.Option) missing = 0;
            else if (optionHeld && ++missing >= 2) optionHeld = false;
            if (kind == DialogKind.None || (kind == DialogKind.Option &&
                (now < optionAt || (optionHeld && Near(selected, point)))))
            {
                previous = DialogKind.None;
                sampleAt = now + IdleMs;
                return false;
            }

            bool stable = previous == kind && now - observedAt <= MaxAgeMs && Near(candidate, point);
            previous = kind;
            candidate = point;
            observedAt = now;
            sampleAt = Math.Max(now + ConfirmMs, clickAt);
            return stable && now >= clickAt;
        }

        internal void Clicked(long now)
        {
            if (previous == DialogKind.Option)
            {
                selected = candidate;
                optionHeld = true;
                optionAt = now + OptionMs;
            }
            previous = DialogKind.None;
            clickAt = now + AdvanceMs;
            sampleAt = now + AdvanceMs / 2;
        }
    }
}
