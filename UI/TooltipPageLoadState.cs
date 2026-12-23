using System;

namespace ObjectsPreview.UI
{
    // Shared by item, weapon, attachment and equipment carousels. A page gets
    // its full reading interval after loading, with a bounded wait for bad assets.
    internal sealed class TooltipPageLoadState
    {
        private int _pending;
        private float _deadline;
        private float _nextRotation;
        internal int Version { get; private set; }

        internal int Begin(int count, float now, float interval)
        {
            Version++;
            _pending = Math.Max(0, count);
            _deadline = now + 8f;
            _nextRotation = now + interval;
            return Version;
        }

        internal void Complete(int version, float now, float interval)
        {
            if (version != Version || _pending == 0) return;
            if (--_pending == 0) _nextRotation = now + interval;
        }

        internal void RestartInterval(float now, float interval)
        {
            // A timed-out page may still receive a valid icon. Keep its version,
            // but don't advance all remaining candidates in consecutive frames.
            _pending = 0;
            _nextRotation = now + interval;
        }

        internal bool CanAdvance(float now)
        {
            return _pending == 0 ? now >= _nextRotation : now >= _deadline;
        }
    }
}
