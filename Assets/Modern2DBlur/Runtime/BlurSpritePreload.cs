using System;
using UnityEngine;

namespace Leafo.Modern2DBlurs
{
    /// <summary>Holds a prepared sprite variant in the shared cache until disposed.</summary>
    public sealed class BlurSpritePreload : IDisposable
    {
        Sprite lease;
        BlurSpritePreload(Sprite sprite) { lease = sprite; }

        /// <summary>Call on the Unity main thread, for example during a loading screen.
        /// Pass padded=false for sliced or tiled SpriteRenderers.</summary>
        public static BlurSpritePreload Acquire(Sprite source, BlurAlgorithm algorithm, float radius,
            Vector2 direction, Vector2 radialCenter, bool padded = true)
        {
            Sprite prepared = SpriteBlurCache.Acquire(source,algorithm,radius,direction,radialCenter,padded);
            return prepared ? new BlurSpritePreload(prepared) : null;
        }

        public void Dispose()
        {
            if (!lease) return;
            SpriteBlurCache.Release(lease);
            lease = null;
        }
    }
}
