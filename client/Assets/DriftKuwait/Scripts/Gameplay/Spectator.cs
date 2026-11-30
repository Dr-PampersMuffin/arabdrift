using UnityEngine;

namespace DriftKuwait
{
    /// One spectator's brain and body language, driven by CrowdSystem every frame (no MonoBehaviour per person).
    /// Waiting: weight shifts, breathing, chatting with the man next to him, arms crossed. A car near: heads and
    /// shoulders follow it. A good slide: each one does his own thing (cheer, clap, fingers-in-mouth whistle,
    /// fist pump, film on the camcorder, snap a photo, wave the ghutra) at his own tempo. A car coming at him:
    /// he backs off with his hands up and drifts back once it has gone. A crash: hands on the head.
    public class Spectator
    {
        public enum Act { Idle, Chat, Crossed, Watch, Cheer, Clap, Whistle, Pump, Film, Photo, Wave, Flinch, Shock }

        public readonly PersonKit.Person p;
        public Vector3 home;
        public float homeYaw, phase, tempo;
        public Act act = Act.Idle;
        public Spectator neighbour;
        public bool Busy => act >= Act.Cheer;

        float actT, nextPick, shockT, yaw, backOff, wander, wanderT;
        Vector3 offset;
        // smoothed pose (degrees / metres)
        float hop, lean, hipsRoll, chestYaw, headYaw, headPitch, headTilt;
        Vector3 armL, armR;      // x = forward, y = out, z = twist
        float elbowL, elbowR, legSwing;

        public Spectator(PersonKit.Person person, Vector3 homePos, float facing)
        {
            p = person; home = homePos; homeYaw = yaw = facing;
            phase = Random.value * 100f;
            tempo = Random.Range(0.85f, 1.2f);
            nextPick = Random.Range(0.5f, 4f);
            act = Random.value < 0.25f ? Act.Crossed : Act.Idle;
        }

        public void Shock() { if (Random.value < 0.8f) { shockT = Random.Range(1.6f, 2.6f); } }

