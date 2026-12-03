using UnityEngine;

namespace FlockFive
{
    public enum BeeFinish
    {
        Normal = 0,
        Holo = 1,
        InverseRainbow = 2,
    }

    public struct BeeKind
    {
        public string Id;
        public string Name;
        public string Front;   // short face-side blurb
        public string Back;    // reverse-side groaner
        public Color Tint;
        // Optional labels for the card's middle row. Empty draws nothing.
        public string[] Attrs;
        // Themed accessory drawn over the bee (BeeAccessoryArt). None draws nothing.
        public BeeAccessory Accessory;
        // Multiplies the accessory sprite. Alpha 0 (struct default) means white.
        public Color AccessoryTint;
        // Face art theme (CardTheme.cs). Auto = hand assignment or the colour family.
        public FaceTheme Theme;
        // True (default): the flipped side shows Back instead of repeating Front.
        public bool OwnBack;
        public BeeKind(string id, string name, string front, string back, Color tint)
        {
            Id = id;
            Name = name;
            Front = front;
            Back = back;
            Tint = tint;
            Attrs = null;
            Accessory = BeeAccessory.None;
            AccessoryTint = Color.white;
            Theme = FaceTheme.Auto;
            OwnBack = true;
        }
    }

    public struct BeeVisit
    {
        public BeeKind Kind;
        public BeeFinish Finish;
        public bool Fresh;
        public int Count;
        public int Slot;
    }

    public static class Hive
    {
        const string PrefV1 = "flockfive.hive.v1";
        const string Pref = "flockfive.hive.v2";
        // Play collects only. Screenshot seeds use GrantVisitor and stay out of this.
        const string PrefCollected = "flockfive.hive.collected";
        const string PrefMigrated = "flockfive.hive.collected.mig";
        const string PrefLegacy = "flockfive.hive.collected.legacy";
        const string PrefUpgrades = "flockfive.hive.up.v1";
        // Set once the first (free) card upgrade has been taken.
        const string PrefFreeUpgrade = "flockfive.hive.up.free";
        const char Pair = ';';
        const char Kv = ':';
        public const int Finishes = 3;

