using UnityEngine;

namespace FlockFive
{
    // Bird Poker is a reward. A new player does not see the poker medal until the first
    // honey badger win. Brandon, 2026-12-02: treat poker as a reward for the player.
    //
    // Saves from earlier builds keep poker when they already played it, or when they
    // already beat a honey badger. The locked medal keeps its seat under the hive so
    // the coin row and hive stay put. Pure rules live here so tests need no scene.
    public static class PokerUnlock
    {
        public const string UnlockedPref = "flockfive.poker.unlocked.v1";
        // 1 from the badger win until the nudge has been seen. Picks the unlock line.
        public const string FreshPref = "flockfive.poker.unlock.fresh.v1";
        // 1 once the one-time migration for earlier builds has run.
        public const string MigratedPref = "flockfive.poker.unlock.mig.v1";
        // 1 once the short unlock moment (chime + line) has played.
        public const string MomentPref = "flockfive.poker.unlock.moment.v1";

        // Shown first after the badger win, in the same home.poker seat as the coins line.
        // Two short rows. The iPad 820 home.poker plate is 411 px with a 383 px
        // inner; the longer coins line already fills that seat, so this reward
        // line stays inside the same GlyphEm measure at cap 34.
        public const string UnlockLine = "Poker unlocked!\nTap poker to bet.";

        // The medal grows in, the chime plays, and this line shows; the glove waits this long.
        public const float MomentSeconds = 1.4f;

        public static bool Unlocked => PlayerPrefs.GetInt(UnlockedPref, 0) == 1;

        public static bool Fresh => Unlocked && PlayerPrefs.GetInt(FreshPref, 0) == 1;

        // True until the one-time unlock moment has been marked played.
        public static bool MomentPending => Fresh && PlayerPrefs.GetInt(MomentPref, 0) == 0;

        // A save that already used poker, or already beat a honey badger, keeps the medal.
        // Clearing a garden alone is not enough.
        public static bool KeepsAccess(bool nudgeSeen, bool tutorSeen, bool handDealt, int adHands,
            bool hasPunchRecord, bool beatenBadger)
        {
            return nudgeSeen || tutorSeen || handDealt || adHands > 0 || hasPunchRecord || beatenBadger;
        }

        // Old builds stored no dedicated win stamp. A cleared first-badger garden with no
        // unpaid flag, or a later unpaid flag, means an earlier fight was won.
        public static bool BeatBadgerOnSave(int nextPlay, int badgerFlag)
        {
            if (badgerFlag > BadgerSchedule.FirstAfter) return true;
            return badgerFlag == 0 && nextPlay >= BadgerSchedule.FirstAfter;
        }

        public static bool BeatBadgerOnSave()
        {
            return BeatBadgerOnSave(LevelData.NextPlay, PrefGuard.GetInt(BadgerSave.Pref, 0));
        }

        // Once per install. A new player, or one who never used poker and never beat a
        // badger, stays locked.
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
                BeatBadgerOnSave());
            if (keep)
            {
                PlayerPrefs.SetInt(UnlockedPref, 1);
                PlayerPrefs.SetInt(MomentPref, 1);
            }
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

        // Marks the short unlock moment played. Returns true only the first time.
        public static bool BeginMoment()
        {
            if (!MomentPending) return false;
            PlayerPrefs.SetInt(MomentPref, 1);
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
            PlayerPrefs.DeleteKey(MomentPref);
        }
    }
}
