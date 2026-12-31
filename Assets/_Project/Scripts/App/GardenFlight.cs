using System;

namespace FlockFive
{
    // Only the player hop and ordinary collect use this clock. The ostrich,
    // fights and finale have separate cues synchronized to scaled time.
    public static class GardenFlight
    {
        public const float Hop = 0.48f;
        public const float Cheer = 0.10f;
        public const float Stagger = 0.035f;
        public const float Collect = 0.40f;

        public static float Step(float scaled, float real, bool paused)
        {
            // Keep solved-board acceleration and cover both a clipped and a
            // zero scaled delta. A deliberate freeze always wins.
            return paused ? 0f : Math.Max(scaled, real);
        }

        // Negative time is a stagger. Carry the remainder of the launch frame
        // into the arc, but show at least one airborne pose even after a hitch.
        public static float Advance(float elapsed, float step, float duration)
        {
            // A single smooth frame before a stall barely lifts the bird.
            float limit = elapsed < duration * 0.15f ? duration * 0.5f : duration;
            return Math.Min(elapsed + step, limit);
        }
    }
}
