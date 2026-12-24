using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The campaign of the bible: 36 stages in three chapters, each on Dr Z's own stage layout, each with its own verb
    /// (stakeout, shootout, chase, drift battle, pink slip, judged tandem, rescue, roadbook, convoy, interception,
    /// photography, Ghost Mode, heist, Slam ...), car, light, weather, music and story beat. Stages unlock one after
    /// another; each chapter's final opens the next chapter; the last stage ends in the choice.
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
                            Jad = "جاد", Latifa = "لطيفة", Saqqar = "الصقّار", Detective = "المحقق";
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
                    B("story_ch1_return", Dalal, "رجعت؟ الكراج مديون للصقّار، والفلوس ما تجي إلا من الشارع. اليوم تحدّي الكورنيش .. نهار، وقدّام الكل."),
                    B("story_ch1_street", Mutheeb, "هذا ولد سلوى؟ الكورنيش مو ساحة تعليم. وريني شغلك من خط البداية لين الدوّار."),
                    B("story_ch1_return", Dalal, "خذ السهم. سيارتي .. رجّعها سليمة.") },
                after = new[] {
                    B("story_ch1_mutheeb", Mutheeb, "مو بطّال .. بس هذا إحماء. الجايّة بالليل على شارع الخليج، والدورية تلف بالمنطقة."),
                    B("story_ch1_return", Dalal, "الصقّار سمع فيك. جهّز نفسك.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, to = 0.245f, stars = new long[] { 800, 4000, 10000 }, goalAr = "خط البداية: إحماء .. جمّع ١٠٬٠٠٠ نقطة قدّام الجمهور" },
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
                howAr = "الاستاد تحت الأنوار. جولتين مع سوّاق الصقّار: مرّة قدّام ومرّة وراه. لطيفة تحكم من ١٠٠: الخط، الزاوية، القرب، السرعة، التحكم والستايل.",
                before = new[] { B("story_k_crew", Latifa, "أنا الحكم. ما يهمني اسمك ولا اسم الصقّار .. اللي أشوفه على الأسفلت هو اللي ينحسب."),
                                 B("story_k_falconer", Saqqar, "سمعت عنك. فوز الليلة .. وتعال سهرتي بالبر.") },
                after = new[] { B("story_k_falconer", Saqqar, "عندك يد. الدعوة لك .. لكن عندي شغلة قبلها بالبر.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Barq, stars = new long[] { 60, 75, 88 }, goalAr = "تاندم محكّم: جولتين، لطيفة تحكم" } } },

            new Stage { n = 5, chapter = 1, titleAr = "إنقاذ الربع الخالي", placeAr = "السعودية", verbAr = "إنقاذ · ملاحة", car = Dhib, weather = WeatherSystem.State.Dust, music = "M08_mus_desert_loop", cash = 9000,
                howAr = "قافلة مسح علقت بالطعوس والغبار جاي. اتبع دفتر الطريق للسيارة العالقة، اوقف عندها لين تشبكها، وبعدين وصّلها للمخرج. السيارة سليمة أهم من السرعة.",
                before = new[] { B("story_k_dunes", Shaikha, "الغبار بيقفل الدنيا خلال دقايق. القافلة على يسار التلّة .. خلّ التلّة على يسارك وانسى الساعة.") },
                after = new[] { B("story_desert_camp", Shaikha, "رجعتهم سالمين. الصقّار قال إنك تسوق زين .. أنا أقول إنك تقرأ البر زين.") },
                phases = new[] { new Phase { kind = Kind.Rescue, dust = true, seconds = 240f, stars = new long[] { 1, 60, 110 }, goalAr = "اوصل للقافلة العالقة ووصّلها للمخرج" } } },

            new Stage { n = 6, chapter = 1, titleAr = "جزر البحر الأحمر", placeAr = "السعودية", verbAr = "اعتراض · التركيز", car = Barq, music = "mus_pursuit", cash = 10000,
                howAr = "حمد كسر شبكة الإشارات. موكب الصقّار المصفّح على الطريق الساحلي: الحقهم، وإذا قربت اضغط التركيز .. الوقت يبطى، والمس الكفرات عشان تطلقها.",
                before = new[] { B("story_desert_run", Hamad, "أنا حمد. معي لابتوب وراديو الشرطة. الإشارات خضرا لك لين الجسر .. بعدها إنت وحظك."),
                                 B("story_k_police", Detective, "الموكب فيه شحنة الصقّار. وقّفه .. بس لا أحد يموت.") },
                after = new[] { B("story_k_crew", Hamad, "الموكب وقف .. والشحنة طلعت قطع سيارات مهرّبة. الصقّار ما يدري إنه إنت. للحين.") },
                phases = new[] { new Phase { kind = Kind.Interception, count = 3, police = false, stars = new long[] { 1, 70, 110 }, goalAr = "وقّف ٣ سيارات من الموكب: اضغط التركيز والمس الكفرات" } } },

            new Stage { n = 7, chapter = 1, titleAr = "دفتر التراث", placeAr = "السعودية", verbAr = "ملاحة · تصوير", car = Dhib, music = "M08_mus_desert_loop", cash = 9000,
                howAr = "اتبع أدلّة القيّم بين القلاع والقرى. بالمناطق التراثية السرعة محدودة .. وصوّر النقاط اللي يبيها.",
                before = new[] { B("story_hist_founding", Shaikha, "القيّم ترك لنا أدلّة. داخل الحدود التراثية لا تزيد عن ٤٠ .. برّاها سوق مثل ما تبي.") },
                after = new[] { B("story_hist_founding", Shaikha, "الصور وصلت للقيّم. والطريق اللي لقيناه .. نفس طريق شاحنات الصقّار.") },
                phases = new[] {
                    new Phase { kind = Kind.Navigation, count = 6, heritage = true, seconds = 200f, goalAr = "اتبع دفتر الطريق .. وخفّف بالمناطق التراثية" },
                    new Phase { kind = Kind.Photo, count = 2, stars = new long[] { 1, 2, 3 }, goalAr = "صوّر نقطتين للقيّم" } } },

            new Stage { n = 8, chapter = 1, titleAr = "مبارزة الأنوار", placeAr = "الإمارات", verbAr = "قدّام ووراه بسرعة", car = Barq, music = "M09_mus_gulf_highway_loop", cash = 11000,
                howAr = "حلبة المدينة المسكّرة تحت الأنوار ضد أفضل سوّاق عند الصقّار. جولة قدّامه لا تخليه يقرب، وجولة وراه لا تبعد عنه.",
                before = new[] { B("story_k_towers", Saqqar, "هذا سوّاقي الأول. إذا غلبته .. تصير من الدايرة.") },
                after = new[] { B("story_k_crew", Hamad, "صرت من الدايرة. حط عينك على كل شي .. وأذنك على الراديو.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Zafir, duel = true, stars = new long[] { 55, 72, 86 }, goalAr = "قدّامه ووراه: جولتين بأعلى سرعة" } } },

            new Stage { n = 9, chapter = 1, titleAr = "قافلة مهرجان الهجن", placeAr = "قطر", verbAr = "قافلة خدمة", car = Dhib, music = "M09_mus_gulf_highway_loop", cash = 9000,
                howAr = "وصّل لوازم المهرجان بالوقت. الحمولة تتأذى من كل صدمة، وبمناطق الهجن خفّف .. الهجن ما تنزعج.",
                before = new[] { B("story_k_camp", Shaikha, "الهجن عندها حق الطريق. المهرجان ينطر اللوازم .. والجمهور يطالعك.") },
                after = new[] { B("story_k_camp", Shaikha, "وصلت والحمولة سليمة. المهرجان عازمك على العرض.") },
                phases = new[] { new Phase { kind = Kind.Convoy, herd = true, seconds = 150f, stars = new long[] { 60, 80, 95 }, goalAr = "وصّل الحمولة سليمة .. وخفّف عند الهجن" } } },

            new Stage { n = 10, chapter = 1, titleAr = "عبور الوادي", placeAr = "عُمان", verbAr = "استكشاف", car = Dhib, music = "M08_mus_desert_loop", cash = 9000,
                howAr = "ثلاث مخاضات بالوادي. اقرأ عمق الماي: ادخل بهدوء تحت ٢٥ وخلّ البانزين ثابت. إذا دخلت بسرعة الماي يدخل الماكينة.",
                before = new[] { B("story_k_dunes", Shaikha, "الوادي ما يسامح. الماي يغطي الصخر .. ادخل ببطء، وارجع بالسيارة سليمة.") },
                after = new[] { B("story_k_dunes", Shaikha, "عديت الثلاث وما ضيّعت شي. الطريق بالوادي صار على خريطة الربع.") },
                phases = new[] { new Phase { kind = Kind.Navigation, count = 5, water = true, seconds = 220f, stars = new long[] { 1, 60, 100 }, goalAr = "اعبر المخاضات الثلاث تحت ٢٥ كم/س" } } },

            new Stage { n = 11, chapter = 1, titleAr = "سباق ساحل اللؤلؤ", placeAr = "البحرين", verbAr = "سباق ساحلي", car = Zafir, music = "M09_mus_gulf_highway_loop", cash = 11000,
                howAr = "سباق على الساحل والهوا عرضي. رجاله بيحاولون يحاصرونك عند الميناء .. لا تخليهم يسكّرون عليك.",
                before = new[] { B("story_k_crew", Mutheeb, "رجال الصقّار بالسباق. ما يبونك تفوز .. يبونك تطيح.") },
                after = new[] { B("story_ch1_mutheeb", Mutheeb, "سقتها نظيف وهم يدفون. احترامي .. يا ولد سلوى.") },
                phases = new[] { new Phase { kind = Kind.Race, count = 3, aggressive = true, wind = true, stars = new long[] { 1, 2, 3 }, goalAr = "خلك الأول .. ولا تخليهم يحاصرونك" } } },

            new Stage { n = 12, chapter = 1, titleAr = "نهائي تاندم الخليج", placeAr = "البحرين", verbAr = "نهائي البطولة", car = null, music = "M10_mus_stadium_loop", cash = 15000,
                howAr = "النهائي ضد فريق منافس لمثيب. جولتين، لطيفة تحكم. الفوز يعطيك دعوة بيروت.",
                before = new[] { B("story_k_crew", Latifa, "النهائي. نفس القوانين .. والغلطة هني تكلّف البطولة."),
                                 B("story_ch1_mutheeb", Mutheeb, "أنا معك الليلة. إذا فزت .. أنا بفريقك.") },
                after = new[] { B("story_k_falconer", Saqqar, "بطل الخليج. بيروت تنطرك .. وريتا تبي تشوف إذا تستاهل."),
                                B("story_k_police", Detective, "بيروت يعني الدايرة الداخلية. من هني .. كل خطوة أخطر.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Sahm, stars = new long[] { 62, 78, 90 }, goalAr = "النهائي: تاندم محكّم، جولتين" } } },

            // ======================================================= Chapter II, The Levant
            new Stage { n = 13, chapter = 2, titleAr = "كورنيش الغروب", placeAr = "بيروت", verbAr = "تفحيط · تصوير", car = Sahm, music = "M13_mus_levant_coast_loop", cash = 10000,
                howAr = "قحّص على الكورنيش وقت الغروب قدّام ربع ريتا، وبعدها صوّر البحر من النقطة.",
                before = new[] { B("story_k_beirut", Rita, "أنا ريتا. بيروت مو ساحة .. بيروت امتحان. ورّني شو عندك.") },
                after = new[] { B("story_k_beirut", Rita, "مش بطّال. بس الجبل غير البحر .. بكرا منشوف.") },
                phases = new[] {
                    new Phase { kind = Kind.DriftBattle, seconds = 75f, stars = new long[] { 2500, 7500, 15000 }, goalAr = "قحّص على الكورنيش قدّام ربع ريتا" },
                    new Phase { kind = Kind.Photo, count = 1, goalAr = "صوّر الغروب على البحر" } } },

            new Stage { n = 14, chapter = 2, titleAr = "مبارزة سوق الليل", placeAr = "وسط بيروت", verbAr = "دقّة", car = Zafir, music = "M13_mus_levant_coast_loop", cash = 11000,
                howAr = "محيط السوق المسكّر بعد الإغلاق. مر من البوابات بدقّة: الخط النظيف أهم من الزاوية، وكل لمسة لبوابة ثواني عليك.",
                before = new[] { B("story_k_beirut", Rita, "هون الزاوية ما بتنفع. الدقّة. بوابة ورا بوابة.") },
                after = new[] { B("story_k_beirut", Rita, "نظيف. صرت تفهم.") },
                phases = new[] { new Phase { kind = Kind.Gates, count = 12, seconds = 120f, stars = new long[] { 1, 25, 45 }, goalAr = "مر من البوابات بدون ما تلمسها" } } },

            new Stage { n = 15, chapter = 2, titleAr = "تتابع ميناء جونية", placeAr = "الساحل اللبناني", verbAr = "توصيل تحت النار", car = Barq, music = "mus_pursuit", cash = 12000,
                howAr = "وصّل القطعة لورشة الميناء. رجاله وراك بالميناء .. القطعة تتأذى من كل صدمة.",
                before = new[] { B("story_k_crew", Rita, "القطعة لازم توصل الليلة. رجال الصقّار عرفوا .. وهني بالميناء.") },
                after = new[] { B("story_k_crew", BuNabeel, "القطعة وصلت. ورشة الميناء تقول: الصقّار يشحن من هني.") },
                phases = new[] { new Phase { kind = Kind.Convoy, count = 2, aggressive = true, seconds = 140f, stars = new long[] { 50, 75, 92 }, goalAr = "وصّل القطعة سليمة .. ورجاله وراك" } } },

            new Stage { n = 16, chapter = 2, titleAr = "دفتر وادي جعيتا", placeAr = "منطقة جعيتا", verbAr = "ملاحة", car = Dhib, music = "M14_mus_mountains_loop", cash = 10000,
                howAr = "طرق الوادي لنقطة المراقبة. اتبع ملاحظات الطريق .. والمغارة محمية، لا تقرّب منها.",
                before = new[] { B("story_k_dunes", Shaikha, "من نقطة المراقبة تشوف الطريق اللي يستخدمونه. المغارة محمية .. نمر من فوقها بس.") },
                after = new[] { B("story_k_dunes", Shaikha, "شفتهم؟ نفس الشاحنات .. نفس الرقم.") },
                phases = new[] { new Phase { kind = Kind.Navigation, count = 7, seconds = 210f, stars = new long[] { 1, 50, 95 }, goalAr = "اتبع دفتر الطريق لنقطة المراقبة" } } },

            new Stage { n = 17, chapter = 2, titleAr = "قبضة البرد", placeAr = "فاريا", verbAr = "مدرسة الثلج · مطاردة", car = Sahm, weather = WeatherSystem.State.Snow, music = "M14_mus_mountains_loop", cash = 12000,
                howAr = "الثلج والجليد. أول شي تدرّب على البوابات: ادخل بدري وخفيف. بعدها الدورية وراك على الجليد.",
                before = new[] { B("story_k_beirut", Rita, "على الجليد البانزين عدوّك. لمسة خفيفة .. وخلّ السيارة تمشي.") },
                after = new[] { B("story_k_beirut", Rita, "ضيّعتهم على الجليد؟ صرت جبلي.") },
                phases = new[] {
                    new Phase { kind = Kind.Gates, count = 8, seconds = 90f, to = 0.5f, goalAr = "مدرسة الثلج: البوابات على الجليد" },
                    new Phase { kind = Kind.Escape, count = 2, police = true, from = 0.5f, stars = new long[] { 1, 45, 70 }, goalAr = "الدورية وراك على الجليد .. ضيّعهم" } } },

            new Stage { n = 18, chapter = 2, titleAr = "مراقبة الأرز", placeAr = "غابات الأرز", verbAr = "رصد · وضع الشبح", car = null, weather = WeatherSystem.State.Storm, music = "M04_mus_stakeout_loop", cash = 12000,
                howAr = "الهليكوبتر يدوّر بالضباب. اوقف تحت الأشجار وطفّي المكينة والأنوار (وضع الشبح) لين يعدّي الضوء. وصل للنزل وعلّم الحرس بالعدسة.",
                before = new[] { B("story_k_police", Detective, "نزل الصقّار بالجبل. الهليكوبتر يحرسه .. السيارة الباردة ما تبين بالحراري.") },
                after = new[] { B("story_k_police", Detective, "الصور توصّلنا لطريق التهريب. بس انتبه .. أحد قريب منك يحكي.") },
                phases = new[] {
                    new Phase { kind = Kind.Ghost, count = 3, goalAr = "طفّي المكينة تحت الأشجار لين يعدّي ضوء الهليكوبتر" },
                    new Phase { kind = Kind.Stakeout, count = 3, seconds = 80f, stars = new long[] { 1, 30, 55 }, goalAr = "علّم ٣ من حرس النزل بالعدسة" } } },

            new Stage { n = 19, chapter = 2, titleAr = "نزول بشرّي", placeAr = "بشرّي", verbAr = "مبارزة منعطفات", car = Zafir, music = "M14_mus_mountains_loop", cash = 13000,
                howAr = "نزول ضد رجاله على منعطفات الدبوس. الفرامل ونقل الوزن: فرّم قبل المنعطف، مو فيه.",
                before = new[] { B("story_k_beirut", Rita, "بالنزول الفرامل هي الدركسون. فرّم دغري .. وبعدين لف.") },
                after = new[] { B("story_k_beirut", Rita, "سبقتهم بالنزول. أنا بفريقك.") },
                phases = new[] { new Phase { kind = Kind.Race, count = 2, aggressive = true, stars = new long[] { 1, 2, 3 }, goalAr = "انزل قبلهم .. ولا تطيح بالمنعطفات" } } },

            new Stage { n = 20, chapter = 2, titleAr = "حصى البقاع", placeAr = "سهل البقاع", verbAr = "رالي", car = Dhib, music = "M14_mus_mountains_loop", cash = 12000,
                howAr = "رالي حصى مع ملاحظات ريتا. بالنص وقفة صيانة: اوقف بالمربع عشان يصلحون السيارة.",
                before = new[] { B("story_k_beirut", Rita, "أنا أقرا لك الملاحظات. إنت سوق. وبالنص في صيانة .. لا تعدّيها.") },
                after = new[] { B("story_k_crew", Jad, "وقت قوي! أنا جاد .. منظم البطولة. شو رأيك تدخل اللفانت؟") },
                phases = new[] { new Phase { kind = Kind.TimeTrial, service = true, seconds = 150f, stars = new long[] { 1, 30, 55 }, goalAr = "رالي الحصى .. ووقفة الصيانة بالنص" } } },

            new Stage { n = 21, chapter = 2, titleAr = "بعثة بعلبك", placeAr = "منطقة بعلبك", verbAr = "بعثة", car = Dhib, music = "M08_mus_desert_loop", cash = 12000,
                howAr = "طرق خيالية برّا المواقع المحمية. اتبع الدفتر وخفّف بالمناطق التراثية، وصوّر الشاحنات المخفية.",
                before = new[] { B("story_hist_founding", Shaikha, "طريق التهريب يمر هني. المواقع محمية .. نصوّر من بعيد.") },
                after = new[] { B("story_k_police", Detective, "هذي الشاحنات نفسها. الطريق صار واضح .. والصقّار قاعد يسأل عنك.") },
                phases = new[] {
                    new Phase { kind = Kind.Navigation, count = 5, heritage = true, seconds = 180f, goalAr = "اتبع الدفتر برّا المواقع المحمية" },
                    new Phase { kind = Kind.Photo, count = 2, stars = new long[] { 1, 2, 3 }, goalAr = "صوّر الشاحنات المخفية" } } },

            new Stage { n = 22, chapter = 2, titleAr = "ملاحة الوادي الأحمر", placeAr = "الأردن", verbAr = "ملاحة · هروب", car = Dhib, music = "M08_mus_desert_loop", cash = 13000,
                howAr = "دفتر الطريق بالوادي، وبعدين جواسيسه يشوفونك .. اهرب.",
                before = new[] { B("story_k_dunes", Shaikha, "الوادي الأحمر .. رجاله على الحواف يراقبون.") },
                after = new[] { B("story_k_dunes", Shaikha, "ضيّعناهم. بس سرقوا قافلة الربع .. لازم نرجعها.") },
                phases = new[] {
                    new Phase { kind = Kind.Navigation, count = 4, seconds = 150f, to = 0.55f, goalAr = "اتبع الدفتر بالوادي" },
                    new Phase { kind = Kind.Escape, count = 2, heli = true, from = 0.55f, stars = new long[] { 1, 40, 70 }, goalAr = "جواسيسه شافوك .. اهرب" } } },

            new Stage { n = 23, chapter = 2, titleAr = "استرجاع قافلة الوادي", placeAr = "الأردن", verbAr = "استرجاع · اشتباك", car = Jamuh, music = "M05_mus_shootout_loop", cash = 14000,
                howAr = "رجّع قافلة الربع من مخيمه. السيارة ساترك .. وبعدين قد القافلة للمخرج.",
                before = new[] { B("story_k_camp", BuNabeel, "ركّبت لك الجموح ومعها المسدس. القافلة فيها شغل سنة .. رجّعها.") },
                after = new[] { B("story_k_camp", BuNabeel, "رجعت القافلة. الحين الصقّار يعرف إن في أحد يلعب عليه.") },
                phases = new[] {
                    new Phase { kind = Kind.Shootout, count = 5, goalAr = "رجاله بالمخيم .. خلّ السيارة ساتر" },
                    new Phase { kind = Kind.Rescue, seconds = 160f, stars = new long[] { 1, 50, 90 }, goalAr = "قد القافلة برّا الوادي" } } },

            new Stage { n = 24, chapter = 2, titleAr = "دعوة المشرق", placeAr = "لبنان", verbAr = "نهائي · خيانة", car = null, music = "M10_mus_stadium_loop", cash = 18000,
                howAr = "نهائي المشرق. تاندم محكّم، جولتين. وبعدها .. لازم تختار.",
                before = new[] { B("story_k_crew", Jad, "الليلة النهائي. كل شي جاهز .. ثق فيني.") },
                after = new[] { B("story_ch2_betrayal", Rita, "جاد باع إعداداتك واسمك للصقّار مقابل راعي. هو يعرف مين إنت الحين."),
                                B("story_ch2_betrayal", Mutheeb, "تبي تتحداه قدّام الكل، ولا تسكّرها بينكم؟ القرار لك.") },
                phases = new[] { new Phase { kind = Kind.Tandem, rival = Barq, stars = new long[] { 64, 80, 92 }, goalAr = "نهائي المشرق: تاندم محكّم" } } },

            // ======================================================= Chapter III, The Legendary Expedition
            new Stage { n = 25, chapter = 3, titleAr = "هزّة الأطلسي", placeAr = "المغرب", verbAr = "مطاردة", car = Barq, music = "mus_pursuit", cash = 14000,
                howAr = "انكشف غطاك. رجاله وراك على المنحدرات .. اهرب.",
                before = new[] { B("story_k_falconer", Saqqar, "كنت تصوّر لي .. ولهم. من الليلة إنت مطلوب.") },
                after = new[] { B("story_k_crew", Hamad, "ضيّعناهم. الطريق للبطولة الكبرى يمر بالمغرب ومصر وتونس .. وهو وراك بكل خطوة.") },
                phases = new[] { new Phase { kind = Kind.Escape, count = 3, aggressive = true, stars = new long[] { 1, 45, 75 }, goalAr = "رجاله وراك على المنحدرات .. اهرب" } } },

            new Stage { n = 26, chapter = 3, titleAr = "منعطفات الأطلس", placeAr = "المغرب", verbAr = "صعود منعطفات", car = Zafir, music = "M15_mus_north_africa_loop", cash = 14000,
                howAr = "صعود على المنعطفات والهليكوبتر فوقك. كل ما بطّأت .. ضوّه لقاك.",
                before = new[] { B("story_k_beirut", Rita, "الصعود عكس النزول: البانزين بدري، والفرامل خفيفة.") },
                after = new[] { B("story_k_beirut", Rita, "فوق. الهليكوبتر رجع .. ما لقى شي.") },
                phases = new[] { new Phase { kind = Kind.TimeTrial, heli = true, seconds = 140f, stars = new long[] { 1, 25, 45 }, goalAr = "اصعد قبل لا يخلص الوقت .. والهليكوبتر فوقك" } } },

            new Stage { n = 27, chapter = 3, titleAr = "دفتر الواحة", placeAr = "المغرب", verbAr = "ملاحة", car = Dhib, music = "M15_mus_north_africa_loop", cash = 13000,
                howAr = "لاقِ طريق الواحة المخفي اللي تستخدمه العصابة. اتبع الاتجاه والعلامات.",
                before = new[] { B("story_k_dunes", Shaikha, "الواحة ما تبين إلا لمن يقرا العلامات. اتبع الاتجاه، مو الطريق.") },
                after = new[] { B("story_k_dunes", Shaikha, "لقيناها. شاحنة القطع واقفة بساحة بالمدينة .. محروسة.") },
                phases = new[] { new Phase { kind = Kind.Navigation, count = 6, seconds = 200f, stars = new long[] { 1, 50, 90 }, goalAr = "اتبع العلامات لطريق الواحة" } } },

            new Stage { n = 28, chapter = 3, titleAr = "تتابع الخدمة الليلي", placeAr = "المغرب", verbAr = "سطو", car = Jamuh, music = "M16_mus_heist_loop", cash = 16000,
                howAr = "ادخل الساحة المحروسة بهدوء: الأنوار طافية وسرعة بطيئة، لا تدخل نظر الحرس. خذ شاحنة القطع .. واهرب.",
                before = new[] { B("story_k_crew", BuNabeel, "قطعنا كلها بهالشاحنة. ادخل مثل الظل .. واطلع مثل الريح.") },
                after = new[] { B("story_k_crew", BuNabeel, "رجعت القطع! الحين نقدر نبني لك سيارة البطولة.") },
                phases = new[] {
                    new Phase { kind = Kind.Heist, count = 4, goalAr = "اوصل للشاحنة بدون ما يشوفك الحرس" },
                    new Phase { kind = Kind.Escape, count = 3, stars = new long[] { 1, 45, 75 }, goalAr = "خذت الشاحنة! اهرب" } } },

            new Stage { n = 29, chapter = 3, titleAr = "رياح البحر الأحمر", placeAr = "مصر", verbAr = "سباق", car = Barq, music = "M15_mus_north_africa_loop", cash = 15000,
                howAr = "سباق ساحلي ضد سوّاقينه والهوا العرضي يدفّك. صحّح بدري.",
                before = new[] { B("story_k_crew", Mutheeb, "الهوا هني يقلب السيارة. صحّح قبل لا يدفّك.") },
                after = new[] { B("story_k_crew", Mutheeb, "الأول! وهم يدفّون وما قدروا.") },
                phases = new[] { new Phase { kind = Kind.Race, count = 3, wind = true, stars = new long[] { 1, 2, 3 }, goalAr = "خلك الأول .. والهوا عرضي" } } },

            new Stage { n = 30, chapter = 3, titleAr = "تحمّل الطريق الصحراوي", placeAr = "مصر", verbAr = "تحمّل · اعتراض", car = Jamuh, music = "mus_pursuit", cash = 16000,
                howAr = "طريق طويل. اعترض شاحنات الإمداد: اضغط التركيز والمس الكفرات.",
                before = new[] { B("story_desert_run", Hamad, "ثلاث شاحنات إمداد على الطريق. وقّفها .. وتنقطع إمداداته عن البطولة.") },
                after = new[] { B("story_desert_run", Hamad, "وقفت الثلاث. هو الحين يدري إن الوقت ضاق عليه.") },
                phases = new[] { new Phase { kind = Kind.Interception, count = 3, enemy = "tr_pickup", stars = new long[] { 1, 60, 100 }, goalAr = "وقّف ٣ شاحنات إمداد بالتركيز" } } },

            new Stage { n = 31, chapter = 3, titleAr = "إمداد الواحة", placeAr = "مصر", verbAr = "قافلة إنقاذ", car = Dhib, weather = WeatherSystem.State.Dust, music = "M08_mus_desert_loop", cash = 14000,
                howAr = "القرية مقطوعة والغبار جاي. وصّل الإمدادات سليمة.",
                before = new[] { B("story_k_dunes", Shaikha, "القرية ما عندها إلا إحنا. الغبار بيقفل الطريق .. خلنا نوصل.") },
                after = new[] { B("story_k_dunes", Shaikha, "وصلت. القرية تقول شكراً .. وتقول إن رجاله مرّوا من هني.") },
                phases = new[] { new Phase { kind = Kind.Convoy, dust = true, seconds = 170f, stars = new long[] { 60, 80, 95 }, goalAr = "وصّل الإمدادات بالغبار" } } },

            new Stage { n = 32, chapter = 3, titleAr = "رالي المنحدر", placeAr = "مصر", verbAr = "رالي", car = Zafir, music = "M15_mus_north_africa_loop", cash = 15000,
                howAr = "نزول المنحدر مع نداءات المساعد. اسمع الملاحظة، ونفّذ.",
                before = new[] { B("story_k_beirut", Rita, "أنا جنبك. اسمع ملاحظاتي بس.") },
                after = new[] { B("story_k_beirut", Rita, "هذا الوقت يكفي للبطولة. باقي تونس.") },
                phases = new[] { new Phase { kind = Kind.TimeTrial, seconds = 130f, stars = new long[] { 1, 25, 45 }, goalAr = "رالي المنحدر مع الملاحظات" } } },

            new Stage { n = 33, chapter = 3, titleAr = "الهروب المصفّح", placeAr = "تونس", verbAr = "هروب · الصدمة", car = Jamuh, music = "M16_mus_heist_loop", cash = 18000,
                howAr = "الجموح المصفّحة ضد رجاله. اشحن الصدمة واضربهم برّا الطريق، ونط فوق الطلعات بالنيترو.",
                before = new[] { B("story_k_crew", BuNabeel, "صفّحت الجموح. السيارة الخفيفة ترتد .. بس هذي تدف. اضربهم.") },
                after = new[] { B("story_k_crew", BuNabeel, "طيّحتهم كلهم. الصقّار ما باقي له إلا إنت .. والبطولة.") },
                phases = new[] { new Phase { kind = Kind.Slam, count = 3, ramps = true, stars = new long[] { 1, 50, 80 }, goalAr = "طيّح ٣ من رجاله بالصدمة" } } },

            new Stage { n = 34, chapter = 3, titleAr = "استرجاع الطعوس", placeAr = "تونس", verbAr = "استرجاع", car = Dhib, music = "M08_mus_desert_loop", cash = 15000,
                howAr = "سيارة ريتا علقت بالطعوس. وصلها قبل رجاله، وطلّعها.",
                before = new[] { B("story_k_dunes", Rita, "سيارتي غرزت. رجاله جايين .. أسرع.") },
                after = new[] { B("story_k_dunes", Rita, "بتمون عليّ للأبد. يلّا .. على الساحل.") },
                phases = new[] { new Phase { kind = Kind.Rescue, count = 2, seconds = 180f, stars = new long[] { 1, 50, 90 }, goalAr = "اوصل لسيارة ريتا قبل رجاله .. وطلّعها" } } },

            new Stage { n = 35, chapter = 3, titleAr = "المواجهة على الساحل", placeAr = "تونس", verbAr = "هجوم · مواجهة", car = null, music = "M17_mus_boss_loop", cash = 20000,
                howAr = "مجمّع الصقّار على الساحل. خلّ السيارة ساتر ضد حرسه، وبعدين هو بسيارته البيضا .. لا تخليه يهرب.",
                before = new[] { B("story_k_falconer", Saqqar, "تعال. نهيها على الساحل .. أنا وإنت.") },
                after = new[] { B("story_k_falconer", Saqqar, "غلبتني على الطريق .. بس البطولة الليلة. وهناك الكل يشوف.") },
                phases = new[] {
                    new Phase { kind = Kind.Shootout, count = 6, goalAr = "حرسه بالمجمّع .. خلّ السيارة ساتر" },
                    new Phase { kind = Kind.Tandem, rival = "tr_sedan_big", duel = true, stars = new long[] { 55, 72, 86 }, goalAr = "الصقّار بسيارته البيضا .. لا تخليه يهرب" } } },

            new Stage { n = 36, chapter = 3, titleAr = "البطولة العربية الكبرى", placeAr = "تونس", verbAr = "النهائي · القرار", car = null, music = "M10_mus_stadium_loop", cash = 30000,
                howAr = "النهائي الكبير. تاندم محكّم، لطيفة آخر صوت على خط البداية. وبعدها .. القرار لك.",
                before = new[] { B("story_k_crew", Latifa, "آخر نهائي. لا محسوبية .. اللي على الأسفلت ينحسب."),
                                 B("story_k_crew", Dalal, "الكراج كله وراك. سوق مثل ما علمتك.") },
                after = new StoryScene.Beat[0],
                phases = new[] {
                    new Phase { kind = Kind.Tandem, rival = Barq, stars = new long[] { 66, 82, 94 }, goalAr = "النهائي الكبير: تاندم محكّم" },
                    new Phase { kind = Kind.Choice, goalAr = "القرار" } } },
        };

        public static Stage Get(int n) => n >= 1 && n <= Stages.Count ? Stages[n - 1] : null;

        // ------------------------------------------------------------------ progress
        public static int StarsOf(int n) => PlayerPrefs.GetInt("dk_stage_" + n, 0);
        public static bool Done(int n) => StarsOf(n) > 0;
        public static bool Unlocked(int n) => n == 1 || Done(n - 1) || PreviewHooks.Active;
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

        public static string ChapterAr(int c) => c == 1 ? "الفصل الأول: الخليج" : c == 2 ? "الفصل الثاني: المشرق" : "الفصل الثالث: البعثة الأسطورية";
    }
}
