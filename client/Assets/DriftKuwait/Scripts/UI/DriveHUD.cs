using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Driving HUD (reference: the night pursuit mock-up). Right-to-left Arabic layout, Eastern Arabic numerals:
    ///  top-left   pause + mission panel          top-right  score, multiplier, callout, chain breakdown
    ///  right edge camera / lights / horn / more  bottom-centre drift angle + radio/dialogue subtitles
    ///  bottom-left minimap, location, chase level, steering (buttons, wheel or tilt)
    ///  bottom-right rev gauge with speed and gear, handbrake, brake and gas pedals
    public class DriveHUD : MonoBehaviour
    {
        GameFlow flow;
        DriftCarController car;
        DriftScorer scorer;
        DriftCamera cam;

        Image scorePlate;
        /// Set by the running event (null = free roam text).
        public string MissionTitle, MissionSub, MissionTime;
        /// During an event: the number the event is judged on (shown big, top right). -1 = free drive (total score).
        public long JudgedValue = -1;
        /// Street tafheet: show the move combo instead of the drift chain.
        public TafheetMoves Moves;
        // The live star bar (score events): the three targets on a track, your score filling it, the gap to the next star.
        GameObject starRoot; RectTransform starFill; Image[] starTicks = new Image[3]; RectTransform[] starTickRt = new RectTransform[3];
        Text starGap; long[] starTargets; long starValue; float starShown;
        const float StarW = 556f;
        string starClock = "";
        public void SetStars(long value, long[] targets, string clock = "") { starTargets = targets; starValue = value; starClock = clock ?? ""; }
        public void ClearStars() { starTargets = null; }
        public bool StarsShown => starRoot != null && starRoot.activeSelf;
        /// The subtitle box is up (the guide button under it steps aside).
        public bool DialogOpen => dialogRoot != null && dialogRoot.activeSelf;
        GameObject shiftUp, shiftDown;
        Text totalTxt, chainTxt, multTxt, calloutTxt, angleTxt, speedTxt, gearTxt, turboTxt, missionTitle, missionSub, missionTime;
        Text[] breakdown = new Text[3];
        GameObject breakdownRoot, multRoot, heatRoot, dialogRoot;
        Image[] angleSegs, flames;
        RectTransform needle;
        Image dialogPortrait;
        Text dialogName, dialogText;
        float calloutTimer, dialogTimer, shownTotal;
        RawImage minimap;
        RectTransform minimapRoot, locRoot;
        GameObject moveListRoot; int seenLanded; float moveFlash;
        Text locName, locSub; float placeT; (string name, string sub) placeNow = ("سلوى", "قطعة ٥");
        RectTransform mapArrow;
        Camera mapCam;
        public static float MapYaw;   // the minimap's heading (degrees): what is "up" on the map
        RenderTexture mapRT;
        HoldButton gas, brake, hand, left, right, nitro;
        Image nitroFill, nitroBody;
        SteeringWheelWidget wheel;
        GameObject steerButtons;
        public int Heat { get; set; }
        public float PursuitTime { get; set; }
        public bool InPursuit { get; set; }

        static readonly Color AngleLow = new Color(1f, 1f, 1f, 0.9f), AngleHigh = new Color(1f, 0.55f, 0.1f, 1f), SegOff = new Color(1f, 1f, 1f, 0.15f);

        public static DriveHUD Build(GameFlow flow, DriftCarController car, DriftScorer scorer, DriftCamera cam)
        {
            var canvas = UIKit.MakeCanvas("DK_DriveHUD", 20);
            var h = canvas.gameObject.AddComponent<DriveHUD>();
            h.flow = flow; h.car = car; h.scorer = scorer; h.cam = cam;
            var safe = UIKit.SafeArea(canvas.transform);
            h.BuildTopLeft(safe);
            h.BuildScore(safe);
            h.BuildRightEdge(safe);
            h.BuildCentre(safe);
            h.BuildMinimap(safe);
            h.BuildControls(safe);
            h.BuildGauge(safe);
            h.BuildCondition(safe);
            scorer.OnCallout += h.Ticker;   // small, under the score: never over the road
            DriftCamera.OnLaqta += h.LaqtaPop;
            // the director's cut: in a slow-motion shot the HUD fades out (the controls still work) and black
            // letterbox bars slide in, like a film
            h.hudGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            var bars = UIKit.MakeCanvas("DK_Letterbox", 21);
            bars.transform.SetParent(canvas.transform.parent, false);
            h.barsRoot = bars.gameObject;
            h.barTop = UIKit.Img(bars.transform, "Top", null, Color.black).rectTransform;
            h.barBot = UIKit.Img(bars.transform, "Bottom", null, Color.black).rectTransform;
            foreach (var b in new[] { h.barTop, h.barBot }) { b.GetComponent<Image>().raycastTarget = false; }
            h.barTop.anchorMin = new Vector2(0f, 1f); h.barTop.anchorMax = new Vector2(1f, 1f); h.barTop.pivot = new Vector2(0.5f, 1f);
            h.barBot.anchorMin = new Vector2(0f, 0f); h.barBot.anchorMax = new Vector2(1f, 0f); h.barBot.pivot = new Vector2(0.5f, 0f);
            h.barTop.sizeDelta = h.barBot.sizeDelta = Vector2.zero;
            return h;
        }

        // ---------------- layout ----------------
        void BuildTopLeft(RectTransform safe)
        {
            var pause = UIKit.Button(safe, "Pause", new Color(0.035f, 0.06f, 0.11f, 0.7f), () => PauseMenu.Open(flow, true), "hud/panel");
            UIKit.Place((RectTransform)pause.transform, new Vector2(0f, 1f), new Vector2(34f, -30f), new Vector2(104f, 104f));
            UIKit.Outline(pause.transform, new Color(1, 1, 1, 0.25f));
            var pi = UIKit.Img(pause.transform, "I", UIKit.S("hud/ic_pause"), Color.white);
            UIKit.Place(pi.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));

            var mp = UIKit.Panel(safe, "Mission", new Color(0.035f, 0.06f, 0.11f, 0.7f));
            UIKit.Place(mp.rectTransform, new Vector2(0f, 1f), new Vector2(156f, -30f), new Vector2(600f, 184f));
            UIKit.Outline(mp.transform, new Color(1, 1, 1, 0.2f));
            UIKit.Stripe(mp.transform, new Vector2(1f, 0f), new Vector2(0f, 0f), 150f, 4f);
            missionTitle = UIKit.Label(mp.transform, "T", "تقحيص حر", 48, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(missionTitle.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -6f), new Vector2(556f, 60f));
            UIKit.Fit(missionTitle, 32, 48);
            missionSub = UIKit.Label(mp.transform, "S", "سلوى · قطعة ٥", 40, new Color(1, 1, 1, 0.88f), TextAnchor.MiddleRight, UIKit.Arabic);
            UIKit.Place(missionSub.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -66f), new Vector2(556f, 56f));
            UIKit.Fit(missionSub, 30, 40);
            var sr = UIKit.Rect(mp.transform, "Stars");
            UIKit.Place(sr, new Vector2(1f, 1f), new Vector2(-24f, -118f), new Vector2(StarW, 60f));   // in the time row: the objective line above stays
            starRoot = sr.gameObject;
            var track = UIKit.Img(sr, "Track", null, new Color(1f, 1f, 1f, 0.16f));
            UIKit.Place(track.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(StarW, 12f));
            var fill = UIKit.Img(sr, "Fill", null, UIKit.Gold);
            UIKit.Place(fill.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(0f, 12f));
            starFill = fill.rectTransform;
            for (int i = 0; i < 3; i++)
            {
                var tk = UIKit.Img(sr, "Tick" + i, UIKit.S("hud/ic_star_big"), new Color(1f, 1f, 1f, 0.35f));
                UIKit.Place(tk.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(34f, 34f));
                starTicks[i] = tk; starTickRt[i] = tk.rectTransform;
            }
            starGap = UIKit.Label(sr, "Gap", "", 28, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(starGap.rectTransform, new Vector2(1f, 0f), new Vector2(0f, -4f), new Vector2(StarW, 36f));
            starRoot.SetActive(false);
            missionTime = UIKit.Label(mp.transform, "Time", "", 44, Color.white, TextAnchor.MiddleRight, UIKit.Digital, false);
            UIKit.Place(missionTime.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -122f), new Vector2(556f, 56f));
            UIKit.Fit(missionTime, 34, 44);
        }

        void BuildScore(RectTransform safe)
        {
            var root = UIKit.Rect(safe, "Score");
            UIKit.Place(root, new Vector2(1f, 1f), new Vector2(-190f, -20f), new Vector2(760f, 470f));   // clear of the side buttons
            var plate = UIKit.Img(root, "Plate", UIKit.S("hud/grad_h"), new Color(1, 1, 1, 0f));   // no box behind the score
            scorePlate = plate;
            UIKit.Place(plate.rectTransform, new Vector2(1f, 1f), new Vector2(40f, -6f), new Vector2(700f, 150f));

            totalTxt = UIKit.Label(root, "Total", "", 104, Color.white, TextAnchor.UpperRight, UIKit.Digital, false);
            UIKit.Place(totalTxt.rectTransform, new Vector2(1f, 1f), new Vector2(-150f, 0f), new Vector2(560f, 140f));
            UIKit.AddShadow(totalTxt, 4f, 0.7f);

            var mb = UIKit.Panel(root, "Mult", new Color(0.035f, 0.06f, 0.11f, 0.6f), "hud/panel_sharp");
            multRoot = mb.gameObject;
            UIKit.Place(mb.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -22f), new Vector2(126f, 96f));
            UIKit.Outline(mb.transform, UIKit.Gold, "hud/panel_sharp_outline");
            multTxt = UIKit.Label(mb.transform, "T", "x1", 50, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Digital, false);
            UIKit.Stretch(multTxt.rectTransform);
            mb.rectTransform.localRotation = Quaternion.Euler(0, 0, 0);

            calloutTxt = UIKit.Label(root, "Callout", "", 62, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Display);
            UIKit.Place(calloutTxt.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -128f), new Vector2(700f, 80f));
            UIKit.AddShadow(calloutTxt, 3f, 0.8f);

            chainTxt = UIKit.Label(root, "Chain", "", 44, Color.white, TextAnchor.MiddleRight, UIKit.Digital, false);
            UIKit.Place(chainTxt.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -200f), new Vector2(500f, 64f));
            UIKit.AddShadow(chainTxt, 3f, 0.7f);

            var bd = UIKit.Panel(root, "Breakdown", new Color(0.035f, 0.06f, 0.11f, 0.62f), "hud/panel");
            breakdownRoot = bd.gameObject;
            UIKit.Place(bd.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -266f), new Vector2(360f, 156f));
            for (int i = 0; i < 3; i++)
            {
                breakdown[i] = UIKit.Label(bd.transform, "B" + i, "", 38, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Arabic);
                UIKit.Place(breakdown[i].rectTransform, new Vector2(1f, 1f), new Vector2(-22f, -6f - i * 48f), new Vector2(320f, 48f));
            }
        }

        void BuildRightEdge(RectTransform safe)
        {
            var col = UIKit.Rect(safe, "Side");
            UIKit.Place(col, new Vector2(1f, 0.5f), new Vector2(-28f, 70f), new Vector2(124f, 580f));
            (string icon, string ar, System.Action act)[] items =
            {
                ("video", "كاميرا", () => cam.NextMode()),
                ("lights", "أضواء", () => Atmosphere.Apply(Atmosphere.IsNight ? Atmosphere.Day : Atmosphere.Preset.Night)),
                ("horn", "هرن", () => Sfx.Play("horn", 0.9f)),
                ("music", "راديو", () => Callout(Radio.Next(), UIKit.Gold)),
            };
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                var b = UIKit.Button(col, "S" + i, new Color(0.035f, 0.06f, 0.11f, 0.68f), it.act, "hud/panel");
                UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0f, -i * 140f), new Vector2(120f, 128f));
                UIKit.Outline(b.transform, new Color(1, 1, 1, 0.2f));
                var ic = UIKit.Img(b.transform, "I", UIKit.S("hud/ic_" + it.icon), Color.white);
                UIKit.Place(ic.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, it.ar == "" ? -34f : -10f), new Vector2(56f, 56f));
                if (it.ar != "")
                {
                    var t = UIKit.Label(b.transform, "T", it.ar, 36, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                    UIKit.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(124f, 56f));
                    UIKit.Fit(t, 28, 42);
                }
            }
        }

        void BuildCentre(RectTransform safe)
        {
            var c = UIKit.Rect(safe, "Centre");
            UIKit.Place(c, new Vector2(0.5f, 0f), new Vector2(-40f, 150f), new Vector2(620f, 130f));
            angleTxt = UIKit.Label(c, "Angle", "", 50, Color.white, TextAnchor.MiddleCenter, UIKit.Digital, false);
            UIKit.Place(angleTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(300f, 70f));
            UIKit.AddShadow(angleTxt, 3f, 0.7f);
            var segRoot = UIKit.Rect(c, "Segs");
            UIKit.Place(segRoot, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(560f, 34f));
            var bgp = UIKit.Panel(segRoot, "Bg", new Color(0, 0, 0, 0.45f), "hud/pill");
            UIKit.Stretch(bgp.rectTransform, -10, -10, -6, -6);
            angleSegs = new Image[14];
            for (int i = 0; i < 14; i++)
            {
                var s = UIKit.Panel(segRoot, "S" + i, SegOff, "hud/panel_sharp");
                UIKit.Place(s.rectTransform, new Vector2(0f, 0.5f), new Vector2(i * 40f, 0f), new Vector2(32f, 22f));
                angleSegs[i] = s;
            }

            // Radio / dialogue subtitle box
            var d = UIKit.Panel(safe, "Dialog", new Color(0.035f, 0.06f, 0.11f, 0.82f), "hud/panel");
            dialogRoot = d.gameObject;
            UIKit.Place(d.rectTransform, new Vector2(0f, 1f), new Vector2(34f, -230f), new Vector2(820f, 214f));
            UIKit.Outline(d.transform, new Color(1, 1, 1, 0.18f));
            var pm = UIKit.Rect(d.transform, "PortraitMask");
            UIKit.Place(pm, new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(110f, 110f));
            pm.gameObject.AddComponent<RectMask2D>();
            dialogPortrait = UIKit.Img(pm, "P", null, Color.white);
            UIKit.Stretch(dialogPortrait.rectTransform);
            dialogName = UIKit.Label(d.transform, "N", "", 42, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(dialogName.rectTransform, new Vector2(1f, 1f), new Vector2(-138f, -8f), new Vector2(620f, 54f));
            dialogText = UIKit.Label(d.transform, "T", "", 38, UIKit.Cream, TextAnchor.UpperRight, UIKit.Arabic);
            UIKit.Place(dialogText.rectTransform, new Vector2(1f, 1f), new Vector2(-138f, -62f), new Vector2(660f, 148f));
            dialogRoot.SetActive(false);
        }

        void BuildMinimap(RectTransform safe)
        {
            var root = UIKit.Rect(safe, "Minimap");
            minimapRoot = root;
            UIKit.Place(root, new Vector2(0f, 0f), new Vector2(34f, 300f), new Vector2(300f, 300f));
            var mask = UIKit.Img(root, "Mask", UIKit.S("hud/circle_mask"), Color.white);
            UIKit.Stretch(mask.rectTransform);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            mapRT = new RenderTexture(320, 320, 16) { name = "MinimapRT" };
            var bgp = UIKit.Img(mask.transform, "Bg", null, new Color(0.08f, 0.09f, 0.1f, 0.9f));
            UIKit.Stretch(bgp.rectTransform);
            minimap = UIKit.Cover(mask.transform, "Map", mapRT);
            minimap.color = new Color(0.85f, 0.85f, 0.9f, 1f);
            var frame = UIKit.Img(root, "Frame", UIKit.S("hud/minimap_frame"), Color.white);
            UIKit.Stretch(frame.rectTransform);
            var arrow = UIKit.Img(root, "Arrow", UIKit.S("hud/player_arrow"), Color.white);
            mapArrow = arrow.rectTransform;
            UIKit.Place(mapArrow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            mapArrow.pivot = new Vector2(0.5f, 0.5f);

            var loc = UIKit.Panel(safe, "Loc", new Color(0.035f, 0.06f, 0.11f, 0.75f), "hud/panel");
            locRoot = loc.rectTransform;
            UIKit.Place(loc.rectTransform, new Vector2(0f, 0f), new Vector2(54f, 208f), new Vector2(280f, 110f));
            var l1 = UIKit.Label(loc.transform, "A", "سلوى", 44, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            locName = l1;
            UIKit.Place(l1.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(280f, 56f));
            var l2 = UIKit.Label(loc.transform, "B", "قطعة ٥", 38, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter, UIKit.Arabic);
            locSub = l2;
            UIKit.Place(l2.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(280f, 48f));

            var camGo = new GameObject("DK_MinimapCam");
            mapCam = camGo.AddComponent<Camera>();
            mapCam.orthographic = true;
            mapCam.orthographicSize = 70f;
            mapCam.targetTexture = mapRT;
            mapCam.clearFlags = CameraClearFlags.SolidColor;
            mapCam.backgroundColor = new Color(0.1f, 0.1f, 0.11f);
            mapCam.cullingMask = ~((1 << 2) | (1 << Showroom.Layer));
            mapCam.farClipPlane = 400f;
            mapCam.depth = -5;
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;

            // Chase level (only during a pursuit)
            var heat = UIKit.Rect(safe, "Heat");
            heatRoot = heat.gameObject;
            UIKit.Place(heat, new Vector2(0f, 0f), new Vector2(34f, 616f), new Vector2(420f, 60f));
            var ht = UIKit.Label(heat, "T", "مستوى الملاحقة", 38, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(ht.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(260f, 56f));
            UIKit.AddShadow(ht, 2f, 0.8f);
            flames = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                flames[i] = UIKit.Img(heat, "F" + i, UIKit.S("hud/ic_flame"), Color.white);
                UIKit.Place(flames[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(i * 38f, 0f), new Vector2(40f, 40f));
            }
            heatRoot.SetActive(false);
        }

        void BuildControls(RectTransform safe)
        {
            steerButtons = UIKit.Rect(safe, "SteerButtons").gameObject;
            var sb = (RectTransform)steerButtons.transform;
            UIKit.Stretch(sb);
            left = HoldImage(sb, "Left", "hud/steer_l", new Vector2(0f, 0f), new Vector2(360f, 26f), new Vector2(178f, 178f));
            right = HoldImage(sb, "Right", "hud/steer_r", new Vector2(0f, 0f), new Vector2(560f, 26f), new Vector2(178f, 178f));

            wheel = SteeringWheelWidget.Build(safe);
            ApplyLayout();

            hand = HoldImage(safe, "Handbrake", "hud/handbrake", new Vector2(1f, 0f), new Vector2(-640f, 40f), new Vector2(210f, 210f));
            var hl = UIKit.Label(hand.transform, "L", "هاند بريك", 40, Color.white, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(hl.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -46f), new Vector2(260f, 54f));
            UIKit.AddShadow(hl, 2f, 0.8f);
            brake = HoldImage(safe, "Brake", "hud/pedal_brake", new Vector2(1f, 0f), new Vector2(-420f, 40f), new Vector2(130f, 160f));
            var bl = UIKit.Label(brake.transform, "L", "بريك", 40, Color.white, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(bl.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -44f), new Vector2(170f, 46f));
            UIKit.AddShadow(bl, 2f, 0.8f);
            // Manual gearbox paddles, beside the gauge
            shiftUp = UIKit.Button(safe, "ShiftUp", Color.white, () => CarInput.ShiftUpRequest = true, "hud/shift_up").gameObject;
            UIKit.Place((RectTransform)shiftUp.transform, new Vector2(1f, 0f), new Vector2(-610f, 440f), new Vector2(120f, 120f));
            shiftDown = UIKit.Button(safe, "ShiftDown", Color.white, () => CarInput.ShiftDownRequest = true, "hud/shift_down").gameObject;
            UIKit.Place((RectTransform)shiftDown.transform, new Vector2(1f, 0f), new Vector2(-610f, 300f), new Vector2(120f, 120f));
            gas = HoldImage(safe, "Gas", "hud/pedal_gas", new Vector2(1f, 0f), new Vector2(-220f, 40f), new Vector2(150f, 230f));
            var gl = UIKit.Label(gas.transform, "L", "بانزين", 40, Color.white, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(gl.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -44f), new Vector2(170f, 46f));
            UIKit.AddShadow(gl, 2f, 0.8f);
            if (car != null && car.nitroCapacity > 0f)
            {
                // Nitro: a round blue button above the brake, its ring shows how full the bottles are
                var ring = UIKit.Img(safe, "NitroRing", UIKit.S("hud/circle_mask"), new Color(0.3f, 0.7f, 1f, 0.95f));
                UIKit.Place(ring.rectTransform, new Vector2(1f, 0f), new Vector2(-460f, 246f), new Vector2(150f, 150f));
                ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = 2; ring.raycastTarget = false;
                nitroFill = ring;
                nitro = HoldImage(safe, "Nitro", "hud/circle_mask", new Vector2(1f, 0f), new Vector2(-470f, 256f), new Vector2(130f, 130f));
                nitroBody = nitro.GetComponent<Image>();
                nitroBody.color = new Color(0.05f, 0.2f, 0.5f, 0.95f);
                var nl = UIKit.Label(nitro.transform, "L", "نيترو", 36, Color.white, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Stretch(nl.rectTransform);
                UIKit.AddShadow(nl, 2f, 0.8f);
            }
            foreach (var (go, sp) in new[] { (shiftUp, "hud/shift_up"), (shiftDown, "hud/shift_down") })
            {
                var im = go.GetComponent<Image>();
                im.sprite = UIKit.S(sp); im.type = Image.Type.Simple; im.preserveAspect = true;
            }
            // Controls are see-through so the car and the road stay visible: about half opacity at rest, firmer while touched.
            Ghost.Add(wheel.gameObject, () => wheel.Held);
            foreach (var h in new[] { hand, brake, gas, left, right }) { var hb = h; Ghost.Add(hb.gameObject, () => hb.Pressed); }
            Ghost.Add(shiftUp, null, 0.55f); Ghost.Add(shiftDown, null, 0.55f);
            ApplyLayout();
        }

        /// Hides the pedals, wheel and handbrake while the car is parked for a stakeout or a gunfight (the action pad has
        /// the screen), and brings them back.
        public void ShowDriveControls(bool on)
        {
            foreach (var g in new[] { hand != null ? hand.gameObject : null, brake != null ? brake.gameObject : null, gas != null ? gas.gameObject : null,
                                      nitro != null ? nitro.gameObject : null, nitroFill != null ? nitroFill.gameObject : null })
                if (g != null) g.SetActive(on);
            if (on) ApplyLayout();
            else
            {
                if (steerButtons != null) steerButtons.SetActive(false);
                if (wheel != null) wheel.gameObject.SetActive(false);
                if (shiftUp != null) { shiftUp.SetActive(false); shiftDown.SetActive(false); }
            }
        }

        public void ApplyLayout()
        {
            var l = GameSettings.Layout;
            steerButtons.SetActive(l == GameSettings.Controls.Buttons);
            wheel.gameObject.SetActive(l == GameSettings.Controls.Wheel);
            if (shiftUp != null) { shiftUp.SetActive(GameSettings.Manual); shiftDown.SetActive(GameSettings.Manual); }
        }

        HoldButton HoldImage(Transform parent, string name, string sprite, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var im = UIKit.Img(parent, name, UIKit.S(sprite), Color.white, true);
            im.preserveAspect = true;
            UIKit.Place(im.rectTransform, anchor, pos, size);
            return im.gameObject.AddComponent<HoldButton>();
        }

        void BuildGauge(RectTransform safe)
        {
            var g = UIKit.Img(safe, "Gauge", UIKit.S("hud/gauge"), Color.white);
            UIKit.Place(g.rectTransform, new Vector2(1f, 0f), new Vector2(-150f, 300f), new Vector2(360f, 360f));
            Ghost.Add(g.gameObject, null, 0.78f);
            var n = UIKit.Img(g.transform, "Needle", UIKit.S("hud/needle"), Color.white);
            needle = n.rectTransform;
            UIKit.Stretch(needle);
            speedTxt = UIKit.Label(g.transform, "Speed", "0", 92, Color.white, TextAnchor.MiddleCenter, UIKit.Digital, false);
            UIKit.Place(speedTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(240f, 96f));
            speedTxt.fontSize = 64;
            var unit = UIKit.Label(g.transform, "Unit", "كم/س", 38, new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter, UIKit.Arabic);
            UIKit.Place(unit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(200f, 48f));
            turboTxt = UIKit.Label(g.transform, "Turbo", "تيربو", 36, new Color(1, 1, 1, 0.45f), TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(turboTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(180f, 44f));
            var gb = UIKit.Panel(g.transform, "GearBox", new Color(0, 0, 0, 0.7f), "hud/panel_sharp");
            UIKit.Place(gb.rectTransform, new Vector2(0f, 0f), new Vector2(-50f, 40f), new Vector2(76f, 96f));
            UIKit.Outline(gb.transform, new Color(1, 1, 1, 0.8f), "hud/panel_sharp_outline");
            gearTxt = UIKit.Label(gb.transform, "T", "1", 52, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Digital, false);
            UIKit.Stretch(gearTxt.rectTransform);
        }

        // ---------------- car condition: four tyres on a little top-down car, and the body ----------------
        Image[] tyreImg; Image bodyImg; Text bodyTxt; RectTransform condRoot;
        int[] lastStage = { 0, 0, 0, 0 }; float lastBody = 1f;
        static readonly Color[] StageCol = { new Color(0.45f, 0.85f, 0.45f), new Color(0.85f, 0.85f, 0.35f), new Color(1f, 0.6f, 0.2f), new Color(0.95f, 0.25f, 0.2f), new Color(0.5f, 0.05f, 0.05f) };

        void BuildCondition(RectTransform safe)
        {
            var p = UIKit.Panel(safe, "Condition", new Color(0.035f, 0.06f, 0.11f, 0.7f), "hud/panel");
            condRoot = p.rectTransform;
            UIKit.Place(condRoot, new Vector2(0f, 1f), new Vector2(156f, -226f), new Vector2(320f, 128f));
            bodyImg = UIKit.Img(p.transform, "Body", null, new Color(0.75f, 0.75f, 0.72f, 0.9f));
            UIKit.Place(bodyImg.rectTransform, new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(46f, 100f));
            tyreImg = new Image[4];
            Vector2[] at = { new Vector2(-66f, 30f), new Vector2(-2f, 30f), new Vector2(-66f, -30f), new Vector2(-2f, -30f) };   // FL FR RL RR (car points up)
            for (int i = 0; i < 4; i++)
            {
                tyreImg[i] = UIKit.Img(p.transform, "Tyre" + i, null, StageCol[0]);
                UIKit.Place(tyreImg[i].rectTransform, new Vector2(1f, 0.5f), at[i], new Vector2(14f, 30f));
            }
            bodyTxt = UIKit.Label(p.transform, "Pct", "100%", 34, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Digital, false);
            UIKit.Place(bodyTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 20f), new Vector2(150f, 48f));
            var lbl = UIKit.Label(p.transform, "L", "حالة السيارة", 26, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, UIKit.Arabic);
            UIKit.Place(lbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, -28f), new Vector2(170f, 38f));
            // tap the box: the arrow takes you to the garage lift (free roam); in an event, it says when you can go
            var btn = p.gameObject.AddComponent<Button>();
            btn.targetGraphic = p; p.raycastTarget = true;
            btn.onClick.AddListener(GoGarage);
        }

        /// The car-condition box was tapped: point the guide at كراج بو نبيل's lift.
        public void GoGarage()
        {
            var place = Guide.Get("garage");
            if (place != null && place.pos() != null && Object.FindAnyObjectByType<GuideHUD>() != null)
            {
                Guide.Set(place);
                flow?.Toast("السهم يوديك لكراج بو نبيل .. ادخل على مهلك والمكانيكي يصلّحها");
            }
            else flow?.Toast("خلّص المرحلة أول .. وبعدها اضغط حالة السيارة يوديك الكراج");
            Sfx.Play("ui_click", 1f);
        }

        /// The street's move hint: no list over the road. A small card under the mission panel shows the next move to try
        /// as pictures (handbrake + circle = تعقيد), with its name; the full list is a tap away (i), with the game paused.
        /// Any round can show a hint in pictures here (the finale's gates): glyphs plus a short label; null clears it.
        public void ExternalHint(GestureIcons.G[] glyphs, string label)
        {
            string key = glyphs == null ? null : string.Join(",", glyphs);
            if (key != extKey) { extKey = key; extGlyphs = glyphs; extDirty = true; }
            extLabel = label;
        }
        GestureIcons.G[] extGlyphs; string extKey, extLabel; bool extDirty;

        void UpdateMoveList()
        {
            bool on = Moves != null || extGlyphs != null;
            if (on && moveListRoot == null) BuildMoveList();
            if (moveListRoot != null && moveListRoot.activeSelf != on) { moveListRoot.SetActive(on); if (on) { seenLanded = Moves != null ? Moves.Landed : 0; hintMove = -2; extDirty = true; } }
            if (!on) return;
            if (Moves == null)
            {
                if (extDirty)
                {
                    extDirty = false; hintMove = -3;
                    foreach (Transform c in hintGlyphs) Destroy(c.gameObject);
                    GestureIcons.Row(hintGlyphs, extGlyphs, 92f, 6f);
                }
                hintName.text = UIKit.Ar(extLabel ?? "");
                hintPanel.color = new Color(0.035f, 0.06f, 0.11f, 0.7f);
                return;
            }
            // the next move: the first in the list not yet in this combo
            int want = (int)TafheetMoves.Move.Slide;
            foreach (var m in TafheetMoves.ListOrder)
                if (!Moves.Recent.Contains(TafheetMoves.NameAr[(int)m])) { want = (int)m; break; }
            if (Moves.Landed != seenLanded) { seenLanded = Moves.Landed; moveFlash = 0.9f; }
            if (want != hintMove)
            {
                hintMove = want;
                foreach (Transform c in hintGlyphs) Destroy(c.gameObject);
                GestureIcons.Row(hintGlyphs, GestureIcons.ForMove((TafheetMoves.Move)want), 92f, 6f);
                hintName.text = UIKit.Ar("جرّب: " + TafheetMoves.NameAr[want]);
            }
            moveFlash -= Time.unscaledDeltaTime;
            hintPanel.color = moveFlash > 0f ? new Color(0.85f, 0.62f, 0.12f, 0.85f) : new Color(0.035f, 0.06f, 0.11f, 0.7f);
        }

        int hintMove = -2; RectTransform hintGlyphs; Text hintName; Image hintPanel;

        void BuildMoveList()
        {
            var safe = (RectTransform)minimapRoot.parent;
            var p = UIKit.Panel(safe, "MoveHint", new Color(0.035f, 0.06f, 0.11f, 0.7f), "hud/panel");
            hintPanel = p;
            moveListRoot = p.gameObject;
            UIKit.Place(p.rectTransform, new Vector2(0f, 1f), new Vector2(156f, -226f), new Vector2(660f, 128f));   // the condition box's spot
            hintGlyphs = UIKit.Rect(p.transform, "Glyphs");
            UIKit.Place(hintGlyphs, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(270f, 100f));
            hintName = UIKit.Label(p.transform, "Name", "", 40, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(hintName.rectTransform, new Vector2(1f, 0.5f), new Vector2(-86f, 0f), new Vector2(270f, 100f));
            UIKit.Fit(hintName, 36, 40);
            var info = UIKit.Button(p.transform, "Info", new Color(1f, 1f, 1f, 0.14f), () => StartCoroutine(MoveList.Popup()), "hud/panel");
            UIKit.Place((RectTransform)info.transform, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(66f, 66f));
            var it = UIKit.Label(info.transform, "T", "i", 44, Color.white, TextAnchor.MiddleCenter, UIKit.Black, false);
            UIKit.Stretch(it.rectTransform);
            moveListRoot.SetActive(false);
        }

        void UpdateCondition()
        {
            if (tyreImg == null) return;
            // a character speaking takes this corner; the condition box steps aside until the line ends
            bool talk = dialogRoot != null && dialogRoot.activeSelf;
            bool hide = talk || Moves != null || extGlyphs != null;   // the move hint takes this corner
            if (condRoot.gameObject.activeSelf == hide) condRoot.gameObject.SetActive(!hide);
            var tw = TyreWear.Current; var dmg = VehicleDamage.Current;
            if (tw != null)
                for (int i = 0; i < 4; i++)
                {
                    int st = tw.Stage(i);
                    var c = StageCol[st];
                    if (st >= 3) c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 5f));   // flashing when damaged / blown
                    tyreImg[i].color = c;
                    if (st > lastStage[i] && st >= 2)
                    {
                        string side = i < 2 ? "الأمامي" : "الخلفي";
                        flow?.Toast(st == 4 ? "انفجر الكفر " + side + " .. اضغط حالة السيارة يوديك الكراج" : st == 3 ? "الكفر " + side + " تالف .. اضغط حالة السيارة يوديك الكراج" : "الكفر " + side + " مستهلك");
                    }
                    lastStage[i] = st;
                }
            if (dmg != null)
            {
                float b = dmg.Body;
                bodyImg.color = Color.Lerp(new Color(0.95f, 0.25f, 0.2f, 0.9f), new Color(0.75f, 0.75f, 0.72f, 0.9f), Mathf.Clamp01((b - 0.3f) / 0.7f));
                bodyTxt.text = Mathf.RoundToInt(b * 100f) + "%";
                if (b < 0.5f && lastBody >= 0.5f) flow?.Toast("السيارة متضررة .. اضغط حالة السيارة يوديك الكراج");
                lastBody = b;
            }
        }

        // ---------------- runtime ----------------
        void Update()
        {
            if (car == null) return;
            Radio.Tick();
            // Controls -> input (preview runs script the inputs directly)
            if (!PreviewHooks.Active)
            {
                CarInput.TouchThrottle = gas.Pressed ? 1f : 0f;
                CarInput.TouchBrake = brake.Pressed ? 1f : 0f;
                CarInput.TouchHandbrake = hand.Pressed;
                CarInput.TouchNitro = nitro != null && nitro.Pressed;
                if (GameSettings.Layout == GameSettings.Controls.Buttons) CarInput.TouchSteer = (right.Pressed ? 1f : 0f) - (left.Pressed ? 1f : 0f);
                else if (GameSettings.Layout == GameSettings.Controls.Wheel) CarInput.TouchSteer = wheel.Value;
                else CarInput.TouchSteer = 0f;
            }

            if (nitroFill != null)
            {
                nitroFill.fillAmount = car.NitroFill;
                nitroBody.color = car.NitroActive ? new Color(0.25f, 0.65f, 1f, 1f) : car.NitroFill > 0.15f ? new Color(0.05f, 0.2f, 0.5f, 0.95f) : new Color(0.2f, 0.22f, 0.26f, 0.85f);
            }

            // Score
            shownTotal = Mathf.Lerp(shownTotal, JudgedValue >= 0 ? JudgedValue : scorer.Total, 1f - Mathf.Exp(-8f * Time.deltaTime));
            totalTxt.text = shownTotal < 0.5f ? "" : UIKit.Dig((long)Mathf.Round(shownTotal));
            UpdateMoveList();
            // where you are (the corner label): twice a second
            placeT -= Time.unscaledDeltaTime;
            if (placeT <= 0f && car != null)
            {
                placeT = 0.5f;
                placeNow = Places.At(car.transform.position);
                if (locName != null) locName.text = UIKit.Ar(placeNow.name);
                if (locSub != null) locSub.text = UIKit.Ar(placeNow.sub);
            }
            if (Moves != null)
            {
                bool combo = Moves.Pending > 1f;
                multRoot.SetActive(Moves.ComboMoves > 1);
                multTxt.text = "x" + Moves.ComboMult.ToString("0.#");
                chainTxt.text = combo ? "+" + UIKit.Dig((long)Moves.Pending) : "";
                breakdownRoot.SetActive(Moves.Recent.Count > 0);
                for (int i = 0; i < 3; i++) breakdown[i].text = i < Moves.Recent.Count ? UIKit.Ar(Moves.Recent[i]) : "";
                scorePlate.enabled = shownTotal >= 0.5f || combo;
            }
            else
            {
                bool chain = scorer.Current > 1f;
                multRoot.SetActive(scorer.Multiplier > 1);
                multTxt.text = "x" + scorer.Multiplier;
                chainTxt.text = chain ? "+" + UIKit.Dig((long)scorer.Current) : "";
                breakdownRoot.SetActive(chain);
                scorePlate.enabled = shownTotal >= 0.5f || chain;
                if (chain)
                {
                    breakdown[0].text = UIKit.Ar("زاوية +" + UIKit.Num((long)scorer.AnglePts));
                    breakdown[1].text = UIKit.Ar("سرعة +" + UIKit.Num((long)scorer.SpeedPts));
                    breakdown[2].text = UIKit.Ar("اقتراب +" + UIKit.Num((long)scorer.ProxPts));
                }
            }
            if (calloutTimer > 0f)
            {
                calloutTimer -= Time.deltaTime;
                var c = calloutTxt.color; c.a = Mathf.Clamp01(calloutTimer / 0.4f); calloutTxt.color = c;
                calloutTxt.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, calloutTimer - 1.6f) * 0.8f);
            }

            // Drift angle
            float ang = Mathf.Abs(car.DriftAngle);
            bool drifting = ang > 8f && car.SpeedKmh > 15f;
            angleTxt.text = drifting ? UIKit.Dig((long)ang) + "°" : "";
            int lit = drifting ? Mathf.Clamp(Mathf.RoundToInt(ang / 90f * 14f), 0, 14) : 0;
            for (int i = 0; i < angleSegs.Length; i++)
                angleSegs[i].color = i < lit ? Color.Lerp(AngleLow, AngleHigh, i / 13f) : SegOff;

            // Gauge
            float rpmT = Mathf.Clamp01(car.Rpm / 8000f);
            needle.localRotation = Quaternion.Euler(0f, 0f, 135f - rpmT * 270f);
            speedTxt.text = UIKit.Dig((long)car.SpeedKmh, false);
            gearTxt.text = car.Gear < 0 ? "R" : car.Gear == 0 ? "N" : UIKit.Dig(car.Gear, false);
            turboTxt.color = new Color(1f, 0.55f, 0.15f, 0.25f + car.Boost * 0.75f);

            // Mission panel / pursuit
            heatRoot.SetActive(InPursuit);
            if (InPursuit)
            {
                missionTitle.text = UIKit.Ar("ملاحقة");
                missionSub.text = UIKit.Ar("اهرب من الدورية");
                int s = Mathf.FloorToInt(PursuitTime);
                missionTime.text = (s / 60) + ":" + (s % 60).ToString("00");
                for (int i = 0; i < 5; i++) flames[i].color = i < Heat ? Color.white : new Color(1f, 1f, 1f, 0.2f);
            }
            else
            {
                missionTitle.text = UIKit.Ar(MissionTitle ?? "تقحيص حر");
                missionSub.text = UIKit.Ar(MissionSub ?? (placeNow.name + " · " + placeNow.sub));
                missionTime.text = MissionTime ?? "";
            }
            UpdateStars();

            if (dialogTimer > 0f) { dialogTimer -= Time.deltaTime; if (dialogTimer <= 0f) { dialogRoot.SetActive(false); Sfx.MusicDuck = 1f; } }
        }

        void LaqtaPop() { }   // the slow-motion shot speaks for itself: no word over it (its sound comes from the camera)

        CanvasGroup hudGroup; RectTransform barTop, barBot; GameObject barsRoot; float cine;
        void Cine()
        {
            if (hudGroup == null) return;
            cine = Mathf.MoveTowards(cine, cam != null && cam.InLaqta ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            hudGroup.alpha = 1f - cine;
            float h = Mathf.SmoothStep(0f, 1f, cine) * 130f;
            barTop.sizeDelta = barBot.sizeDelta = new Vector2(0f, h);
        }

        void UpdateStars()
        {
            bool on = starTargets != null && starTargets.Length == 3 && !InPursuit && starRoot != null;
            if (starRoot != null && starRoot.activeSelf != on) starRoot.SetActive(on);
            missionTime.enabled = !on;   // the bar shows the clock and the gap; the objective (missionSub) always stays
            if (!on) return;
            float max = Mathf.Max(1f, starTargets[2] * 1.1f);
            starShown = Mathf.Lerp(starShown, starValue, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            starFill.sizeDelta = new Vector2(StarW * Mathf.Clamp01(starShown / max), 12f);
            int got = 0;
            for (int i = 0; i < 3; i++)
            {
                float x = StarW * starTargets[i] / max;
                starTickRt[i].anchoredPosition = new Vector2(x - 17f, 7f);
                bool have = starValue >= starTargets[i];
                if (have) got++;
                starTicks[i].color = have ? UIKit.Gold : new Color(1f, 1f, 1f, 0.35f);
            }
            string[] nth = { "الأولى", "الثانية", "الثالثة" };
            string gapAr = got >= 3 ? UIKit.Ar("٣ نجوم!") : UIKit.Ar("ناقصك " + UIKit.Num(starTargets[got] - starValue) + " للنجمة " + nth[got]);
            starGap.text = string.IsNullOrEmpty(starClock) ? gapAr : starClock + "    " + gapAr;
            starGap.color = got >= 3 ? UIKit.Gold : new Color(1f, 1f, 1f, 0.9f);
        }

        void LateUpdate()
        {
            Cine();
            UpdateCondition();
            if (car == null || mapCam == null) return;
            var p = car.transform.position;
            mapCam.transform.position = p + Vector3.up * 150f;
            // heading-up: the map turns so the way you are going is always up (smoothed, and by your direction of
            // travel rather than the body, so a drift does not spin the map)
            var v = car.Body != null ? car.Body.linearVelocity : Vector3.zero; v.y = 0f;
            float want = v.sqrMagnitude > 16f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : car.transform.eulerAngles.y;
            MapYaw = Mathf.LerpAngle(MapYaw, want, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            mapCam.transform.rotation = Quaternion.Euler(90f, MapYaw, 0f);
            mapArrow.localRotation = Quaternion.Euler(0f, 0f, MapYaw - car.transform.eulerAngles.y);
            mapCam.enabled = Time.frameCount % 2 == 0;
        }

        /// The big moment word, mid-screen, like a fighting game's finisher: thick painted letters with a dark outline,
        /// slammed in oversized and tilted, a beat of hold, then it bursts up and fades. For praise, crashes, escapes.
        public void Pop(string text, Color c)
        {
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(PopAnim(text, c));
        }

        Coroutine popRoutine;
        Text popTxt;

        IEnumerator PopAnim(string text, Color c)
        {
            if (popTxt == null)
            {
                popTxt = UIKit.Label(transform, "PopWord", "", 170, Color.white, TextAnchor.MiddleCenter, UIKit.Display);
                UIKit.Place(popTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1800f, 260f));
                popTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
                var o1 = popTxt.gameObject.AddComponent<Outline>(); o1.effectColor = new Color(0.03f, 0.03f, 0.05f, 1f); o1.effectDistance = new Vector2(6f, -6f);
                var o2 = popTxt.gameObject.AddComponent<Outline>(); o2.effectColor = new Color(0.03f, 0.03f, 0.05f, 1f); o2.effectDistance = new Vector2(-6f, 6f);
                var sh = popTxt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.6f); sh.effectDistance = new Vector2(12f, -14f);
                popTxt.raycastTarget = false;
            }
            popTxt.text = UIKit.Ar(text);
            popTxt.color = c;
            var rt = popTxt.rectTransform;
            float tilt = Random.Range(-7f, -3f);
            for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
            {
                float s, a = 1f;
                if (t < 0.16f) s = Mathf.Lerp(2.4f, 0.92f, t / 0.16f);              // slam in
                else if (t < 0.26f) s = Mathf.Lerp(0.92f, 1.05f, (t - 0.16f) / 0.1f); // bounce
                else if (t < 1.15f) s = 1.05f + (t - 0.26f) * 0.04f;                   // hold, slow creep
                else { float k = (t - 1.15f) / 0.35f; s = 1.09f + k * 0.5f; a = 1f - k; }   // burst and fade
                rt.localScale = Vector3.one * s;
                rt.localRotation = Quaternion.Euler(0f, 0f, tilt);
                var col = c; col.a = a; popTxt.color = col;
                yield return null;
            }
            popTxt.text = "";
        }

        /// The scorer's running comments (يلا، حلو، على الشعرة): the small line under the score, short-lived,
        /// and they wait their turn behind a coaching line. Big mid-screen words (Pop) are kept for rare moments.
        public void Ticker(string text, Color c)
        {
            if (calloutTimer > 0.8f && calloutCoach) return;
            calloutTxt.text = UIKit.Ar(text);
            calloutTxt.color = c;
            calloutTimer = 1.3f; calloutCoach = false;
        }
        bool calloutCoach;

        public void Callout(string text, Color c)
        {
            calloutCoach = true;
            calloutTxt.text = UIKit.Ar(text);
            calloutTxt.color = c;
            calloutTimer = 2f;
        }

        /// Subtitle box with portrait, plus the voice line. Returns the line length.
        public float Say(string voiceKey, string portrait, string nameAr, string textAr)
        {
            float len = Sfx.Voice(voiceKey, 1f);
            dialogRoot.SetActive(true);
            dialogPortrait.sprite = UIKit.S(portrait);
            dialogName.text = UIKit.Ar(nameAr);
            string body = Sfx.Line(voiceKey, textAr) ?? "";
            bool longLine = body.Length > 96;   // a long line: smaller and wider, so it stays inside the box
            dialogText.fontSize = longLine ? 30 : 38;
            dialogText.text = UIKit.ArWrap(body, longLine ? 46 : 36);
            dialogTimer = Mathf.Max(3f, len + 0.6f, body.Length / 12f);   // no voice: long enough to read
            Sfx.MusicDuck = 0.45f;
            return dialogTimer;
        }

        public void PlayIntro() => StartCoroutine(Intro());

        IEnumerator Intro()
        {
            yield return new WaitForSeconds(1.0f);
            yield return new WaitForSeconds(Say("ab_intro_1", "por_abu_rashid", "بو نبيل:", "هلا فيك يا ولدي. هذي سلوى .. والسيارة جاهزة."));
            yield return new WaitForSeconds(Say("ab_intro_2", "por_abu_rashid", "بو نبيل:", "الشارع هني له روح .. وروح الشارع ما تنشرى، تنكسب."));
            float t = 0f;
            while (car != null && car.SpeedKmh < 25f && t < 6f) { t += Time.deltaTime; yield return null; }
            if (car == null) yield break;
            if (car.SpeedKmh < 25f) yield return new WaitForSeconds(Say("ab_tut_throttle", "por_abu_rashid", "بو نبيل:", "دوس البانزين .. خل التيربو يصفّر."));
            t = 0f;
            while (car != null && car.SpeedKmh < 55f && t < 10f) { t += Time.deltaTime; yield return null; }
            if (car == null) yield break;
            yield return new WaitForSeconds(Say("ab_tut_handbrake", "por_abu_rashid", "بو نبيل:", "الحين! شد الهاندبريك وخل الصدر يلف .. لا تخاف."));
            t = 0f;
            while (car != null && Mathf.Abs(car.DriftAngle) < 20f && t < 8f) { t += Time.deltaTime; yield return null; }
            if (car == null) yield break;
            yield return new WaitForSeconds(Say("ab_tut_counter", "por_abu_rashid", "بو نبيل:", "عاكس الدركسون .. إي، جذي. لا تفك الدعسة."));
            long before = scorer.Total;
            t = 0f;
            while (car != null && scorer.Total - before < 800 && t < 20f) { t += Time.deltaTime; yield return null; }
            if (car == null) yield break;
            if (scorer.Total - before >= 800) Say("ab_good", "por_abu_rashid", "بو نبيل:", "كفو! هذا التقحيص اللي أبيه.");
        }

        void OnDestroy()
        {
            DriftCamera.OnLaqta -= LaqtaPop;
            if (barsRoot != null) Destroy(barsRoot);
            if (scorer != null) scorer.OnCallout -= Ticker;
            if (mapCam != null) Destroy(mapCam.gameObject);
            if (mapRT != null) mapRT.Release();
            CarInput.TouchThrottle = CarInput.TouchBrake = CarInput.TouchSteer = 0f;
            CarInput.TouchHandbrake = false;
            Sfx.MusicDuck = 1f;
        }
    }

    /// Virtual steering wheel: drag around its centre like a real wheel. It turns a full 360° each way (the finger's
    /// movement is accumulated, so you can wind it round past half a turn), and springs back to centre on release.
    /// Value -1..1; the sensitivity setting makes small turns bite harder.
    public class SteeringWheelWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public float Value { get; private set; }
        public bool Held => held;
        RectTransform rt, wheelImg;
        float angle, lastPointer;
        bool held;

        public static SteeringWheelWidget Build(RectTransform parent)
        {
            // Touch area a little larger than the wheel so a thumb can grab the rim anywhere
            var bg = UIKit.Img(parent, "Wheel", null, new Color(0, 0, 0, 0), true);
            UIKit.Place(bg.rectTransform, new Vector2(0f, 0f), new Vector2(330f, 0f), new Vector2(420f, 420f));
            var w = bg.gameObject.AddComponent<SteeringWheelWidget>();
            w.rt = bg.rectTransform;
            var im = UIKit.Img(bg.transform, "WheelIcon", UIKit.S("hud/steering_wheel"), new Color(1, 1, 1, 0.92f));
            UIKit.Place(im.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 360f));
            w.wheelImg = im.rectTransform;
            return w;
        }

        float PointerAngle(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp);
            return Mathf.Atan2(lp.x, lp.y) * Mathf.Rad2Deg;
        }

        public void OnPointerDown(PointerEventData e) { held = true; lastPointer = PointerAngle(e); }
        public void OnDrag(PointerEventData e)
        {
            float now = PointerAngle(e);
            angle = Mathf.Clamp(angle + Mathf.DeltaAngle(lastPointer, now), -Lock, Lock);   // accumulate: no wrap at 180
            lastPointer = now;
        }
        const float Lock = 360f;   // a full turn each way
        public void OnPointerUp(PointerEventData e) { held = false; }

        void Update()
        {
            if (!held) angle = Mathf.MoveTowards(angle, 0f, 900f * Time.deltaTime);
            // Calibrated: the wheel turns a full 360 each way, but full steering lock arrives earlier (220 degrees on the
            // gentlest setting, 110 on the quickest; default 0.6 = about 155), with a mild curve so small corrections are fine.
            float full = Mathf.Lerp(220f, 110f, GameSettings.SteerSens);
            float t = Mathf.Clamp01(Mathf.Abs(angle) / full);
            Value = Mathf.Sign(angle) * Mathf.Pow(t, 0.85f);
            wheelImg.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }

    /// Semi-transparent control: a CanvasGroup at rest alpha, brightening while the thumb is on it.
    public class Ghost : MonoBehaviour
    {
        CanvasGroup cg;
        System.Func<bool> active;
        float rest;
        public static void Add(GameObject go, System.Func<bool> active, float rest = 0.5f)
        {
            if (go == null) return;
            var g = go.AddComponent<Ghost>();
            g.cg = go.GetComponent<CanvasGroup>();
            if (g.cg == null) g.cg = go.AddComponent<CanvasGroup>();
            g.active = active; g.rest = rest;
            g.cg.alpha = rest;
        }
        void Update()
        {
            float want = active != null && active() ? 0.88f : rest;
            cg.alpha = Mathf.MoveTowards(cg.alpha, want, 4f * Time.unscaledDeltaTime);
        }
    }
}