        // Pun density: high. Emotional damage: intentional.
        public static readonly BeeKind[] Roster =
        {
            new BeeKind("honey", "Honey Gold",
                "Sweetest sting in the yard.",
                "Pure gold, never spoils, never lets you forget it. Sweet talk with a sting clause.",
                new Color(1.00f, 0.78f, 0.24f)),
            new BeeKind("ginger", "Garden Ginger",
                "Spicy little garden pest.",
                "Root of all buzzness. Leaves a warm aftertaste and a welt.",
                new Color(1.00f, 0.50f, 0.14f)),
            new BeeKind("dusk", "Dusk Stripe",
                "Works the late shift.",
                "Clocks in at sunset, clocks out at sunrise. Overtime paid in moonlight.",
                new Color(0.56f, 0.29f, 0.00f)),
            new BeeKind("clover", "Clover Nap",
                "Lucky and sleepy.",
                "So lucky it sleeps through every alarm. Wakes up on four leaves and zero worries.",
                new Color(0.48f, 0.72f, 0.24f)),
            new BeeKind("pollen", "Pollen Fog",
                "Hard to see, easy to sneeze.",
                "Rolls in like a weather front and leaves you misty-eyed. Bless you, and you're welcome.",
                new Color(0.96f, 0.90f, 0.39f)),
            new BeeKind("moon", "Moon Dust",
                "Lunar powered.",
                "Only works the night shift and still gets top billing. Phases out of every meeting.",
                new Color(0.67f, 0.76f, 0.97f)),
            new BeeKind("rust", "Rust Belt",
                "Industrial strength.",
                "Built tough, aged orange. Clocks in, flakes a little, never calls in sick.",
                new Color(0.76f, 0.29f, 0.00f)),
            new BeeKind("ink", "Ink Band",
                "Writes its own buzz.",
                "Signs every flower it visits. The original byline buzz — never short on stinging copy.",
                new Color(0.22f, 0.18f, 0.21f)) { Accessory = BeeAccessory.BowTie },
            new BeeKind("amber", "Amber Nap",
                "Preserved energy.",
                "Napped so hard it got preserved. Wakes up ten thousand years late, still groggy.",
                new Color(1.00f, 0.68f, 0.44f)),
            new BeeKind("thistle", "Thistle",
                "Prickly but popular.",
                "Gets under your skin and calls it networking. Everyone wants a piece; nobody wants a hug.",
                new Color(0.53f, 0.36f, 0.72f)),
            new BeeKind("dew", "Dew Cap",
                "Morning person.",
                "Up before the sun, already glistening. Says 'dew it now' and means every single errand.",
                new Color(0.57f, 0.89f, 0.79f)),
            new BeeKind("coal", "Coal Stripe",
                "Old-school grind.",
                "Under pressure since the dawn of time. Still waiting to become a diamond.",
                new Color(0.24f, 0.25f, 0.26f)),
            // Batch A — Chief of Puns approved (12 Keep / 6 Punch up)
            new BeeKind("lavender", "Lavender Buzz",
                "Soft purple, hard sting.",
                "Essential oils, optional attitude. Smells like calm; acts like overtime.",
                new Color(0.62f, 0.48f, 0.86f)),
            new BeeKind("rose", "Rose Petal",
                "Looks delicate. Isn't.",
                "Thorn-adjacent and proud. Petals for days, patience for none.",
                new Color(0.87f, 0.37f, 0.52f)) { Accessory = BeeAccessory.Flower },
            new BeeKind("sunflower", "Sunflower Sid",
                "Faces the light. Judging you.",
                "Tall, bright, and emotionally available — to the sun only.",
                new Color(0.91f, 0.79f, 0.15f)),
            new BeeKind("lilac", "Lilac Lane",
                "Spring's soft launch.",
                "Seasonal drop. If you missed it, wait a year. Scalpers hate this bee.",
                new Color(0.70f, 0.55f, 0.82f)),
            new BeeKind("frost", "Frost Tip",
                "Cold open.",
                "Opens cold, stays cool. Gives everyone the cold shoulder, plus a light dusting.",
                new Color(0.81f, 0.98f, 0.95f)),
            new BeeKind("storm", "Storm Cell",
                "Pressure drop with wings.",
                "Forecast: 100% chance of buzz. Pack a jacket; the hive's already loud.",
                new Color(0.27f, 0.35f, 0.52f)),
            new BeeKind("haze", "Haze Drift",
                "Soft focus. Hard landing.",
                "Visibility low, attitude lower. Golden hour on; comments off.",
                new Color(0.65f, 0.68f, 0.53f)) { Accessory = BeeAccessory.Shades },
            new BeeKind("drizzle", "Drizzle Dot",
                "Light precipitation, heavy opinions.",
                "Not a downpour — a persistent drip. Mild annoyance, chance of sting.",
                new Color(0.51f, 0.65f, 0.84f)),
            new BeeKind("mint", "Mint Sting",
                "Fresh to death.",
                "After-dinner bee. Clears the palate and the personal space.",
                new Color(0.41f, 0.86f, 0.70f)),
            new BeeKind("berry", "Berry Bomb",
                "Sweet until it isn't.",
                "Antioxidant with an agenda. Pair with yogurt; dodge the welt.",
                new Color(0.66f, 0.12f, 0.44f)),
            new BeeKind("caramel", "Caramel Comb",
                "Sticky situation.",
                "Slow drip, fast regret. Dessert first; dignity second.",
                new Color(0.88f, 0.48f, 0.15f)),
            new BeeKind("cocoa", "Cocoa Nib",
                "Bitter-sweet buzz.",
                "70% dark, 30% drama. Bittersweet on the tongue, bitter on the welt.",
                new Color(0.53f, 0.34f, 0.30f)) { Accessory = BeeAccessory.Beanie },
            new BeeKind("neon", "Neon Nectar",
                "Glow-in-the-dark grind.",
                "Buzzes louder after midnight. Open 24 hours; the I in STING burned out.",
                new Color(0.27f, 0.91f, 0.57f)),
            new BeeKind("velvet", "Velvet Hour",
                "After-hours elegance.",
                "Dress code: stripes. Playlist: buzz. Cover charge: one flower.",
                new Color(0.46f, 0.18f, 0.49f)),
            new BeeKind("metro", "Metro Swarm",
                "Rush-hour wings.",
                "Holds the doors for nobody. Next stop: your picnic, please mind the stinger.",
                new Color(0.37f, 0.43f, 0.49f)) { Accessory = BeeAccessory.Cap },
            new BeeKind("static", "Static Wing",
                "Charged personality.",
                "One shuffle across the carpet and it's charged for the day. Hugs are a shocking choice.",
                new Color(0.83f, 0.92f, 0.53f)),
            new BeeKind("copper", "Copper Wing",
                "Conducts business.",
                "Takes every current event personally. Turns green with envy, then calls it patina.",
                new Color(0.80f, 0.42f, 0.44f)),
            new BeeKind("chrome", "Chrome Comb",
                "Reflects poorly on rivals.",
                "Polished finish, unfinished business. Mirror, mirror, who's the buzz?",
                new Color(0.81f, 0.87f, 0.88f)),
            // Batch B — CoP punch-ups (+24 → 54)
            new BeeKind("salt", "Salt Spray",
                "Seasoned wings.",
                "Briny and brief. Leaves a crunch; keeps the receipt.",
                new Color(0.70f, 0.90f, 0.91f)),
            new BeeKind("coral", "Coral Reef",
                "Builds the neighborhood.",
                "Builds slowly, stings suddenly. Underwater HOA president.",
                new Color(1.00f, 0.51f, 0.57f)),
            new BeeKind("tide", "Tide Pool",
                "Comes and goes.",
                "High in the morning, low by lunch. Moody, salty, and always back for more.",
                new Color(0.22f, 0.55f, 0.68f)),
            new BeeKind("pearl", "Pearl Drop",
                "Smooth operator.",
                "Irritation optional, glow included. Worth the dive.",
                new Color(1.00f, 0.96f, 1.00f)),
            new BeeKind("jade", "Jade Sting",
                "Lucky strike.",
                "Cool to the touch, warm to the welt. Fortune favors the bold.",
                new Color(0.28f, 0.57f, 0.55f)),
            new BeeKind("ruby", "Ruby Wing",
                "Hard shine.",
                "Cut above the rest. Clarity: perfect. Patience: zero.",
                new Color(0.69f, 0.00f, 0.17f)),
            new BeeKind("onyx", "Onyx Shade",
                "Dark mode bee.",
                "Absorbs light and small talk. Formal wear for the hive.",
                new Color(0.16f, 0.15f, 0.20f)) { Accessory = BeeAccessory.TopHat },
            new BeeKind("topaz", "Topaz Gleam",
                "Golden glance.",
                "Warm stone, warmer sting. Jewelry with opinions.",
                new Color(0.93f, 0.70f, 0.17f)),
            new BeeKind("maple", "Maple Turn",
                "Leaves early.",
                "Turns early, sticks around. Syrup for the soul; leaf for the lawn.",
                new Color(0.78f, 0.16f, 0.00f)),
            new BeeKind("pine", "Pine Needle",
                "Evergreen attitude.",
                "Sharp year-round. Scent: forest. Handshake: poke.",
                new Color(0.31f, 0.50f, 0.40f)),
            new BeeKind("harvest", "Harvest Hum",
                "Peak season.",
                "Brings the basket. Shares the credit. Keeps the last apple.",
                new Color(0.93f, 0.62f, 0.00f)),
            new BeeKind("blizzard", "Blizzard Buzz",
                "White-out wings.",
                "Visibility: none. Vibes: many. Bundle up or buzz off.",
                new Color(0.91f, 1.00f, 1.00f)),
            new BeeKind("bass", "Bass Note",
                "Low frequency.",
                "Felt more than heard. Subwoofer of the garden.",
                new Color(0.22f, 0.22f, 0.38f)),
            new BeeKind("treble", "Treble Hook",
                "High and mighty.",
                "Hits the high notes and your ear. Sheet music optional.",
                new Color(1.00f, 0.99f, 0.63f)) { Accessory = BeeAccessory.Headphones },
            new BeeKind("tempo", "Tempo Mark",
                "On the beat.",
                "Metronome with a mean streak. Don't rush the nectar.",
                new Color(0.61f, 0.82f, 0.93f)),
            new BeeKind("encore", "Encore Bee",
                "One more song.",
                "Crowd favorite. Always has another sting in the setlist.",
                new Color(0.63f, 0.30f, 0.61f)),
            new BeeKind("pretzel", "Pretzel Twist",
                "Salted and sorted.",
                "Tied in knots, still flying. Snack break, forever.",
                new Color(0.69f, 0.49f, 0.00f)),
            new BeeKind("pickle", "Pickle Jar",
                "Brined personality.",
                "Sour when it counts. Crunch included; lid optional.",
                new Color(0.57f, 0.68f, 0.27f)),
            new BeeKind("waffle", "Waffle Iron",
                "Grid locked.",
                "Breakfast architecture. Syrup optional; opinions required.",
                new Color(0.85f, 0.72f, 0.28f)),
            new BeeKind("chili", "Chili Flake",
                "Heat check.",
                "Starts mild, ends in tears. Ask for extra flakes at your own risk.",
                new Color(0.90f, 0.24f, 0.03f)),
            new BeeKind("fleece", "Fleece Cloud",
                "Looks laundry-soft.",
                "Fluffy as a sheep and twice as baa-d. Pull the wool, catch the welt.",
                new Color(0.90f, 0.92f, 1.00f)) { Accessory = BeeAccessory.Scarf },
            new BeeKind("marsh", "Marshmallow",
                "Toasty temper.",
                "Gets roasted at every campfire and only gets sweeter. Golden brown and still standing.",
                new Color(1.00f, 0.88f, 1.00f)),
            new BeeKind("cotton", "Cotton Candy",
                "Spun sugar.",
                "Sugar on a stick, sting in the middle. Gone in a bite, stuck to your fingers for days.",
                new Color(0.98f, 0.62f, 0.78f)),
            new BeeKind("plush", "Plush Puff",
                "Soft spoken.",
                "Squeezable and silent. Stuff it in a claw machine, it claws back.",
                new Color(0.87f, 0.76f, 0.94f)),
            new BeeKind("dialup", "Dial-Up Drone",
                "Connecting…",
                "Screeches in, stings late. Buffering is a lifestyle.",
                new Color(0.65f, 0.48f, 0.44f)),
            new BeeKind("popup", "Pop-Up Pest",
                "Unskippable.",
                "Closes one flower, opens three. Terms of service: pain.",
                new Color(0.86f, 0.56f, 0.14f)),
            new BeeKind("404", "Four-Oh-Four",
                "Bee not found.",
                "The comb you seek has moved. Try a different garden.",
                new Color(0.32f, 0.34f, 0.43f)) { Accessory = BeeAccessory.PixelShades },
            new BeeKind("leet", "Leet Mode",
                "1337 buzz.",
                "Speaks in numbers, stings in paragraphs. Elite optional.",
                new Color(0.24f, 1.00f, 0.37f)),
            new BeeKind("fine", "Still Fine",
                "Everything's great.",
                "Garden's on fire. Mood: unbothered. Sip continues.",
                new Color(0.94f, 0.60f, 0.40f)),
            new BeeKind("wow", "Much Buzz",
                "Very sting. Wow.",
                "So wing. Very pollen. Much garden. Wow.",
                new Color(0.86f, 0.83f, 0.40f)),
            new BeeKind("sus", "Kinda Sus",
                "Kinda sus.",
                "Was in the clover the whole time. Vents through the hive when nobody's looking.",
                new Color(0.48f, 0.19f, 0.28f)),
            new BeeKind("distracted", "Distracted Wing",
                "Looking elsewhere.",
                "One flower on the arm. Better flower in frame. Classic.",
                new Color(0.58f, 0.35f, 0.56f)),
            new BeeKind("dramatic", "Side-Eye Snap",
                "Turns. Stares.",
                "Full side-eye in 0.2 seconds. Cue the strings.",
                new Color(0.77f, 0.62f, 0.00f)),
            new BeeKind("shadow", "Shadow Swarm",
                "Come to the shade.",
                "Big mood: mysterious. Bigger mood: sting first, monologue later.",
                new Color(0.20f, 0.12f, 0.23f)),
            new BeeKind("sorted", "Vibe Sort",
                "Where you belong.",
                "Labels optional; vibe's eternal. House rules: share nectar.",
                new Color(0.42f, 0.22f, 0.55f)),
            new BeeKind("spaghetti", "Spaghetti Nest",
                "All noodles, no chill.",
                "Tangled in the comb. Sauce on the stripes. Still flying.",
                new Color(0.80f, 0.75f, 0.34f)) { Accessory = BeeAccessory.ChefHat },
            new BeeKind("left", "Offbeat Shark",
                "Off-beat icon.",
                "Wrong choreography, right legend. Keeps dancing anyway.",
                new Color(0.55f, 0.72f, 0.82f)),
            new BeeKind("assist", "Hover Help",
                "Need a hand?",
                "Pops up mid-flight to ask if you need help. You didn't. It's helping anyway.",
                new Color(0.83f, 0.80f, 0.82f)),
            new BeeKind("rick", "Link Trap",
                "You know the link.",
                "Promised a flower, played the old switcheroo. You knew the link, and you clicked anyway.",
                new Color(0.38f, 0.51f, 0.93f)),
            new BeeKind("phoenix", "Phoenix Pollen",
                "Burns once. Buzzes twice.",
                "Ash optional. Comeback mandatory. Hot take with wings.",
                new Color(1.00f, 0.33f, 0.20f)),
            new BeeKind("hydra", "Hydra Hum",
                "Cut one, get two.",
                "Problem multiplies. Patience does not. Bring a bigger jar.",
                new Color(0.27f, 0.58f, 0.18f)),
            new BeeKind("sphinx", "Sphinx Sting",
                "Riddle first.",
                "Answers cost nectar. Wrong answers cost welts.",
                new Color(0.20f, 0.80f, 1.00f)) { Accessory = BeeAccessory.Nemes },
            new BeeKind("kraken", "Kraken Grip",
                "Deep issues.",
                "Tentatively friendly. Absolutely clingy. Surface with snacks.",
                new Color(0.18f, 0.28f, 0.42f)),
            new BeeKind("goal", "Goal Post",
                "Posts up.",
                "Moves the goal when you're close. Still counts it as a win.",
                new Color(0.91f, 0.87f, 1.00f)) { Accessory = BeeAccessory.Headband },
            new BeeKind("slam", "Slam Dunk",
                "From downtown.",
                "Pulls up from downtown, hangs on the comb. Crowd goes mild.",
                new Color(0.89f, 0.37f, 0.00f)),
            new BeeKind("huddle", "Huddle Buzz",
                "Break on three.",
                "Strategy: sting. Backup strategy: also sting.",
                new Color(0.14f, 0.52f, 0.31f)),
            new BeeKind("relay", "Relay Wing",
                "Passes the baton.",
                "Drops it sometimes. Blames the flower. Keeps running.",
                new Color(0.50f, 0.75f, 0.96f)),
            new BeeKind("orbit", "Orbit Drop",
                "Circles back.",
                "Goes around and around and calls it progress. Somehow always lands on your snack.",
                new Color(0.42f, 0.48f, 0.78f)),
            new BeeKind("comet", "Comet Trail",
                "Brief visit.",
                "Drops by once a lifetime, then won't stop talking about the trip. Wish fast.",
                new Color(0.72f, 0.84f, 1.00f)),
            new BeeKind("nova", "Nova Flash",
                "Supernova? Super-nova-vice.",
                "Lights up the garden, then asks who cut the lights. Big star, big exit.",
                new Color(0.90f, 0.92f, 0.50f)) { Accessory = BeeAccessory.StarCrown, Theme = FaceTheme.Supernova, OwnBack = true },
            new BeeKind("lunar", "Lunar Latch",
                "Moonstruck.",
                "Latches onto one orbit and never lets go. Sleeps in craters, wakes in phases.",
                new Color(0.75f, 0.79f, 0.89f)),
            new BeeKind("toast", "Toast Point",
                "Golden both sides.",
                "Butter optional. Opinions required. Crunch is character.",
                new Color(0.84f, 0.65f, 0.45f)),
            new BeeKind("noodle", "Noodle Loop",
                "Loopy logic.",
                "Loops back on every plan. Al dente sting, extra sauce.",
                new Color(0.75f, 1.00f, 0.25f)) { Accessory = BeeAccessory.NoodleBowl },
            new BeeKind("soda", "Soda Fizz",
                "Bubbly temper.",
                "Pops off at the slightest shake. Fizzles out by the second sip.",
                new Color(1.00f, 0.31f, 0.52f)),
            new BeeKind("salsa", "Salsa Step",
                "Hot move.",
                "Spins you once, then dips. Mild on the dance floor, extra hot on the sting.",
                new Color(0.90f, 0.08f, 0.24f)),
            new BeeKind("thunder", "Thunder Clap",
                "Loud entrance.",
                "Shows up after the flash, takes all the credit. Rumbles about it for hours.",
                new Color(0.35f, 0.35f, 0.48f)) { Accessory = BeeAccessory.Bolt },
            new BeeKind("mirage", "Mirage Wing",
                "Almost there.",
                "Looks like nectar. Isn't. Heat shimmer with attitude.",
                new Color(0.98f, 0.76f, 0.69f)),
            new BeeKind("gust", "Gust Front",
                "Blows in.",
                "Rearranges the garden. Claims it was always like that.",
                new Color(0.64f, 0.77f, 0.71f)) { Accessory = BeeAccessory.ScarfSky },
            new BeeKind("horn", "Harbor Horn",
                "Warning shot.",
                "Heard before seen. Subtlety not installed.",
                new Color(0.62f, 0.53f, 0.62f)) { Accessory = BeeAccessory.SailorCap },
            new BeeKind("moth", "Moth Guest",
                "Wrong party.",
                "Came for the light. Stayed for the drama.",
                new Color(0.72f, 0.68f, 0.55f)),
            new BeeKind("firefly", "Firefly Glow",
                "Bring your own glow.",
                "Brings a lamp to every party. The butt of every joke, and proud of it.",
                new Color(0.55f, 0.95f, 0.42f)),
            new BeeKind("ant", "Ant Line",
                "Single file.",
                "Marches single file straight to your picnic. Security detail in tiny boots.",
                new Color(0.36f, 0.22f, 0.00f)) { Accessory = BeeAccessory.HardHat },
            new BeeKind("snail", "Snail Mail",
                "Eventually.",
                "Your package left the hive in spring. Expected arrival: when it feels like it.",
                new Color(0.72f, 0.78f, 0.48f)),
            new BeeKind("yarn", "Yarn Ball",
                "All tied up.",
                "Hobby that stings. Knit one, purl one, welt one.",
                new Color(0.88f, 0.51f, 0.69f)),
            new BeeKind("glue", "Glue Stick",
                "Sticks around.",
                "Sticks with you through thick and thin, mostly thick. Hard to shake, harder to peel.",
                new Color(1.00f, 0.86f, 0.54f)),
            new BeeKind("pixel", "Pixel Bead",
                "Low-res legend.",
                "Blocky on the outside, crisp on the sting. Respawns at the nearest flower.",
                new Color(0.43f, 0.93f, 0.50f)),
            new BeeKind("stencil", "Stencil Bee",
                "Paint inside the lines.",
                "Then ignores the lines. Art is pain; pain is art.",
                new Color(0.57f, 0.59f, 0.67f)),
            new BeeKind("alley", "Alley Scout",
                "Shortcut specialist.",
                "Knows every dumpster flower. Tips in mystery.",
                new Color(0.43f, 0.40f, 0.48f)),
            new BeeKind("rooftop", "Rooftop Perch",
                "Better view.",
                "Elevator optional. Attitude penthouse. Pigeons jealous.",
                new Color(0.48f, 0.55f, 0.72f)),
        };

