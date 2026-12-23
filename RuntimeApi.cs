using System;
using EFT.Quests;
using UnityEngine;

namespace ObjectsPreview
{
    internal static class RuntimeApi
    {
        // Native fields are exposed as generated properties by Il2CppInterop.
#if IL2CPP
        internal static System.Reflection.PropertyInfo Member(Type type, string name) =>
            HarmonyLib.AccessTools.Property(type, name);
#else
        internal static System.Reflection.FieldInfo Member(Type type, string name) =>
            HarmonyLib.AccessTools.Field(type, name);
#endif

        internal static GameObject Create(string name, params Type[] components)
        {
#if IL2CPP
            return new GameObject(name, Array.ConvertAll(components, Il2CppInterop.Runtime.Il2CppType.From));
#else
            return new GameObject(name, components);
#endif
        }

        internal static bool Resets(Condition condition)
        {
#if IL2CPP
            return condition.ResetOnSessionEnd;
#else
            return condition.resetOnSessionEnd;
#endif
        }

#if IL2CPP
        internal static string[][] Groups(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray> groups)
        {
            if (groups == null) return null;
            var result = new string[groups.Length][];
            for (int i = 0; i < result.Length; ++i) result[i] = groups[i];
            return result;
        }
#else
        internal static string[][] Groups(string[][] groups) => groups;
#endif
    }
}
