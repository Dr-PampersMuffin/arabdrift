using UnityEngine;

namespace DriftKuwait
{
    /// The five cars of the bible (fictional names and badges): سهم GT ٧٧، جموح ٧٩، ظافر ٢٨٠، برق ٨٠، ذيب ٤٠, plus the patrol sedan.
    /// The ids are the old ones so saves, paint and parts carry over.
    /// Bodies come from Resources/DriftKuwait/Cars/<id>/ (Tripo model -> tools/art/car_prep.py -> body.obj + maps).
    /// A car without a 3D body yet still shows in the garage with its reference art and "قريباً" (coming soon).
    public class CarSpec
    {
        public string id, nameAr, nameEn, taglineAr, cylinderAr;
        public float topSpeed, accel, handling, braking, drift;      // garage bars, 0..10
        public float mass, baseTorque, maxRpm, turboSpool, boost;     // physics
        public float frontGrip, rearGrip, handbrakeGrip;
        // Drift DNA: how a slide feels. slideHold: grip after the peak (higher = slides hold longer and calmer, lower =
        // the tail snaps); driftLock: the steering lock you get once sideways (more = deeper angles).
        public float slideHold = 1.6f, driftLock = 46f;
        public bool turbo;
        public int rimSpokes;          // 0 = mesh/cross-spoke wheel
        public Color rimColor, rimLip;
        public string engineSet;       // engine: a live EngineVoice (deep6, deep6t, v8monster, deep4) or a loop set Audio/<set>_idle|2000|4000|6000
        public bool police;
        // workshop tuning (Tuning.Effective)
        public float rideDrop, springMul = 1f, antiRollMul = 1f;
        public int paintIndex;
        public CarSpec Clone() => (CarSpec)MemberwiseClone();
    }

    public static class CarCatalog
    {
        public static readonly CarSpec[] Garage =
        {
            new CarSpec { id = "shaheen", nameAr = "برق ٨٠", nameEn = "BARQ 80", taglineAr = "تيربو .. ثبّت السيارة قبل المنعطف", cylinderAr = "تيربو ٦ سلندر", slideHold = 1.55f, driftLock = 48f,   // light and eager: flicks in fast
                topSpeed = 7.4f, accel = 7.8f, handling = 7.2f, braking = 6.8f, drift = 8.0f,
                mass = 1150f, baseTorque = 175f, maxRpm = 7200f, turboSpool = 0.55f, boost = 0.55f, turbo = true,
                frontGrip = 1.15f, rearGrip = 1.0f, handbrakeGrip = 0.42f,
                rimSpokes = 8, rimColor = new Color(0.17f, 0.17f, 0.18f), rimLip = new Color(0.82f, 0.82f, 0.84f), engineSet = "q8_barq" },
            new CarSpec { id = "ghazal", nameAr = "ظافر ٢٨٠", nameEn = "ZAFIR 280", taglineAr = "خفيفة وسريعة الدوران .. حطها بدقة", cylinderAr = "٦ سلندر خفيف", slideHold = 1.85f, driftLock = 52f,   // the angle machine: long, calm, deep
                topSpeed = 7.8f, accel = 6.6f, handling = 7.6f, braking = 6.5f, drift = 8.4f,
                mass = 1250f, baseTorque = 215f, maxRpm = 6600f, turboSpool = 0.7f, boost = 0.35f, turbo = true,
                frontGrip = 1.12f, rearGrip = 1.0f, handbrakeGrip = 0.45f,
                rimSpokes = 0, rimColor = new Color(0.78f, 0.78f, 0.8f), rimLip = new Color(0.85f, 0.85f, 0.87f), engineSet = "q8_zafir" },
            new CarSpec { id = "faris", nameAr = "جموح ٧٩", nameEn = "JAMUH 79", taglineAr = "عزم قوي .. غذّ البانزين لا تفتحه فجأة", cylinderAr = "V8 ٥٫٠", slideHold = 1.4f, driftLock = 44f,   // muscle: the tail snaps, catch it
                topSpeed = 8.0f, accel = 8.4f, handling = 5.8f, braking = 6.0f, drift = 7.6f,
                mass = 1380f, baseTorque = 360f, maxRpm = 6000f, turboSpool = 0.1f, boost = 0f, turbo = false,
                frontGrip = 1.1f, rearGrip = 0.92f, handbrakeGrip = 0.4f,
                rimSpokes = 10, rimColor = new Color(0.75f, 0.75f, 0.77f), rimLip = new Color(0.8f, 0.8f, 0.82f), engineSet = "q8_jamuh" },
            new CarSpec { id = "wanait", nameAr = "ذيب ٤٠", nameEn = "DHIB 40", taglineAr = "ذيب البر .. اقرأ الطعس وخل الزخم", cylinderAr = "٦ سلندر ٤×٤", slideHold = 1.5f, driftLock = 42f,   // a pickup: short angles, built for sand
                topSpeed = 5.6f, accel = 5.4f, handling = 5.2f, braking = 5.6f, drift = 6.2f,
                mass = 1320f, baseTorque = 190f, maxRpm = 5400f, turboSpool = 0.1f, boost = 0f, turbo = false,
                frontGrip = 1.05f, rearGrip = 0.95f, handbrakeGrip = 0.38f,
                rimSpokes = 5, rimColor = new Color(0.86f, 0.86f, 0.88f), rimLip = new Color(0.86f, 0.86f, 0.88f), engineSet = "q8_dhib" },
            new CarSpec { id = "abusitta", nameAr = "سهم GT ٧٧", nameEn = "SAHM GT 77", taglineAr = "متوازنة ومسامحة .. اربط منعطفين بسحبة وحدة", cylinderAr = "٦ سلندر", slideHold = 1.8f, driftLock = 50f,   // quiet power: long smooth slides
                topSpeed = 7.0f, accel = 6.5f, handling = 6.0f, braking = 6.8f, drift = 8.5f,
                mass = 1360f, baseTorque = 240f, maxRpm = 6200f, turboSpool = 0.1f, boost = 0f, turbo = false,
                frontGrip = 1.12f, rearGrip = 0.97f, handbrakeGrip = 0.44f,
                rimSpokes = 0, rimColor = new Color(0.78f, 0.62f, 0.30f), rimLip = new Color(0.88f, 0.88f, 0.9f), engineSet = "q8_sahm" },
        };