        static int[] _counts;
        static int[] _upgrades;
        static bool _ready;

        public static int Kinds => Roster.Length;
        public static int AlbumSlots => Kinds * Finishes;
        public static int Found => CountFound();
        public static int Visitors => CountAll();
        // True after a bird is uncovered in a stage. An album seeded for screenshots stays false.
        public static bool Collected => ReadCollected();
        // Albums that already had bees when this stamp shipped. Those players already know the hive.
        public static bool LegacyAdopted => PlayerPrefs.GetInt(PrefLegacy, 0) != 0;

        public static int SlotOf(int kind, BeeFinish finish) => kind * Finishes + (int)finish;
        public static int KindOfSlot(int slot) => slot / Finishes;
        public static BeeFinish FinishOfSlot(int slot) => (BeeFinish)(slot % Finishes);

        // Base honey a finish is worth in the badger contest. Foil is Holo.
        // Regular 2, foil 3, Inverse Rainbow 5. Yard tiles are not a finish.
        // Card upgrades add on top (see HoneyOfSlot); this is the floor only.
        public static int HoneyOfFinish(BeeFinish finish)
        {
            if (finish == BeeFinish.Holo) return 3;
            if (finish == BeeFinish.InverseRainbow) return 5;
            return 2;
        }

        // Build 64: coin upgrades raise honey. Caps by rarity — Normal 1, Holo 2, Inverse 3.
        public const int UpgradeCost = 1000;

