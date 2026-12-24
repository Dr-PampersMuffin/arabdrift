using UnityEngine;

namespace DriftKuwait
{
    /// One part of a stage (a stakeout, a gunfight, a chase ...). Begin sets it up, Tick runs it every frame until it
    /// is won or lost, End clears it away. 'score' is what the stage's stars are judged on when this phase carries them.
    public abstract class StagePhase
    {
        public enum Result { Running, Won, Failed }

        public StageRunner R;
        public Campaign.Phase spec;
        public long score;
        public string failAr;
        protected float timeLeft, t;

        protected DriftCarController Car => R.car;
        protected DriveHUD Hud => R.hud;
        protected ActionPad Pad => R.pad;
        protected StageWorld World => R.world;
        protected StagePack Pack => R.pack;
        protected bool LastPhase => R.phaseIndex == R.def.phases.Length - 1;

        public static StagePhase Make(Campaign.Phase spec, StageRunner r)
        {
            StagePhase p;
            switch (spec.kind)
            {
                case Campaign.Kind.Stakeout: p = new StakeoutPhase(); break;
                case Campaign.Kind.Shootout: p = new ShootoutPhase(); break;
                case Campaign.Kind.Escape: p = new EscapePhase(); break;
                case Campaign.Kind.DriftBattle: p = new DriftBattlePhase(); break;
                case Campaign.Kind.Tandem: p = new TandemPhase(); break;
                case Campaign.Kind.Race: p = new RacePhase(); break;
                case Campaign.Kind.Navigation: p = new NavigationPhase(); break;
                case Campaign.Kind.Convoy: p = new ConvoyPhase(); break;
                case Campaign.Kind.Rescue: p = new RescuePhase(); break;
                case Campaign.Kind.Photo: p = new PhotoPhase(); break;
                case Campaign.Kind.Interception: p = new InterceptionPhase(); break;
                case Campaign.Kind.Ghost: p = new GhostPhase(); break;
                case Campaign.Kind.Slam: p = new SlamPhase(); break;
                case Campaign.Kind.Heist: p = new HeistPhase(); break;
                case Campaign.Kind.TimeTrial: p = new TimeTrialPhase(); break;
                case Campaign.Kind.Gates: p = new GatesPhase(); break;
                case Campaign.Kind.Combo: p = new ComboPhase(); break;
                case Campaign.Kind.Roundabout: p = new RoundaboutPhase(); break;
                default: p = new ChoicePhase(); break;
            }
            p.R = r; p.spec = spec;
            p.timeLeft = spec.seconds > 0f ? spec.seconds : 0f;
            return p;
        }

        public virtual void Begin() { }
        public abstract Result Tick(float dt);
        public virtual void End() { }

        protected Result Fail(string why) { failAr = why; return Result.Failed; }

        /// The clock on the HUD bar (counts down when the phase has a limit).
        protected bool Clock(float dt)
        {
            t += dt;
            if (spec.seconds <= 0f) { Hud.MissionTime = Mmss(t); return false; }
            timeLeft -= dt;
            Hud.MissionTime = Mmss(Mathf.Max(0f, timeLeft));
            return timeLeft <= 0f;
        }

        protected static string Mmss(float s)
        {
            int m = Mathf.FloorToInt(s / 60f), ss = Mathf.FloorToInt(s % 60f);
            return UIKit.Dig(m, false) + ":" + (ss < 10 ? "0" : "") + UIKit.Dig(ss, false);
        }

        /// The end of this phase's stretch of road (or the last lap) reached.
        protected bool AtEnd => R.Progress >= R.To(spec);

        protected Vector3 RoadAhead(float metres, float lateral = 0f) => World.OnRoad(R.Along + metres, lateral);

        /// The nearest point on screen among some objects to a tap, or -1.
        protected int PickNearest(Vector2 tap, System.Collections.Generic.IList<Vector3> pts, float px = 110f) => R.Pick(tap, pts, px);

        protected void Speak(string who, string line) => Hud.Say(null, Campaign.Portrait(who), who + ":", line);
    }
}
