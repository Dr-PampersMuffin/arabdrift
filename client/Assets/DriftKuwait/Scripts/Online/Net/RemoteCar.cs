using UnityEngine;

namespace DriftKuwait
{
    /// Another player's car: a full car (body, wheels, engine sound, smoke, lights) with no physics of its own, placed
    /// from the received states. Drawn 120 ms in the past and smoothly interpolated between states (so it never
    /// teleports or jitters), extrapolated up to 250 ms when packets are late, and only snapped when it is far off
    /// (a respawn). A small name tag (name, crew, score) floats over it and fades with distance.
    public class RemoteCar : MonoBehaviour
    {
        const float Delay = 0.12f, MaxExtrapolate = 0.25f;
        DriftCarController car;
        TextMesh tag;
        Transform tagT;
        public float MaxStepThisFrame { get; private set; }   // tests: how far it moved in one frame
        Vector3 lastPos; bool placed;

        public static RemoteCar Spawn(NetSession.Peer p, Transform parent)
        {
            var go = CarFactory.Build(CarCatalog.Get(p.carId) != null ? p.carId : "shaheen", new Vector3(0f, -200f, 0f), Quaternion.identity);
            go.name = "Remote_" + p.name;
            var rc = go.AddComponent<RemoteCar>();
            rc.car = go.GetComponent<DriftCarController>();
            rc.car.remote = true;
            var rb = rc.car.Body; rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            var input = go.GetComponent<CarInput>(); if (input != null) input.enabled = false;
            // paint as the owner has it
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                foreach (var m in r.materials) if (m != null && m.name.Contains("paint")) m.SetColor("_BaseColor", p.paint);
            // name tag
            var t = new GameObject("NameTag"); t.transform.SetParent(go.transform, false);
            t.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            rc.tag = t.AddComponent<TextMesh>();
            rc.tag.font = UIKit.Black; rc.tag.fontSize = 64; rc.tag.characterSize = 0.05f; rc.tag.anchor = TextAnchor.LowerCenter; rc.tag.alignment = TextAlignment.Center;
            t.GetComponent<MeshRenderer>().sharedMaterial = rc.tag.font.material;
            rc.tagT = t.transform;
            rc.SetLabel(p.name, p.crew);
            return rc;
        }

        public void SetLabel(string name, string crew)
        {
            if (tag == null) return;
            tag.text = UIKit.Ar(string.IsNullOrEmpty(crew) ? name : name + "  •  " + crew);
        }

        public void Tick(NetSession.Peer p)
        {
            if (p.buf.Count == 0) return;
            float rt = Time.time - Delay;
            NetState a = p.buf[0], b = a; bool found = false;
            for (int i = 0; i < p.buf.Count - 1; i++)
                if (p.buf[i].t <= rt && p.buf[i + 1].t >= rt) { a = p.buf[i]; b = p.buf[i + 1]; found = true; break; }
            Vector3 pos; Quaternion rot; NetState s;
            if (found)
            {
                float k = Mathf.InverseLerp(a.t, b.t, rt);
                // Hermite between the two states using their velocities: follows the arc of a slide, not a straight cut
                float h = b.t - a.t;
                float k2 = k * k, k3 = k2 * k;
                pos = (2 * k3 - 3 * k2 + 1) * a.pos + (k3 - 2 * k2 + k) * h * a.vel + (-2 * k3 + 3 * k2) * b.pos + (k3 - k2) * h * b.vel;
                rot = Quaternion.Slerp(a.rot, b.rot, k);
                s = k < 0.5f ? a : b;
            }
            else
            {
                s = p.buf[p.buf.Count - 1];
                float ahead = Mathf.Clamp(rt - s.t, 0f, MaxExtrapolate);
                pos = s.pos + s.vel * ahead; rot = s.rot;
            }
            if (placed && (pos - transform.position).sqrMagnitude > 12f * 12f) placed = false;   // far off: a respawn, snap
            MaxStepThisFrame = placed ? (pos - lastPos).magnitude : 0f;
            transform.SetPositionAndRotation(pos, rot);
            lastPos = pos; placed = true;
            car.ApplyRemote(s.vel.magnitude * 3.6f, s.drift, s.steer, s.throttle, s.rpm, s.gear, s.rearSkid, s.frontSkid, s.boost);

            // the tag faces the camera and fades out far away
            var cam = Camera.main;
            if (cam != null && tagT != null)
            {
                tagT.rotation = Quaternion.LookRotation(tagT.position - cam.transform.position);
                float d = Vector3.Distance(cam.transform.position, tagT.position);
                var c = Color.white; c.a = Mathf.Clamp01(1f - (d - 25f) / 35f);
                tag.color = p.tandem ? new Color(1f, 0.8f, 0.3f, c.a) : c;   // gold while they are in a tandem
            }
        }
    }
}
