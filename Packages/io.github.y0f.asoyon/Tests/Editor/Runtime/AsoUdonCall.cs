using System;
using System.Collections.Generic;
using System.Reflection;
using UdonSharp;
using VRC.Udon;

namespace Asoyon.Tests
{
    // Calls a public method of a compiled program from a test. UdonSharp numbers the names of methods with parameters, of
    // parameters and of return values per class, but it reads the files of a partial class in any order: the number of a parameter
    // differs from one compile to the next, so every parameter with that name and type gets the value.
    public static class AsoUdonCall
    {
        public static object Call(UdonBehaviour udon, Type type, string method, params object[] args)
        {
            Layout(type, method, args.Length, out string export, out string[] names, out string result);
            for (int i = 0; i < names.Length; i++)
            {
                bool set = false;
                for (int n = 0; udon.GetProgramVariableType(Numbered(n, names[i])) is Type slot; n++)
                {
                    if (args[i] == null ? slot.IsValueType : !slot.IsInstanceOfType(args[i])) continue;
                    udon.SetProgramVariable(Numbered(n, names[i]), args[i]);
                    set = true;
                }
                if (!set) throw new MissingFieldException(type.Name + " has no variable for the parameter " + names[i] + " of " + method);
            }
            udon.SendCustomEvent(export);
            return result == null ? null : udon.GetProgramVariable(result);
        }

        // The string a stand-in was given for a parameter, whichever of the numbers of that name the caller used.
        public static string Received(UdonBehaviour udon, string parameter)
        {
            for (int n = 0; udon.GetProgramVariableType(Numbered(n, parameter)) != null; n++)
            {
                if (udon.GetProgramVariable(Numbered(n, parameter)) is string text) return text;
            }
            return null;
        }

        // The same for a number. A parameter that nothing was passed under holds 0.
        public static int ReceivedInt(UdonBehaviour udon, string parameter)
        {
            for (int n = 0; udon.GetProgramVariableType(Numbered(n, parameter)) != null; n++)
            {
                if (udon.GetProgramVariable(Numbered(n, parameter)) is int number && number != 0) return number;
            }
            return 0;
        }

        // How many parameters of this name the class declares, over all its files.
        public static int Declared(Type type, string parameter)
        {
            int count = 0;
            foreach (MethodInfo method in Methods(type))
            {
                foreach (ParameterInfo candidate in method.GetParameters()) if (candidate.Name == parameter) count++;
            }
            return count;
        }

        // The exported names of a method. Overloads are told apart by their number of parameters.
        public static void Layout(Type type, string method, int parameterCount, out string export, out string[] parameters, out string result)
        {
            Dictionary<string, int> counters = new Dictionary<string, int>();
            Stack<Type> line = new Stack<Type>();
            for (Type each = type; each != typeof(UdonSharpBehaviour); each = each.BaseType) line.Push(each);
            foreach (Type declaring in line)
            {
                foreach (MethodInfo candidate in Methods(declaring))
                {
                    // An override goes by the names of the method it overrides.
                    if (candidate.Name == "Start" || candidate.GetBaseDefinition().DeclaringType != declaring) continue;
                    parameters = Array.ConvertAll(candidate.GetParameters(), parameter => parameter.Name);
                    export = parameters.Length > 0 ? Unique(counters, candidate.Name) : candidate.Name;
                    result = candidate.ReturnType != typeof(void) ? Unique(counters, export + "__ret") : null;
                    if (candidate.Name == method && parameters.Length == parameterCount) return;
                }
            }
            throw new MissingMethodException(type.Name, method + " with " + parameterCount + " arguments");
        }

        private static MethodInfo[] Methods(Type type)
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            Array.Sort(methods, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            return methods;
        }

        private static string Numbered(int number, string parameter)
        {
            return "__" + number + "_" + parameter + "__param";
        }

        private static string Unique(Dictionary<string, int> counters, string id)
        {
            counters.TryGetValue(id, out int used);
            counters[id] = used + 1;
            return "__" + used + "_" + id;
        }
    }
}
