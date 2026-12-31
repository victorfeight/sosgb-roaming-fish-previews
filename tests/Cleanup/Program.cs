using System.Reflection;
using BokuMono;
using UnityEngine;

namespace RoamingFishPreviews;

public sealed partial class Plugin
{
    private static readonly StrongBox _enabled = new();
    private sealed class StrongBox { public bool Value = true; }

    private static T Hook<T>(string name) where T : Delegate =>
        typeof(Compatibility).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic).CreateDelegate<T>();

    public static void Main()
    {
        static void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }
        var freeze = Hook<Func<PlayerCharacter, bool, bool>>("FreezePrefix");
        var end = Hook<Func<PlayerActionFishingRod, bool>>("RodEndPrefix");
        var dispose = Hook<Action<FishManager>>("DisposePrefix");
        int pairs = 0;
        foreach (bool gravity in new[] { true, false })
        foreach (bool paused in new[] { true, false })
        for (int mask = 0; mask <= 126; mask += 2)
        {
            var player = new PlayerCharacter();
            player.pauseObject.IsPaused = paused;
            var body = player.charaRigidbody;
            body.useGravity = gravity;
            body.constraints = (RigidbodyConstraints)mask;
            Check(freeze(player, true) && player.freezeRigidbodyParamsCache == null, "Dynamic path");
            body.isKinematic = true;
            Check(freeze(player, false), "Empty thaw");
            Check(!freeze(player, true) && !body.useGravity && body.constraints == RigidbodyConstraints.FreezeAll, "Freeze");
            Check(!freeze(player, false) && body.isKinematic && body.useGravity == gravity &&
                (int)body.constraints == mask && player.freezeRigidbodyParamsCache == null, "Restore");
            Check(player.pauseObject.Saved == (paused ? body.constraints : null), "Pause cache");
            pairs++;
        }
        for (int layerCount = 0; layerCount < 12; ++layerCount)
        {
            var rod = new PlayerActionFishingRod();
            rod.TM.CurrentToolCache.ToolObject.animator.layerCount = layerCount;
            bool guarded = layerCount is > 0 and <= 7;
            Check(end(rod) != guarded && rod.TM.Active == guarded &&
                rod.TM.Resets == (guarded ? 1 : 0) && rod.Character.Action != guarded &&
                rod.Character.ToolType == (guarded ? 0 : 1) && rod.Character.CurrentLayerIndex == 7, "Rod cleanup");
        }
        var fish = new FishManager();
        ResourceManager.Instance = new();
        dispose(fish);
        Check(fish.buoyObject != null, "Normal release");
        ResourceManager.Instance = null;
        dispose(fish);
        Check(fish.buoyObject == null, "Late teardown");
        _enabled.Value = false;
        var disabled = new PlayerCharacter();
        disabled.charaRigidbody.isKinematic = true;
        Check(freeze(disabled, true) && end(new PlayerActionFishingRod()), "Disabled");
        Console.WriteLine($"PASS {pairs} freeze/restore pairs, 12 rod layer counts, buoy teardown and disabled guards");
    }
}
