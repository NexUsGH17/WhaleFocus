using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>Post-animation local bone override, shared by runtime and Layout.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class SitPose : MonoBehaviour
    {
        public WhaleFocusApp app;
        public float maxOverride = 105f;
        public float wristOverride = 90f;
        bool requested;
        readonly Dictionary<Transform, Quaternion> originals = new Dictionary<Transform, Quaternion>();

        Transform Bone(string suffix)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "mixamorig:" + suffix) return t;
            return null;
        }

        public void Enable(bool value)
        {
            requested = value;
            if (!value) Restore();
        }

        public void Restore()
        {
            foreach (var pair in originals)
                if (pair.Key != null) pair.Key.localRotation = pair.Value;
            originals.Clear();
        }

        // Restore before animation evaluation so disabling cannot leave a stale pose.
        void Update() { Restore(); }
        void OnDisable() { Restore(); }
        void LateUpdate() { Apply(); }

        public void Apply()
        {
            Restore();
            if (!requested || app == null || app.Core == null) return;
            if (ArmIk.Enabled && app.Core.PresentationMode == Mode.Idle) return;
            float leftHeight = app.Core.PresentationMode == Mode.Focus ? 0.81f : 0.79f;
            Reach("Left", new Vector3(-0.77f, leftHeight, 1.35f), new Vector3(-0.66f, 0.79f, 1.64f));
            Reach("Right", SceneFactory.NotebookPos + new Vector3(0.04f, 0.033f, 0.08f), new Vector3(-1.18f, 0.80f, 1.64f));
        }

        void Turn(Transform bone, Vector3 from, Vector3 to)
        {
            var before = bone.localRotation;
            originals[bone] = before;
            var world = Quaternion.FromToRotation(from, to) * bone.rotation;
            var local = Quaternion.Inverse(bone.parent.rotation) * world;
            bone.localRotation = Quaternion.RotateTowards(before, local, maxOverride);
        }

        void Reach(string side, Vector3 target, Vector3 pole)
        {
            var arm = Bone(side + "Arm");
            var fore = Bone(side + "ForeArm");
            var hand = Bone(side + "Hand");
            if (arm == null || fore == null || hand == null) return;
            float a = Vector3.Distance(arm.position, fore.position);
            float b = Vector3.Distance(fore.position, hand.position);
            var direction = (target - arm.position).normalized;
            float distance = Mathf.Clamp(Vector3.Distance(arm.position, target), Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            var bend = Vector3.ProjectOnPlane(pole - arm.position, direction).normalized;
            var elbow = arm.position + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Turn(arm, fore.position - arm.position, elbow - arm.position);
            Turn(fore, hand.position - fore.position, target - fore.position);
            var finger = Bone(side + "HandMiddle1");
            if (finger != null)
            {
                float limit = maxOverride;
                maxOverride = wristOverride;
                Turn(hand, finger.position - hand.position,
                    new Vector3(0f, -0.01f, -0.08f));
                maxOverride = limit;
                var index = Bone(side + "HandIndex1");
                var pinky = Bone(side + "HandPinky1");
                if (index != null && pinky != null)
                {
                    var forward = (finger.position - hand.position).normalized;
                    var normal = Vector3.Cross(forward, index.position - pinky.position).normalized;
                    if (side == "Left") normal = -normal;
                    // Keep the palm down rather than leaving the sampled wrist supinated.
                    var palmDown = Vector3.ProjectOnPlane(Vector3.down, forward).normalized;
                    hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(normal, palmDown, forward), forward) * hand.rotation;
                }
            }
            if (!Application.isPlaying)
                Debug.Log($"SIT OVERRIDE {side} elbow={fore.position:F3} hand={hand.position:F3} finger={(finger != null ? finger.position : Vector3.zero):F3}");
        }
    }
}