        public static int MaxUpgrades(BeeFinish finish)
        {
            if (finish == BeeFinish.InverseRainbow) return 3;
            if (finish == BeeFinish.Holo) return 2;
            return 1;
        }

        public static int UpgradeOfSlot(int slot)
        {
            Warm();
            if ((uint)slot >= (uint)_upgrades.Length) return 0;
            int n = _upgrades[slot];
            int cap = MaxUpgrades(FinishOfSlot(slot));
            return n > cap ? cap : n;
        }

        public static int UpgradeOf(int kind, BeeFinish finish) =>
            UpgradeOfSlot(SlotOf(kind, finish));

        // One comb per upgrade, on top of the rarity floor. Caps stay 1 / 2 / 3,
        // so a maxed card is normal 3, foil 5, inverse 8.
        public static int HoneyAfterUpgrades(BeeFinish finish, int upgrades)
        {
            int cap = MaxUpgrades(finish);
            if (upgrades < 0) upgrades = 0;
            if (upgrades > cap) upgrades = cap;
            return HoneyOfFinish(finish) + upgrades;
        }

        // Live honey for album + badger: base finish value + purchased upgrades.
        public static int HoneyOfSlot(int slot)
        {
            Warm();
            return HoneyAfterUpgrades(FinishOfSlot(slot), UpgradeOfSlot(slot));
        }

