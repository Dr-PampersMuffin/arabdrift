using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The campaign: 36 stages in three chapters, pure racing and drifting (Dr Z, Dec 2026: "pure racing and drifting
    /// like the main blueprint, no GTA stuff"): drift battles, combo chains, roundabouts, judged tandems, pink slips,
    /// duels, races, rally time trials, gate runs and police runs. A street-racing rivalry from Salwa to the Arab
    /// championship final; stages unlock one after another and the last ends in the coronation.
    public static class Campaign
    {
        public enum Kind { Stakeout, Shootout, Escape, DriftBattle, Tandem, Race, Navigation, Convoy, Rescue, Photo, Interception, Ghost, Slam, Heist, TimeTrial, Gates, Choice, Combo, Roundabout }

        public class Phase
        {
            public Kind kind;
            public int count = 3;              // targets to tag, gunmen, pursuers, rivals, vehicles to stop, gates, viewpoints
            public float seconds;              // time limit (0: none)
            public long[] stars;               // the stage's stars from this phase's result (score, or seconds left)
            public string rival;               // the rival's car (tandem, duel)
            public string enemy = "tr_suv";    // his men's car
            public bool police, heli, pinkSlip, duel, aggressive, wind, ramps, service, heritage, water, herd, dust;
            public float from, to = 1f;        // the stretch of road this phase uses (fraction of the road)
            public int laps = 1;
            public string goalAr;              // the line on the HUD
        }

        public class Stage
        {
            public int n, chapter;
            public string titleAr, placeAr, verbAr, howAr, car;   // car: an id, or null for the player's own build
            public WeatherSystem.State weather = WeatherSystem.State.Clear;
            public string music;
            public Phase[] phases;
            public StoryScene.Beat[] before, after;
            public int cash = 6000;
            public string Car => car ?? CarCatalog.SelectedId;
        }

        // the cars by the bible's names (the ids are the old garage ids)
        public const string Sahm = "abusitta", Jamuh = "faris", Zafir = "ghazal", Barq = "shaheen", Dhib = "wanait";

        // who speaks: name and portrait
        public const string Dalal = "دلال", BuNabeel = "بو نبيل", Mutheeb = "مثيب", Shaikha = "شيخة", Hamad = "حمد", Rita = "ريتا",
                            Jad = "جاد", Latifa = "لطيفة", Saqqar = "الصقّار", Detective = "المحقق", Judge = "بو فهد";
        public static string Portrait(string who)
        {
            switch (who)
            {
                case Dalal: return "por_noura";
                case BuNabeel: return "por_abu_rashid";
                case Mutheeb: return "por_mishari";
                case Saqqar: return "por_salem";
                case Detective: return "por_bader";
                case Shaikha: return "por_shaikha";
                case Hamad: return "por_hamad";
                case Rita: return "por_rita";
                case Jad: return "por_jad";
                case Latifa: return "por_latifa";
                case Judge: return "por_bader";
                default: return "por_abu_rashid";
            }
        }

        static StoryScene.Beat B(string panel, string who, string text) => StoryScene.Beat.Line(panel, who, text);
        static Phase P(Kind k) => new Phase { kind = k };

        public static readonly List<Stage> Stages = new List<Stage>
        {
            // ======================================================= Chapter I, The Gulf
            new Stage { n = 1, chapter = 1, titleAr = "تحدّي الكورنيش", placeAr = "شارع الخليج العربي", verbAr = "تفحيط · سلسلة · دوّار", car = Sahm, music = "mus_tafheet", cash = 5000,
                howAr = "نهار على شارع الخليج، الطريق مسكّر واتجاه واحد. إحماء على خط البداية قدّام الجمهور، بعدها اربط منعطفات الكورنيش لين x5، وآخرها لفّة كاملة مقحّص حول دوّار المثنى.",
                before = new[] {
                    B("story_ch1_return", BuNabeel, "رجعت؟ الكراج يبي فلوس، والفلوس ما تجي إلا من السباقات. اليوم تحدّي الكورنيش .. نهار، وقدّام الكل."),
                    B("story_ch1_street", Mutheeb, "هذا ولد سلوى؟ الكورنيش مو ساحة تعليم. وريني شغلك من خط البداية لين الدوّار."),
                    B("story_ch1_return", BuNabeel, "خذ السهم. سيارتي .. رجّعها سليمة.") },
                after = new[] {
                    B("story_ch1_mutheeb", Mutheeb, "مو بطّال .. بس هذا إحماء. الجايّة بالليل على شارع الخليج، والدورية تلف بالمنطقة."),
                    B("story_ch1_return", BuNabeel, "الصقّار سمع فيك. جهّز نفسك.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, to = 0.245f, stars = new long[] { 300, 4000, 10000 }, goalAr = "خط البداية: إحماء .. جمّع ١٠٬٠٠٠ نقطة قدّام الجمهور" },
                    new Phase { kind = Kind.Combo, count = 5, from = 0.245f, to = 0.62f, goalAr = "منعطفات الكورنيش: اربط السلسلة لين x5" },
                    new Phase { kind = Kind.Roundabout, seconds = 75f, from = 0.62f, goalAr = "دوّار المثنى: لفّة كاملة وإنت مقحّص" } } },

            new Stage { n = 2, chapter = 1, titleAr = "تتابع الدوّارات", placeAr = "سلوى", verbAr = "معركة تفحيط", car = Sahm, music = "mus_tafheet", cash = 6000,
                howAr = "تجمّع الربع على الوصلة المسكّرة والدوّارات. قحّص قدّام الجمهور: زاوية، سرعة، وقرب من الرصيف .. وخلّ الزخم من دوّار لدوّار.",
                before = new[] { B("story_ch1_street", Mutheeb, "هذا ولد سلوى اللي يقولون عنه؟ خلنا نشوف .. الجمهور ما يرحم.") },
                after = new[] { B("story_ch1_mutheeb", Mutheeb, "زين .. بس الرميثية غير. تعال الليلة الجاية، والورقة على الطاولة.") },
                phases = new[] { new Phase { kind = Kind.DriftBattle, seconds = 90f, stars = new long[] { 2500, 8000, 16000 }, goalAr = "جمّع نقاط تفحيط قدّام الجمهور" } } },

            new Stage { n = 3, chapter = 1, titleAr = "الخط الهادي", placeAr = "الرميثية", verbAr = "ورقة السيارة", car = Sahm, music = "M03_mus_kuwait_night_loop", cash = 8000,
                howAr = "ورقة مقابل ورقة ضد مثيب. جولتين: بالأولى إنت وراه .. خلك لازق فيه. بالثانية إنت قدّام .. لا تخليه يقرب. الأعلى بالمجموع ياخذ ورقة الثاني.",
                before = new[] { B("story_k_rumaithiya", Mutheeb, "ورقتي على الطاولة. لو فزت .. الظافر لك. لو خسرت .. السهم صار لي.") },
                after = new[] { B("story_ch1_mutheeb", Mutheeb, "خذ الورقة. بس اعرف .. الصقّار شافك الليلة، وهذا مو شي زين.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Zafir, pinkSlip = true, stars = new long[] { 55, 72, 86 }, goalAr = "ورقة مقابل ورقة: جولتين ضد مثيب" } } },

            new Stage { n = 4, chapter = 1, titleAr = "تأهيل الاستاد", placeAr = "الكويت", verbAr = "تاندم محكّم", car = null, music = "M10_mus_stadium_loop", cash = 9000,
                howAr = "الاستاد تحت الأنوار. جولتين مع سوّاق الصقّار: مرّة قدّام ومرّة وراه. بو فهد يحكم من ١٠٠: الخط، الزاوية، القرب، السرعة، التحكم والستايل.",
                before = new[] {
                    B("story_k_crew", Judge, "أنا الحكم. ما يهمني اسمك ولا اسم الصقّار .. اللي أشوفه على الأسفلت هو اللي ينحسب."),
                    B("story_k_falconer", Saqqar, "سمعت عنك. فوز الليلة .. ونشوفك بالبر.") },
                after = new[] {
                    B("story_k_falconer", Saqqar, "عندك يد. الجولة الجاية بالربع الخالي .. نشوف إذا البر يرحمك.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Barq, stars = new long[] { 60, 75, 88 }, goalAr = "تاندم محكّم: جولتين، بو فهد يحكم" } } },

            new Stage { n = 5, chapter = 1, titleAr = "رالي الربع الخالي", placeAr = "السعودية", verbAr = "رالي · غبار", car = Dhib, weather = WeatherSystem.State.Dust, music = "M08_mus_desert_loop", cash = 9000,
                howAr = "مرحلة رالي بين الطعوس والغبار جاي. خلّص المرحلة قبل ما يخلص الوقت .. والسيارة سليمة أهم من الخدش.",
                before = new[] {
                    B("story_k_dunes", Hamad, "الغبار بيقفل الدنيا خلال دقايق. خلّ التلّة على يسارك ودوس.") },
                after = new[] {
                    B("story_desert_camp", Saqqar, "خلّصتها بالغبار؟ زين .. الساحل الجاي سباق، مو استعراض.") },
                phases = new[] {
                    new Phase { kind = Kind.TimeTrial, seconds = 200f, stars = new long[] { 1, 40, 80 }, goalAr = "خلّص مرحلة الرالي قبل الوقت" } } },

            new Stage { n = 6, chapter = 1, titleAr = "سباق جزر البحر الأحمر", placeAr = "السعودية", verbAr = "سباق ساحلي", car = Barq, music = "mus_pursuit", cash = 10000,
                howAr = "ثلاث سوّاقين من دايرة الصقّار على الطريق الساحلي. اطلع الأول على خط النهاية.",
                before = new[] {
                    B("story_desert_run", Hamad, "هذول سوّاقين الصقّار. لا تحتك فيهم .. اسبقهم بالمنعطفات.") },
                after = new[] {
                    B("story_k_crew", Hamad, "طلعت الأول. الصقّار بدا يسأل عنك.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 3, stars = new long[] { 1, 2, 3 }, goalAr = "اطلع الأول على ٣ سوّاقين" } } },

            new Stage { n = 7, chapter = 1, titleAr = "بوابات التراث", placeAr = "السعودية", verbAr = "بوابات · وقت", car = Dhib, music = "M08_mus_desert_loop", cash = 9000,
                howAr = "طريق بين القلاع والقرى، والبوابات على الطريق. مرّ من كل بوابة قبل ما يخلص الوقت.",
                before = new[] {
                    B("story_hist_founding", Hamad, "البوابات على الطريق القديم. كل بوابة تعطيك ثواني.") },
                after = new[] {
                    B("story_hist_founding", Hamad, "سريع وناعم. دبي تنتظرك.") },
                phases = new[] {
                    new Phase { kind = Kind.Gates, count = 10, seconds = 160f, stars = new long[] { 1, 30, 55 }, goalAr = "مرّ من ١٠ بوابات قبل الوقت" } } },

            new Stage { n = 8, chapter = 1, titleAr = "مبارزة الأنوار", placeAr = "الإمارات", verbAr = "قدّام ووراه بسرعة", car = Barq, music = "M09_mus_gulf_highway_loop", cash = 11000,
                howAr = "حلبة المدينة المسكّرة تحت الأنوار ضد أفضل سوّاق عند الصقّار. جولة قدّامه لا تخليه يقرب، وجولة وراه لا تبعد عنه.",
                before = new[] {
                    B("story_k_towers", Saqqar, "هذا سوّاقي الأول. إذا غلبته .. تصير من الدايرة.") },
                after = new[] {
                    B("story_k_crew", Hamad, "صرت من الدايرة. الحين كل سوّاق بالخليج يبي يتحدّاك.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Zafir, duel = true, stars = new long[] { 55, 72, 86 }, goalAr = "قدّامه ووراه: جولتين بأعلى سرعة" } } },

            new Stage { n = 9, chapter = 1, titleAr = "استعراض مهرجان الهجن", placeAr = "قطر", verbAr = "استعراض تفحيط", car = Dhib, music = "M09_mus_gulf_highway_loop", cash = 9000,
                howAr = "الجمهور متجمّع على طريق المهرجان. قحّص قدّامهم وجمّع النقاط قبل ما يخلص الوقت.",
                before = new[] {
                    B("story_k_camp", Mutheeb, "جيت قطر عشان تسرق الجمهور؟ نشوف.") },
                after = new[] {
                    B("story_k_camp", Mutheeb, "الجمهور معك .. بس الوادي ما فيه جمهور.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, seconds = 90f, stars = new long[] { 2500, 8000, 16000 }, goalAr = "جمّع نقاط تفحيط قدّام الجمهور" } } },

            new Stage { n = 10, chapter = 1, titleAr = "رالي الوادي", placeAr = "عُمان", verbAr = "رالي · مي", car = Dhib, music = "M08_mus_desert_loop", cash = 9000,
                howAr = "مرحلة رالي بين الصخور ومجاري المي. خلّصها قبل الوقت، وخفّف عند المي.",
                before = new[] {
                    B("story_k_dunes", Hamad, "المي مو عميق .. بس يسحب السيارة. ادخله دغري.") },
                after = new[] {
                    B("story_k_dunes", Hamad, "عديت الوادي. البحرين تنتظر سباق الساحل.") },
                phases = new[] {
                    new Phase { kind = Kind.TimeTrial, seconds = 210f, stars = new long[] { 1, 40, 75 }, goalAr = "خلّص مرحلة الوادي قبل الوقت" } } },

            new Stage { n = 11, chapter = 1, titleAr = "سباق ساحل اللؤلؤ", placeAr = "البحرين", verbAr = "سباق ساحلي", car = Zafir, music = "M09_mus_gulf_highway_loop", cash = 11000,
                howAr = "ثلاث سيارات على ساحل البحرين والريح من البحر. اطلع الأول على خط النهاية.",
                before = new[] {
                    B("story_k_crew", Mutheeb, "ثلاث سيارات والريح من البحر. اللي يطلع الأول ياخذ مكان بالنهائي.") },
                after = new[] {
                    B("story_ch1_mutheeb", Mutheeb, "مكانك بالنهائي محجوز. لا تخيّبنا.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 3, wind = true, stars = new long[] { 1, 2, 3 }, goalAr = "خلك الأول على خط النهاية" } } },

            new Stage { n = 12, chapter = 1, titleAr = "نهائي تاندم الخليج", placeAr = "البحرين", verbAr = "نهائي البطولة", car = null, music = "M10_mus_stadium_loop", cash = 15000,
                howAr = "نهائي تاندم الخليج بالاستاد. جولتين: قدّام ووراه. بو فهد يحكم من ١٠٠.",
                before = new[] {
                    B("story_k_crew", Judge, "نهائي الخليج. جولتين، والحكم من ١٠٠."),
                    B("story_ch1_mutheeb", Saqqar, "الكأس لي من خمس سنين. تعال خذها إذا تقدر.") },
                after = new[] {
                    B("story_k_falconer", Saqqar, "أخذتها .. هالمرة. المشرق ينتظرك، وأنا بكون هناك.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Sahm, stars = new long[] { 62, 78, 90 }, goalAr = "النهائي: تاندم محكّم، جولتين" } } },

            // ======================================================= Chapter II, The Levant
            new Stage { n = 13, chapter = 2, titleAr = "كورنيش الغروب", placeAr = "بيروت", verbAr = "استعراض تفحيط", car = Sahm, music = "M13_mus_levant_coast_loop", cash = 10000,
                howAr = "كورنيش بيروت عالغروب والناس عالرصيف. قحّص وجمّع نقاط قبل الوقت.",
                before = new[] {
                    B("story_k_beirut", Jad, "أهلين بالكويتي. بيروت ما بتعرفك .. فرجيها شغلك عالكورنيش.") },
                after = new[] {
                    B("story_k_beirut", Jad, "مش بطّال. الليلة بوسط البلد .. بوابات، وما في رحمة.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, seconds = 75f, stars = new long[] { 2500, 7500, 15000 }, goalAr = "جمّع نقاط تفحيط عالكورنيش" } } },

            new Stage { n = 14, chapter = 2, titleAr = "مبارزة سوق الليل", placeAr = "وسط بيروت", verbAr = "بوابات · دقّة", car = Zafir, music = "M13_mus_levant_coast_loop", cash = 11000,
                howAr = "محيط السوق المسكّر بعد الإغلاق. مر من البوابات بدقّة: الخط النظيف أهم من الزاوية، وكل لمسة لبوابة ثواني عليك.",
                before = new[] {
                    B("story_k_beirut", Jad, "١٢ بوابة بين الشوارع الضيقة. كل ثانية بتفرق.") },
                after = new[] {
                    B("story_k_beirut", Jad, "سرعتك حلوة. جونية بكرا .. والدورية بتكون بالانتظار.") },
                phases = new[] { new Phase { kind = Kind.Gates, count = 12, seconds = 120f, stars = new long[] { 1, 25, 45 }, goalAr = "مر من البوابات بدون ما تلمسها" } } },

            new Stage { n = 15, chapter = 2, titleAr = "مطاردة ميناء جونية", placeAr = "الساحل اللبناني", verbAr = "هروب من الدورية", car = Barq, music = "mus_pursuit", cash = 12000,
                howAr = "الدورية لقطتكم بالميناء. اهرب منهم لآخر الطريق بدون ما يمسكونك.",
                before = new[] {
                    B("story_k_crew", Hamad, "صفارات بالميناء! دوس .. ولا توقف لين نطلع من الساحل.") },
                after = new[] {
                    B("story_k_crew", Hamad, "ضيّعناهم. الجبل أهدى .. بس أطول.") },
                phases = new[] {
                    new Phase { kind = Kind.Escape, count = 2, police = true, stars = new long[] { 1, 45, 75 }, goalAr = "اهرب من الدورية لآخر الطريق" } } },

            new Stage { n = 16, chapter = 2, titleAr = "رالي وادي جعيتا", placeAr = "منطقة جعيتا", verbAr = "رالي", car = Dhib, music = "M14_mus_mountains_loop", cash = 10000,
                howAr = "مرحلة رالي طويلة بين الغابة والوادي. خلّصها قبل الوقت.",
                before = new[] {
                    B("story_k_dunes", Jad, "الطريق ضيّق والشجر قريب. لا تفوّت الكوع.") },
                after = new[] {
                    B("story_k_dunes", Jad, "رالي نظيف. فاريا فيها تلج .. حضّر حالك.") },
                phases = new[] {
                    new Phase { kind = Kind.TimeTrial, seconds = 220f, stars = new long[] { 1, 40, 80 }, goalAr = "خلّص مرحلة الرالي قبل الوقت" } } },

            new Stage { n = 17, chapter = 2, titleAr = "قبضة البرد", placeAr = "فاريا", verbAr = "بوابات التلج · هروب", car = Sahm, weather = WeatherSystem.State.Snow, music = "M14_mus_mountains_loop", cash = 12000,
                howAr = "الثلج والجليد. أول شي تدرّب على البوابات: ادخل بدري وخفيف. بعدها الدورية وراك على الجليد.",
                before = new[] {
                    B("story_k_beirut", Jad, "التلج بيزحلق. أول البوابات .. وبعدها الدورية بتطلع.") },
                after = new[] {
                    B("story_k_beirut", Hamad, "نزلت من الجبل سليم. الأرز الليلة .. عاصفة.") },
                phases = new[] {
                    new Phase { kind = Kind.Gates, count = 8, seconds = 90f, to = 0.5f, goalAr = "مدرسة الثلج: البوابات على الجليد" },
                    new Phase { kind = Kind.Escape, count = 2, police = true, from = 0.5f, stars = new long[] { 1, 45, 70 }, goalAr = "الدورية وراك على الجليد .. ضيّعهم" } } },

            new Stage { n = 18, chapter = 2, titleAr = "عاصفة الأرز", placeAr = "غابات الأرز", verbAr = "رالي ليلي", car = null, weather = WeatherSystem.State.Storm, music = "M04_mus_stakeout_loop", cash = 12000,
                howAr = "مرحلة رالي بالليل والعاصفة بين الأرز. خلّصها قبل الوقت والطريق مبلول.",
                before = new[] {
                    B("story_k_police", Jad, "المطر قوي والطريق زلق. خفّف قبل الكوع مش فيه.") },
                after = new[] {
                    B("story_k_police", Jad, "عديت العاصفة. بشرّي بكرا .. نزلة منعطفات.") },
                phases = new[] {
                    new Phase { kind = Kind.TimeTrial, seconds = 210f, stars = new long[] { 1, 35, 70 }, goalAr = "خلّص الرالي الليلي قبل الوقت" } } },

            new Stage { n = 19, chapter = 2, titleAr = "نزول بشرّي", placeAr = "بشرّي", verbAr = "سباق منعطفات", car = Zafir, music = "M14_mus_mountains_loop", cash = 13000,
                howAr = "نزول ضد رجاله على منعطفات الدبوس. الفرامل ونقل الوزن: فرّم قبل المنعطف، مو فيه.",
                before = new[] {
                    B("story_k_beirut", Jad, "نزلة بشرّي، منعطف ورا منعطف. سوّاقين الصقّار ناطرينك.") },
                after = new[] {
                    B("story_k_beirut", Jad, "سبقتهم بالنزلة. البقاع سهل .. بس الحصى غدّار.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 2, stars = new long[] { 1, 2, 3 }, goalAr = "انزل قبلهم .. ولا تطيح بالمنعطفات" } } },

            new Stage { n = 20, chapter = 2, titleAr = "حصى البقاع", placeAr = "سهل البقاع", verbAr = "رالي", car = Dhib, music = "M14_mus_mountains_loop", cash = 12000,
                howAr = "رالي حصى مع ملاحظات ريتا. بالنص وقفة صيانة: اوقف بالمربع عشان يصلحون السيارة.",
                before = new[] {
                    B("story_k_beirut", Hamad, "حصى البقاع. وقف بنقطة الخدمة إذا احتجت .. والوقت يمشي.") },
                after = new[] {
                    B("story_k_crew", Hamad, "مرحلة قوية. بعلبك بعدها.") },
                phases = new[] { new Phase { kind = Kind.TimeTrial, service = true, seconds = 150f, stars = new long[] { 1, 30, 55 }, goalAr = "رالي الحصى .. ووقفة الصيانة بالنص" } } },

            new Stage { n = 21, chapter = 2, titleAr = "بوابات بعلبك", placeAr = "منطقة بعلبك", verbAr = "بوابات · وقت", car = Dhib, music = "M08_mus_desert_loop", cash = 12000,
                howAr = "بوابات بين الأعمدة القديمة. مرّ من كلها قبل الوقت.",
                before = new[] {
                    B("story_hist_founding", Jad, "البوابات بين الأعمدة القديمة. مرّ منها كلها.") },
                after = new[] {
                    B("story_k_police", Jad, "سريع. الأردن بعدها .. الوادي الأحمر.") },
                phases = new[] {
                    new Phase { kind = Kind.Gates, count = 10, seconds = 170f, stars = new long[] { 1, 30, 55 }, goalAr = "مرّ من ١٠ بوابات قبل الوقت" } } },

            new Stage { n = 22, chapter = 2, titleAr = "الوادي الأحمر", placeAr = "الأردن", verbAr = "بوابات · هروب", car = Dhib, music = "M08_mus_desert_loop", cash = 13000,
                howAr = "بوابات بالوادي، وبعدها الدورية والهليكوبتر وراك. اهرب لآخر الطريق.",
                before = new[] {
                    B("story_k_dunes", Hamad, "بوابات بالوادي .. وبعدها الدورية والهليكوبتر. لا توقف.") },
                after = new[] {
                    B("story_k_dunes", Hamad, "ضيّعنا الهليكوبتر بالوادي. باقي النهائي.") },
                phases = new[] {
                    new Phase { kind = Kind.Gates, count = 8, seconds = 100f, to = 0.55f, goalAr = "مرّ من ٨ بوابات بالوادي" },
                    new Phase { kind = Kind.Escape, count = 2, police = true, heli = true, from = 0.55f, stars = new long[] { 1, 40, 70 }, goalAr = "اهرب من الدورية والهليكوبتر" } } },

            new Stage { n = 23, chapter = 2, titleAr = "سباق الوادي", placeAr = "الأردن", verbAr = "سباق", car = Jamuh, music = "M05_mus_shootout_loop", cash = 14000,
                howAr = "ثلاث سوّاقين من دايرة الصقّار بالوادي. اطلع الأول.",
                before = new[] {
                    B("story_k_camp", Saqqar, "سوّاقيني الثلاثة بالوادي. لو سبقتهم .. أشوفك بنهائي المشرق.") },
                after = new[] {
                    B("story_k_camp", Jad, "سبقتهم كلهم. نهائي المشرق جاهز.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 3, stars = new long[] { 1, 2, 3 }, goalAr = "اطلع الأول على ٣ سوّاقين" } } },

            new Stage { n = 24, chapter = 2, titleAr = "نهائي المشرق", placeAr = "لبنان", verbAr = "نهائي", car = null, music = "M10_mus_stadium_loop", cash = 18000,
                howAr = "نهائي المشرق بالاستاد: تاندم جولتين ضد سوّاق الصقّار. بو فهد يحكم.",
                before = new[] {
                    B("story_k_crew", Judge, "نهائي المشرق. جولتين والحكم من ١٠٠."),
                    B("story_ch2_betrayal", Jad, "أنا معك بالفريق من اليوم. اغلبه.") },
                after = new[] {
                    B("story_ch2_betrayal", Saqqar, "غلبتني مرتين. البطولة العربية الكبرى .. تبدا بالمغرب، والنهائي بتونس.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Barq, stars = new long[] { 64, 80, 92 }, goalAr = "نهائي المشرق: تاندم محكّم" } } },

            // ======================================================= Chapter III, The Legendary Expedition
            new Stage { n = 25, chapter = 3, titleAr = "هزّة الأطلسي", placeAr = "المغرب", verbAr = "هروب من الدورية", car = Barq, music = "mus_pursuit", cash = 14000,
                howAr = "الدورية على كورنيش الأطلسي. اهرب منهم لآخر الطريق.",
                before = new[] {
                    B("story_k_falconer", Hamad, "الدورية على الكورنيش. اهرب لآخر الطريق.") },
                after = new[] {
                    B("story_k_crew", Hamad, "نجينا. الأطلس بعده.") },
                phases = new[] {
                    new Phase { kind = Kind.Escape, count = 3, police = true, stars = new long[] { 1, 45, 75 }, goalAr = "اهرب من الدورية لآخر الطريق" } } },

            new Stage { n = 26, chapter = 3, titleAr = "منعطفات الأطلس", placeAr = "المغرب", verbAr = "صعود منعطفات", car = Zafir, music = "M15_mus_north_africa_loop", cash = 14000,
                howAr = "صعود على المنعطفات والهليكوبتر فوقك. كل ما بطّأت .. ضوّه لقاك.",
                before = new[] {
                    B("story_k_beirut", Jad, "صعود الأطلس بمنعطفاته. الوقت قصير.") },
                after = new[] {
                    B("story_k_beirut", Jad, "صعدته بوقت حلو. الواحة بعدها.") },
                phases = new[] { new Phase { kind = Kind.TimeTrial, heli = true, seconds = 140f, stars = new long[] { 1, 25, 45 }, goalAr = "اصعد قبل لا يخلص الوقت .. والهليكوبتر فوقك" } } },

            new Stage { n = 27, chapter = 3, titleAr = "رالي الواحة", placeAr = "المغرب", verbAr = "رالي", car = Dhib, music = "M15_mus_north_africa_loop", cash = 13000,
                howAr = "رمل وحصى بين النخل. خلّص مرحلة الرالي قبل الوقت.",
                before = new[] {
                    B("story_k_dunes", Hamad, "رمل وحصى بين النخل. خلّص قبل الوقت.") },
                after = new[] {
                    B("story_k_dunes", Hamad, "الواحة خلصت. الليلة سباق المدينة.") },
                phases = new[] {
                    new Phase { kind = Kind.TimeTrial, seconds = 200f, stars = new long[] { 1, 40, 80 }, goalAr = "خلّص مرحلة الرالي قبل الوقت" } } },

            new Stage { n = 28, chapter = 3, titleAr = "سباق المدينة الليلي", placeAr = "المغرب", verbAr = "سباق · هروب", car = Jamuh, music = "M16_mus_heist_loop", cash = 16000,
                howAr = "سباق بشوارع المدينة بالليل ضد مثيب واثنين معه، وبعدها الدورية تطلع .. اهرب.",
                before = new[] {
                    B("story_k_crew", Mutheeb, "جيت من الكويت عشان أغلبك هني. سباق .. وبعدها الدورية.") },
                after = new[] {
                    B("story_k_crew", Mutheeb, "إنت أسرع مني .. أعترف. مصر تنتظرك.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 3, goalAr = "اطلع الأول بسباق المدينة" },
                    new Phase { kind = Kind.Escape, count = 3, police = true, stars = new long[] { 1, 45, 75 }, goalAr = "اهرب من الدورية" } } },

            new Stage { n = 29, chapter = 3, titleAr = "رياح البحر الأحمر", placeAr = "مصر", verbAr = "سباق", car = Barq, music = "M15_mus_north_africa_loop", cash = 15000,
                howAr = "سباق ساحلي ضد سوّاقينه والهوا العرضي يدفّك. صحّح بدري.",
                before = new[] {
                    B("story_k_crew", Jad, "الريح من البحر الأحمر. خلك ورا وطلع بالآخر.") },
                after = new[] {
                    B("story_k_crew", Jad, "فزت. طريق الصحرا بعده .. طويل.") },
                phases = new[] { new Phase { kind = Kind.Race, count = 3, wind = true, stars = new long[] { 1, 2, 3 }, goalAr = "خلك الأول .. والهوا عرضي" } } },

            new Stage { n = 30, chapter = 3, titleAr = "سباق الطريق الصحراوي", placeAr = "مصر", verbAr = "سباق سرعة", car = Jamuh, music = "mus_pursuit", cash = 16000,
                howAr = "طريق دغري وطويل بالصحرا ضد ثلاث سوّاقين. اطلع الأول.",
                before = new[] {
                    B("story_desert_run", Hamad, "طريق دغري وطويل. ثلاث سوّاقين وسرعة عالية.") },
                after = new[] {
                    B("story_desert_run", Hamad, "سبقتهم. الجاي فيه غبار.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 3, stars = new long[] { 1, 2, 3 }, goalAr = "اطلع الأول على ٣ سوّاقين" } } },

            new Stage { n = 31, chapter = 3, titleAr = "رالي الغبار", placeAr = "مصر", verbAr = "رالي · غبار", car = Dhib, weather = WeatherSystem.State.Dust, music = "M08_mus_desert_loop", cash = 14000,
                howAr = "الغبار جاي على مرحلة الرالي. خلّصها قبل ما يقفل الطريق.",
                before = new[] {
                    B("story_k_dunes", Hamad, "الغبار جاي. خلّص المرحلة قبل ما يقفل الطريق.") },
                after = new[] {
                    B("story_k_dunes", Hamad, "خلّصتها بالغبار. باقي المنحدر.") },
                phases = new[] {
                    new Phase { kind = Kind.TimeTrial, seconds = 190f, stars = new long[] { 1, 40, 75 }, goalAr = "خلّص مرحلة الرالي قبل الوقت" } } },

            new Stage { n = 32, chapter = 3, titleAr = "رالي المنحدر", placeAr = "مصر", verbAr = "رالي", car = Zafir, music = "M15_mus_north_africa_loop", cash = 15000,
                howAr = "نزول المنحدر مع نداءات المساعد. اسمع الملاحظة، ونفّذ.",
                before = new[] {
                    B("story_k_beirut", Jad, "المنحدر سريع والمنعطفات حادة. لا تفرمل بالكوع.") },
                after = new[] {
                    B("story_k_beirut", Jad, "تونس بعدها. النهائي قريب.") },
                phases = new[] { new Phase { kind = Kind.TimeTrial, seconds = 130f, stars = new long[] { 1, 25, 45 }, goalAr = "رالي المنحدر مع الملاحظات" } } },

            new Stage { n = 33, chapter = 3, titleAr = "بوابات السبخة", placeAr = "تونس", verbAr = "بوابات سرعة", car = Jamuh, music = "M16_mus_heist_loop", cash = 18000,
                howAr = "السبخة مسطّحة: ١٢ بوابة وسرعة قصوى. مرّ منها كلها قبل الوقت.",
                before = new[] {
                    B("story_k_crew", Hamad, "السبخة مسطحة .. ١٢ بوابة وسرعة قصوى.") },
                after = new[] {
                    B("story_k_crew", Hamad, "أسرع وقت بالسبخة. الطعوس بعدها.") },
                phases = new[] {
                    new Phase { kind = Kind.Gates, count = 12, seconds = 110f, stars = new long[] { 1, 25, 45 }, goalAr = "مرّ من ١٢ بوابة قبل الوقت" } } },

            new Stage { n = 34, chapter = 3, titleAr = "استعراض الطعوس", placeAr = "تونس", verbAr = "استعراض تفحيط", car = Dhib, music = "M08_mus_desert_loop", cash = 15000,
                howAr = "الطعوس ساحة تفحيط والجمهور على التلال. جمّع النقاط قبل الوقت.",
                before = new[] {
                    B("story_k_dunes", Mutheeb, "الطعوس ساحة تفحيط. وريني.") },
                after = new[] {
                    B("story_k_dunes", Mutheeb, "تستاهل النهائي. الصقّار ينتظرك بالساحل.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, seconds = 90f, stars = new long[] { 2500, 8000, 16000 }, goalAr = "جمّع نقاط تفحيط على الطعوس" } } },

            new Stage { n = 35, chapter = 3, titleAr = "المواجهة على الساحل", placeAr = "تونس", verbAr = "مبارزة", car = null, music = "M17_mus_boss_loop", cash = 20000,
                howAr = "قبل النهائي: مبارزة على الساحل ضد الصقّار. جولة قدّامه وجولة وراه، بأعلى سرعة.",
                before = new[] {
                    B("story_k_falconer", Saqqar, "قبل النهائي .. مبارزة على الساحل. قدّام ووراه، بأعلى سرعة.") },
                after = new[] {
                    B("story_k_falconer", Saqqar, "باقي النهائي. الاستاد بكرا.") },
                phases = new[] {
                    new Phase { kind = Kind.Tandem, rival = Barq, duel = true, stars = new long[] { 55, 72, 86 }, goalAr = "قدّامه ووراه: جولتين بأعلى سرعة" } } },

            new Stage { n = 36, chapter = 3, titleAr = "البطولة العربية الكبرى", placeAr = "تونس", verbAr = "النهائي الكبير", car = null, music = "M10_mus_stadium_loop", cash = 30000,
                howAr = "النهائي الكبير ضد الصقّار. تاندم جولتين، بو فهد يحكم. الفايز بطل العرب.",
                before = new[] {
                    B("story_k_crew", Judge, "آخر نهائي. لا محسوبية .. اللي على الأسفلت ينحسب."),
                    B("story_k_crew", BuNabeel, "الكراج كله وراك. سوق مثل ما علمتك.") },
                after = new StoryScene.Beat[0],
                phases = new[] {
                    new Phase { kind = Kind.Tandem, rival = Barq, stars = new long[] { 66, 82, 94 }, goalAr = "النهائي الكبير: تاندم محكّم" },
                    new Phase { kind = Kind.Choice, goalAr = "التتويج" } } },

            // ---- Chapter IV: SARAB, the dream world beyond the dunes (open from the start: Dr Z's new direction)
            new Stage { n = 37, chapter = 4, titleAr = "كثبان الغيم", placeAr = "سراب", verbAr = "تفحيط فوق الغيم", car = Sahm, music = "M19_mus_hub_loop", cash = 8000,
                howAr = "جزر طعوس طايرة فوق بحر من الغيم، شلالات تصب في السحاب، وجسور قوس قزح بين الجزر. قحّص على الطريق المضيء وجمّع النقاط .. وإذا طحت من الجزيرة، الغيم يرجّعك.",
                before = new[] {
                    B("story_k_dunes", Hamad, "شفت السراب ورا الطعوس؟ .. مو سراب. هذا طريق للغيم."),
                    B("story_k_dunes", BuNabeel, "يقولون اللي يقحّص فوق الغيم ما يرجع مثل ما راح. روح .. وارجع لنا بقصة.") },
                after = new[] {
                    B("story_k_dunes", Hamad, "قوس قزح تحت الكفرات .. والحيتان تطير فوقنا. السراب فيه عوالم ثانية، وهذا أولها.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, seconds = 120f, stars = new long[] { 3000, 9000, 18000 }, goalAr = "اركب الغيم: جمّع نقاط تفحيط على الجزر وجسور قوس قزح" } } },
            new Stage { n = 38, chapter = 4, titleAr = "البحر الزجاجي", placeAr = "سراب", verbAr = "سباق فوق المي", car = Sahm, music = "M13_mus_levant_coast_loop", cash = 9000,
                howAr = "بحر هادي مثل المراية، والمي نفسها هي الطريق. سابق ثلاث سوّاقين على الخط المضيء بين الأقواس والمنارة، والشلالات تصب من الجزر الطايرة فوقك.",
                before = new[] {
                    B("story_k_dunes", Hamad, "البحر ما يغرّق هني .. يشيلك. دوس عليه مثل الإسفلت."),
                    B("story_k_dunes", Jad, "ثلاثة ناطرينك عند المنارة. اللي يطلع الأول ياخذ البحر.") },
                after = new[] {
                    B("story_k_dunes", Jad, "طرت فوق المي! السراب للحين ما خلّص .. فيه عوالم ثانية.") },
                phases = new[] {
                    new Phase { kind = Kind.Race, count = 3, stars = new long[] { 1, 2, 3 }, goalAr = "اطلع الأول على البحر الزجاجي" } } },

        };

        public static Stage Get(int n) => n >= 1 && n <= Stages.Count ? Stages[n - 1] : null;

        // ------------------------------------------------------------------ progress
        public static int StarsOf(int n) => PlayerPrefs.GetInt("dk_stage_" + n, 0);
        public static bool Done(int n) => StarsOf(n) > 0;
        public static bool Unlocked(int n) => n == 1 || n == 37 || n == 38 || Done(n - 1) || PreviewHooks.Active;   // 37: Sarab, open from the start
        public static int TotalStars { get { int t = 0; for (int i = 1; i <= Stages.Count; i++) t += StarsOf(i); return t; } }
        public static int Current { get { for (int i = 1; i <= Stages.Count; i++) if (!Done(i)) return i; return Stages.Count; } }
        public static int Ending { get => PlayerPrefs.GetInt("dk_ending", 0); set { PlayerPrefs.SetInt("dk_ending", value); PlayerPrefs.Save(); } }   // 1 the badge, 2 the street

        /// Saves a result; returns true when it is the stage's first clear (the reward is paid once per new star).
        public static int Record(int n, int stars)
        {
            int was = StarsOf(n);
            if (stars > was) { PlayerPrefs.SetInt("dk_stage_" + n, stars); PlayerPrefs.Save(); }
            return Mathf.Max(0, stars - was);
        }

        public static string ChapterAr(int c) => c == 1 ? "الفصل الأول: الخليج" : c == 2 ? "الفصل الثاني: المشرق" : c == 3 ? "الفصل الثالث: البطولة العربية" : "سراب: عالم الأحلام";
    }
}
