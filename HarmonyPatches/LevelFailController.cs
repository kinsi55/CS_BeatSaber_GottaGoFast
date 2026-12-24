using GottaGoFast.Configuration;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace GottaGoFast.HarmonyPatches {
	[HarmonyPatch]
	static class PatchStandardLevelFailedController {
		static WaitForSeconds FailWait(float original) => new WaitForSeconds(PluginConfig.Instance.SongFailDisplayTime);

		static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original) {
			var code = instructions.ToList();
			var ctor = AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) });
			var waits = code.Where(i => i.opcode == OpCodes.Newobj && Equals(i.operand, ctor)).ToArray();
			if(waits.Length != 1) {
				Plugin.Log.Warn($"Expected one failure wait in {original.DeclaringType}, found {waits.Length}. Leaving it unchanged.");
				return code;
			}
			// Same stack signature. Keep the original instruction's labels and exception boundaries.
			waits[0].opcode = OpCodes.Call;
			waits[0].operand = AccessTools.Method(typeof(PatchStandardLevelFailedController), nameof(FailWait));
			return code;
		}

		static IEnumerable<MethodBase> TargetMethods() {
			foreach(var type in new[] { typeof(StandardLevelFailedController), typeof(MissionLevelFailedController) }) {
				var coroutine = AccessTools.Method(type, "LevelFailedCoroutine");
				var moveNext = coroutine == null ? null : AccessTools.EnumeratorMoveNext(coroutine);
				if(moveNext != null)
					yield return moveNext;
				else
					Plugin.Log.Warn($"Could not find {type.Name}.LevelFailedCoroutine");
			}
		}

		static Exception Cleanup(MethodBase original, Exception ex) => Plugin.PatchFailed(original, ex);
	}
}
