/*
 * Copyright 2020-2022 Lava Gang
 * as per MelonLoader's LICENSE
 * 
 * This file has been sampled from
 * https://github.com/LavaGang/MelonLoader/blob/master/MelonLoader/Fixes/ForcedCultureInfo.cs
 * 
 * This part of code is strictly licensed under MelonLoader's license, Apache-2.0 license
 * https://github.com/LavaGang/MelonLoader/blob/master/LICENSE.md
 */
#pragma warning disable IDE0051
using HarmonyLib;
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Launcher
{
    internal static class ForcedCultureInfo
    {
        private static readonly CultureInfo SelectedCultureInfo = CultureInfo.InvariantCulture;
        private static bool installed;

        public static void Install()
        {
            if (installed) return;
            var harmony = new Harmony("loadson.launcher.culture");
            CultureInfo.DefaultThreadCurrentCulture = SelectedCultureInfo;
            CultureInfo.DefaultThreadCurrentUICulture = SelectedCultureInfo;
            Thread.CurrentThread.CurrentCulture = SelectedCultureInfo;
            Thread.CurrentThread.CurrentUICulture = SelectedCultureInfo;
            Type PatchType = typeof(ForcedCultureInfo);
            HarmonyMethod PatchMethod_Get = new HarmonyMethod(PatchType.GetMethod("GetMethod", BindingFlags.NonPublic | BindingFlags.Static));
            HarmonyMethod PatchMethod_Set = new HarmonyMethod(PatchType.GetMethod("SetMethod", BindingFlags.NonPublic | BindingFlags.Static));

            Type CultureInfoType = typeof(CultureInfo);
            Type ThreadType = typeof(Thread);

            foreach (PropertyInfo propertyInfo in ThreadType
                .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                .Where(x => x.PropertyType == CultureInfoType))
            {
                MethodInfo getMethod = propertyInfo.GetGetMethod();
                if (getMethod != null)
                    try { harmony.Patch(getMethod, PatchMethod_Get); }
                    catch (Exception ex) { UnityEngine.Debug.LogWarning($"[FCI] Cannot patch {getMethod.Name}: {ex}"); }

                MethodInfo setMethod = propertyInfo.GetSetMethod();
                if (setMethod != null)
                    try { harmony.Patch(setMethod, PatchMethod_Set); }
                    catch (Exception ex) { UnityEngine.Debug.LogWarning($"[FCI] Cannot patch {setMethod.Name}: {ex}"); }
            }
            installed = true;
        }
        private static bool GetMethod(ref CultureInfo __result)
        {
            __result = SelectedCultureInfo;
            return false;
        }
        private static bool SetMethod() => false;
    }
}
#pragma warning restore
