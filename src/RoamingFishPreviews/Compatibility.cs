using BokuMono;
using HarmonyLib;
using UnityEngine;

namespace RoamingFishPreviews;

public sealed partial class Plugin
{
    // Restrict these fixes to the game build whose original branches we inspected.
    // Never patch Unity setters, animator methods or logging globally.
    private static class Compatibility
    {
        [HarmonyPatch(typeof(PlayerCharacter), nameof(PlayerCharacter.FreezeRigidbody))]
        [HarmonyPrefix]
        private static bool FreezePrefix(PlayerCharacter __instance, bool __0)
        {
            if (!_enabled.Value)
                return true;
            var body = __instance.charaRigidbody;
            if (body == null || !body.isKinematic)
                return true;

            // The stock routine zeros both velocities on freeze and thaw.
            // Kinematic bodies reject those writes. Keep the native cache and
            // pause bookkeeping so a later dynamic thaw still works normally.
            if (__0)
            {
                __instance.freezeRigidbodyParamsCache = new PlayerCharacter.FreezeRigidbodyParams
                {
                    useGravity = body.useGravity,
                    constraints = body.constraints
                };
                body.useGravity = false;
                body.constraints = RigidbodyConstraints.FreezeAll;
            }
            else
            {
                var saved = __instance.freezeRigidbodyParamsCache;
                if (saved == null)
                    return true;
                body.useGravity = saved.useGravity;
                body.constraints = saved.constraints;
                var pause = __instance.pauseObject;
                if (pause != null && pause.IsPaused)
                    pause.SetConstraints(body.constraints);
                __instance.freezeRigidbodyParamsCache = null;
            }
            return false;
        }

        [HarmonyPatch(typeof(PlayerActionFishingRod), "EndAction")]
        [HarmonyPrefix]
        private static bool RodEndPrefix(PlayerActionFishingRod __instance)
        {
            if (!_enabled.Value)
                return true;
            var player = __instance.Character;
            if (player == null || player.CurrentLayerIndex != 7)
                return true;
            var tools = __instance.TM;
            var animator = tools?.CurrentToolCache?.ToolObject?.animator;
            if (animator == null || animator.layerCount > 7 || animator.layerCount == 0)
                return true;

            // The player has layer 7, but the rod animator does not. Run the
            // normal cleanup and reset without querying the missing layer.
            player.SetAnimationInt("ToolType", 0);
            player.SetAnimationBool("Action", false);
            tools.SetToolActive(true);
            tools.ResetToolAnimation();
            return false;
        }

        [HarmonyPatch(typeof(FishManager), "OnDispose")]
        [HarmonyPrefix]
        private static void DisposePrefix(FishManager __instance)
        {
            // During teardown the resource manager can be destroyed first.
            // Let the native method run, skipping only the impossible release.
            if (_enabled.Value && __instance.buoyObject != null && ResourceManager.Instance == null)
                __instance.buoyObject = null;
        }
    }
}
