using System.Collections;
using UnityEngine;

namespace DriftKuwait
{
    /// The campaign: the stage map, and the 36 stages, each built on its own terrain with its own car.
    public partial class GameFlow
    {
        StageRunner stageRunner;
        StageWorld stageWorld;
        AudioSource stageBed;

        public void ShowStages()
        {
            EndDrive();
            ClearScreen();
            screen = StageSelect.Build(this).gameObject;
        }

        public void StartStage(int n) => StartCoroutine(StageRoutine(n));

        static Atmosphere.Preset PresetFor(string timeOfDay)
        {
            switch (timeOfDay)
            {
                case "night": case "storm": return Atmosphere.Preset.Night;
                case "bluehour": return Atmosphere.Preset.BlueHour;
                case "golden": return Atmosphere.Preset.GoldenHour;
                case "sunset": return Atmosphere.Preset.Sunset;
                case "dream": return Atmosphere.Preset.Dream;
                default: return Atmosphere.Preset.ClearDay;
            }
        }

        /// The ambience under each place (the bible's W cues).
        static string BedFor(StagePack p, bool night)
        {
            switch (p.biome)
            {
                case "city": case "suburb": return "W03_kuwait_night_ambience_loop";
                case "coast": return p.title != null && p.title.ToLowerInvariant().Contains("port") ? "W05_port_container_yard_loop" : "W08_sea_waves_loop";
                case "heritage": return "W06_beirut_street_night_loop";
                case "festival": return "W11_market_festival_crowd_loop";
                case "stadium": return "W10_stadium_crowd_idle_loop";
                case "forest": case "valley": case "snow": return "W07_mountain_forest_loop";
                default: return night ? "W04_desert_night_ambience_loop" : "W04_desert_day_ambience_loop";
            }
        }

        IEnumerator StageRoutine(int n)
        {
            var def = Campaign.Get(n);
            if (def == null) yield break;
            if (!PreviewHooks.Active) yield return Fade(1f, 0.35f);
            ClearScreen();
            EndDrive();
            var pack = StagePack.Load(n);
            if (pack == null) { Debug.LogError("[Stage] no pack for stage " + n); ShowStages(); yield return Fade(0f, 0.3f); yield break; }
            var preset = PresetFor(pack.timeOfDay);
            stageWorld = StageWorld.Build(pack, preset);
            yield return null;

            carId = def.Car;
            pack.Locate(0f, out var start, out var fwd);
            start.y = Mathf.Max(stageWorld.GroundY(start), start.y) + 0.6f;
            car = CarFactory.Build(carId, start, Quaternion.LookRotation(fwd), def.car == null);
            var ctl = car.GetComponent<DriftCarController>();
            ctl.counterSteerAssist = GameSettings.Assist;
            bool ramps = false;
            foreach (var ph in def.phases) ramps |= ph.ramps;
            if (ramps && ctl.nitroCapacity <= 0f) { ctl.nitroCapacity = 4f; ctl.nitroLeft = 4f; }   // the jumps need it (before the HUD, so it shows the button)
            if (car.GetComponent<DriftFX>() == null) car.AddComponent<DriftFX>();
            if (car.GetComponent<StuckGuard>() == null) car.AddComponent<StuckGuard>();
            if (car.GetComponent<TyreWear>() == null) car.AddComponent<TyreWear>();
            if (car.GetComponent<VehicleDamage>() == null) car.AddComponent<VehicleDamage>();
            driftCam.target = car.GetComponent<Rigidbody>();
            driftCam.enabled = true;
            worldCam.enabled = true;
            var scorer = car.AddComponent<DriftScorer>();
            scorer.cam = driftCam;
            hud = DriveHUD.Build(this, ctl, scorer, driftCam);

            weather = new GameObject("DK_Weather").AddComponent<WeatherSystem>();
            weather.car = ctl; weather.cam = driftCam.GetComponent<Camera>();
            weather.autoChange = false;
            var ws = def.weather;
            if (pack.timeOfDay == "storm" && ws == WeatherSystem.State.Clear) ws = WeatherSystem.State.Storm;
            if (ws == WeatherSystem.State.Snow && pack.biome != "snow") ws = WeatherSystem.State.Clear;
            weather.Set(ws, true);
            if (car.GetComponent<CarGlint>() == null) car.AddComponent<CarGlint>().cam = driftCam;

            // the place's own sound under everything
            var bed = Sfx.Clip("Q8/" + BedFor(pack, Atmosphere.IsNight));
            if (bed != null)
            {
                stageBed = new GameObject("DK_StageBed").AddComponent<AudioSource>();
                stageBed.clip = bed; stageBed.loop = true; stageBed.spatialBlend = 0f; stageBed.volume = 0.45f;
                stageBed.Play();
            }
            // the engine stays silent through the story and the mission card; StageRunner starts it on the line
            var ea = car.GetComponent<EngineAudio>();
            if (ea != null) ea.Muted = true;

            stageRunner = new GameObject("DK_Stage").AddComponent<StageRunner>();
            stageRunner.def = def; stageRunner.pack = pack; stageRunner.world = stageWorld;
            stageRunner.car = ctl; stageRunner.hud = hud; stageRunner.scorer = scorer;
            stageRunner.cam = driftCam; stageRunner.worldCam = worldCam; stageRunner.flow = this;
            driftCam.Snap();
            if (!PreviewHooks.Active) yield return Fade(0f, 0.5f);
        }

        void EndStage()
        {
            if (stageRunner != null) Destroy(stageRunner.gameObject);
            stageRunner = null;
            foreach (var g in new[] { "DK_StageCard", "DK_StageResults", "DK_Choice", "DK_Credits" })
            {
                var o = GameObject.Find(g);
                if (o != null) Destroy(o);
            }
            if (stageBed != null) Destroy(stageBed.gameObject);
            stageBed = null;
            if (stageWorld != null) Destroy(stageWorld.gameObject);
            stageWorld = null;
        }

        /// The stage map in the preview tour (the stages themselves are shot by the StageTour test).
        void RegisterStagePreviews()
        {
            PreviewHooks.Register("29_stage_select", () => PreviewScreen(() => ShowStages()));
        }
    }
}
