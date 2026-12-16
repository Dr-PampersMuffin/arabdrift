using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The first three minutes, scripted to the second (first launch only, no menu):
    /// 0:00 night at the Salwa roundabout, the crowd and the parked cars with hazards, the engine idling.
    /// 0:20 one instruction: drift at the roundabout. The first slide is easy and the crowd roars.
    /// 0:45 a لقطة on the next good slide: slow motion, low camera, horns.
    /// 1:30 بو صالح pulls up and challenges you; the battle is tuned so you win by a hair (if you drift at all).
    /// 3:00 the police siren. Then the title screen, the garage and the map.
    public class ColdOpen : MonoBehaviour
    {
        public static bool Running;
        /// First launch, a real device (never in tests or batch builds).
        public static bool Due
        {
            get
            {
                if (PreviewHooks.Active || Application.isBatchMode) return false;
                try { return PlayerPrefs.GetInt("dk_coldopen", 0) == 0 && !Story.IntroSeen; } catch { return false; }
            }
        }

        public GameFlow flow;
        public DriftCarController car;
        public DriveHUD hud;
        public DriftScorer scorer;

        public enum Stage { Arrive, FirstDrift, Laqta, Rival, Police, Done }
        public Stage stage = Stage.Arrive;
        bool advance;
        /// Tests: skip the current wait.
        public void Advance() => advance = true;

        GameObject hintRoot; Transform hintPanel; Text hintTxt; float hintT;

        IEnumerator Start()
        {
            Running = true;
            StreetRivals.Hold = true;
            yield return null;
            var rivals = Object.FindAnyObjectByType<StreetRivals>();
            hud.MissionTitle = "ليلة الدوّار";
            hud.MissionSub = "سلوى · ١٩٨٧";

            // 0:00 arrive
            hud.Pop("سلوى ١٩٨٧", UIKit.Gold);
            yield return Wait(2.6f);

            // 0:20 the one instruction
            stage = Stage.FirstDrift;
            hud.Say("co_meet", "por_abu_rashid", "بو نبيل:", "الليلة الكل طالع يشوف .. وريهم شغلك عند الدوّار!");
            Hint("دوس بانزين .. وعند الدوّار اسحب الهاندبريك وقحّص");
            long start = scorer.Total;
            float t = 0f;
            while (!advance && t < 50f && scorer.Total + scorer.Current - start < 250f) { t += Time.deltaTime; yield return null; }
            advance = false;
            HideHint();
            hud.Pop("كفو!", UIKit.Gold);
            yield return Wait(1.5f);

            // 0:45 the لقطة on the next good slide
            stage = Stage.Laqta;
            Hint("طوّل التقحيصة .. والزاوية كبيرة");
            t = 0f;
            while (!advance && t < 25f)
            {
                t += Time.deltaTime;
                if (t > 1f && scorer.Drifting && Mathf.Abs(car.DriftAngle) > 24f && car.SpeedKmh > 35f) { flow.driftCam.Laqta(); break; }
                yield return null;
            }
            advance = false;
            HideHint();
            yield return Wait(3.5f);

            // 1:30 بو صالح
            stage = Stage.Rival;
            StreetRivals.Hold = false; StreetRivals.FirstNight = true;
            if (rivals != null)
            {
                int asks = 0;
                rivals.Challenge(StreetRivals.Roster[0]); asks++;
                float wait = 0f;
                while (!advance)
                {
                    wait += Time.deltaTime;
                    if (rivals.state == StreetRivals.State.Result) break;
                    if (rivals.state == StreetRivals.State.Idle && wait > 3f)
                    {
                        // he could not pull up, or you said no and he drove off: once more, then on with the night
                        if (asks >= 2) break;
                        yield return Wait(5f);
                        rivals.Challenge(StreetRivals.Roster[0]); asks++; wait = 0f;
                    }
                    if (wait > 150f) break;
                    yield return null;
                }
                advance = false;
                if (rivals.state == StreetRivals.State.Result) yield return Wait(4.5f);
            }
            StreetRivals.FirstNight = false; StreetRivals.Hold = true;

            // 3:00 the police
            stage = Stage.Police;
            var pursuit = Object.FindAnyObjectByType<Pursuit>();
            if (pursuit != null) pursuit.ForceStart();
            hud.Pop("دورية!", new Color(0.4f, 0.85f, 1f));
            hud.Say("co_police", "por_abu_rashid", "بو نبيل:", "دورية! .. فك عنهم وتعال الكراج عندي، عندنا شغل");
            t = 0f;
            while (!advance && t < 8f) { t += Time.deltaTime; yield return null; }
            advance = false;
            Finish();
        }

        /// End of the first night: remember it, then the title screen in daylight.
        public void Finish()
        {
            if (stage == Stage.Done) return;
            stage = Stage.Done;
            StopAllCoroutines();
            StartCoroutine(Out());
        }

        IEnumerator Out()
        {
            try { PlayerPrefs.SetInt("dk_coldopen", 1); PlayerPrefs.Save(); } catch { }
            HideHint();
            yield return flow.Fade(1f, 0.7f);
            Running = false; StreetRivals.Hold = false; StreetRivals.FirstNight = false;
            Offers.FirstNightGift(GameFlow.I);   // the first night over: 100 pearls and a pointer to the paints
            Atmosphere.Apply(Atmosphere.Day);
            flow.ShowTitle();
            yield return flow.Fade(0f, 0.6f);
            flow.Toast("هلا بك بسلوى .. اضغط العب وابدأ القصة");
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (hintRoot != null) Destroy(hintRoot);
            if (stage != Stage.Done) { Running = false; StreetRivals.Hold = false; StreetRivals.FirstNight = false; }
        }

        IEnumerator Wait(float sec)
        {
            float t = 0f;
            while (!advance && t < sec) { t += Time.deltaTime; yield return null; }
            advance = false;
        }

        // ------------------------------------------------------------------ the hint banner (one line, pulsing)
        void Hint(string ar)
        {
            if (hintRoot == null)
            {
                var c = UIKit.MakeCanvas("DK_FirstNightHint", 35);
                hintRoot = c.gameObject;
                var p = UIKit.Panel(c.transform, "P", new Color(0.035f, 0.06f, 0.11f, 0.78f), "hud/panel_sharp");
                UIKit.Place(p.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(1180f, 104f));
                hintPanel = p.transform;
                UIKit.Outline(p.transform, UIKit.Gold, "hud/panel_sharp_outline");
                hintTxt = UIKit.Label(p.transform, "T", "", 46, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Stretch(hintTxt.rectTransform, 24f, 24f, 6f, 6f);
            }
            hintRoot.SetActive(true);
            hintTxt.text = UIKit.Ar(ar);
            UIKit.Fit(hintTxt, 30, 46);
            hintT = 0f;
        }

        void HideHint() { if (hintRoot != null) hintRoot.SetActive(false); }

        void Update()
        {
            if (hintRoot != null && hintRoot.activeSelf)
            {
                hintT += Time.unscaledDeltaTime;
                float s = 1f + 0.035f * Mathf.Sin(hintT * 5f);
                if (hintPanel != null) hintPanel.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
