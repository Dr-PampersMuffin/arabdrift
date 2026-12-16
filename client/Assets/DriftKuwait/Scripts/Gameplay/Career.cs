using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The career: events per district, each with a goal, three star targets and a reward. Stars unlock the next events
    /// (and later districts). Saved locally; the server validates results once online competition arrives.
    public static class Career
    {
        public enum Kind { FreeRoam, Score, Zone, Chain, Escape, Run, Delivery, Sprint, Circuit, SpeedTrap, Smash, Tafheet, Activity, Finale }

        public class EventDef
        {
            public string id, district, titleAr, goalAr, howAr;
            public Kind kind;
            public float seconds;              // time limit (0 = none)
            public long[] stars;               // score for 1, 2, 3 stars (Escape: seconds, lower is better)
            public int cash, rep;              // reward for the first time at each star level
            public int needStars;              // career stars needed to unlock
            public Vector3 spawn; public float yaw;
            public Vector3 zone; public float zoneRadius;
            public Vector2 mapPos;             // 0..1 on the district map
            public int chapter = 1;            // story chapter that opens it
            public string carId;               // repair jobs: the customer's car you drive (null = your own)
            public Vector3 dest;               // repair jobs: where the customer waits
            public string clientAr;            // repair jobs: who the car belongs to
            public int police;                 // police missions: 0 plain escape, 1 roadblocks, 2 full manhunt, 3 delivery under chase
            public int difficulty = 1;         // police missions: 0 easy, 1 normal, 2 hard
            public int startHeat = 1;
            public string route;               // races: RaceRoutes id
            public int laps = 1, traps = 5;    // circuits: laps; speed traps: cameras
            public string[] rivalCars;         // races: the three cars on the grid
            public float width = 14f;          // races: road width (arch size, lanes)
            public bool knockout;              // circuits: last place is out at the end of each lap
            public bool night;                 // played at night
            public int sky = -1;               // an Atmosphere.Preset for this round (-1: day, or night above)
            public int weather = -1;           // a WeatherSystem.State for this round; -1: usually clear, sometimes not
            public int arena;                  // tafheet: 0 the Salwa street, 1 a ring (zone = centre, zoneRadius = radius)
            public string activity;            // Activity rounds: "convoy" or "hunt" (the desert activities, played as a round)
            public string stageAr;             // the story destination this round belongs to (مدينة الكويت، سلوى، ...)
        }

        public static readonly List<EventDef> Events = new List<EventDef>
        {
            new EventDef { id = "salwa_free", district = "salwa", kind = Kind.FreeRoam, titleAr = "تقحيص حر", goalAr = "سوق براحتك وتعلّم على السيارة",
                howAr = "ماكو وقت ولا نجوم. تدرّب على الهاندبريك وعكس السكّان.", spawn = new Vector3(-3f, 0.6f, -140f), mapPos = new Vector2(0.5f, 0.68f) },
            new EventDef { id = "salwa_first", district = "salwa", kind = Kind.Score, titleAr = "أول تقحيص", goalAr = "جمّع نقاط تقحيص خلال دقيقة",
                howAr = "اسحب الهاندبريك عشان تبدأ التقحيص، وعاكس السكّان مع البانزين عشان تكمل.", seconds = 60f, stars = new long[] { 600, 2000, 4500 },
                cash = 1500, rep = 20, spawn = new Vector3(-3f, 0.6f, -390f), mapPos = new Vector2(0.5f, 0.92f) },
            // ===== Chapter 1, الكويت: الصقّار's first nights. Kuwait City, Salwa, Rumaithiya, the Empty Quarter, then the finale.
            new EventDef { id = "kc_towers", district = "salwa", kind = Kind.Tafheet, arena = 1, stageAr = "مدينة الكويت", titleAr = "ليلة الأبراج",
                goalAr = "فحّط بساحة الأبراج قدام الربع .. والصقّار يطالع",
                howAr = "ساحة أبراج الكويت بالليل، والسيارات مصفوفة حولها. لف داخل الدائرة وسوّ حركات. كل ما قربت من الجمهور زادت النقاط.",
                seconds = 90f, stars = new long[] { 1500, 6000, 15000 }, cash = 2500, rep = 25, night = true,
                zone = new Vector3(240f, 0f, 1392f), zoneRadius = 36f, spawn = new Vector3(240f, 0.6f, 1368f), yaw = 0f, mapPos = new Vector2(0.62f, 0.12f) },
            new EventDef { id = "salwa_street", district = "salwa", kind = Kind.Tafheet, weather = 2, stageAr = "سلوى", titleAr = "ليلة الشارع", goalAr = "فحّط قدام الجمهور: سوّ حركات وكوّن كومبو",
                howAr = "دوس للآخر، وبالهاندبريك سوّ تنطيل وعكسيات وتعقيد. كل حركة مختلفة تكبّر الكومبو، وكل ما قربت من الجمهور زادت النقاط. صدمة وحدة تضيّع الكومبو.",
                seconds = 90f, stars = new long[] { 1500, 6000, 15000 }, cash = 2500, rep = 25, spawn = new Vector3(0f, 0.6f, 470f), yaw = 0f, night = true,
                mapPos = new Vector2(0.5f, 0.5f) },
            new EventDef { id = "salwa_dallah", district = "salwa", kind = Kind.Zone, stageAr = "سلوى", titleAr = "دوّار الدلّة", goalAr = "قحّص حول دوّار الدلّة",
                howAr = "النقاط تنحسب بس داخل الدائرة حول الدوّار. لف عليه وخل الزاوية كبيرة.", seconds = 75f, stars = new long[] { 1200, 3500, 7000 },
                cash = 2500, rep = 35, needStars = 0, spawn = new Vector3(-4f, 0.6f, -70f), zone = new Vector3(0f, 0f, 0f), zoneRadius = 38f, mapPos = new Vector2(0.5f, 0.5f) },
            new EventDef { id = "salwa_chain", district = "salwa", kind = Kind.Chain, titleAr = "السلسلة الطويلة", goalAr = "أطول سلسلة تقحيص بدون ما توقف",
                howAr = "تنحسب أكبر سلسلة وحدة. لا تخلي السيارة تعتدل ولا تصدم.", seconds = 90f, stars = new long[] { 1200, 3500, 7000 },
                cash = 3000, rep = 45, needStars = 3, spawn = new Vector3(3f, 0.6f, 380f), yaw = 180f, mapPos = new Vector2(0.5f, 0.1f) },
            new EventDef { id = "salwa_block5", district = "salwa", kind = Kind.Score, titleAr = "شارع قطعة ٥", goalAr = "أكبر رصيد نقاط خلال دقيقة ونص",
                howAr = "الشارع الطويل والدوّار الصغير. قرّب من الجدران عشان نقاط الاقتراب.", seconds = 90f, stars = new long[] { 3000, 8000, 15000 },
                cash = 4000, rep = 60, needStars = 5, spawn = new Vector3(-150f, 0.6f, -240f), yaw = 90f, zone = new Vector3(0f, 0f, -240f), mapPos = new Vector2(0.18f, 0.78f) },
            new EventDef { id = "salwa_escape", district = "salwa", kind = Kind.Escape, titleAr = "هروب من الدورية", goalAr = "اهرب من الدورية بأسرع وقت",
                howAr = "الدورية وراك من البداية. ابتعد عنها لين تفقدك. لو وقفت جنبها تنحجز السيارة.", seconds = 150f, stars = new long[] { 150, 80, 45 },
                cash = 5000, rep = 80, needStars = 7, spawn = new Vector3(3f, 0.6f, 200f), yaw = 180f, mapPos = new Vector2(0.82f, 0.3f) },
            // Need for Speed style: race the crew out of Salwa down the desert highway to the camp, lose the patrol on the way.
            new EventDef { id = "salwa_desert_run", district = "salwa", kind = Kind.Run, titleAr = "سباق البر", goalAr = "اسبق الربع للمخيم واهرب من الدورية",
                howAr = "اطلع من سلوى جنوب للبر. اسبقهم للمخيم، ولو لحقتك الدورية لا توقف.", seconds = 210f, stars = new long[] { 1, 2, 3 },
                cash = 6000, rep = 90, needStars = 2, spawn = new Vector3(2f, 0.6f, -392f), yaw = 180f, mapPos = new Vector2(0.5f, 0.98f) },

            // The new maps. Each stage takes you somewhere new: the corniche, the suburb, the farms.
            new EventDef { id = "gulf_sprint", district = "salwa", kind = Kind.Sprint, titleAr = "سباق شارع الخليج", goalAr = "اسبق الربع لآخر شارع الخليج",
                howAr = "أول مرة على شارع الخليج. ثلاث سيارات وأنت .. من الدوّار شرق لين آخر الشارع. خذ المنعطفات من الداخل ودوس بالخطوط الطويلة.",
                seconds = 0f, stars = new long[] { 1, 2, 3 }, cash = 7000, rep = 90, needStars = 2, route = "gulf_east", width = 19f,
                rivalCars = new[] { "faris", "ghazal", "wanait" }, spawn = new Vector3(4f, 0.6f, 1150f), yaw = 90f, mapPos = new Vector2(0.6f, 0.4f) },
            new EventDef { id = "gulf_traps", district = "salwa", kind = Kind.SpeedTrap, titleAr = "كاميرات الخليج", goalAr = "مر على خمس كاميرات رادار بأعلى سرعة",
                howAr = "الشرطة حطت كاميرات على شارع الخليج. كل كاميرا تصوّر سرعتك .. مجموع السرعات هو نتيجتك. دوس!",
                seconds = 150f, stars = new long[] { 650, 800, 900 }, cash = 6500, rep = 80, needStars = 3, route = "gulf_full", width = 19f, traps = 5,
                spawn = new Vector3(-1140f, 0.6f, 1108f), yaw = 80f, mapPos = new Vector2(0.62f, 0.42f) },
            new EventDef { id = "rum_circuit", district = "salwa", kind = Kind.Circuit, stageAr = "الرميثية", titleAr = "حلبة الرميثية", goalAr = "لفّتين على شوارع الرميثية .. وخلك الأول",
                howAr = "الرميثية: شوارع ضيقة وزوايا قايمة. لفّتين حول الديرة ضد ثلاث سيارات. قحّص بالزوايا بس لا تصدم الجدران.",
                seconds = 0f, stars = new long[] { 1, 2, 3 }, cash = 8000, rep = 100, route = "suburb_loop", laps = 2, width = 9f,
                rivalCars = new[] { "shaheen", "faris", "ghazal" }, spawn = new Vector3(1262f, 0.6f, 20f), yaw = 0f, mapPos = new Vector2(0.7f, 0.5f) },
            new EventDef { id = "rum_sail", district = "salwa", kind = Kind.Zone, stageAr = "الرميثية", titleAr = "دوّار الشراع", goalAr = "قحّص حول دوّار الشراع بالرميثية",
                howAr = "أكبر دوّار بالمنطقة، والنصب بنصّه مثل أشرعة البوم. النقاط تنحسب بس داخل الدائرة.",
                seconds = 75f, stars = new long[] { 1600, 4200, 8000 }, cash = 7000, rep = 90, zone = new Vector3(1560f, 0f, 0f), zoneRadius = 38f,
                spawn = new Vector3(1556f, 0.6f, -72f), yaw = 0f, mapPos = new Vector2(0.7f, 0.52f) },
            new EventDef { id = "farm_rally", district = "salwa", kind = Kind.Circuit, chapter = 2, titleAr = "رالي المزارع", goalAr = "لفّة كاملة على طرق الحصى حول المزارع .. وخلك الأول",
                howAr = "حصى وغبار وجمال على الطريق. لفّة وحدة حول المزارع ضد ثلاث سيارات. الحصى يزلّق .. ادخل المنعطف بدري.",
                seconds = 0f, stars = new long[] { 1, 2, 3 }, cash = 9000, rep = 110, route = "farms_loop", laps = 1, width = 11f,
                rivalCars = new[] { "wanait", "faris", "shaheen" }, spawn = new Vector3(-1370f, 0.6f, -60f), yaw = 0f, mapPos = new Vector2(0.3f, 0.55f) },

            new EventDef { id = "gulf_night", district = "salwa", kind = Kind.Escape, police = 0, difficulty = 1, startHeat = 2, night = true, weather = 3, stageAr = "سلوى", titleAr = "ليل الخليج",
                goalAr = "الدورية شافتك على شارع الخليج بالليل .. اهرب", howAr = "الساعة ٢ الفجر، والشارع فاضي إلا منك والدورية. الشارع طويل وسريع .. استغل الخطوط الطويلة وضيّعهم.",
                seconds = 150f, stars = new long[] { 130, 90, 60 }, cash = 7500, rep = 100, needStars = 0, spawn = new Vector3(-700f, 0.6f, 1170f), yaw = 90f, mapPos = new Vector2(0.62f, 0.38f) },
            new EventDef { id = "rum_knockout", district = "salwa", kind = Kind.Circuit, knockout = true, weather = 2, stageAr = "الرميثية", titleAr = "الإقصاء", goalAr = "ثلاث لفّات .. الأخير بكل لفّة يطلع",
                howAr = "كل ما تخلص لفّة، اللي بالمركز الأخير يطلع من السباق. آخر لفّة: إنت وواحد بس. لا تكون الأخير ولا مرّة.",
                seconds = 0f, stars = new long[] { 1, 2, 3 }, cash = 10000, rep = 120, route = "suburb_loop", laps = 3, width = 9f, difficulty = 2,
                rivalCars = new[] { "abusitta", "shaheen", "faris" }, spawn = new Vector3(1262f, 0.6f, 20f), yaw = 0f, mapPos = new Vector2(0.71f, 0.49f) },

            // The Empty Quarter: out to the dunes with the crew, the sand circle, the hunt; then the finale to الصقّار's camp
            new EventDef { id = "rq_convoy", district = "salwa", kind = Kind.Activity, activity = "convoy", stageAr = "الربع الخالي", titleAr = "القافلة",
                goalAr = "اطلع مع الربع للبر .. خلك وراهم لين المخيم", howAr = "الربع طالعين البر بسياراتهم. خلّك قريب منهم طول الطريق، ولو بعدت عنهم ثمان ثواني ضاعت القافلة.",
                stars = new long[] { 1, 2, 3 }, cash = 4000, rep = 40, spawn = new Vector3(3f, 0.6f, -392f), yaw = 180f, mapPos = new Vector2(0.5f, 0.9f) },
            new EventDef { id = "rq_ring", district = "salwa", kind = Kind.Tafheet, arena = 1, sky = 1, stageAr = "الربع الخالي", titleAr = "دوّاسة البر",
                goalAr = "تفحيط بالرمل وسط الربع .. سوّ حركات وكوّن كومبو", howAr = "الربع صفّوا سياراتهم دايرة بالرمل وقت الغروب. الرمل يزلّق أكثر من الإسفلت .. التعقيد أسهل والتنطيل أصعب.",
                seconds = 90f, stars = new long[] { 2000, 7000, 16000 }, cash = 4500, rep = 45, zone = new Vector3(-80f, 0f, -1610f), zoneRadius = 38f,
                spawn = new Vector3(-94f, 0.6f, -1610f), yaw = 90f, mapPos = new Vector2(0.45f, 0.95f) },
            new EventDef { id = "rq_hunt", district = "salwa", kind = Kind.Activity, activity = "hunt", stageAr = "الربع الخالي", titleAr = "المقناص",
                goalAr = "صيد الطيور من ورا السفاري", howAr = "بو نبيل يسوق السفاري على طريق البر وإنت ورا بالشوزن. اسحب عشان تحرّك النيشان وارفع إصبعك عشان ترمي. خمس طلقات.",
                stars = new long[] { 5, 10, 16 }, cash = 4500, rep = 45, spawn = new Vector3(3f, 0.6f, -392f), yaw = 180f, mapPos = new Vector2(0.52f, 0.93f) },
            new EventDef { id = "rq_finale", district = "salwa", kind = Kind.Finale, night = true, stageAr = "الخاتمة", titleAr = "الطريق لمخيم الصقّار",
                goalAr = "من دوّار سلوى لمخيم الصقّار بالبر .. أول واحد يوصل ياخذ الدعوة",
                howAr = "سباق ضد الربع من سلوى للمخيم. على الطريق: بوابات تفحيط وتعقيد، بالونات تفقعها بإصبعك، والدورية بالنص. كل بوابة تملي النيترو، وكل بالونة تنقص من وقتك.",
                seconds = 0f, stars = new long[] { 1, 2, 3 }, cash = 15000, rep = 200, spawn = new Vector3(2f, 0.6f, -60f), yaw = 180f, mapPos = new Vector2(0.5f, 0.99f) },
            new EventDef { id = "farm_smash", district = "salwa", kind = Kind.Smash, chapter = 2, titleAr = "تكسير بالمزارع", goalAr = "كسّر صناديق التمر على طريق الحصى قبل لا يخلص الوقت",
                howAr = "المزارع حطوا صناديق تمر وبراميل على الطريق. كل وحدة تكسرها نقطة .. وتقدر تقحّص فيها. لفّة كاملة قبل الوقت.",
                seconds = 150f, stars = new long[] { 25, 45, 65 }, cash = 8500, rep = 100, route = "farms_loop", width = 11f,
                spawn = new Vector3(-1370f, 0.6f, -60f), yaw = 0f, mapPos = new Vector2(0.29f, 0.56f) },

            // Chapter 2, the workshop's own work: deliver repaired customer cars across Salwa, on time and without a scratch.
            // Result = the car's condition in % on arrival (0 = late). Stars at 60 / 80 / 95 %.
            new EventDef { id = "salwa_job_taxi", district = "salwa", kind = Kind.Delivery, chapter = 2, titleAr = "تاكسي بو فهد", clientAr = "بو فهد",
                goalAr = "وصّل التاكسي لبو فهد .. اتبع السهم الأخضر للعمود الأخضر", howAr = "بو فهد ينطر سيارته. لا تصدم ولا تتأخر... الزبون يبي سيارته مثل ما سلّمها.",
                seconds = 60f, stars = new long[] { 60, 80, 95 }, cash = 5000, rep = 50, carId = "tr_taxi",
                spawn = new Vector3(-95f, 0.6f, -120f), yaw = 0f, dest = new Vector3(90f, 0f, 160f), mapPos = new Vector2(0.5f, 0.68f) },
            new EventDef { id = "salwa_job_pickup", district = "salwa", kind = Kind.Delivery, chapter = 2, titleAr = "ونيت أبو صالح", clientAr = "أبو صالح",
                goalAr = "رجّع الونيت لأبو صالح .. اتبع السهم الأخضر", howAr = "الونيت ثگيل ومحمّل. خفّف عند الدوّارات... وصّله گبل لا يسكّر المحل.",
                seconds = 80f, stars = new long[] { 60, 80, 95 }, cash = 6500, rep = 60, carId = "tr_pickup",
                spawn = new Vector3(90f, 0.6f, 40f), yaw = 180f, dest = new Vector3(-190f, 0f, -160f), mapPos = new Vector2(0.5f, 0.1f) },
            new EventDef { id = "salwa_job_sedan", district = "salwa", kind = Kind.Delivery, chapter = 2, titleAr = "سيارة الشيخ", clientAr = "الشيخ",
                goalAr = "وصّل سيارة الشيخ لجمعية الرميثية .. اتبع السهم، ولا خدش واحد", howAr = "هذي أغلى سيّارة دخلت الكراج. لو وصلت سليمة، اسمنا يكبر بالديرة.",
                seconds = 110f, stars = new long[] { 70, 88, 97 }, cash = 9000, rep = 90, carId = "tr_sedan_big", needStars = 2,
                spawn = new Vector3(180f, 0.6f, -200f), yaw = 0f, dest = new Vector3(1410f, 0f, 112f), mapPos = new Vector2(0.18f, 0.78f) },   // to the co-op in Rumaithiya
            // Police missions: the patrol gets organised. Roadblocks, cars that cut you off, and a full manhunt.
            new EventDef { id = "salwa_roadblock", district = "salwa", kind = Kind.Escape, police = 1, difficulty = 1, startHeat = 2, titleAr = "الحواجز",
                goalAr = "اهرب من الدورية .. وفيه حواجز قدّامك", howAr = "الدوريات سكّرت الشوارع. كل حاجز فيه فتحة صغيرة جنب الرصيف .. دوّرها وعدّ منها.",
                seconds = 180f, stars = new long[] { 170, 110, 70 }, cash = 6500, rep = 90, needStars = 9,
                spawn = new Vector3(-150f, 0.6f, -240f), yaw = 90f, mapPos = new Vector2(0.2f, 0.62f) },
            new EventDef { id = "salwa_hotdrop", district = "salwa", kind = Kind.Escape, police = 3, difficulty = 1, startHeat = 1, titleAr = "شحنة الكاسيتات",
                goalAr = "وصّل الكاسيتات للإذاعة والدورية وراك", howAr = "شحنة أشرطة للإذاعة لازم توصل الحين. الدورية شافتك .. لا توقف لين توصل العمود الأخضر.",
                seconds = 120f, stars = new long[] { 110, 75, 50 }, cash = 7000, rep = 100, needStars = 10,
                spawn = new Vector3(-190f, 0.6f, -160f), yaw = 0f, dest = new Vector3(90f, 0f, 160f), mapPos = new Vector2(0.3f, 0.75f) },
            new EventDef { id = "salwa_manhunt", district = "salwa", kind = Kind.Escape, police = 2, difficulty = 2, startHeat = 3, titleAr = "الطوق",
                goalAr = "أربع دوريات وحواجز .. اطلع من الطوق", howAr = "هالمرة كل دوريات سلوى وراك. وحدة تلحقك، وحدة تقطع عليك، وحدة تسكّر التقاطع. لا تمشي سيدة.",
                seconds = 240f, stars = new long[] { 220, 150, 100 }, cash = 12000, rep = 150, needStars = 14,
                spawn = new Vector3(3f, 0.6f, 200f), yaw = 180f, mapPos = new Vector2(0.85f, 0.18f) },
        };

        public static EventDef Get(string id) => Events.Find(e => e.id == id);

        public static int Stars(string id) { try { return PlayerPrefs.GetInt("dk_star_" + id, 0); } catch { return 0; } }
        public static long Best(string id) { try { return long.Parse(PlayerPrefs.GetString("dk_best_" + id, "0")); } catch { return 0; } }
        public static int TotalStars { get { int n = 0; foreach (var e in Events) n += Stars(e.id); return n; } }
        public static bool Unlocked(EventDef e) => TotalStars >= e.needStars && Story.Chapter >= e.chapter;

        public static int StarsFor(EventDef e, long result)
        {
            if (e.stars == null) return 0;
            int n = 0;
            for (int i = 0; i < 3; i++)
                if (e.kind == Kind.Escape ? (result > 0 && result <= e.stars[i]) : result >= e.stars[i]) n = i + 1;
            return n;
        }

        /// Saves the result; returns (stars earned now, cash, rep, new best?).
        public static (int stars, int cash, int rep, bool best) Record(EventDef e, long result)
        {
            int got = StarsFor(e, result), had = Stars(e.id);
            long best = Best(e.id);
            bool isBest = e.kind == Kind.Escape ? (result > 0 && (best == 0 || result < best)) : result > best;
            int cash = 0, rep = 0;
            if (got > had)
            {
                // Reward each newly reached star level once; replays still pay a little.
                cash = e.cash * (got - had) / 3 + e.cash / 6 * (got - had) + (had == 0 ? e.cash / 2 : 0);   // the first star clears a level: a bigger reward
                rep = e.rep * (got - had) / 3;
            }
            else if (got > 0) { cash = e.cash / 10; rep = 1; }
            try
            {
                if (got > had) PlayerPrefs.SetInt("dk_star_" + e.id, got);
                if (isBest) PlayerPrefs.SetString("dk_best_" + e.id, result.ToString());
                PlayerPrefs.Save();
            }
            catch { }
            Wallet.Add(cash, rep);
            return (got, cash, rep, isBest);
        }
    }
}
