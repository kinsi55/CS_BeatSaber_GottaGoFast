using GottaGoFast.Configuration;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace GottaGoFast.HarmonyPatches {
	[HarmonyPatch]
	static class PatchLevelTransitions {
		static bool IsStart(string name) =>
			name == nameof(MenuTransitionsHelper.StartStandardLevel) ||
			name == nameof(MenuTransitionsHelper.StartMissionLevel);

		static IEnumerable<MethodBase> TargetMethods() =>
			AccessTools.GetDeclaredMethods(typeof(MenuTransitionsHelper)).Where(m =>
				IsStart(m.Name) || m.Name == nameof(MenuTransitionsHelper.HandleMainGameSceneDidFinish) ||
				m.Name == nameof(MenuTransitionsHelper.HandleMissionLevelSceneDidFinish));

		static float StartTime() => PluginConfig.Instance.SongStartTransition;
		static float RestartTime() => PluginConfig.Instance.SongRestartTransition;
		static float EndTime() => PluginConfig.Instance.SongPassFailTransition;

		static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original) {
			// Only inspect floats leading up to each scene call. Keep the game's own quit/pass/fail branches.
			var code = instructions.ToList();
			bool start = IsStart(original.Name);
			var delays = new List<CodeInstruction>();
			foreach(var i in code) {
				if(i.opcode == OpCodes.Ldc_R4)
					delays.Add(i);

				if((i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) &&
				   i.operand is MethodInfo call && call.DeclaringType == typeof(GameScenesManager)) {
					if(start && call.Name == nameof(GameScenesManager.PushScenes))
						Replace(delays, 0.7f, nameof(StartTime), original);
					else if(!start && call.Name == nameof(GameScenesManager.ReplaceScenes))
						Replace(delays, 0.7f, nameof(RestartTime), original);
					else if(!start && call.Name == nameof(GameScenesManager.PopScenes)) {
						Replace(delays, 0.35f, nameof(RestartTime), original);
						Replace(delays, 1.3f, nameof(EndTime), original);
					}
					delays.Clear();
				}
			}
			return code;
		}

		static void Replace(List<CodeInstruction> delays, float stock, string getter, MethodBase original) {
			var matches = delays.Where(i => i.opcode == OpCodes.Ldc_R4 && (float)i.operand == stock).ToArray();
			if(matches.Length != 1) {
				Plugin.Log.Warn($"Skipping {stock}s delay in {original}: expected one matching constant, found {matches.Length}");
				return;
			}
			// Mutating in place preserves labels and exception boundaries.
			matches[0].opcode = OpCodes.Call;
			matches[0].operand = AccessTools.Method(typeof(PatchLevelTransitions), getter);
		}

		static Exception Cleanup(MethodBase original, Exception ex) => Plugin.PatchFailed(original, ex);
	}
}
