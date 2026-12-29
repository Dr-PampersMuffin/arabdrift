using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DriftKuwait
{
    /// Keeps the picture smooth on every iPhone ("the whole picture stutters", Dr Z, Dec 2026). The game asked for
    /// 60 fps at full resolution with 4x MSAA and long shadows; a phone that can only manage 40-something then shows
    /// uneven frames, which reads as stutter. This starts each device at a render scale its memory tier can carry,
    /// then watches real frame times: while frames run long it lowers the render scale a step at a time, then the
    /// shadow distance, and as a last resort settles on a steady 30 fps (an even 30 looks smoother than a ragged 45).
    /// When there is headroom again it climbs back, one step at a time, never more often than every few seconds.
    public class PerfGovernor : MonoBehaviour
    {
        static PerfGovernor me;
        float acc, worst; int frames; float since;
        int step;            // 0 = the tier's best; each step trades a little sharpness for time
        const int MaxStep = 6;

        public static void Install()
        {
            if (me != null) return;
            var go = new GameObject("DK_PerfGovernor");
            DontDestroyOnLoad(go);
            me = go.AddComponent<PerfGovernor>();
            me.Apply();
        }

        float BaseScale => GfxTier.Current == GfxTier.Level.High ? 0.9f : GfxTier.Current == GfxTier.Level.Medium ? 0.8f : 0.7f;

        void Apply()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float scale = Mathf.Max(0.55f, BaseScale - Mathf.Min(step, 4) * 0.07f);
            if (urp != null)
            {
                urp.renderScale = scale;
                urp.msaaSampleCount = step >= 2 || GfxTier.Current == GfxTier.Level.Low ? 1 : 2;
                urp.shadowDistance = step >= 5 ? 60f : step >= 3 ? 90f : 120f;
            }
            Application.targetFrameRate = step >= MaxStep ? 30 : 60;
            Debug.Log($"[Perf] step {step}: render scale {scale:F2}, msaa {(urp != null ? urp.msaaSampleCount : 0)}, shadows {(urp != null ? urp.shadowDistance : 0):F0} m, target {Application.targetFrameRate} fps");
        }

        void Update()
        {
            if (Time.timeScale < 0.5f) return;   // paused or slow motion: not a fair reading
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.25f) return;               // a load or a scene change, not a frame
            acc += dt; frames++; worst = Mathf.Max(worst, dt); since += dt;
            if (acc < 2.5f) return;
            float avg = acc / frames;
            acc = 0f; frames = 0;
            float wantFrame = Application.targetFrameRate >= 60 ? 1f / 60f : 1f / 30f;
            if (since > 3f && avg > wantFrame * 1.12f && step < MaxStep) { step++; since = 0f; Apply(); }
            else if (since > 12f && step > 0 && avg < (step >= MaxStep ? 1f / 58f : wantFrame * 0.8f)) { step--; since = 0f; Apply(); }
            worst = 0f;
        }
    }
}
