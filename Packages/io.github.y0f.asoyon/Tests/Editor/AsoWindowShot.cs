using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Tests
{
    // Draws an open window immediately, so that an error in it fails the test. If ASO_SHOTS names a folder, it also saves a picture there.
    public static class AsoWindowShot
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Draw(EditorWindow window, string name = null)
        {
            object view = typeof(EditorWindow).GetField("m_Parent", Any).GetValue(window);
            view.GetType().GetMethod("RepaintImmediately", Any, null, Type.EmptyTypes, null).Invoke(view, null);
            string folder = Environment.GetEnvironmentVariable("ASO_SHOTS");
            if (name == null || string.IsNullOrEmpty(folder)) return;
            Save(view, (int)window.position.width, (int)window.position.height, Path.Combine(folder, name + (EditorGUIUtility.isProSkin ? " dark" : " light") + ".png"));
        }

        private static void Save(object view, int width, int height, string path)
        {
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            view.GetType().GetMethod("GrabPixels", Any).Invoke(view, new object[] { target, new Rect(0, 0, width, height) });
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = previous;
            Color32[] pixels = picture.GetPixels32();
            picture.SetPixels32(Enumerable.Range(0, height).SelectMany(row => pixels.Skip((height - 1 - row) * width).Take(width)).ToArray());
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
