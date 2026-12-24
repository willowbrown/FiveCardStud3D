using System;
using UnityEngine;

namespace Stud.Game
{
    [Serializable]
    public class CharacterEntry
    {
        public string displayName;
        public bool female;
        public GameObject prefab;
    }

    /// <summary>Everything the game loads at run time. Filled in by Assets/Editor/ProjectSetup.cs.</summary>
    public class GameAssets : ScriptableObject
    {
        public CharacterEntry[] characters;
        public AnimationClip[] femaleClips;   // [0] is the resting pose, the rest are gestures
        public AnimationClip[] maleClips;
        public Material lit;                  // URP Lit, opaque
        public Material cutout;               // URP Lit, alpha clipped
        public Material glow;                 // URP Lit, emissive
    }
}

