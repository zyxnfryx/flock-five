namespace FlockFive
{
    // Gardens 51-75. Authored with the existing Pack kit (shift clones, Peach queue,
    // leaf-lock tips, inner bees, pinched nectar) and verified with GardenSolve
    // (Winnable, no gift) plus a deterministic short-path walk in the 14-55 move band.
    public static partial class LevelData
    {
        // genseed 51016 short 32 proof 32/32
        static Board Garden51()
        {
            var b = Eight(
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal, BirdColor.Gold),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Teal;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[4], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[3]);
            return b;
        }

        // genseed 52004 short 31 proof 31/31
        static Board Garden52()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Teal, BirdColor.Gold, BirdColor.Gold),
                new BranchState());
            b.Live[0] = BirdColor.Gold;
            b.Live[1] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[5], 1);
            HideInner(b.Branches[6], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[6]);
            return b;
        }

        // genseed 53051 short 33 proof 2625/2625
        static Board Garden53()
        {
            var b = Eight(
                Row(BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Gold, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Teal, BirdColor.Teal),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Teal;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[3], 2);
            HideInner(b.Branches[4], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[5]);
            return b;
        }

        // genseed 54066 short 32 proof 32/32
        static Board Garden54()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Teal, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[4], 3);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[4]);
            return b;
        }

        // genseed 55028 short 30 proof 300/300
        static Board Garden55()
        {
            var b = Eight(
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Teal, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Gold),
                new BranchState());
            b.Live[0] = BirdColor.Teal;
            b.Live[1] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[2], 1);
            HideInner(b.Branches[3], 1);
            return Prep(b);
        }

        // genseed 56254 short 42 proof 81/81
        static Board Garden56()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Violet, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Teal, BirdColor.Gold, BirdColor.Gold),
                new BranchState());
            b.Live[0] = BirdColor.Gold;
            b.Live[1] = BirdColor.Teal;
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[5], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[6]);
            return b;
        }

        // genseed 57001 short 34 proof 34/34
        static Board Garden57()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Teal, BirdColor.Gold),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal),
                new BranchState());
            b.Live[0] = BirdColor.Teal;
            b.Live[1] = BirdColor.Gold;
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 58039 short 40 proof 38/38
        static Board Garden58()
        {
            var b = Eight(
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Violet, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Teal;
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[3], 1);
            HideInner(b.Branches[4], 1);
            HideInner(b.Branches[5], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[5]);
            return b;
        }

        // genseed 59023 short 44 proof 50/146
        static Board Garden59()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Ruby, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Gold, BirdColor.Gold),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Violet, BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Gold, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Teal);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[2]);
            return b;
        }

        // genseed 60006 short 37 proof 37/37
        static Board Garden60()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Teal;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[1], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[6]);
            return b;
        }

        // genseed 61184 short 41 proof 55/55
        static Board Garden61()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Gold, BirdColor.Gold, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Violet, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Gold, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Gold;
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[4], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 62084 short 40 proof 40/40
        static Board Garden62()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Violet, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Gold, BirdColor.Gold),
                new BranchState());
            b.Live[0] = BirdColor.Gold;
            b.Live[1] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[3], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[4]);
            return b;
        }

        // genseed 63206 short 34 proof 47/47
        static Board Garden63()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Teal, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Gold);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[0]);
            return b;
        }

        // genseed 64001 short 43 proof 40/62
        static Board Garden64()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Ruby, BirdColor.Gold, BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby, BirdColor.Gold),
                Row(BirdColor.Ruby, BirdColor.Gold, BirdColor.Violet, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal),
                new BranchState());
            b.Live[0] = BirdColor.Gold;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Teal);
            HideInner(b.Branches[6], 4);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[2]);
            return b;
        }

        // genseed 65034 short 30 proof 30/30
        static Board Garden65()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Gold, BirdColor.Teal, BirdColor.Gold),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Teal),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Gold;
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            HideInner(b.Branches[5], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 66055 short 39 proof 39/40
        static Board Garden66()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Teal, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Teal, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Ruby;
            b.Live[1] = BirdColor.Teal;
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[0], 1);
            HideInner(b.Branches[4], 2);
            HideInner(b.Branches[6], 3);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[0]);
            return b;
        }

        // genseed 67124 short 41 proof 62/62
        static Board Garden67()
        {
            var b = Eight(
                Row(BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Violet, BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Gold, BirdColor.Teal, BirdColor.Gold),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Violet, BirdColor.Teal),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[1], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 68455 short 48 proof 67/67
        static Board Garden68()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Violet, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Teal);
            HideInner(b.Branches[6], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 69033 short 38 proof 78/78
        static Board Garden69()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Teal);
            HideInner(b.Branches[2], 2);
            HideInner(b.Branches[4], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[0]);
            return b;
        }

        // genseed 70075 short 46 proof 46/46
        static Board Garden70()
        {
            var b = Eight(
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Violet, BirdColor.Ruby, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Violet, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Gold),
                Row(BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Teal, BirdColor.Violet, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Teal;
            b.Live[1] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[2], 1);
            HideInner(b.Branches[5], 1);
            HideInner(b.Branches[6], 4);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 71023 short 44 proof 70/70
        static Board Garden71()
        {
            var b = Eight(
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Violet, BirdColor.Violet, BirdColor.Ruby, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Violet, BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Gold;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Violet);
            HideInner(b.Branches[1], 1);
            HideInner(b.Branches[3], 3);
            HideInner(b.Branches[4], 3);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[4]);
            return b;
        }

        // genseed 72019 short 49 proof 93/101
        static Board Garden72()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Teal, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Violet, BirdColor.Violet, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Gold, BirdColor.Gold),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Gold;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Violet);
            HideInner(b.Branches[2], 4);
            HideInner(b.Branches[4], 1);
            HideInner(b.Branches[6], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[0]);
            return b;
        }

        // genseed 73048 short 36 proof 263/263
        static Board Garden73()
        {
            var b = Eight(
                Row(BirdColor.Ruby, BirdColor.Gold),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Gold, BirdColor.Gold, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Violet),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Teal, BirdColor.Gold, BirdColor.Violet, BirdColor.Gold, BirdColor.Gold),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Ruby);
            HideInner(b.Branches[1], 2);
            HideInner(b.Branches[6], 1);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[1]);
            return b;
        }

        // genseed 74005 short 48 proof 61/67
        static Board Garden74()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Ruby, BirdColor.Ruby, BirdColor.Teal),
                Row(BirdColor.Gold, BirdColor.Gold, BirdColor.Ruby, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Gold, BirdColor.Teal, BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Gold, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby, BirdColor.Violet),
                Row(BirdColor.Teal, BirdColor.Ruby, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Teal, BirdColor.Teal, BirdColor.Ruby),
                new BranchState());
            b.Live[0] = BirdColor.Ruby;
            b.Live[1] = BirdColor.Violet;
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Gold);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Teal);
            HideInner(b.Branches[0], 2);
            HideInner(b.Branches[1], 2);
            HideInner(b.Branches[4], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[2]);
            return b;
        }

        // genseed 75041 short 54 proof 91/97
        static Board Garden75()
        {
            var b = Eight(
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby, BirdColor.Gold, BirdColor.Teal),
                Row(BirdColor.Ruby, BirdColor.Teal, BirdColor.Teal),
                Row(BirdColor.Violet, BirdColor.Teal, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Violet, BirdColor.Ruby, BirdColor.Violet, BirdColor.Ruby),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Violet, BirdColor.Gold),
                Row(BirdColor.Violet, BirdColor.Violet, BirdColor.Ruby, BirdColor.Gold, BirdColor.Ruby),
                Row(BirdColor.Ruby, BirdColor.Ruby, BirdColor.Gold, BirdColor.Gold, BirdColor.Violet),
                new BranchState());
            b.Live[0] = BirdColor.Violet;
            b.Live[1] = BirdColor.Ruby;
            b.Queue.Add(BirdColor.Violet);
            b.Queue.Add(BirdColor.Teal);
            b.Queue.Add(BirdColor.Ruby);
            b.Queue.Add(BirdColor.Gold);
            HideInner(b.Branches[0], 1);
            HideInner(b.Branches[5], 2);
            b.BreezeOnCollect = true;
            Prep(b, keepTipShrouds: true);
            HideTip(b.Branches[5]);
            return b;
        }
    }
}
