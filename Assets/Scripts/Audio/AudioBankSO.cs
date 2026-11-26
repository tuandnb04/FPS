using UnityEngine;

namespace Audio
{
    /// <summary>
    /// Data-driven AudioBank ScriptableObject allowing authored .wav/.ogg clips
    /// to override procedural synth fallback clips in AudioManager.
    /// </summary>
    [CreateAssetMenu(menuName = "Vanguard/Audio/Audio Bank", fileName = "SO_AudioBank")]
    public sealed class AudioBankSO : ScriptableObject
    {
        [Header("Weapon SFX")]
        public AudioClip shootClip;
        public AudioClip rifleClip;
        public AudioClip burstCarbineClip;
        public AudioClip smgClip;
        public AudioClip shotgunClip;
        public AudioClip dmrCrackClip;
        public AudioClip lmgClip;
        public AudioClip launcherThumpClip;
        public AudioClip reloadClip;
        public AudioClip shotgunShellInsertClip;

        [Header("Combat & Foley SFX")]
        public AudioClip footstepClip;
        public AudioClip hitClip;
        public AudioClip explodeClip;
        public AudioClip dashClip;
        public AudioClip hitmarkerClip;
        public AudioClip hitmarkerKillClip;

        [Header("UI, Tactical & Radio SFX")]
        public AudioClip pickupBlipClip;
        public AudioClip milestoneStingClip;
        public AudioClip uiClickClip;
        public AudioClip nvgOnClip;
        public AudioClip nvgOffClip;
        public AudioClip radioChirpClip;
        public AudioClip radioSquelchClip;

        [Header("Music & Ducking")]
        public AudioClip ambientBedClip;
        [Range(0f, 1f)] public float normalDuckGain = 1f;
        [Range(0f, 1f)] public float pausedDuckGain = 0.5f;
        [Min(0.5f)] public float duckTransitionSpeed = 4f;
    }
}