        public static readonly CarSpec Patrol = new CarSpec
        {
            id = "dawriya", nameAr = "دورية سيدان", nameEn = "PATROL", taglineAr = "الدورية", cylinderAr = "V8", police = true,
            mass = 1700f, baseTorque = 330f, maxRpm = 5200f, turboSpool = 0.1f, boost = 0f,
            frontGrip = 1.1f, rearGrip = 1.05f, handbrakeGrip = 0.5f,
            rimSpokes = 0, rimColor = new Color(0.08f, 0.08f, 0.08f), rimLip = new Color(0.6f, 0.6f, 0.62f), engineSet = "cobra",
        };

        static readonly System.Collections.Generic.Dictionary<string, CarSpec> extra = new System.Collections.Generic.Dictionary<string, CarSpec>();

        public static CarSpec Get(string id)
        {
            foreach (var c in Garage) if (c.id == id) return c;
            if (id == Patrol.id) return Patrol;
            // Everyday traffic cars (tr_*): their own bodies, plain steel wheels, a generic engine.
            if (id != null && id.StartsWith("tr_") && Has3D(id))
            {
                if (!extra.TryGetValue(id, out var t))
                    extra[id] = t = new CarSpec { id = id, nameAr = "", nameEn = id, taglineAr = "", cylinderAr = "",
                        mass = 1350f, baseTorque = 200f, maxRpm = 5800f, turboSpool = 0.1f, boost = 0f,
                        frontGrip = 1.1f, rearGrip = 1.0f, handbrakeGrip = 0.45f,
                        rimSpokes = id == "tr_safari" ? 6 : 0, rimColor = new Color(0.62f, 0.62f, 0.64f), rimLip = new Color(0.7f, 0.7f, 0.72f), engineSet = id == "tr_safari" ? "v8" : id == "tr_taxi" ? "cobra_taxi" : id == "tr_pickup" ? "cobra_pickup" : id == "tr_sedan_big" ? "cobra_sheikh" : "six" };   // سفاري: six-spoke alloys, a big V8; the taxi: a real V8 rumble
                return t;
            }
            return Garage[0];
        }

        public static bool Has3D(string id) => Resources.Load<TextAsset>($"DriftKuwait/Cars/{id}/car") != null;

        const string SelKey = "dk_selected_car";
        public static string SelectedId
        {
            get { try { return PlayerPrefs.GetString(SelKey, "shaheen"); } catch { return "shaheen"; } }
            set { try { PlayerPrefs.SetString(SelKey, value); PlayerPrefs.Save(); } catch { } }
        }
    }
}
