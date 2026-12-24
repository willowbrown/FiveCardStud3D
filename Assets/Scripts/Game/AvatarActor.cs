using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Stud.Game
{
    /// <summary>A seated person: breathing idle, occasional gestures, blinking and looking around.</summary>
    public class AvatarActor : MonoBehaviour
    {
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClip[] clips;
        private AnimationClipPlayable gesture;
        private float gestureTime = -1, gestureLength, nextIdleGesture, blinkAt, weightNow;
        private Transform head, hips;
        private Vector3 hipTarget;
        private Quaternion look = Quaternion.identity;
        private readonly List<(SkinnedMeshRenderer mesh, int shape)> lids = new List<(SkinnedMeshRenderer, int)>();

        public Vector3? LookAt;
        public Vector3 HeadPosition => head != null ? head.position : transform.position + Vector3.up * 1.2f;

        public void Setup(AnimationClip[] animations, Vector3 seat)
        {
            clips = animations;
            var animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            var idle = AnimationClipPlayable.Create(graph, clips[0]);
            idle.SetTime(Random.value * clips[0].length);   // so the players do not move in step
            idle.SetSpeed(Random.Range(0.9f, 1.1f));
            graph.Connect(idle, 0, mixer, 0);
            mixer.SetInputWeight(0, 1);
            AnimationPlayableOutput.Create(graph, "pose", animator).SetSourcePlayable(mixer);
            graph.Play();
            graph.Evaluate(0);

            // Put the hips on the chair, wherever the animation happens to place them.
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (hips != null)
            {
                hipTarget = seat + new Vector3(0, 0.57f, 0);
                transform.position += hipTarget - hips.position;
            }

            foreach (var mesh in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                mesh.updateWhenOffscreen = true;
                var shared = mesh.sharedMesh;
                for (int i = 0; i < shared.blendShapeCount; i++)
                {
                    string shape = shared.GetBlendShapeName(i).ToLowerInvariant();
                    if (shape.Contains("eyeblink")) lids.Add((mesh, i));
                }
            }
            blinkAt = Time.time + Random.Range(0.5f, 4f);
            nextIdleGesture = Time.time + Random.Range(6f, 25f);
        }

        /// <summary>Plays one of the gestures, fading in and back to the resting pose.</summary>
        public void Gesture(int index = -1)
        {
            if (!graph.IsValid() || clips.Length < 2 || gestureTime >= 0) return;
            if (index < 1 || index >= clips.Length) index = Random.Range(1, clips.Length);
            if (gesture.IsValid())
            {
                graph.Disconnect(mixer, 1);
                gesture.Destroy();
            }
            gesture = AnimationClipPlayable.Create(graph, clips[index]);
            graph.Connect(gesture, 0, mixer, 1);
            gestureLength = Mathf.Min(clips[index].length, 7f);
            gestureTime = 0;
        }

        private void Update()
        {
            if (gestureTime >= 0)
            {
                gestureTime += Time.deltaTime;
                float w = Mathf.Clamp01(Mathf.Min(gestureTime, gestureLength - gestureTime) / 0.6f);
                if (gestureTime >= gestureLength) { gestureTime = -1; w = 0; }
                weightNow = w;
                mixer.SetInputWeight(0, 1 - weightNow);
                mixer.SetInputWeight(1, weightNow);
            }
            else if (Time.time > nextIdleGesture)
            {
                nextIdleGesture = Time.time + Random.Range(12f, 35f);
                Gesture();
            }

            float since = Time.time - blinkAt;
            if (since >= 0)
            {
                float closed = since < 0.07f ? since / 0.07f : Mathf.Clamp01(1 - (since - 0.07f) / 0.11f);
                foreach (var (mesh, shape) in lids) mesh.SetBlendShapeWeight(shape, closed * 100);
                if (since > 0.2f) blinkAt = Time.time + Random.Range(1.8f, 5.5f);
            }
        }

        private void LateUpdate()
        {
            if (hips != null) transform.position += hipTarget - hips.position;
            if (head == null) return;
            var wanted = Quaternion.identity;
            if (LookAt.HasValue)
            {
                var local = transform.InverseTransformDirection(LookAt.Value - head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -55, 55);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -10, 22);
                wanted = Quaternion.Euler(pitch * 0.6f, yaw * 0.8f, 0);
            }
            look = Quaternion.Slerp(look, wanted, 1 - Mathf.Exp(-4 * Time.deltaTime));
            var world = transform.rotation * look * Quaternion.Inverse(transform.rotation);
            head.rotation = world * head.rotation;
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
