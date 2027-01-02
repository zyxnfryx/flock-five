#if UNITY_EDITOR
using NUnit.Framework;

namespace FlockFive.Editor
{
    public class DailyBonusDoubleOfferTests
    {
        [TestCase(0)]
        [TestCase(-1)]
        public void LandedSpinWithoutAPrizeHidesDoubleEvenWhenAdIsReady(int coins)
        {
            try
            {
                // Boot in memory so TestLand never loads or migrates saved daily claims.
                DailyBonus.PoseWheelShot(2, 0);
                DailyBonus.TestLand(100, false);
                Assert.IsTrue(DailyBonus.ShowDouble(true, false), "A paying spin must be eligible.");

                DailyBonus.TestLand(coins, false);
                Assert.IsFalse(DailyBonus.ShowDouble(true, false));
            }
            finally
            {
                DailyBonus.ClearWheelShot();
            }
        }
    }
}
#endif
