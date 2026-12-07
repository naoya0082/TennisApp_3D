using UnityEngine;

namespace TennisApp.Shots {
    [RequireComponent(typeof(Rigidbody))]
    public class BallTrajectoryModifier : MonoBehaviour {

        public ShotType currentType { get; private set; }

        Rigidbody rb;
        Vector3 targetPos;
        Vector3 netPivot;
        float elapsed;
        bool bounced;
        bool hammerApplied;
        float sideCurve;
        float dropTargetDir;

        const float DROP_EXTRA_GRAVITY = 14f;
        const float DROP_NET_MARGIN = 0.4f;
        const float BOOMERANG_OMEGA_DEG = 220f;

        void Awake() {
            rb = GetComponent<Rigidbody>();
            enabled = false;
        }

        public void Activate(ShotType type, Vector3 target, Vector3 pivot) {
            currentType = type;
            targetPos = target;
            netPivot = pivot;
            elapsed = 0f;
            bounced = false;
            hammerApplied = false;
            sideCurve = ShotDatabase.Get(type).sideCurve;
            dropTargetDir = Mathf.Sign(target.z - pivot.z);
            if (Mathf.Approximately(dropTargetDir, 0f)) dropTargetDir = 1f;
            enabled = (type != ShotType.Normal);
        }

        public void Deactivate() {
            currentType = ShotType.Normal;
            enabled = false;
        }

        public void NotifyGroundHit() {
            if (currentType == ShotType.DropShot && !bounced) {
                Vector3 v = rb.linearVelocity;
                v.x *= 0.15f;
                v.z *= 0.15f;
                v.y *= 0.6f;
                rb.linearVelocity = v;
            }
            bounced = true;
            if (currentType != ShotType.TwistServe) {
                Deactivate();
            }
        }

        void FixedUpdate() {
            elapsed += Time.fixedDeltaTime;

            switch (currentType) {
                case ShotType.TwistServe:
                    if (bounced) {
                        float dir = Mathf.Sign(targetPos.x - transform.position.x);
                        if (Mathf.Approximately(dir, 0f)) dir = 1f;
                        rb.AddForce(Vector3.right * sideCurve * dir, ForceMode.Acceleration);
                        if (elapsed > 1.4f) Deactivate();
                    }
                    break;

                case ShotType.BoomerangSnake: {
                    Vector3 vel = rb.linearVelocity;
                    float speed = vel.magnitude;
                    if (speed < 0.1f) { Deactivate(); break; }

                    Vector3 toPivot = netPivot - transform.position;
                    toPivot.y = 0f;
                    Vector3 tangent = Vector3.Cross(Vector3.up, toPivot.normalized);

                    Vector3 horizVel = new Vector3(vel.x, 0f, vel.z);
                    Vector3 desired = tangent * horizVel.magnitude;
                    Vector3 rotated = Vector3.RotateTowards(
                        horizVel,
                        desired,
                        BOOMERANG_OMEGA_DEG * Mathf.Deg2Rad * Time.fixedDeltaTime,
                        0f
                    );
                    rb.linearVelocity = new Vector3(rotated.x, vel.y, rotated.z);

                    if (elapsed > 1.8f || bounced) Deactivate();
                    break;
                }

                case ShotType.Hammer:
                    if (!hammerApplied) {
                        Vector3 v = rb.linearVelocity;
                        v.y *= 0.4f;
                        rb.linearVelocity = v;
                        hammerApplied = true;
                    }
                    if (bounced || elapsed > 1.5f) Deactivate();
                    break;

                case ShotType.DropShot: {
                    float netOffset = (transform.position.z - netPivot.z) * dropTargetDir;
                    if (netOffset > DROP_NET_MARGIN) {
                        rb.AddForce(Vector3.down * DROP_EXTRA_GRAVITY, ForceMode.Acceleration);
                    }
                    if (bounced) Deactivate();
                    break;
                }

                default:
                    Deactivate();
                    break;
            }
        }
    }
}
