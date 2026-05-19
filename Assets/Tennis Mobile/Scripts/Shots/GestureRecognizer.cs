using System.Collections.Generic;
using UnityEngine;

namespace TennisApp.Shots {
    public class GestureRecognizer {
        struct GestureSample {
            public Vector2 pos;
            public float time;
        }

        const float MIN_TOTAL_LEN = 60f;
        const float HAMMER_DY_FACTOR = 1.5f;
        const float DROP_DY_FACTOR = 1.0f;
        const float Z_SIGN_FLIPS = 2;
        const float BOOMERANG_LEN_FACTOR = 2.0f;

        readonly List<GestureSample> samples = new List<GestureSample>(32);

        public void Reset() {
            samples.Clear();
        }

        public void Sample(Vector2 pos, float time) {
            if (samples.Count > 0) {
                GestureSample last = samples[samples.Count - 1];
                if ((pos - last.pos).sqrMagnitude < 4f) return;
            }
            samples.Add(new GestureSample { pos = pos, time = time });
        }

        public ShotType Resolve(bool isServe, float dragDistance) {
            if (samples.Count < 3) return ShotType.Normal;

            Vector2 start = samples[0].pos;
            Vector2 end = samples[samples.Count - 1].pos;
            Vector2 delta = end - start;
            float dx = delta.x;
            float dy = delta.y;

            if (isServe && CountSignFlipsX() >= Z_SIGN_FLIPS) {
                return ShotType.TwistServe;
            }

            if (dy > dragDistance * HAMMER_DY_FACTOR && Mathf.Abs(dy) > Mathf.Abs(dx) * HAMMER_DY_FACTOR) {
                return ShotType.Hammer;
            }

            if (dy < -dragDistance * DROP_DY_FACTOR && Mathf.Abs(dy) > Mathf.Abs(dx) * 1.2f) {
                return ShotType.DropShot;
            }

            if (!isServe && IsArc() && TotalLength() > dragDistance * BOOMERANG_LEN_FACTOR) {
                return ShotType.BoomerangSnake;
            }

            return ShotType.Normal;
        }

        int CountSignFlipsX() {
            int flips = 0;
            int prevSign = 0;
            for (int i = 1; i < samples.Count; i++) {
                float ddx = samples[i].pos.x - samples[i - 1].pos.x;
                if (Mathf.Abs(ddx) < 1f) continue;
                int sign = ddx > 0 ? 1 : -1;
                if (prevSign != 0 && sign != prevSign) flips++;
                prevSign = sign;
            }
            return flips;
        }

        bool IsArc() {
            Vector2 a = samples[0].pos;
            Vector2 b = samples[samples.Count / 2].pos;
            Vector2 c = samples[samples.Count - 1].pos;

            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (Mathf.Abs(cross) < 500f) return false;

            int sign = cross > 0 ? 1 : -1;
            int matches = 0;
            int checks = 0;
            for (int i = 1; i < samples.Count - 1; i++) {
                Vector2 p = samples[i].pos;
                float crossI = (p.x - a.x) * (c.y - a.y) - (p.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(crossI) < 50f) continue;
                checks++;
                int signI = crossI > 0 ? 1 : -1;
                if (signI == sign) matches++;
            }
            return checks > 0 && matches >= checks * 0.7f;
        }

        float TotalLength() {
            float sum = 0f;
            for (int i = 1; i < samples.Count; i++) {
                sum += (samples[i].pos - samples[i - 1].pos).magnitude;
            }
            return sum;
        }
    }
}
