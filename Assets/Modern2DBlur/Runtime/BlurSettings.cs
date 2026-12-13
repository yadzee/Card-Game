using System;
using UnityEngine;

namespace Leafo.Modern2DBlurs
{
    public enum BlurAlgorithm { Gaussian, DualKawase, Directional, Radial, Bokeh }
    public enum BlurPreset { SoftFocus, PauseMenu, FrostedGlass, CameraPan, DreamPulse, TunnelZoom, PixelBackdrop, BokehLights }

    // Balanced is the original filter budget and retains the serialized zero value.
    public enum BlurQuality { Balanced = 0, Performance = 1, High = 2 }
    public enum BlurAperture { Disc = 0, Hexagon = 1 }

    [Serializable]
    public sealed class BlurLook
    {
        internal BlurLook Copy() => (BlurLook)MemberwiseClone();
        public BlurQuality quality = BlurQuality.Balanced;
        [Range(.25f,4),Tooltip("Horizontal-to-vertical lens aspect. A value of 1 is round.")] public float stretch = 1;
        [Range(0,.75f),Tooltip("Radius of the sharp radial center, measured in image heights.")] public float radialSharpCenter;
        [Min(0),Tooltip("Only scene-linear luminance above this level receives extra Bokeh weight.")] public float bokehThreshold;
        [Range(0,8),Tooltip("Extra sampling weight for highlights above the threshold. Zero gives an unweighted aperture.")] public float bokehHighlightGain = 1;
        public BlurAperture aperture;
    }

    // Zero-valued optional shader parameters keep existing materials neutral.
    // Profiles without serialized lens options retain their original appearance.
    internal readonly struct LensValues : IEquatable<LensValues>
    {
        public readonly Vector4 sampling;
        public readonly Vector2 form;
        public LensValues(BlurLook look, BlurAlgorithm algorithm)
        {
            sampling = Vector4.zero;
            form = Vector2.zero;
            if (look == null) return;
            sampling.x = (int)look.quality;
            if (algorithm == BlurAlgorithm.Bokeh)
            {
                sampling.y = Mathf.Max(0, look.bokehThreshold);
                sampling.z = Mathf.Clamp(look.bokehHighlightGain,0,8) - 1;
                sampling.w = look.aperture == BlurAperture.Hexagon ? 1 : 0;
            }
            if (algorithm == BlurAlgorithm.Gaussian || algorithm == BlurAlgorithm.DualKawase || algorithm == BlurAlgorithm.Bokeh)
                form.x = Mathf.Sqrt(Mathf.Clamp(look.stretch,.25f,4)) - 1;
            if (algorithm == BlurAlgorithm.Radial) form.y = Mathf.Clamp(look.radialSharpCenter,0,.75f);
        }
        public int AdjustDivisor(int divisor) => sampling.x == (int)BlurQuality.Performance ? Mathf.Min(8,divisor * 2) :
            sampling.x == (int)BlurQuality.High ? Mathf.Max(1,divisor / 2) : divisor;
        public bool Equals(LensValues other) => sampling.Equals(other.sampling) && form.Equals(other.form);
        public override bool Equals(object obj) => obj is LensValues other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(sampling,form);
    }

    [Serializable]
    public sealed class BlurSettings
    {
        public BlurLook look = new BlurLook();
        public BlurAlgorithm algorithm = BlurAlgorithm.DualKawase;
        [Tooltip("Apply blur to scene color before post-processing and overlay UI.")] public bool global = true;
        [Range(0, 96), Tooltip("Radius in camera target pixels.")] public float radius = 10;
        [Range(0, 1), Tooltip("Blend between the original scene and the global effect.")] public float mix = 1;
        [Tooltip("Resolution divisor: 1, 2, 4 or 8.")] public int downsample = 4;
        public int EffectiveDownsample => new LensValues(look,algorithm).AdjustDivisor(
            Mathf.ClosestPowerOfTwo(Mathf.Clamp(downsample,1,8)));
        public Vector2 direction = Vector2.right;
        [Tooltip("Normalized screen coordinates, bottom-left origin.")] public Vector2 radialCenter = new Vector2(.5f, .5f);
        public bool pixelArt;
        [Range(16,1080)] public int pixelHeight = 270;
        [HideInInspector] public bool staticCache; // Legacy serialized field; captures now refresh every frame.
        public bool reactToCamera;
        [Range(0,20), Tooltip("Extra radius per unit of camera speed.")] public float motionGain = 2;
        [Min(0), Tooltip("Velocity smoothing time in seconds.")] public float motionSmoothing = .10f;
        [Min(.001f), Tooltip("Reset blur when the camera travels this far in one rendered frame.")] public float cutDistance = 3;
        public bool pulse;
        [Range(0,1), Tooltip("Fraction of the base radius added or removed by the oscillation.")] public float pulseAmount = .35f;
        [Range(0,10), Tooltip("Oscillations per second.")] public float pulseFrequency = .6f;

        internal BlurSettings Copy()
        {
            var copy = (BlurSettings)MemberwiseClone();
            copy.look = look?.Copy() ?? new BlurLook();
            return copy;
        }

        public static BlurSettings FromPreset(BlurPreset preset)
        {
            var s = new BlurSettings();
            switch (preset)
            {
                case BlurPreset.SoftFocus:
                    s.algorithm = BlurAlgorithm.Gaussian;
                    s.radius = 6;
                    s.downsample = 2;
                    break;
                case BlurPreset.PauseMenu:
                    s.radius = 18;
                    break;
                case BlurPreset.FrostedGlass:
                    s.global = false;
                    s.radius = 14;
                    break;
                case BlurPreset.CameraPan:
                    s.algorithm = BlurAlgorithm.Directional;
                    s.radius = 0;
                    s.downsample = 2;
                    s.reactToCamera = true;
                    s.motionGain = 3;
                    break;
                case BlurPreset.DreamPulse:
                    s.algorithm = BlurAlgorithm.Gaussian;
                    s.radius = 9;
                    s.pulse = true;
                    s.pulseAmount = .65f;
                    s.pulseFrequency = .45f;
                    break;
                case BlurPreset.TunnelZoom:
                    s.algorithm = BlurAlgorithm.Radial;
                    s.radius = 34;
                    s.downsample = 2;
                    break;
                case BlurPreset.PixelBackdrop:
                    s.algorithm = BlurAlgorithm.Gaussian;
                    s.radius = 8;
                    s.downsample = 2;
                    s.pixelArt = true;
                    s.pixelHeight = 180;
                    break;
                case BlurPreset.BokehLights:
                    s.algorithm = BlurAlgorithm.Bokeh;
                    s.radius = 16;
                    s.downsample = 2;
                    break;
            }
            return s;
        }
    }
}
