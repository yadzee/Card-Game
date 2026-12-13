using System;
using System.Collections.Generic;
using UnityEngine;

namespace Leafo.Modern2DBlurs
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Camera")]
    public sealed class ModernBlurCamera : MonoBehaviour, ISerializationCallbackReceiver
    {
        public BlurSettings settings = new BlurSettings { global = false };
        // Existing scenes keep their linked lens until the author selects Separate.
        [HideInInspector] public bool independentGlass = true;
        [SerializeField, HideInInspector] int lensSchema;
        void ISerializationCallbackReceiver.OnBeforeSerialize() { lensSchema = 1; }
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (lensSchema != 0) return;
            independentGlass = false;
            lensSchema = 1;
        }
        [HideInInspector] public BlurSettings glassSettings = BlurSettings.FromPreset(BlurPreset.FrostedGlass);
        public BlurSettings SurfaceSettings => independentGlass && glassSettings != null ? glassSettings : settings;

        void Reset()
        {
            independentGlass = true;
            settings = new BlurSettings { global = false };
            glassSettings = BlurSettings.FromPreset(BlurPreset.FrostedGlass);
        }

        public void SeparateGlass()
        {
            if (independentGlass) return;
            glassSettings = settings.Copy();
            independentGlass = true;
            InvalidateCache();
        }

        /// <summary>Set the optics used by glass and zones. Does not touch fullscreen state or a running fade.</summary>
        public void ApplyGlassLens(BlurPreset preset)
        {
            var next = BlurSettings.FromPreset(preset);
            next.staticCache = SurfaceSettings != null && SurfaceSettings.staticCache;
            glassSettings = next;
            independentGlass = true;
            InvalidateCache();
        }

        public void ApplyFullscreenLens(BlurPreset preset)
        {
            SeparateGlass();
            bool active = settings.global;
            float mix = settings.mix;
            settings = BlurSettings.FromPreset(preset);
            settings.global = active;
            settings.mix = mix;
            ResetMotion();
            InvalidateCache();
        }
        [Tooltip("Preview this camera's settings in Scene view. The tagged MainCamera takes priority.")]
        public bool scenePreview = true;

        [Tooltip("Highest background Sorting Layer included in a same-camera glass capture. The glass Canvas draws on a later Sorting Layer.")]
        [HideInInspector] public int canvasBackgroundLayerId;
        [Tooltip("Universal Renderer: include supported 2D objects on the boundary layer only through the selected order.")]
        [HideInInspector] public bool canvasUseOrderCutoff;
        [HideInInspector] public int canvasBackgroundMaxOrder;
        [Tooltip("Universal Renderer: transparent GameObject layers to include in the early capture. Nothing captures only opaque objects and the skybox.")]
        [HideInInspector] public LayerMask canvasBackgroundMask = ~0;

        static readonly List<ModernBlurCamera> controllers = new List<ModernBlurCamera>();
        internal static bool HasAnimatedScenePreview
        {
            get
            {
                foreach (var camera in controllers)
                {
                    if (!camera || !camera.isActiveAndEnabled || !camera.scenePreview) continue;
                    if ((camera.settings != null && camera.settings.global && camera.settings.pulse) ||
                        (camera.SurfaceSettings != null && camera.SurfaceSettings.pulse)) return true;
                }
                return false;
            }
        }
        Camera view;
        Vector3 previousPosition;
        Quaternion previousRotation;
        double lastSampleTime = -1;
        int lastSampleFrame = -1;
        float lastHeight;
        Vector2 panVelocity;
        float lensVelocity;
        bool fading;
        double fadeStartTime;
        float fadeStart, fadeEnd, fadeDuration;

        static double Now => Application.isPlaying ? Time.unscaledTimeAsDouble : Time.realtimeSinceStartupAsDouble;
        public int CacheRevision { get; private set; }
        public bool GlobalActive => settings != null && settings.global && EffectiveMix > 0 && EffectiveRadius > .001f;
        public float EffectiveMix => Mathf.Clamp01(settings.mix);
        public float EffectiveRadius
        {
            get
            {
                float value = settings.radius;
                if (settings.pulse)
                    value *= 1 + settings.pulseAmount * (float)Math.Sin(2.0 * Math.PI * settings.pulseFrequency * Now);
                if (settings.reactToCamera)
                    value += (panVelocity.magnitude + lensVelocity) * Mathf.Max(0, settings.motionGain);
                return Mathf.Clamp(value, 0, 96);
            }
        }
        public Vector2 EffectiveDirection
        {
            get
            {
                if (settings.reactToCamera && panVelocity.sqrMagnitude > .0001f)
                    return panVelocity.normalized;
                return settings.direction.sqrMagnitude > .000001f ? settings.direction.normalized : Vector2.right;
            }
        }

        void OnEnable()
        {
            view = GetComponent<Camera>();
            if (!controllers.Contains(this)) controllers.Add(this);
            if (settings == null) settings = new BlurSettings();
            ResetMotion();
            InvalidateCache();
        }

        void OnDisable()
        {
            controllers.Remove(this);
            BlurBoundaryReplay.Release(this);
            fading = false;
        }

        void OnValidate() { InvalidateCache(); }

        // Called during camera rendering, after Cinemachine has applied blends, damping and noise.
        public static ModernBlurCamera For(Camera camera)
        {
            if (!camera) return null;
            ModernBlurCamera result = null;
            if (camera.cameraType == CameraType.SceneView)
            {
#if UNITY_EDITOR
                // Do not preview a camera from the main scene while editing an isolated
                // prefab stage, or pick a controller in another open stage.
                var stage = UnityEditor.SceneManagement.StageUtility.GetCurrentStageHandle();
#endif
                foreach (var candidate in controllers)
                {
                    if (!candidate || !candidate.scenePreview || !candidate.isActiveAndEnabled ||
                        !candidate.view || !candidate.view.enabled) continue;
#if UNITY_EDITOR
                    if (UnityEditor.SceneManagement.StageUtility.GetStageHandle(candidate.gameObject) != stage)
                        continue;
#endif
                    if (!result) result = candidate;
                    if (candidate.CompareTag("MainCamera")) { result = candidate; break; }
                }
            }
            else if (camera.cameraType == CameraType.Game)
                camera.TryGetComponent(out result);
            if (!result || !result.isActiveAndEnabled || result.settings == null) return null;
            // Preview the authored camera's motion, not the editor navigation camera's
            // movement. This also updates after manually moving the source camera.
            if (camera == result.view || camera.cameraType == CameraType.SceneView)
                result.SampleCamera();
            result.TickFade();
            return result;
        }

        void SampleCamera()
        {
            // Game and Scene views can render the same controller in one frame.
            // A second sample must not mistake the same pose for a stopped camera.
            if (Application.isPlaying && lastSampleFrame == Time.frameCount) return;
            var pose = view.transform;
            var position = pose.position;
            var rotation = pose.rotation;
            float height = view.orthographic ? view.orthographicSize : Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            double now = Now;
            float dt = (float)(now - lastSampleTime);
            if (lastSampleTime >= 0 && dt < .00001f) return;
            lastSampleFrame = Time.frameCount;
            Vector3 delta = position - previousPosition;
            float angle = Quaternion.Angle(previousRotation, rotation);
            bool cut = lastSampleTime < 0 || dt > .3f || delta.sqrMagnitude >= settings.cutDistance * settings.cutDistance || angle > 60;
            if (!settings.reactToCamera || cut)
            {
                panVelocity = Vector2.zero;
                lensVelocity = 0;
            }
            else
            {
                Vector2 projected = new Vector2(Vector3.Dot(delta, pose.right), Vector3.Dot(delta, pose.up));
                float lens = (Mathf.Abs(height - lastHeight) + angle * Mathf.Deg2Rad * height) / dt;
                float blend = settings.motionSmoothing > 0 ? 1 - Mathf.Exp(-dt / settings.motionSmoothing) : 1;
                panVelocity = projected.sqrMagnitude < 1e-12f
                    ? Vector2.zero : Vector2.LerpUnclamped(panVelocity, projected / dt, blend);
                lensVelocity = lens < .00001f ? 0 : Mathf.LerpUnclamped(lensVelocity, lens, blend);
            }
            previousPosition = position;
            previousRotation = rotation;
            lastHeight = height;
            lastSampleTime = now;
        }

        public void ResetMotion()
        {
            lastSampleTime = -1;
            lastSampleFrame = -1;
            panVelocity = Vector2.zero;
            lensVelocity = 0;
        }

        public void InvalidateCache() { unchecked { CacheRevision++; } }

        public void ApplyPreset(BlurPreset preset)
        {
            settings = BlurSettings.FromPreset(preset);
            fading = false;
            ResetMotion();
            InvalidateCache();
        }

        // Single float parameter is directly selectable in Button.onClick and other UnityEvents.
        public void ShowGlobal(float seconds)
        {
            if (!settings.global)
            {
                fading = false;
                settings.mix = 0;
                settings.global = true;
            }
            FadeTo(1, seconds);
        }

        public void HideGlobal(float seconds) => FadeTo(0, seconds);

        public void FadeTo(float target, float seconds)
        {
            TickFade();
            fadeStart = EffectiveMix;
            fadeEnd = Mathf.Clamp01(target);
            fadeDuration = Mathf.Max(0, seconds);
            fadeStartTime = Now;
            fading = fadeDuration > 0;
            if (!fading) settings.mix = fadeEnd;
        }

        void TickFade()
        {
            if (!fading) return;
            float t = Mathf.Clamp01((float)(Now - fadeStartTime) / fadeDuration);
            settings.mix = Mathf.SmoothStep(fadeStart, fadeEnd, t);
            if (t >= 1) fading = false;
        }
    }
}
