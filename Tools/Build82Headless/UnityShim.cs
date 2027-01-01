using System.Collections.Generic;

namespace UnityEngine
{
    public static class PlayerPrefs
    {
        private static readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public static int GetInt(string key, int fallback) => values.TryGetValue(key, out var v) ? (int)v : fallback;
        public static void SetInt(string key, int value) => values[key] = value;
        public static bool HasKey(string key) => values.ContainsKey(key);
        public static string GetString(string key, string fallback) => values.TryGetValue(key, out var v) ? (string)v : fallback;
        public static void SetString(string key, string value) => values[key] = value;
        public static void Save() { }
    }
    public static class Random
    {
        private static readonly System.Random random = new System.Random(1);
        public static float value => (float)random.NextDouble();
        public static int Range(int min, int max) => random.Next(min, max);
    }
}

namespace FlockFive
{
    // Additional compile-only dependencies outside the source snapshot.
    // Layout and restart calls fail loudly if reached.
    public static class WorldBuilder
    {
        public static float PlayHalfWidth() => throw new System.NotSupportedException("WorldBuilder is outside the headless snapshot");
        public static float PortraitAspect => throw new System.NotSupportedException("WorldBuilder is outside the headless snapshot");
    }
    public static class SparrowView
    {
        public static void DismissForReset() => throw new System.NotSupportedException();
        public static void ClearFx() => throw new System.NotSupportedException();
    }
    public static class HawkView
    {
        public static void DismissForReset() => throw new System.NotSupportedException();
    }
    public static class PestSchedule
    {
        public const int FirstSparrowGarden = 4;
        public static void ReleaseHold() => throw new System.NotSupportedException();
    }
}
