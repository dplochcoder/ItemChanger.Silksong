using HarmonyLib;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ItemChanger.Silksong.Util;

public static class CustomEnums
{
    private static readonly Dictionary<Type, EnumData> data = [];
    private static readonly Harmony harmony = new(typeof(CustomEnums).FullName);

    private class EnumData
    {
        private readonly Type type;
        // True if this is a flag-set enum that should use powers of 2 for values.
        public bool IsFlagSet { get; init; }
        // Signed values use sign-extended keys for Enum.GetName comparisons.
        private readonly bool signed;
        // The max unsigned value of the enum.
        private readonly ulong mask;
        // Values indexed by unique names. Values may be duplicates in the presence of compiled aliases.
        private readonly Dictionary<string, ulong> valuesByName = [];
        // Names indexed by values.
        private readonly SortedDictionary<ulong, SortedSet<string>> namesByValue = [];
        // Union of all flag-set values.
        private ulong allFlagValues = 0;
        // The next value to use for new enum creations.
        private ulong nextValue = 1;

        public EnumData(Type type)
        {
            this.type = type;
            IsFlagSet = type.IsDefined(typeof(FlagsAttribute), inherit: false);
            Type underlying = Enum.GetUnderlyingType(type);
            signed = Type.GetTypeCode(underlying) is TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64;
            mask = ulong.MaxValue >> (64 - Marshal.SizeOf(underlying) * 8);

            string[] names = Enum.GetNames(type);
            Array values = Enum.GetValues(type);
            for (int i = 0; i < names.Length; i++)
                Add(names[i], Bits(values.GetValue(i)!));
        }

        private void Add(string name, ulong value)
        {
            valuesByName.Add(name, value);
            if (!namesByValue.TryGetValue(value, out SortedSet<string> names))
            {
                names = [];
                namesByValue.Add(value, names);
            }
            names.Add(name);

            if (IsFlagSet)
                allFlagValues |= value;
        }

        public ulong CreateNew(string name)
        {
            if (IsFlagSet)
            {
                while (nextValue != 0 && (nextValue & allFlagValues) != 0)
                    nextValue = (nextValue << 1) & mask;
                if (nextValue == 0)
                    throw new InvalidOperationException("No unused flag bits remain.");
            }
            else
            {
                while (namesByValue.ContainsKey(ToKey(nextValue)))
                {
                    if (nextValue == mask)
                        throw new InvalidOperationException("No unused enum values remain.");
                    ++nextValue;
                }
            }

            ulong value = ToKey(nextValue);
            Add(name, value);
            return value;
        }

        // Extend allocated values only. GetName may receive a wider integer that must not wrap.
        private ulong ToKey(ulong value) => signed && value > (mask >> 1) ? value | ~mask : value;

        private static ulong Bits(object value) => Convert.GetTypeCode(value) switch
        {
            TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 => unchecked((ulong)Convert.ToInt64(value)),
            _ => Convert.ToUInt64(value)
        };

        public bool IsDefined(object value) => value is string name
            ? valuesByName.ContainsKey(name)
            : namesByValue.ContainsKey(Bits(value));

        public Array GetValues()
        {
            object[] values = [.. GetNames().Select(n => Enum.ToObject(type, valuesByName[n]))];
            Array array = Array.CreateInstance(type, values.Length);
            Array.Copy(values, array, values.Length);
            return array;
        }

        public bool TryParse(string name, bool ignoreCase, out ulong bits)
        {
            bits = 0;
            foreach (string part in name.Split(','))
            {
                string segment = part.Trim();
                if (!valuesByName.TryGetValue(segment, out ulong value))
                {
                    if (!ignoreCase)
                        return false;

                    string? match = GetNames().FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                    if (match == null)
                        return false;
                    value = valuesByName[match];
                }
                bits |= value;
            }
            return true;
        }

        public string? Format(object value, bool combineFlags)
        {
            ulong remaining = Bits(value);
            if (namesByValue.TryGetValue(remaining, out SortedSet<string> names))
                return names.Min;
            if (!combineFlags || remaining == 0)
                return null;

            List<string> parts = [];
            foreach (var entry in namesByValue.Reverse())
            {
                ulong bits = entry.Key;
                if (bits == 0 || (remaining & bits) != bits)
                    continue;

                parts.Add(entry.Value.Min!);
                remaining &= ~bits;
                if (remaining == 0)
                {
                    parts.Reverse();
                    return string.Join(", ", parts);
                }
            }

            return null;
        }

        public IEnumerable<string> GetNames() => namesByValue.Values.SelectMany(s => s);
    }

    private static bool IsValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim() == name && !name.Contains(',') && !long.TryParse(name, out _) && !ulong.TryParse(name, out _);