        public static int HoneyOf(int kind, BeeFinish finish) =>
            HoneyOfSlot(SlotOf(kind, finish));

        public static bool UpgradeRoom(int slot)
        {
            Warm();
            if ((uint)slot >= (uint)AlbumSlots) return false;
            if (CountOfSlot(slot) <= 0) return false;
            return UpgradeOfSlot(slot) < MaxUpgrades(FinishOfSlot(slot));
        }

        // Upgrade UI + tutor wait for the first honey-badger encounter (coach stamp).
        public static bool UpgradesUnlocked =>
            BadgerSchedule.Enabled && BadgerCopy.CoachDone();

        public static bool CanUpgrade(int slot) =>
            UpgradesUnlocked && UpgradeRoom(slot) && (FreeUpgradeAvailable || Purse.Coins >= UpgradeCost);

        // The first upgrade a player ever takes costs nothing, once. A player who already
        // bought an upgrade before this shipped does not get one back.
        public static bool FreeUpgradeAvailable
        {
            get
            {
                Warm();
                if (PlayerPrefs.GetInt(PrefFreeUpgrade, 0) != 0) return false;
                for (int i = 0; i < _upgrades.Length; i++)
                    if (_upgrades[i] > 0) return false;
                return true;
            }
        }

        // Spends UpgradeCost and bumps the slot. The first upgrade ever is free.
        // False if maxed or broke.
        public static bool TryUpgrade(int slot)
        {
            if (!UpgradesUnlocked || !UpgradeRoom(slot)) return false;
            if (FreeUpgradeAvailable)
            {
                PlayerPrefs.SetInt(PrefFreeUpgrade, 1);
            }
            else if (!Purse.TrySpend(UpgradeCost)) return false;
            _upgrades[slot] = UpgradeOfSlot(slot) + 1;
            SaveUpgrades();
            return true;
        }

