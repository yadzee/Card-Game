using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Leafo.Modern2DBlurs
{
    // Bake once per sprite/setting and share the result. Only immutable source
    // geometry is read on CPU; normal operation never reads source texture pixels.
    internal static class SpriteBlurCache
    {
        readonly struct Key : IEquatable<Key>
        {
            public readonly Sprite source;
            public readonly BlurAlgorithm algorithm;
            public readonly float radius;
            public readonly Vector2 direction, center;
            public readonly bool padded;
            public readonly LensValues look;
            readonly Texture2D sourceTexture;
            readonly uint textureRevision;
            public Key(Sprite s, BlurAlgorithm a, float r, Vector2 d, Vector2 c,bool pad,LensValues look)
            {
                this.look = look;
                source = s; algorithm = a;
                radius = Mathf.Round(Mathf.Clamp(r,0,32)*4) * .25f;
                direction = a == BlurAlgorithm.Directional ? (d.sqrMagnitude > .0001f ? d.normalized : Vector2.right) : Vector2.right;
                center = a == BlurAlgorithm.Radial ? new Vector2(Mathf.Clamp01(c.x),Mathf.Clamp01(c.y)) : Vector2.one * .5f;
                padded = pad;
                sourceTexture = s.texture;
                textureRevision = sourceTexture.updateCount;
            }
            public bool Equals(Key b) => source == b.source && algorithm == b.algorithm && radius.Equals(b.radius)
                && look.Equals(b.look) && padded == b.padded && sourceTexture == b.sourceTexture
                && direction.Equals(b.direction) && center.Equals(b.center) && textureRevision == b.textureRevision;
            public override bool Equals(object obj) => obj is Key b && Equals(b);
            public override int GetHashCode() => HashCode.Combine(HashCode.Combine(source,sourceTexture,algorithm,radius),direction,center,textureRevision,padded,look);
        }

        sealed class Entry
        {
            public Key key;
            public Sprite sprite;
            public Texture2D texture;
            public SecondarySpriteTexture[] secondary;
            public int refs;
            public long bytes;
            public LinkedListNode<Entry> idleNode;
            public void Dispose()
            {
                BlurSurfaceMesh.Dispose(sprite);
                BlurSurfaceMesh.Dispose(texture);
                if (secondary != null) foreach (var map in secondary) BlurSurfaceMesh.Dispose(map.texture);
            }
        }
        const long IdleBudget = 64L*1024*1024;
        static readonly Dictionary<Key,Entry> byKey = new Dictionary<Key,Entry>();
        static readonly Dictionary<Sprite,Entry> bySprite = new Dictionary<Sprite,Entry>();
        static long budgetUsed;
        static readonly LinkedList<Entry> idle = new LinkedList<Entry>();
        static Material material;
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int SplitAlpha = Shader.PropertyToID("_SplitAlpha");
        static readonly int HasSplit = Shader.PropertyToID("_HasSplit");
        static readonly int Filter = Shader.PropertyToID("_Filter");
        static readonly int Center = Shader.PropertyToID("_Center");
        static SpriteBlurCache()
        {
            Application.quitting += Clear;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Clear;
#endif
        }
        internal static Sprite Original(Sprite s) => s && bySprite.TryGetValue(s,out var e) ? e.key.source : s;
        internal static Sprite Acquire(Sprite source, BlurAlgorithm algorithm, float radius, Vector2 direction, Vector2 radialCenter,bool padded = true, LensValues look = default)
        {
            source = Original(source);
            if (!source || !source.texture || radius < .125f) return null;
            Key key = new Key(source, algorithm, radius, direction, radialCenter, padded,look);
            if (!byKey.TryGetValue(key, out Entry entry))
            {
                if (!material)
                {
                    Shader shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/SpriteBake");
                    if (!shader || !shader.isSupported) return null;
                    material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }
                entry = Bake(key);
                if (entry == null) return null;
                entry.idleNode = new LinkedListNode<Entry>(entry);
                byKey.Add(key,entry);
                bySprite.Add(entry.sprite,entry);
                budgetUsed += entry.bytes;
            }
            entry.refs++;
            if (entry.idleNode.List != null) idle.Remove(entry.idleNode);
            Trim();
            return entry.sprite;
        }
        internal static void Release(Sprite blurred)
        {
            if (!blurred || !bySprite.TryGetValue(blurred, out Entry entry)) return;
            if (entry.refs == 0 || --entry.refs != 0) return;
            idle.AddLast(entry.idleNode);
            Trim();
        }
        static void Trim()
        {
            while (byKey.Count > 64 || budgetUsed > IdleBudget)
            {
                if (idle.First == null) return;
                Entry victim = idle.First.Value;
                idle.RemoveFirst();
                budgetUsed -= victim.bytes;
                byKey.Remove(victim.key); bySprite.Remove(victim.sprite);
                victim.Dispose();
            }
        }
        static void Clear()
        {
            SpriteBlurRenderScope.ReleasePresentations();
            foreach (var e in byKey.Values) e.Dispose();
            byKey.Clear(); bySprite.Clear(); idle.Clear(); budgetUsed = 0;
            BlurSurfaceMesh.Dispose(material); material = null;
        }

        static RenderTexture Temp(int w, int h, GraphicsFormat format)
        {
            var d = new RenderTextureDescriptor(w,h) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1,
                useMipMap = false, autoGenerateMips = false, sRGB = false };
            var rt = RenderTexture.GetTemporary(d);
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            return rt;
        }
        static void Extract(RenderTexture rt, Mesh mesh, Texture2D src, Texture2D split, int pass, Color clear)
        {
            CommandBuffer cmd = CommandBufferPool.Get("Modern Blurs / Extract sprite");
            try
            {
                var p = new MaterialPropertyBlock();
                p.SetTexture(MainTex,src); p.SetFloat(HasSplit,split ? 1 : 0);
                if (split) p.SetTexture(SplitAlpha,split);
                cmd.SetRenderTarget(rt);
                cmd.SetViewport(new Rect(0,0,rt.width,rt.height));
                cmd.ClearRenderTarget(false,true,clear);
                cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,pass,p);
                Graphics.ExecuteCommandBuffer(cmd);
            }
            finally { CommandBufferPool.Release(cmd); }
        }
        static void Kawase(RenderTexture source, RenderTexture destination, float radius)
        {
            int levels = Mathf.Clamp(Mathf.RoundToInt(Mathf.Log(Mathf.Max(1,radius),2)),1,4);
            var chain = new RenderTexture[levels];
            try
            {
                material.SetVector(Filter, new Vector4(0,0,0,Mathf.Clamp(radius/(1<<levels),.25f,1.5f)));
                RenderTexture prev = source;
                for (int i = 0; i < levels; i++)
                {
                    chain[i] = Temp(Mathf.Max(1,prev.width/2),Mathf.Max(1,prev.height/2),source.graphicsFormat);
                    Graphics.Blit(prev,chain[i],material,2); prev = chain[i];
                }
                for (int i = levels-2; i >= 0; i--) Graphics.Blit(chain[i+1],chain[i],material,3);
                Graphics.Blit(chain[0],destination,material,3);
            }
            finally { foreach (var rt in chain) if (rt) RenderTexture.ReleaseTemporary(rt); }
        }
        static Texture2D Copy(RenderTexture src, string name, FilterMode filter)
        {
            var texture = new Texture2D(src.width,src.height,src.graphicsFormat,TextureCreationFlags.None)
            { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            if ((SystemInfo.copyTextureSupport & CopyTextureSupport.RTToTexture) != 0)
            {
                // Release the CPU backing before the GPU copy. Apply afterwards would overwrite it.
                texture.Apply(false,true);
                Graphics.CopyTexture(src,texture);
            }
            else
            {
                RenderTexture.active = src;
                texture.ReadPixels(new Rect(0,0,src.width,src.height),0,0,false);
                texture.Apply(false,true);
            }
            return texture;
        }
        static GraphicsFormat OutputFormat(Texture2D source, GraphicsFormat working)
        {
            return GraphicsFormatUtility.IsHDRFormat(source.format) &&
                working == GraphicsFormat.R16G16B16A16_SFloat ? working : GraphicsFormat.R8G8B8A8_UNorm;
        }
        static long TextureBytes(RenderTexture texture) =>
            (long)texture.width * texture.height * GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat);

        internal static int Padding(BlurAlgorithm algorithm, float radius, LensValues look)
        {
            float stretch = 1f + look.form.x;
            // Reserve the complete convolution support and a transparent safety border.
            return Mathf.CeilToInt(radius * Mathf.Max(stretch, 1f / stretch) *
                (algorithm == BlurAlgorithm.DualKawase ? 3f : 1f)) + 2;
        }

        static Entry Bake(Key key)
        {
            var src = key.source;
            // Sliced/tiled renderers and grid tiles keep their original rect. Matching
            // opaque edges remain opaque when adjacent tiles sample beyond their bounds.
            int pad = key.padded ? Padding(key.algorithm, key.radius, key.look) : 0;
            int w = Mathf.RoundToInt(src.rect.width) + 2*pad;
            int h = Mathf.RoundToInt(src.rect.height) + 2*pad;
            if (w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize) return null;
            var savedRT = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            GraphicsFormat work = SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormatUsage.Render) &&
                SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormatUsage.Sample) &&
                SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormatUsage.Linear)
                ? GraphicsFormat.R16G16B16A16_SFloat : GraphicsFormat.R8G8B8A8_UNorm;
            Mesh mesh = null;
            RenderTexture a = null, b = null, output = null;
            var entry = new Entry { key = key };
            bool success = false;
            try
            {
                GL.sRGBWrite = false;
                mesh = BlurSurfaceMesh.Build(src,pad);
                a = Temp(w,h,work); b = Temp(w,h,work); output = Temp(w,h,OutputFormat(src.texture,work));
                Extract(a,mesh,src.texture,src.associatedAlphaSplitTexture,0,Color.clear);
                material.SetVector("_M2DLook",key.look.sampling);
                material.SetVector("_M2DLookForm",key.look.form);
                material.SetVector(Filter,new Vector4(key.radius,key.direction.x,key.direction.y,0));
                material.SetVector(Center,new Vector4((pad+key.center.x*src.rect.width)/w,
                    (pad+key.center.y*src.rect.height)/h,1f/Mathf.Max(w,h),src.rect.height/h));
                RenderTexture filtered = b;
                switch (key.algorithm)
                {
                    case BlurAlgorithm.DualKawase: Kawase(a,b,key.radius); break;
                    case BlurAlgorithm.Gaussian:
                        material.SetVector(Filter,new Vector4(key.radius,1,0,0));
                        Graphics.Blit(a,b,material,1);
                        material.SetVector(Filter,new Vector4(key.radius,0,1,0));
                        Graphics.Blit(b,a,material,1);
                        filtered = a;
                        break;
                    case BlurAlgorithm.Directional: Graphics.Blit(a,b,material,4); break;
                    case BlurAlgorithm.Radial: Graphics.Blit(a,b,material,5); break;
                    case BlurAlgorithm.Bokeh: Graphics.Blit(a,b,material,6); break;
                }
                // The result is straight alpha only at the renderer-facing boundary.
                // No alpha threshold removes faint filtered pixels.
                Graphics.Blit(filtered,output,material,7);
                entry.texture = Copy(output,src.name+" (blur)",src.texture.filterMode);
                entry.bytes = TextureBytes(output);
                int count = src.GetSecondaryTextureCount();
                if (count > 0)
                {
                    var maps = new SecondarySpriteTexture[count];
                    count = src.GetSecondaryTextures(maps);
                    entry.secondary = new SecondarySpriteTexture[count];
                    for (int i = 0; i < count; i++)
                    {
                        if (!maps[i].texture) continue;
                        var format = OutputFormat(maps[i].texture,work);
                        if (output.graphicsFormat != format)
                        {
                            RenderTexture.ReleaseTemporary(output);
                            output = null;
                            output = Temp(w,h,format);
                        }
                        Color neutral = maps[i].name == "_NormalMap" ? new Color(.5f,.5f,1,1) : Color.clear;
                        Extract(output,mesh,maps[i].texture,null,8,neutral);
                        entry.secondary[i] = new SecondarySpriteTexture { name = maps[i].name,
                            texture = Copy(output,maps[i].name,maps[i].texture.filterMode) };
                        entry.bytes += TextureBytes(output);
                    }
                }
                Vector2 pivot = new Vector2((src.pivot.x+pad)/w,(src.pivot.y+pad)/h);
                entry.sprite = Sprite.Create(entry.texture,new Rect(0,0,w,h),pivot,src.pixelsPerUnit,0,
                    SpriteMeshType.FullRect,src.border + Vector4.one*pad,false,entry.secondary);
                entry.sprite.name = src.name+" (blur)";
                entry.sprite.hideFlags = HideFlags.HideAndDontSave;
                success = true;
                return entry;
            }
            finally
            {
                RenderTexture.active = savedRT;
                GL.sRGBWrite = srgb;
                if (a) RenderTexture.ReleaseTemporary(a);
                if (b) RenderTexture.ReleaseTemporary(b);
                if (output) RenderTexture.ReleaseTemporary(output);
                BlurSurfaceMesh.Dispose(mesh);
                if (!success) entry.Dispose();
            }
        }
    }
}
