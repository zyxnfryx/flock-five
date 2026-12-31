// Standalone guard. PowerShell from repo root, with $data set to Unity's Editor/Data directory:
// $m = "$data/MonoBleedingEdge"
// $s = "Assets/_Project/Scripts"
// $files = Get-ChildItem "$s/Puzzle/*.cs" -Exclude Pest*,OstrichTurn.cs,TrapProbe.cs | ForEach-Object FullName
// $refs = "mscorlib","System","System.Core" | ForEach-Object { "-r:$m/lib/mono/4.5/$_.dll" }
// dotnet "$data/DotNetSdkRoslyn/csc.dll" -nostdlib $refs -out:GardenSaveTests.exe scripts/ci/GardenSaveTests.cs "$s/App/Purse.cs" "$s/App/StreakTier.cs" $files
// & "$m/bin/mono.exe" GardenSaveTests.exe
using System;
using System.Collections.Generic;
using System.IO;
using FlockFive;
using UnityEngine;

namespace UnityEngine
{
    static class PlayerPrefs
    {
        static Dictionary<string, object> live = new Dictionary<string, object>();
        static Dictionary<string, object> saved;
        public static void Save() => saved = new Dictionary<string, object>(live);
        public static void Reload() => live = new Dictionary<string, object>(saved);
        public static bool HasKey(string key) => live.ContainsKey(key);
        public static void DeleteKey(string key) => live.Remove(key);
        public static void SetInt(string key, int value) => live[key] = value;
        public static void SetString(string key, string value) => live[key] = value;
        public static int GetInt(string key, int fallback) => HasKey(key) ? (int)live[key] : fallback;
        public static string GetString(string key, string fallback) => HasKey(key) ? (string)live[key] : fallback;
    }

    static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Clamp(int v, int min, int max) => Max(min, Min(v, max));
    }
    static class Random { public static float value => 0; public static int Range(int a, int b) => a; }
    public struct Color {}
    static class StreakBadge { public static (Color Fill, Color Edge, bool Shimmer) Colors(int n) => default; }
}

static class GardenSaveTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Main()
    {
        const string app = "Assets/_Project/Scripts/App/";
        string flow = File.ReadAllText(app + "FlockFiveApp.cs");
        int win = flow.IndexOf("_won = true;", flow.IndexOf("IEnumerator SettleIfIdle()"));
        int save = flow.IndexOf("Purse.SaveGardenClear();", win);
        Check(save > win && save < flow.IndexOf("yield", win), "Win must save before yielding");
        string purse = File.ReadAllText(app + "Purse.cs");
        // Mono can't execute the browser import. Check the platform-specific call order.
        int flush = purse.IndexOf("static void SaveProgress()");
        string body = purse.Substring(flush, purse.IndexOf('}', flush) - flush);
        int prefs = body.IndexOf("PlayerPrefs.Save();");
        int web = body.IndexOf("#if UNITY_WEBGL && !UNITY_EDITOR");
        int sync = body.IndexOf("JS_FileSystem_Sync();");
        Check(prefs >= 0 && web > prefs && sync > web && sync < body.IndexOf("#endif"), "Missing WebGL sync after prefs save");
        int settle = flow.IndexOf("void SettleUnshownStreakPay()");
        Check(System.Text.RegularExpressions.Regex.IsMatch(flow, @"if \(Purse.Pending <= 0\)\s*SettleUnshownStreakPay\(\);")
            && flow.Substring(settle, flow.IndexOf('}', settle) - settle).Contains("Purse.CommitStreakPay();"),
            "Home must settle unshown rewards");

        Purse.Boot();
        int total = 0;
        for (int garden = 1; garden <= 4; garden++)
        {
            LevelData.Open(LevelData.NextPlay);
            Purse.BeginStage();
            Purse.SaveGardenClear();
            int reward = (20 + 5 * garden) * garden;
            PlayerPrefs.Reload();
            Check(LevelData.NextPlay == garden && PlayerPrefs.GetInt("flockfive.owed", 0) == reward,
                "Missing immediate garden or reward save at " + garden);
            if (garden == 4)
            {
                // Relaunch during finale. Home settles an unpresented reward.
                Purse.Pending = 0;
                Purse.Boot();
                Check(Purse.Coins == total && Purse.OwedPay == reward, "Lost balance or interrupted reward");
            }
            Check(Purse.CommitStreakPay(), "Missing payout");
            total += reward;
            PlayerPrefs.Reload();
            Purse.Boot();
            Check(Purse.Coins == total && !Purse.CommitStreakPay(), "Lost or duplicate payout");
        }
        LevelData.Open(LevelData.NextPlay);
        Check(LevelData.DisplayNumber == 5 && Purse.Coins == 350, "Expected LEVEL 5 / $350");
        Purse.Credit(7);
        PlayerPrefs.Reload();
        Purse.Boot();
        Check(Purse.Coins == 357, "Lost direct coin credit");
        Console.WriteLine("PASS garden checkpoint, interrupted reward, paid reload and WebGL sync guard");
    }
}
static class PestSchedule { public const int FirstSparrowGarden = 4; }
static class WorldBuilder { public const float PortraitAspect = 0.5625f; public static float PlayHalfWidth() => 1; }
