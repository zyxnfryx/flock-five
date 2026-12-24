#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FlockFive.Editor
{
    // Brandon: player-facing copy uses American spelling. Scans the string literals in the
    // files that hold player copy for common British spellings.
    public static class CopySpellingTests
    {
        static readonly string[] CopyFiles =
        {
            "App/BadgerCopy.cs", "App/CardCopy.cs", "App/RuleTips.cs", "App/AdRetry.cs",
            "App/SettingsSheet.cs", "App/FlockFiveApp.VipOffer.cs", "App/RewardChoiceInput.cs",
            "App/TipPill.cs", "App/CaptionLayout.cs",
        };

        static readonly Regex British = new Regex(
            @"\b(colour\w*|centre\w*|favourite\w*|honour\w*|realis\w+|organis\w+|behaviour\w*|cancelled|cancelling|travelled|travelling|labelled|neighbour\w*|flavour\w*|metre\w*|licence|whilst|learnt|spelt|grey|cosy|programme|analys(e|ed|ing)|apologis\w+|recognis\w+|odour\w*|harbour\w*|savour\w*|armour\w*)\b",
            RegexOptions.IgnoreCase);

        static readonly Regex Literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");

        public static void Run()
        {
            int pass = 0, fail = 0;
            void Check(string name, bool ok, string detail)
            {
                if (ok) pass++; else fail++;
                Debug.Log("[copy-spelling] " + (ok ? "PASS  " : "FAIL  ") + name + "  " + detail);
            }

            string root = Path.Combine(Application.dataPath, "_Project/Scripts");
            foreach (var rel in CopyFiles)
            {
                string path = Path.Combine(root, rel);
                if (!File.Exists(path)) { Check("present " + rel, false, "missing"); continue; }
                string hit = null;
                var lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length && hit == null; i++)
                {
                    string ln = lines[i];
                    if (ln.TrimStart().StartsWith("//")) continue;
                    if (ln.Contains("AdLog.") || ln.Contains("Debug.Log") || ln.Contains("NoteFail(")) continue;
                    foreach (Match m in Literal.Matches(ln))
                    {
                        var w = British.Match(m.Value);
                        if (w.Success) { hit = "line " + (i + 1) + ": " + w.Value; break; }
                    }
                }
                Check("american " + rel, hit == null, hit ?? "");
            }
            Check("power-up canceled", BadgerCopy.CancelTieLine(5, 5).EndsWith("Your power-up was canceled."), BadgerCopy.CancelTieLine(5, 5).Replace("\n", "/"));
            Debug.Log("[copy-spelling] " + (fail == 0 ? "ALL OK  " + pass : "FAILED  " + fail + "  passed " + pass));
        }
    }
}
#endif