    /// <summary>
    /// Registers a new enum value for the process lifetime. Values are not stable across multiple sessions, so serializers should use string format.
    /// </summary>
    public static T CreateNew<T>(string name) where T : struct, Enum
    {
        if (!IsValidName(name))
            throw new ArgumentNullException(nameof(name));

        Type type = typeof(T);
        lock (data)
        {
            if (!data.TryGetValue(type, out EnumData info))
            {
                info = new(type);
                PatchGenericParsing(type);
                data.Add(type, info);
            }

            ulong value = info.CreateNew(name);
            return (T)Enum.ToObject(type, value);
        }
    }

    static CustomEnums() => harmony.PatchAll(typeof(Patches));

    // Generic methods must be patched individually.
    private static void PatchGenericParsing(Type type)
    {
        MethodInfo parseMethod = typeof(Enum).GetMethods().First(m => m.Name == nameof(Enum.Parse) && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
        MethodInfo parsePatch = AccessTools.Method(typeof(CustomEnums), nameof(GenericParsePrefix)).MakeGenericMethod(type);
        harmony.Patch(parseMethod.MakeGenericMethod(type), prefix: new HarmonyMethod(parsePatch));

        MethodInfo tryParseMethod = typeof(Enum).GetMethods().First(m => m.Name == nameof(Enum.TryParse) && m.IsGenericMethodDefinition && m.GetParameters().Length == 3);
        MethodInfo tryParsePatch = AccessTools.Method(typeof(CustomEnums), nameof(GenericTryParsePrefix)).MakeGenericMethod(type);
        harmony.Patch(tryParseMethod.MakeGenericMethod(type), prefix: new HarmonyMethod(tryParsePatch));
    }

    private static bool TryParseCustom(Type enumType, string? value, bool ignoreCase, out object parsed)
    {
        if (enumType != null && !string.IsNullOrWhiteSpace(value))
        {
            lock (data)
            {
                if (data.TryGetValue(enumType, out EnumData info) && info.TryParse(value!, ignoreCase, out ulong bits))
                {
                    parsed = Enum.ToObject(enumType, bits);
                    return true;
                }
            }
        }

        parsed = null!;
        return false;
    }

    private static bool GenericParsePrefix<T>(string? value, bool ignoreCase, ref T __result) where T : struct, Enum
    {
        if (TryParseCustom(typeof(T), value, ignoreCase, out object parsed))
        {
            __result = (T)parsed;
            return false;
        }

        return true;
    }

    private static bool GenericTryParsePrefix<T>(string? value, bool ignoreCase, ref T result, ref bool __result) where T : struct, Enum
    {
        if (TryParseCustom(typeof(T), value, ignoreCase, out object parsed))
        {
            result = (T)parsed;
            __result = true;
            return false;
        }

        return true;
    }

    [HarmonyPatch]
    private static class Patches
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.ToString), [])]
        private static void ToStringPostfix(Enum __instance, ref string __result)
            => FormatPostfix(__instance.GetType(), __instance, null, ref __result);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.ToString), typeof(string))]
        private static void FormattedPostfix(Enum __instance, string? format, ref string __result)
            => FormatPostfix(__instance.GetType(), __instance, format, ref __result);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.Format))]
        private static void FormatPostfix(Type enumType, object value, string? format, ref string __result)
        {
            bool forceFlags = format is "F" or "f";
            if (!forceFlags && format is not (null or "" or "G" or "g"))
                return;

            lock (data)
                if (data.TryGetValue(enumType, out EnumData info))
                    __result = info.Format(value, forceFlags || info.IsFlagSet) ?? __result;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.GetName))]
        private static void NamePostfix(Type enumType, object value, ref string __result)
        {
            lock (data)
                if (data.TryGetValue(enumType, out EnumData info) && info.Format(value, combineFlags: false) is string name)
                    __result = name;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.GetNames))]
        private static void NamesPostfix(Type enumType, ref string[] __result)
        {
            lock (data)
                if (data.TryGetValue(enumType, out EnumData info))
                    __result = [.. info.GetNames()];
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.GetValues))]
        private static void ValuesPostfix(Type enumType, ref Array __result)
        {
            lock (data)
                if (data.TryGetValue(enumType, out EnumData info))
                    __result = info.GetValues();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.IsDefined))]
        private static void DefinedPostfix(Type enumType, object value, ref bool __result)
        {
            lock (data)
                if (!__result && data.TryGetValue(enumType, out EnumData info))
                    __result = info.IsDefined(value);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.Parse), typeof(Type), typeof(string), typeof(bool))]
        private static bool ParsePrefix(Type enumType, string? value, bool ignoreCase, ref object __result) => !TryParseCustom(enumType, value, ignoreCase, out __result);

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Enum), nameof(Enum.TryParse),
            [typeof(Type), typeof(string), typeof(bool), typeof(object)],
            [ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out])]
        private static bool TryParsePrefix(Type enumType, string? value, bool ignoreCase, ref object result, ref bool __result)
        {
            if (TryParseCustom(enumType, value, ignoreCase, out result))
            {
                __result = true;
                return false;
            }

            return true;
        }
    }
}
