using System;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // A baked AsoOutput on copies, so no packaged asset is written by a test.
    public sealed class AsoOutputRig : IDisposable
    {
        public readonly AsoOutput Output;
        public readonly CustomRenderTexture OutputCrt;
        public readonly CustomRenderTexture GlobalCrt;
        public readonly CustomRenderTexture RawCrt;
        public readonly Material OutputMaterial;
        public readonly Material GlobalMaterial;
        public readonly Material RawMaterial;
        public readonly Material Skybox;
        public readonly Texture2D Source;
        public readonly Texture[] StateTextures = new Texture[6];
        public readonly Renderer Direct;
        public readonly Renderer ViaOutput;

        private readonly List<Object> owned = new List<Object>();

        public AsoOutputRig()
        {
            Shader blit = Shader.Find("asoyon/Blit");
            OutputMaterial = Own(new Material(blit) { name = "output" });
            GlobalMaterial = Own(new Material(blit) { name = "global" });
            GlobalMaterial.EnableKeyword("_ASO_NATIVE");
            RawMaterial = Own(new Material(blit) { name = "raw" });
            RawMaterial.EnableKeyword("_ASO_RAW");
            Skybox = Own(new Material(Shader.Find("asoyon/Screen360")));

            OutputCrt = Crt("output", 256, 144, RenderTextureReadWrite.sRGB, OutputMaterial);
            GlobalCrt = Crt("global", 64, 64, RenderTextureReadWrite.sRGB, GlobalMaterial);
            RawCrt = Crt("raw", 256, 144, RenderTextureReadWrite.Linear, RawMaterial);

            Source = Own(new Texture2D(64, 32, TextureFormat.RGBA32, false));
            for (int i = 0; i < StateTextures.Length; i++) StateTextures[i] = Own(new Texture2D(16, 9, TextureFormat.RGBA32, false));

            Direct = NewRenderer();
            ViaOutput = NewRenderer();

            GameObject go = Own(new GameObject("AsoOutput under test"));
            Output = go.AddComponent<AsoOutput>();
            Output.outputTexture = OutputCrt;
            Output.globalTexture = GlobalCrt;
            Output.rawTexture = RawCrt;
            Output.screenRenderers = new[] { Direct, ViaOutput };
            Output.screenMaterialIndex = new[] { 0, 0 };
            Output.screenTextureProperty = new[] { "_MainTex", "_MainTex" };
            Output.screenMode = new[] { AsoK.SCREEN_DIRECT, AsoK.SCREEN_OUTPUT_TEXTURE };
            Output.screenFit = new[] { AsoK.FIT_STRETCH, AsoK.FIT_DEFAULT };
            Output.screenKind = new[] { AsoK.KIND_FLAT, AsoK.KIND_FLAT };
            Output.screenAspect = new[] { 2.5f, 0f };
            Output.screenGI = new[] { false, false };
            Output.screenSubtitles = new[] { false, true };
            Output.stateTextures = StateTextures;
            Output.publishGlobals = true;
            Output.defaultFit = AsoK.FIT_CONTAIN;
            Output.giInterval = 0.2f;
            Output.skyboxMaterial = Skybox;
        }

        public Renderer NewRenderer()
        {
            GameObject go = Own(GameObject.CreatePrimitive(PrimitiveType.Quad));
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = Own(new Material(Shader.Find("asoyon/Screen")));
            return renderer;
        }

        public MaterialPropertyBlock Block(Renderer renderer)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, 0);
            return block;
        }

        public T Private<T>(string field)
        {
            return (T)typeof(AsoOutput).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Output);
        }

        public void Dispose()
        {
            foreach (CustomRenderTexture crt in new[] { OutputCrt, GlobalCrt, RawCrt }) crt.Release();
            foreach (Object o in owned)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
        }

        private CustomRenderTexture Crt(string name, int width, int height, RenderTextureReadWrite readWrite, Material material)
        {
            CustomRenderTexture crt = Own(new CustomRenderTexture(width, height, RenderTextureFormat.ARGB32, readWrite) { name = name });
            crt.material = material;
            crt.updateMode = CustomRenderTextureUpdateMode.OnDemand;
            crt.initializationMode = CustomRenderTextureUpdateMode.OnDemand;
            return crt;
        }

        private T Own<T>(T o) where T : Object
        {
            owned.Add(o);
            return o;
        }
    }
}
