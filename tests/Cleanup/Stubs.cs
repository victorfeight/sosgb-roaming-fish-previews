// Minimal offline game doubles. The release plugin references the installed interop assemblies.
namespace HarmonyLib
{
    sealed class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string name) {} }
    sealed class HarmonyPrefix : Attribute {}
}

namespace UnityEngine
{
    [Flags]
    enum RigidbodyConstraints { None = 0, FreezeAll = 126 }
    class Rigidbody
    {
        public bool isKinematic, useGravity;
        public RigidbodyConstraints constraints;
    }
    class Animator { public int layerCount; }
}

namespace BokuMono
{
    using UnityEngine;
    class PlayerCharacter
    {
        public class FreezeRigidbodyParams { public bool useGravity; public RigidbodyConstraints constraints; }
        public Rigidbody charaRigidbody = new();
        public FreezeRigidbodyParams freezeRigidbodyParamsCache;
        public PauseObject pauseObject = new();
        public void FreezeRigidbody(bool enabled) {}
        public int CurrentLayerIndex = 7;
        public int ToolType = 1;
        public bool Action = true;
        public void SetAnimationInt(string key, int value)
        {
            if (key != "ToolType") throw new Exception(key);
            ToolType = value;
        }
        public void SetAnimationBool(string key, bool value)
        {
            if (key != "Action") throw new Exception(key);
            Action = value;
        }
    }
    class PauseObject
    {
        public bool IsPaused;
        public RigidbodyConstraints? Saved;
        public void SetConstraints(RigidbodyConstraints value) => Saved = value;
    }
    class PlayerActionFishingRod
    {
        public PlayerCharacter Character = new();
        public ToolManager TM = new();
    }
    class ToolManager
    {
        public class Tool { public Animator animator = new(); }
        public class Cache { public Tool ToolObject = new(); }
        public Cache CurrentToolCache = new();
        public bool Active;
        public int Resets;
        public void SetToolActive(bool value) => Active = value;
        public void ResetToolAnimation() => Resets++;
    }
    class FishManager { public object buoyObject = new(); }
    class ResourceManager { public static ResourceManager Instance; }
}
