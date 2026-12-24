// asoyon by y0f (jonathan)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Types, components and fields of packages that may not be installed, by name only.
    public static class AsoForeign
    {
        // A package that is not what the setup expects. The message is for the creator.
        public sealed class Unsupported : Exception
        {
            public Unsupported(string message) : base(message)
            {
            }
        }

        // Tests put stand-ins here.
        public static Func<string, Type> Find = FindLoaded;

        private static readonly Dictionary<string, Type> loaded = new Dictionary<string, Type>();

        public static Type FindLoaded(string name)
        {
            // A new package brings a new domain, so an answer holds as long as this table.
            if (loaded.TryGetValue(name, out Type known)) return known;
            Type found = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(name)).FirstOrDefault(type => type != null);
            loaded.Add(name, found);
            return found;
        }

        // Active ones first: a creator who keeps an old copy switched off means the other one.
        public static List<Component> InScene(Scene scene, string type)
        {
            Type wanted = Find(type);
            if (wanted == null) return new List<Component>();
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(wanted, true)).OrderBy(item => item.gameObject.activeInHierarchy ? 0 : 1).ToList();
        }

        public static Component On(Component item, string type)
        {
            Type wanted = Find(type);
            return wanted != null ? item.GetComponent(wanted) : null;
        }

        public static bool Has(Component item, string field)
        {
            return new SerializedObject(item).FindProperty(field) != null;
        }

        public static SerializedProperty Get(Component item, string field)
        {
            SerializedProperty property = new SerializedObject(item).FindProperty(field);
            if (property == null) throw new Unsupported("asoyon cannot work with this version: " + item.GetType().Name + " has no " + field + ". Update the package in the Creator Companion.");
            return property;
        }

        // A value that is there already is not written again, so a second run leaves the scene as it is.
        public static void Set(Component item, string field, object value)
        {
            SerializedProperty property = Get(item, field);
            if (Is(property, value)) return;
            switch (value)
            {
                case bool on: property.boolValue = on; break;
                case int number: property.intValue = number; break;
                case float number: property.floatValue = number; break;
                case Color color: property.colorValue = color; break;
                default: property.objectReferenceValue = (Object)value; break;
            }
            property.serializedObject.ApplyModifiedProperties();
        }

        public static bool Is(Component item, string field, object value)
        {
            return Is(Get(item, field), value);
        }

        private static bool Is(SerializedProperty property, object value)
        {
            switch (value)
            {
                case bool on: return property.boolValue == on;
                case int number: return property.intValue == number;
                case float number: return property.floatValue == number;
                case Color color: return property.colorValue == color;
                default: return property.objectReferenceValue == (Object)value;
            }
        }

        public static Component Add(GameObject target, string type)
        {
            Type wanted = Find(type);
            return typeof(UdonSharpBehaviour).IsAssignableFrom(wanted) ? UdonSharpUndo.AddComponent(target, wanted) : Undo.AddComponent(target, wanted);
        }

        public static void Call(Component item, string method)
        {
            MethodInfo found = item.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (found == null) return;
            try
            {
                found.Invoke(item, null);
            }
            catch (TargetInvocationException failure)
            {
                // The wiring is saved; what the other package makes of it is reported in its own words.
                Debug.LogException(failure.InnerException, item);
            }
        }

        // The prefab of that name that carries the component, wherever the package was installed.
        public static Component AddPrefab(Scene scene, string name, string type)
        {
            Type wanted = Find(type);
            string path = AssetDatabase.FindAssets(name + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                .Where(file => Path.GetFileNameWithoutExtension(file) == name)
                .FirstOrDefault(file => AssetDatabase.LoadAssetAtPath<GameObject>(file).GetComponentInChildren(wanted, true) != null);
            if (path == null) throw new Unsupported("The prefab '" + name + "' is missing from the package. Install the package again in the Creator Companion.");
            GameObject added = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            Undo.RegisterCreatedObjectUndo(added, "Add " + name);
            return added.GetComponentInChildren(wanted, true);
        }

        public static void Repoint(Component item, Object from, Object to)
        {
            SerializedObject data = new SerializedObject(item);
            SerializedProperty property = data.GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == from) property.objectReferenceValue = to;
            }
            data.ApplyModifiedProperties();
        }
    }
}
