using System;
using System.Drawing;

namespace GuoGuo
{
    // Each input consumes both observations. All deadlines are relative
    // to real samples or inputs, so a late timer never builds a queue.
    internal sealed class DialogCadence
    {
        internal const int AdvanceMs = 70, OptionMs = 400, NarrationMs = 400;
        private const int ConfirmMs = 24, IdleMs = 100, MaxAgeMs = 160;
        private readonly int tolerance;
        private long sampleAt, inputAt, optionAt, narrationAt, observedAt;
        private DialogKind previous;
        private Point candidate;
        private bool narrationHeld;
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
            // Only narration is one-shot. A visible option can need another F
            // after its entrance animation, confirmed by two new observations.
            if (kind == DialogKind.Narration) missing = 0;
            else if (narrationHeld && ++missing >= 2) narrationHeld = false;
            if (kind == DialogKind.None ||
                (kind == DialogKind.Narration && (now < narrationAt || narrationHeld)) ||
                (kind == DialogKind.Option && now < optionAt))
            {
                previous = DialogKind.None;
                sampleAt = kind == DialogKind.Option ? Math.Min(now + IdleMs, optionAt) : now + IdleMs;
                return false;
            }

            bool stable = previous == kind && now - observedAt <= MaxAgeMs && Near(candidate, point);
            previous = kind;
            candidate = point;
            observedAt = now;
            sampleAt = Math.Max(now + ConfirmMs, inputAt);
            return stable && now >= inputAt;
        }

        internal void Sent(long now)
        {
            if (previous == DialogKind.Option) optionAt = now + OptionMs;
            if (previous == DialogKind.Narration)
            {
                narrationHeld = true;
                narrationAt = now + NarrationMs;
            }
            previous = DialogKind.None;
            inputAt = now + AdvanceMs;
            sampleAt = now + AdvanceMs / 2;
        }
    }
}