        // "H2" / "H3" / … Live label includes upgrades for the owned slot when known.
        public static string HoneyLabel(BeeFinish finish)
        {
            return "H" + HoneyOfFinish(finish);
        }

        public static string HoneyLabelOfSlot(int slot) => "H" + HoneyOfSlot(slot);

        static string[][] _honeyChips;

        // Legacy text-chip helper. Album inspect draws honeycomb tiles via
        // CardText.DrawHoneyRow + HoneyOfSlot instead — no empty placeholders.
        public static string[] HoneyChips(BeeFinish finish)
        {
            if (!BadgerSchedule.Enabled) return null;
            if (_honeyChips == null)
            {
                _honeyChips = new string[Finishes][];
                for (int f = 0; f < Finishes; f++)
                    _honeyChips[f] = new[] { HoneyLabel((BeeFinish)f) };
            }
            int ix = (int)finish;
            if ((uint)ix >= (uint)Finishes) return null;
            return _honeyChips[ix];
        }

        /// <summary>Total owned copies of a kind across all finishes.</summary>
        public static int CountOf(int kind)
        {
            Warm();
            if ((uint)kind >= (uint)Kinds) return 0;
            int n = 0;
            int baseIx = kind * Finishes;
            for (int f = 0; f < Finishes; f++)
                n += _counts[baseIx + f];
            return n;
        }

        public static int CountOf(int kind, BeeFinish finish)
        {
            Warm();
            int ix = SlotOf(kind, finish);
            if ((uint)ix >= (uint)_counts.Length) return 0;
            return _counts[ix];
        }

        public static int CountOfSlot(int slot)
        {
            Warm();
            if ((uint)slot >= (uint)_counts.Length) return 0;
            return _counts[slot];
        }

        public static BeeVisit TakeVisitor()
        {
            var visit = AddVisitor();
            NoteCollected();
            return visit;
        }

        // Badger win bee. Strong finishes only; garden clears keep TakeVisitor.
        // Pick order (Phase 5 / Brandon): (1) Inverse Rainbow of a kind not
        // yet owned as that finish (album holes / CountOf(kind)==0 first),
        // else (2) foil (BeeFinish.Holo) the same way, else (3) a duplicate
        // Inverse Rainbow of any kind. Foil is Holo in the album enums.
        // Grant / save / BeeVisit fields share GrantVisitorAt with TakeVisitor.
        public static BeeVisit TakeBossVisitor()
        {
            Warm();
            int kind;
            BeeFinish finish;
            if (TryPickKindMissing(BeeFinish.InverseRainbow, out kind))
                finish = BeeFinish.InverseRainbow;
            else if (TryPickKindMissing(BeeFinish.Holo, out kind))
                finish = BeeFinish.Holo;
            else
            {
                kind = Random.Range(0, Kinds);
                finish = BeeFinish.InverseRainbow;
            }
            var visit = GrantVisitorAt(kind, finish);
            NoteCollected();
            return visit;
        }

        // Fills the album for a screenshot. Does not count as a bee the player found.
        public static BeeVisit GrantVisitor()
        {
            bool seeded = PlayerPrefs.GetInt(PrefCollected, 0) == 0
                && PlayerPrefs.GetInt(PrefMigrated, 0) == 0
                && CountFound() == 0;
            var visit = AddVisitor();
            if (!seeded) return visit;
            PlayerPrefs.SetInt(PrefMigrated, 1);
            PlayerPrefs.Save();
            return visit;
        }

        static BeeVisit AddVisitor()
        {
            Warm();
            ChooseNewestFirst(_counts, Kinds, PickFinish(), Random.Range, out int kind, out BeeFinish finish);
            return GrantVisitorAt(kind, finish);
        }

        // Reward preference. The finish roll keeps its weights. Then, in order:
        // (1) a bee the player has no card of yet (any finish) gets the rolled finish,
        // (2) a bee that lacks the rolled finish,
        // (3) a bee that lacks another finish (the roll moves to a finish still missing),
        // (4) only when every bee has every finish, a plain duplicate of the roll.
        // range(min, max) is an exclusive-max int roll. counts is kind-major, Finishes per kind.
        public static void ChooseNewestFirst(int[] counts, int kinds, BeeFinish rolled,
            System.Func<int, int, int> range, out int kind, out BeeFinish finish)
        {
            finish = rolled;
            kind = 0;
            int holes = 0;
            for (int k = 0; k < kinds; k++)
                if (KindTotal(counts, k) == 0) holes++;
            if (holes > 0)
            {
                kind = NthKind(counts, kinds, range(0, holes), -1);
                return;
            }
            int miss = 0;
            for (int k = 0; k < kinds; k++)
                if (counts[k * Finishes + (int)rolled] == 0) miss++;
            if (miss > 0)
            {
                kind = NthKind(counts, kinds, range(0, miss), (int)rolled);
                return;
            }
            // Rolled finish is owned for every bee. Move to a finish that still has a gap.
            int bestMiss = 0;
            for (int f = 0; f < Finishes; f++)
            {
                int m = 0;
                for (int k = 0; k < kinds; k++)
                    if (counts[k * Finishes + f] == 0) m++;
                if (m > 0) bestMiss++;
            }
            if (bestMiss > 0)
            {
                int pickF = range(0, bestMiss);
                for (int f = 0; f < Finishes; f++)
                {
                    int m = 0;
                    for (int k = 0; k < kinds; k++)
                        if (counts[k * Finishes + f] == 0) m++;
                    if (m == 0) continue;
                    if (pickF-- > 0) continue;
                    finish = (BeeFinish)f;
                    kind = NthKind(counts, kinds, range(0, m), f);
                    return;
                }
            }
            kind = range(0, kinds);
        }

