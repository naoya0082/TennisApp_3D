using UnityEngine;

namespace TennisApp.Shots {
    public struct ShotParams {
        public float forceMul;
        public float upForceMul;
        public float sideCurve;
        public float shakeDur;
        public float shakeAmp;
        public float hitStopSec;
        public Color trailColor;
        public string displayName;
        public bool isServeOnly;
        public bool isRallyOnly;
    }

    public static class ShotDatabase {
        public static ShotParams Get(ShotType type) {
            switch (type) {
                case ShotType.TwistServe:
                    return new ShotParams {
                        forceMul = 1.0f,
                        upForceMul = 1.8f,
                        sideCurve = 4.0f,
                        shakeDur = 0.18f,
                        shakeAmp = 0.7f,
                        hitStopSec = 0.05f,
                        trailColor = new Color(0.7f, 0.3f, 1.0f),
                        displayName = "Twist Serve",
                        isServeOnly = true,
                        isRallyOnly = false
                    };
                case ShotType.BoomerangSnake:
                    return new ShotParams {
                        forceMul = 0.85f,
                        upForceMul = 1.0f,
                        sideCurve = 0f,
                        shakeDur = 0.15f,
                        shakeAmp = 0.6f,
                        hitStopSec = 0.06f,
                        trailColor = new Color(0.2f, 1.0f, 0.4f),
                        displayName = "Boomerang Snake",
                        isServeOnly = false,
                        isRallyOnly = true
                    };
                case ShotType.Hammer:
                    return new ShotParams {
                        forceMul = 1.3f,
                        upForceMul = 0.4f,
                        sideCurve = 0f,
                        shakeDur = 0.18f,
                        shakeAmp = 0.8f,
                        hitStopSec = 0.06f,
                        trailColor = new Color(1.0f, 0.3f, 0.2f),
                        displayName = "The Hammer",
                        isServeOnly = false,
                        isRallyOnly = true
                    };
                case ShotType.DropShot:
                    return new ShotParams {
                        forceMul = 0.75f,
                        upForceMul = 0.85f,
                        sideCurve = 0f,
                        shakeDur = 0.10f,
                        shakeAmp = 0.4f,
                        hitStopSec = 0.04f,
                        trailColor = new Color(0.3f, 0.8f, 1.0f),
                        displayName = "Drop Shot",
                        isServeOnly = false,
                        isRallyOnly = true
                    };
                default:
                    return new ShotParams {
                        forceMul = 1.0f,
                        upForceMul = 1.0f,
                        sideCurve = 0f,
                        shakeDur = 0.12f,
                        shakeAmp = 0.5f,
                        hitStopSec = 0f,
                        trailColor = Color.white,
                        displayName = "",
                        isServeOnly = false,
                        isRallyOnly = false
                    };
            }
        }
    }
}