        /// carPos/carVel: the car to react to; excite: the group's excitement (0..1).
        public void Tick(float dt, float time, Vector3 carPos, Vector3 carVel, float carSpeedKmh, float drift, float excite)
        {
            float t = time * tempo + phase;
            Vector3 me = p.go.transform.position;
            Vector3 toCar = carPos - me; toCar.y = 0f;
            float dist = toCar.magnitude;
            bool carNear = dist < 80f;

            // ---- danger: a car heading at me, close and quick -> back off
            float closing = dist > 0.1f ? Vector3.Dot(carVel, -toCar / dist) : 0f;
            bool danger = dist < 11f && carSpeedKmh > 12f && (closing > 2.5f || dist < 5f);
            backOff = Mathf.MoveTowards(backOff, danger ? Mathf.Clamp(11f - dist, 1.2f, 3.2f) : 0f, dt * (danger ? 4.5f : 0.6f));

            // ---- choose what to do
            nextPick -= dt; actT += dt;
            if (shockT > 0f) { shockT -= dt; act = Act.Shock; }
            else if (backOff > 0.4f) act = Act.Flinch;
            else if (nextPick <= 0f || act == Act.Flinch || act == Act.Shock)
            {
                nextPick = Random.Range(2.5f, 6f);
                actT = 0f;
                float keen = excite * Random.Range(0.75f, 1.25f);
                if (keen > 0.42f)
                {
                    switch (p.propKind)
                    {
                        case PersonKit.Prop.Camcorder: act = Act.Film; nextPick += 4f; break;
                        case PersonKit.Prop.FlashCamera: act = Random.value < 0.75f ? Act.Photo : Act.Cheer; break;
                        case PersonKit.Prop.Flag: act = Act.Wave; break;
                        default:
                            float r = Random.value;
                            act = r < 0.3f ? Act.Cheer : r < 0.55f ? Act.Clap : r < 0.72f ? Act.Whistle : r < 0.88f ? Act.Pump : Act.Watch;
                            break;
                    }
                }
                else if (carNear && carSpeedKmh > 15f) act = p.propKind == PersonKit.Prop.Camcorder && Random.value < 0.5f ? Act.Film : Act.Watch;
                else
                {
                    float r = Random.value;
                    act = r < 0.35f ? Act.Chat : r < 0.55f ? Act.Crossed : Act.Idle;
                }
            }

            // ---- target pose
            float tHop = 0f, tLean = 0f, tRoll = Mathf.Sin(t * 0.37f) * 2.2f, tLeg = 0f;
            Vector3 tL = new Vector3(4f, 7f, 0f), tR = new Vector3(4f, 7f, 0f);
            float tEL = 10f, tER = 10f, breath = Mathf.Sin(t * 1.6f) * 1.2f;
            float lookYaw = 0f, lookPitch = 0f, tilt = 0f;

            // where to look: the car if it is around, otherwise the neighbour (chatting) or idly about
            float yawToCar = dist > 0.5f ? Mathf.DeltaAngle(yaw, Mathf.Atan2(toCar.x, toCar.z) * Mathf.Rad2Deg) : 0f;
            if (carNear && (carSpeedKmh > 6f || dist < 25f)) { lookYaw = yawToCar; lookPitch = Mathf.Clamp(-Mathf.Atan2(0f - 0.3f, Mathf.Max(dist, 1f)) * Mathf.Rad2Deg, -10f, 12f); }
            else if (act == Act.Chat && neighbour != null)
            {
                Vector3 tn = neighbour.p.go.transform.position - me; tn.y = 0f;
                lookYaw = tn.sqrMagnitude > 0.01f ? Mathf.DeltaAngle(yaw, Mathf.Atan2(tn.x, tn.z) * Mathf.Rad2Deg) : 0f;
            }
            else lookYaw = Mathf.Sin(t * 0.23f) * 35f + Mathf.Sin(t * 0.61f) * 10f;

            switch (act)
            {
                case Act.Chat:
                    tR = new Vector3(32f + Mathf.Sin(t * 2.1f) * 12f, 6f, -10f); tER = 70f + Mathf.Sin(t * 3.3f) * 20f;
                    tilt = Mathf.Sin(t * 1.4f) * 5f; lookPitch += Mathf.Sin(t * 2.6f) * 3f;
                    break;
                case Act.Crossed:
                    tL = new Vector3(14f, -6f, 42f); tR = new Vector3(16f, -6f, -42f); tEL = 84f; tER = 80f;   // forearms folded at the waist
                    break;
                case Act.Watch:
                    tR = new Vector3(8f, 9f, 0f); tL = new Vector3(6f, 8f, 0f); tLean = 4f;
                    if (actT < 1.2f && drift > 25f) { tR = new Vector3(80f, 12f, 0f); tER = 8f; }   // pointing at the slide
                    break;
                case Act.Cheer:
                    {
                        float s = Mathf.Sin(t * 6.5f);
                        tL = new Vector3(158f + s * 10f, 22f, 0f); tR = new Vector3(158f - s * 10f, 22f, 0f);
                        tEL = tER = 18f + s * 12f;
                        tHop = Mathf.Max(0f, Mathf.Sin(t * 6.5f)) * 0.16f * excite;
                        break;
                    }
                case Act.Clap:
                    {
                        float c = Mathf.Abs(Mathf.Sin(t * 11f));
                        tL = new Vector3(48f, -6f + c * 14f, 30f); tR = new Vector3(48f, -6f + c * 14f, -30f);
                        tEL = tER = 88f; tLean = 5f;
                        break;
                    }
                case Act.Whistle:
                    tR = new Vector3(128f, -14f, -40f); tER = 136f; tL = new Vector3(70f + Mathf.Sin(t * 5f) * 25f, 30f, 0f); tEL = 30f;
                    lookPitch -= 4f;
                    break;
                case Act.Pump:
                    {
                        float s = Mathf.Sin(t * 8f);
                        tR = new Vector3(150f + s * 8f, 18f, 0f); tER = 55f + s * 35f;
                        tHop = Mathf.Max(0f, s) * 0.08f;
                        break;
                    }
                case Act.Film:
                    tR = new Vector3(96f, -6f, -22f); tER = 118f; tL = new Vector3(60f, -4f, 30f); tEL = 95f; tLean = 3f;
                    break;
                case Act.Photo:
                    tR = new Vector3(100f, -16f, -30f); tER = 124f; tL = new Vector3(100f, -16f, 30f); tEL = 124f;
                    break;
                case Act.Wave:
                    tR = new Vector3(160f + Mathf.Cos(t * 7f) * 14f, 26f + Mathf.Sin(t * 7f) * 20f, 0f); tER = 12f;
                    tHop = Mathf.Max(0f, Mathf.Sin(t * 7f)) * 0.07f * excite;
                    break;
                case Act.Flinch:
                    tL = new Vector3(72f, 10f, 20f); tR = new Vector3(72f, 10f, -20f); tEL = tER = 55f; tLean = -12f;
                    tLeg = Mathf.Sin(t * 9f) * 18f;
                    break;
                case Act.Shock:
                    tL = new Vector3(150f, 38f, 40f); tR = new Vector3(150f, 38f, -40f); tEL = tER = 140f; tLean = -6f;
                    lookPitch += 4f;
                    break;
            }

            // ---- feet: back away from danger, otherwise a slow wander on the spot and back home
            wanderT -= dt;
            if (wanderT <= 0f) { wanderT = Random.Range(6f, 14f); wander = Random.value < 0.35f ? Random.Range(-1.2f, 1.2f) : 0f; }
            Vector3 away = toCar.sqrMagnitude > 0.01f ? -toCar.normalized : Vector3.zero;
            Vector3 side = Quaternion.Euler(0f, homeYaw, 0f) * Vector3.right;
            Vector3 want = away * backOff + side * wander;
            Vector3 before = offset;
            offset = Vector3.MoveTowards(offset, want, dt * (backOff > 0.1f ? 3.2f : 0.5f));
            float moving = (offset - before).magnitude / Mathf.Max(dt, 1e-4f);
            if (moving > 0.2f) { tLeg = Mathf.Sin(t * 9f) * Mathf.Clamp(moving * 14f, 0f, 22f); tHop += Mathf.Abs(Mathf.Sin(t * 9f)) * 0.02f; }

            // ---- body yaw: keep the head within comfortable reach of the car; drift back to facing the road otherwise
            float wantYaw = homeYaw;
            if (carNear && Mathf.Abs(yawToCar) > 65f && act != Act.Chat) wantYaw = yaw + yawToCar - Mathf.Sign(yawToCar) * 45f;
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, dt * (Busy ? 140f : 70f));
            float headYawT = Mathf.Clamp(lookYaw, -75f, 75f);