        static int KindTotal(int[] counts, int k)
        {
            int n = 0;
            for (int f = 0; f < Finishes; f++) n += counts[k * Finishes + f];
            return n;
        }

        // nth kind with no copies at all (finish -1) or none of this finish.
        static int NthKind(int[] counts, int kinds, int nth, int finish)
        {
            for (int k = 0; k < kinds; k++)
            {
                bool gap = finish < 0 ? KindTotal(counts, k) == 0 : counts[k * Finishes + finish] == 0;
                if (!gap) continue;
                if (nth == 0) return k;
                nth--;
            }
            return 0;
        }

        // Shared grant / save / BeeVisit reveal fields for TakeVisitor,
        // TakeBossVisitor, and GrantVisitor.
        static BeeVisit GrantVisitorAt(int kind, BeeFinish finish)
        {
            if ((uint)kind >= (uint)Kinds) kind = 0;
            int ix = SlotOf(kind, finish);
            bool fresh = _counts[ix] == 0;
            _counts[ix]++;
            Save();
            return new BeeVisit
            {
                Kind = Roster[kind],
                Finish = finish,
                Fresh = fresh,
                Count = _counts[ix],
                Slot = ix,
            };
        }

        // Prefer a fully unowned kind (CountOf==0), else any kind still
        // missing this finish. Uniform among ties. False when every kind
        // already has at least one copy of the finish.
        static bool TryPickKindMissing(BeeFinish finish, out int kind)
        {
            int holes = 0;
            for (int k = 0; k < Kinds; k++)
                if (CountOf(k) == 0) holes++;
            if (holes > 0)
            {
                int skip = Random.Range(0, holes);
                for (int k = 0; k < Kinds; k++)
                {
                    if (CountOf(k) != 0) continue;
                    if (skip == 0)
                    {
                        kind = k;
                        return true;
                    }
                    skip--;
                }
            }

            int miss = 0;
            for (int k = 0; k < Kinds; k++)
                if (CountOf(k, finish) == 0) miss++;
            if (miss == 0)
            {
                kind = 0;
                return false;
            }
            int skip2 = Random.Range(0, miss);
            for (int k = 0; k < Kinds; k++)
            {
                if (CountOf(k, finish) != 0) continue;
                if (skip2 == 0)
                {
                    kind = k;
                    return true;
                }
                skip2--;
            }
            kind = 0;
            return false;
        }

        static void NoteCollected()
        {
            if (PlayerPrefs.GetInt(PrefCollected, 0) != 0) return;
            PlayerPrefs.SetInt(PrefCollected, 1);
            PlayerPrefs.SetInt(PrefMigrated, 1);
            PlayerPrefs.Save();
        }

        static bool ReadCollected()
        {
            if (PlayerPrefs.GetInt(PrefCollected, 0) != 0) return true;
            if (PlayerPrefs.GetInt(PrefMigrated, 0) != 0) return false;
            // One read: a filled album from before the stamp was earned in play.
            bool legacy = CountFound() > 0;
            PlayerPrefs.SetInt(PrefMigrated, 1);
            if (legacy)
            {
                PlayerPrefs.SetInt(PrefCollected, 1);
                PlayerPrefs.SetInt(PrefLegacy, 1);
            }
            PlayerPrefs.Save();
            return legacy;
        }

        static BeeFinish PickFinish()
        {
            // Mostly Normal, uncommon Holo, rare InverseRainbow.
            float roll = Random.value;
            if (roll < 0.78f) return BeeFinish.Normal;
            if (roll < 0.95f) return BeeFinish.Holo;
            return BeeFinish.InverseRainbow;
        }

        // Moth Guest is a rare kind. Every other kind shares one weight.
        public static int KindWeight(int kind)
        {
            if ((uint)kind >= (uint)Kinds) return 0;
            return Roster[kind].Id == "moth" ? 1 : 8;
        }

        public static bool IsRareKind(int kind) => KindWeight(kind) == 1;

        // roll is in [0, WeightSum). holesOnly skips kinds the album already has.
        public static int KindAtWeight(int roll, bool holesOnly)
        {
            if (roll < 0) roll = 0;
            Warm();
            for (int k = 0; k < Kinds; k++)
            {
                if (holesOnly && CountOf(k) != 0) continue;
                int w = KindWeight(k);
                if (roll < w) return k;
                roll -= w;
            }
            return 0;
        }

        public static int WeightSum(bool holesOnly)
        {
            Warm();
            int n = 0;
            for (int k = 0; k < Kinds; k++)
            {
                if (holesOnly && CountOf(k) != 0) continue;
                n += KindWeight(k);
            }
            return n;
        }

        static int PickKind()
        {
            // Prefer kinds with no copies of any finish (album holes).
            int holes = 0;
            for (int k = 0; k < Kinds; k++)
                if (CountOf(k) == 0) holes++;
            bool holePick = holes > 0 && Random.value < 0.74f;
            int sum = WeightSum(holePick);
            if (sum <= 0) return Random.Range(0, Mathf.Max(1, Kinds));
            return KindAtWeight(Random.Range(0, sum), holePick);
        }

        static int CountFound()
        {
            Warm();
            int n = 0;
            for (int i = 0; i < _counts.Length; i++)
                if (_counts[i] > 0) n++;
            return n;
        }

