using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GottaGoFast.HarmonyPatches {
	[HarmonyPatch]
	static class FadeInOutControllerPatch {
		static void Prefix(ref float duration, ref float startDelay) {
			startDelay = 0f;
			duration = Configuration.PluginConfig.Instance.MaxFadeInTransitionTime;
		}

		// Ignore unrelated overloads and let the game run its own fade and completion callbacks.
		static IEnumerable<MethodBase> TargetMethods() {
			foreach(var method in AccessTools.GetDeclaredMethods(typeof(FadeInOutController))) {
				if(method.Name != nameof(FadeInOutController.Fade) || method.IsStatic || method.ContainsGenericParameters)
					continue;
				var args = method.GetParameters();
				if(args.Any(p => p.Name == "duration" && p.ParameterType == typeof(float)) &&
				   args.Any(p => p.Name == "startDelay" && p.ParameterType == typeof(float)))
					yield return method;
			}
		}

		static Exception Cleanup(MethodBase original, Exception ex) => Plugin.PatchFailed(original, ex);
	}
}
