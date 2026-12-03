using UnityEngine;

namespace FlockFive
{
    // Bird Poker is a reward. A new player does not see the poker button until the first
    // honey badger win. Brandon, 2026-12-02 4:49 PM PT: "Does that mean poker option is also
    // hidden until the first honey badger fight? Treat it as a reward for the player"
    //
    // Saves from earlier builds keep poker. They had the button, so Boot unlocks them once.
    // Pure rules live here so tests need no scene.
    public static class PokerUnlock
    {
        public const string UnlockedPref = "flockfive.poker.unlocked.v1";
        // 1 from the badger win until the nudge has been seen. Picks the unlock line.
        public const string FreshPref = "flockfive.poker.unlock.fresh.v1";
        // 1 once the one-time migration for earlier builds has run.
        public const string MigratedPref = "flockfive.poker.unlock.mig.v1";

        // Shown first after the badger win, in the same caption seat as the coins line.
        public const string UnlockLine = "Bird Poker unlocked!\nTap poker to bet them.";

        // The icon grows in, the chime plays and this line shows; the glove waits this long.
        public const float MomentSeconds = 1.4f;

        public static bool Unlocked => PlayerPrefs.GetInt(UnlockedPref, 0) == 1;

        public static bool Fresh => Unlocked && PlayerPrefs.GetInt(FreshPref, 0) == 1;

        // A save that had the poker button, or has touched poker, keeps it.
        // nextPlay >= 1 means level 1 was cleared, which is when the old builds showed the button.
        public static bool KeepsAccess(bool nudgeSeen, bool tutorSeen, bool handDealt, int adHands,
            bool hasPunchRecord, int nextPlay)
        {
            return nudgeSeen || tutorSeen || handDealt || adHands > 0 || hasPunchRecord || nextPlay >= 1;
        }

        // Once per install. A fresh install reads nextPlay 0 and stays locked.
        public static bool Boot()
        {
            if (PlayerPrefs.GetInt(MigratedPref, 0) == 1) return Unlocked;
            bool keep = KeepsAccess(
                PlayerPrefs.GetInt("flockfive.coach.poker", 0) != 0,
                PlayerPrefs.GetInt("flockfive.coach.pokerpage", 0) != 0,
                PlayerPrefs.GetInt("flockfive.coach.pokerdealt", 0) != 0,
                PlayerPrefs.GetInt("flockfive.ads.pokerhands", 0),
                PlayerPrefs.HasKey("flockfive.poker.punch.v1") || PlayerPrefs.HasKey("flockfive.poker.fullcard.v1")
                    || PlayerPrefs.HasKey(BirdPoker.PrefFives),
                LevelData.NextPlay);
            if (keep) PlayerPrefs.SetInt(UnlockedPref, 1);
            PlayerPrefs.SetInt(MigratedPref, 1);
            PlayerPrefs.Save();
            return keep;
        }

        // The first honey badger win. Returns true only the first time.
        public static bool GrantOnBadgerWin()
        {
            if (Unlocked) return false;
            PlayerPrefs.SetInt(UnlockedPref, 1);
            PlayerPrefs.SetInt(FreshPref, 1);
            PlayerPrefs.SetInt(MigratedPref, 1);
            PlayerPrefs.Save();
            return true;
        }

        // The nudge was seen or the player opened poker. The plain coins line from here on.
        public static void EndFresh()
        {
            if (PlayerPrefs.GetInt(FreshPref, 0) == 0) return;
            PlayerPrefs.SetInt(FreshPref, 0);
            PlayerPrefs.Save();
        }

        // Tests only.
        public static void ResetForTest()
        {
            PlayerPrefs.DeleteKey(UnlockedPref);
            PlayerPrefs.DeleteKey(FreshPref);
            PlayerPrefs.DeleteKey(MigratedPref);
        }
    }
}