            // ---- smooth everything (snappier when excited)
            float k = 1f - Mathf.Exp(-dt * (Busy || act == Act.Flinch ? 12f : 5f));
            float kh = 1f - Mathf.Exp(-dt * 7f);
            hop = Mathf.Lerp(hop, tHop, 1f - Mathf.Exp(-dt * 20f));
            lean = Mathf.Lerp(lean, tLean, k); hipsRoll = Mathf.Lerp(hipsRoll, tRoll, k);
            headYaw = Mathf.Lerp(headYaw, headYawT, kh); headPitch = Mathf.Lerp(headPitch, lookPitch, kh); headTilt = Mathf.Lerp(headTilt, tilt, kh);
            chestYaw = Mathf.Lerp(chestYaw, headYawT * 0.35f, kh);
            armL = Vector3.Lerp(armL, tL, k); armR = Vector3.Lerp(armR, tR, k);
            elbowL = Mathf.Lerp(elbowL, tEL, k); elbowR = Mathf.Lerp(elbowR, tER, k);
            legSwing = Mathf.Lerp(legSwing, tLeg, 1f - Mathf.Exp(-dt * 14f));

            // ---- write the bones
            var tr = p.go.transform;
            tr.position = home + offset + Vector3.up * hop;
            tr.rotation = Quaternion.Euler(0f, yaw, 0f);
            var b = p.bones; var rest = p.rest;
            b[(int)PersonKit.B.Hips].localRotation = rest[1] * Quaternion.Euler(0f, 0f, hipsRoll);
            b[(int)PersonKit.B.Spine].localRotation = rest[2] * Quaternion.Euler(lean * 0.4f, chestYaw * 0.4f, -hipsRoll * 0.6f);
            b[(int)PersonKit.B.Chest].localRotation = rest[3] * Quaternion.Euler(lean * 0.6f + breath, chestYaw * 0.6f, 0f);
            b[(int)PersonKit.B.Neck].localRotation = rest[4] * Quaternion.Euler(headPitch * 0.4f, (headYaw - chestYaw) * 0.4f, 0f);
            b[(int)PersonKit.B.Head].localRotation = rest[5] * Quaternion.Euler(headPitch * 0.6f, (headYaw - chestYaw) * 0.6f, headTilt);
            // arms: forward swing about x, out about z (mirrored), twist about the arm (y)
            b[(int)PersonKit.B.ArmL].localRotation = rest[6] * Quaternion.Euler(-armL.x, armL.z, -armL.y);
            b[(int)PersonKit.B.ForeL].localRotation = rest[7] * Quaternion.Euler(-elbowL, 0f, 0f);
            b[(int)PersonKit.B.ArmR].localRotation = rest[8] * Quaternion.Euler(-armR.x, armR.z, armR.y);
            b[(int)PersonKit.B.ForeR].localRotation = rest[9] * Quaternion.Euler(-elbowR, 0f, 0f);
            b[(int)PersonKit.B.ThighL].localRotation = rest[10] * Quaternion.Euler(-legSwing, 0f, 0f);
            b[(int)PersonKit.B.ShinL].localRotation = rest[11] * Quaternion.Euler(Mathf.Max(0f, legSwing) * 0.8f, 0f, 0f);
            b[(int)PersonKit.B.ThighR].localRotation = rest[12] * Quaternion.Euler(legSwing, 0f, 0f);
            b[(int)PersonKit.B.ShinR].localRotation = rest[13] * Quaternion.Euler(Mathf.Max(0f, -legSwing) * 0.8f, 0f, 0f);