        static int CountAll()
        {
            Warm();
            int n = 0;
            for (int i = 0; i < _counts.Length; i++) n += _counts[i];
            return n;
        }

        static void Warm()
        {
            if (_ready && _counts != null && _counts.Length == AlbumSlots
                && _upgrades != null && _upgrades.Length == AlbumSlots) return;
            _counts = new int[AlbumSlots];
            _upgrades = new int[AlbumSlots];
            _ready = true;

            var raw = PlayerPrefs.GetString(Pref, "");
            if (!string.IsNullOrEmpty(raw))
            {
                LoadFlat(raw);
                LoadUpgrades();
                return;
            }

            // Migrate v1 kind-only counts into Normal finish slots.
            var v1 = PlayerPrefs.GetString(PrefV1, "");
            if (string.IsNullOrEmpty(v1)) return;
            var parts = v1.Split(Pair);
            for (int p = 0; p < parts.Length; p++)
            {
                var bit = parts[p];
                int cut = bit.IndexOf(Kv);
                if (cut <= 0) continue;
                var id = bit.Substring(0, cut);
                if (!int.TryParse(bit.Substring(cut + 1), out int n) || n <= 0) continue;
                int kind = IndexOf(id);
                if (kind >= 0) _counts[SlotOf(kind, BeeFinish.Normal)] = n;
            }
            Save();
            LoadUpgrades();
        }

        // v2 format: id|finish:count  (finish is 0/1/2); also accepts legacy id:count as Normal.
        static void LoadFlat(string raw)
        {
            var parts = raw.Split(Pair);
            for (int p = 0; p < parts.Length; p++)
            {
                var bit = parts[p];
                int cut = bit.IndexOf(Kv);
                if (cut <= 0) continue;
                var key = bit.Substring(0, cut);
                if (!int.TryParse(bit.Substring(cut + 1), out int n) || n <= 0) continue;

                int kind;
                BeeFinish finish = BeeFinish.Normal;
                int bar = key.IndexOf('|');
                if (bar > 0)
                {
                    kind = IndexOf(key.Substring(0, bar));
                    if (int.TryParse(key.Substring(bar + 1), out int f) && f >= 0 && f < Finishes)
                        finish = (BeeFinish)f;
                }
                else
                {
                    kind = IndexOf(key);
                }
                if (kind >= 0) _counts[SlotOf(kind, finish)] = n;
            }
        }

        // Card art only knows the kind id (CardCritter). None for unknown ids.
        public static BeeAccessory AccessoryOf(string id, out Color tint)
        {
            tint = Color.white;
            int k = IndexOf(id);
            if (k < 0) return BeeAccessory.None;
            if (Roster[k].AccessoryTint.a > 0f) tint = Roster[k].AccessoryTint;
            return Roster[k].Accessory;
        }

        static int IndexOf(string id)
        {
            for (int i = 0; i < Roster.Length; i++)
                if (Roster[i].Id == id) return i;
            return -1;
        }

        static void Save()
        {
            var sb = new System.Text.StringBuilder();
            for (int kind = 0; kind < Kinds; kind++)
            {
                for (int f = 0; f < Finishes; f++)
                {
                    int n = _counts[SlotOf(kind, (BeeFinish)f)];
                    if (n <= 0) continue;
                    if (sb.Length > 0) sb.Append(Pair);
                    sb.Append(Roster[kind].Id).Append('|').Append(f).Append(Kv).Append(n);
                }
            }
            PlayerPrefs.SetString(Pref, sb.ToString());
            PlayerPrefs.Save();
        }

        // Same id|finish:n shape as counts. Missing keys stay 0.
        static void LoadUpgrades()
        {
            if (_upgrades == null || _upgrades.Length != AlbumSlots)
                _upgrades = new int[AlbumSlots];
            for (int i = 0; i < _upgrades.Length; i++) _upgrades[i] = 0;
            var raw = PlayerPrefs.GetString(PrefUpgrades, "");
            if (string.IsNullOrEmpty(raw)) return;
            var parts = raw.Split(Pair);
            for (int p = 0; p < parts.Length; p++)
            {
                var bit = parts[p];
                int cut = bit.IndexOf(Kv);
                if (cut <= 0) continue;
                var key = bit.Substring(0, cut);
                if (!int.TryParse(bit.Substring(cut + 1), out int n) || n <= 0) continue;
                int kind;
                BeeFinish finish = BeeFinish.Normal;
                int bar = key.IndexOf('|');
                if (bar > 0)
                {
                    kind = IndexOf(key.Substring(0, bar));
                    if (int.TryParse(key.Substring(bar + 1), out int f) && f >= 0 && f < Finishes)
                        finish = (BeeFinish)f;
                }
                else kind = IndexOf(key);
                if (kind < 0) continue;
                int slot = SlotOf(kind, finish);
                int cap = MaxUpgrades(finish);
                _upgrades[slot] = n > cap ? cap : n;
            }
        }

        static void SaveUpgrades()
        {
            if (_upgrades == null) return;
            var sb = new System.Text.StringBuilder();
            for (int kind = 0; kind < Kinds; kind++)
            {
                for (int f = 0; f < Finishes; f++)
                {
                    int slot = SlotOf(kind, (BeeFinish)f);
                    int n = _upgrades[slot];
                    if (n <= 0) continue;
                    int cap = MaxUpgrades((BeeFinish)f);
                    if (n > cap) n = cap;
                    if (sb.Length > 0) sb.Append(Pair);
                    sb.Append(Roster[kind].Id).Append('|').Append(f).Append(Kv).Append(n);
                }
            }
            PlayerPrefs.SetString(PrefUpgrades, sb.ToString());
            PlayerPrefs.Save();
        }
    }
}