using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Asoyon.Tests
{
    public class AsoOutputAssetTests
    {
        private const string Runtime = "Packages/io.github.y0f.asoyon/Runtime";

        private static readonly string[] Shaders = { "asoyon/Blit", "asoyon/Screen", "asoyon/Screen360" };

        private static readonly string[] StateTextureNames = { "Standby", "Loading", "Error", "Blocked", "Rate Limited", "Audio Only" };

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(Runtime + "/" + path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        [Test]
        public void ShadersCompileAndUseOnlyAsoProperties()
        {
            foreach (string name in Shaders)
            {
                Shader shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), name + " has errors");
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                {
                    Assert.Fail(name + ": " + message.message + " (" + message.file + ":" + message.line + ")");
                }
                for (int i = 0; i < shader.GetPropertyCount(); i++)
                {
                    string property = shader.GetPropertyName(i);
                    bool allowed = property == "_MainTex" || property.StartsWith("_Aso", StringComparison.Ordinal);
                    Assert.IsTrue(allowed, name + " property " + property);
                }
            }
        }

        [TestCase("asoyon Blit.mat", 0f, 0f)]
        [TestCase("asoyon Blit Raw.mat", 1f, 0f)]
        [TestCase("asoyon Blit Global.mat", 0f, 1f)]
        public void BlitMaterialTogglesAgreeWithTheirKeywords(string name, float raw, float native)
        {
            Material material = Load<Material>("Materials/" + name);
            Assert.AreEqual(raw, material.GetFloat("_AsoRaw"));
            Assert.AreEqual(native, material.GetFloat("_AsoNative"));
            Assert.AreEqual(raw > 0f, material.IsKeywordEnabled("_ASO_RAW"));
            Assert.AreEqual(native > 0f, material.IsKeywordEnabled("_ASO_NATIVE"));
            Assert.IsFalse(material.HasProperty("_ASO"));
        }

        // A batched mesh is in world space, but the sphere shader reads directions in object space.
        [Test]
        public void TheSphereShaderIsNeverBatched()
        {
            foreach (string name in new[] { "asoyon Screen 360.mat", "asoyon Skybox.mat" })
            {
                StringAssert.AreEqualIgnoringCase("True", Load<Material>("Materials/" + name).GetTag("DisableBatching", false), name);
            }
        }

        // name, sRGB, keyword of its Blit material
        [TestCase("asoyon Output", true, null)]
        [TestCase("asoyon Global", true, "_ASO_NATIVE")]
        [TestCase("asoyon Raw", false, "_ASO_RAW")]
        public void RenderTexturesMatch(string name, bool srgb, string keyword)
        {
            CustomRenderTexture crt = Load<CustomRenderTexture>("RenderTextures/" + name + ".asset");
            Assert.AreEqual(1920, crt.width);
            Assert.AreEqual(1080, crt.height);
            Assert.AreEqual(RenderTextureFormat.ARGB32, crt.format);
            Assert.AreEqual(srgb, crt.sRGB);
            Assert.AreEqual(0, crt.depth);
            Assert.AreEqual(TextureDimension.Tex2D, crt.dimension);
            Assert.AreEqual(TextureWrapMode.Clamp, crt.wrapMode);
            Assert.IsFalse(crt.doubleBuffered);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, crt.updateMode);

            Material material = crt.material;
            Assert.IsNotNull(material, "update material");
            Assert.AreEqual("asoyon/Blit", material.shader.name);
            Assert.AreEqual(keyword == "_ASO_NATIVE", material.IsKeywordEnabled("_ASO_NATIVE"));
            Assert.AreEqual(keyword == "_ASO_RAW", material.IsKeywordEnabled("_ASO_RAW"));
            Assert.IsNull(material.GetTexture("_MainTex"), "no frame is saved into the material");
        }

        [Test]
        public void EveryRenderTextureHasItsOwnMaterial()
        {
            HashSet<Material> materials = new HashSet<Material>();
            foreach (string name in new[] { "Output", "Global", "Raw" })
            {
                materials.Add(Load<CustomRenderTexture>("RenderTextures/asoyon " + name + ".asset").material);
            }
            Assert.AreEqual(3, materials.Count);
        }

        [Test]
        public void StateTexturesAreSixOpaqueColourTexturesWithMips()
        {
            foreach (string name in StateTextureNames)
            {
                string path = "Textures/asoyon " + name + ".png";
                Texture2D texture = Load<Texture2D>(path);
                Assert.AreEqual(16f / 9f, texture.width / (float)texture.height, 0.01f, path);
                Assert.Greater(texture.mipmapCount, 1, path);
                Assert.AreEqual(TextureWrapMode.Clamp, texture.wrapMode, path);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Runtime + "/" + path);
                Assert.IsTrue(importer.sRGBTexture, path);
                Assert.IsFalse(importer.isReadable, path);
                Assert.IsFalse(importer.DoesSourceTextureHaveAlpha(), path);
            }
        }

        [Test]
        public void ScreenMaterialsShowTheStandbyTextureBeforeTheFirstFrame()
        {
            Texture standby = Load<Texture2D>("Textures/asoyon Standby.png");
            foreach (string name in new[] { "asoyon Blit", "asoyon Screen", "asoyon Screen GI", "asoyon Screen 360" })
            {
                Material material = Load<Material>("Materials/" + name + ".mat");
                Assert.AreSame(standby, material.GetTexture("_AsoStateTex"), name);
                Assert.AreEqual(AsoOutput.SHOW_STATE, material.GetFloat("_AsoState"), name);
            }
        }

        [Test]
        public void MaterialsUseTheirShaders()
        {
            Assert.AreEqual("asoyon/Screen", Load<Material>("Materials/asoyon Screen.mat").shader.name);
            Assert.AreEqual("asoyon/Screen360", Load<Material>("Materials/asoyon Screen 360.mat").shader.name);

            Material gi = Load<Material>("Materials/asoyon Screen GI.mat");
            Assert.AreEqual("asoyon/Screen", gi.shader.name);
            Assert.AreEqual(MaterialGlobalIlluminationFlags.RealtimeEmissive, gi.globalIlluminationFlags);
            Assert.GreaterOrEqual(gi.FindPass("META"), 0, "realtime GI needs a meta pass");

            Material skybox = Load<Material>("Materials/asoyon Skybox.mat");
            Assert.AreEqual("asoyon/Screen360", skybox.shader.name);
            Assert.AreEqual(0f, skybox.GetFloat("_AsoZWrite"));
            Assert.AreEqual((float)CullMode.Off, skybox.GetFloat("_AsoCull"));
            Assert.AreEqual((int)RenderQueue.Background, skybox.renderQueue);

            Material dmx = Load<Material>("Materials/asoyon DMX.mat");
            Assert.AreSame(Load<CustomRenderTexture>("RenderTextures/asoyon Raw.asset"), dmx.mainTexture);
            Assert.AreEqual("Unlit/Texture", dmx.shader.name);
        }

        [Test]
        public void ScreenPrefabIsAQuadWithTheScreenMaterialAndTheAuthoringMarker()
        {
            GameObject prefab = Load<GameObject>("Prefabs/Parts/Screen.prefab");
            Assert.AreEqual("Screen", prefab.name);
            Assert.IsNotNull(prefab.GetComponent<AsoScreen>());
            Assert.IsNotNull(prefab.GetComponent<MeshFilter>().sharedMesh);
            MeshRenderer renderer = prefab.GetComponent<MeshRenderer>();
            Assert.AreSame(Load<Material>("Materials/asoyon Screen.mat"), renderer.sharedMaterial);
            Vector3 scale = prefab.transform.localScale;
            Assert.AreEqual(renderer.sharedMaterial.GetFloat("_AsoScreenAspect"), scale.x / scale.y, 0.001f);
            Assert.AreEqual(1, prefab.GetComponents<Component>().Length - 3, "nothing besides transform, mesh, renderer and marker");
        }

        [Test]
        public void BakedFieldsKeepTheirFrozenNamesAndTypes()
        {
            Dictionary<string, Type> frozen = new Dictionary<string, Type>
            {
                { "player", typeof(AsoPlayer) },
                { "outputTexture", typeof(CustomRenderTexture) },
                { "globalTexture", typeof(CustomRenderTexture) },
                { "rawTexture", typeof(CustomRenderTexture) },
                { "screenRenderers", typeof(Renderer[]) },
                { "screenMaterialIndex", typeof(int[]) },
                { "screenTextureProperty", typeof(string[]) },
                { "screenMode", typeof(int[]) },
                { "screenFit", typeof(int[]) },
                { "screenKind", typeof(int[]) },
                { "screenAspect", typeof(float[]) },
                { "screenGI", typeof(bool[]) },
                { "screenSubtitles", typeof(bool[]) },
                { "stateTextures", typeof(Texture[]) },
                { "outputUnread", typeof(bool) },
                { "publishGlobals", typeof(bool) },
                { "globalInterval", typeof(float) },
                { "defaultFit", typeof(int) },
                { "matchVideoResolution", typeof(bool) },
                { "giInterval", typeof(float) },
                { "skyboxMaterial", typeof(Material) },
            };
            foreach (KeyValuePair<string, Type> pair in frozen)
            {
                FieldInfo field = typeof(AsoOutput).GetField(pair.Key, BindingFlags.Public | BindingFlags.Instance);
                Assert.IsNotNull(field, pair.Key);
                Assert.AreEqual(pair.Value, field.FieldType, pair.Key);
            }
        }
    }
}