            // ---- props
            if (p.prop != null)
            {
                var head = b[(int)PersonKit.B.Head];
                Vector3 look = carNear ? (carPos + Vector3.up * 0.6f - head.position) : tr.forward;
                if (look.sqrMagnitude < 0.01f) look = tr.forward;
                switch (p.propKind)
                {
                    case PersonKit.Prop.Camcorder:
                        if (act == Act.Film)
                        {
                            // on the right shoulder, eye to the viewfinder, following the car
                            Vector3 at = head.position + tr.right * 0.11f * tr.localScale.x + Vector3.down * 0.02f + look.normalized * 0.06f;
                            p.prop.position = Vector3.Lerp(p.prop.position, at, k);
                            p.prop.rotation = Quaternion.Slerp(p.prop.rotation, Quaternion.LookRotation(look.normalized), kh);
                        }
                        else { p.prop.localPosition = new Vector3(0f, -0.34f, 0.04f); p.prop.localRotation = Quaternion.Euler(90f, 0f, 0f); }
                        break;
                    case PersonKit.Prop.FlashCamera:
                        if (act == Act.Photo)
                        {
                            Vector3 at = head.position + look.normalized * 0.13f + Vector3.down * 0.01f;
                            p.prop.position = Vector3.Lerp(p.prop.position, at, k);
                            p.prop.rotation = Quaternion.Slerp(p.prop.rotation, Quaternion.LookRotation(look.normalized), kh);
                        }
                        else { p.prop.localPosition = new Vector3(0f, -0.33f, 0.03f); p.prop.localRotation = Quaternion.Euler(90f, 0f, 0f); }
                        break;
                    case PersonKit.Prop.Flag:
                        // the ghutra trails beyond the hand and flaps
                        p.prop.localPosition = new Vector3(0f, -0.33f, 0f);
                        p.prop.localRotation = Quaternion.Euler(180f, Mathf.Sin(t * 9f) * 40f, Mathf.Cos(t * 6.5f) * 18f);
                        break;
                }
            }
        }

        /// Is this one holding a camera up to his face right now (for the flash)?
        public bool Snapping => act == Act.Photo && p.propKind == PersonKit.Prop.FlashCamera;
    }
}
