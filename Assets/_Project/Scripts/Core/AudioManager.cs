using System.Collections;
using PixelFrontier.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Core
{
    public enum MusicTrack
    {
        MenuTown = 0,
        Exploration = 1,
        ArenaBoss = 2,
        SurvivalNight = 3
    }

    public enum SfxId
    {
        Hit = 0,
        CritHit = 1,
        Jump = 2,
        MineChop = 3,
        Pickup = 4,
        ComboSuccess = 5,
        ComboFail = 6,
        EggHatch = 7,
        ChestOpen = 8,
        LevelUp = 9
    }

    /// <summary>
    /// Persistent retro chiptune AudioManager (GDD §8):
    /// - Crossfades music tracks across scenes and Survival Day/Night phases
    /// - Pools SFX AudioSources with random pitch in [0.92, 1.08]
    /// - Persists Music and SFX volume preferences in PlayerPrefs
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public const string MusicVolumePrefKey = "PF_MusicVolume";
        public const string SfxVolumePrefKey = "PF_SfxVolume";
        public const float MinSfxPitch = 0.92f;
        public const float MaxSfxPitch = 1.08f;
        private const int SfxPoolSize = 8;

        public static AudioManager Instance { get; private set; }

        [Header("Music Clips (16-bit Chiptune Loops)")]
        [SerializeField] private AudioClip musicMenuTown;
        [SerializeField] private AudioClip musicExploration;
        [SerializeField] private AudioClip musicArenaBoss;
        [SerializeField] private AudioClip musicSurvivalNight;

        [Header("SFX Clips")]
        [SerializeField] private AudioClip sfxHit;
        [SerializeField] private AudioClip sfxCritHit;
        [SerializeField] private AudioClip sfxJump;
        [SerializeField] private AudioClip sfxMineChop;
        [SerializeField] private AudioClip sfxPickup;
        [SerializeField] private AudioClip sfxComboSuccess;
        [SerializeField] private AudioClip sfxComboFail;
        [SerializeField] private AudioClip sfxEggHatch;
        [SerializeField] private AudioClip sfxChestOpen;
        [SerializeField] private AudioClip sfxLevelUp;

        [Header("Mixer / Crossfade Settings")]
        [SerializeField] private float defaultCrossfadeSeconds = 0.75f;

        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private bool _usingSourceA = true;
        private Coroutine _crossfadeRoutine;
        private MusicTrack? _currentTrack;

        private AudioSource[] _sfxPool;
        private int _sfxPoolCursor;

        public float MusicVolume { get; private set; } = 0.7f;
        public float SfxVolume { get; private set; } = 0.85f;
        public MusicTrack? CurrentTrack => _currentTrack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            LoadVolumesFromPrefs();
            EnsureAudioSources();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Start()
        {
            PlayMusicForScene(SceneManager.GetActiveScene().name);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeForTests(float musicVol = 0.7f, float sfxVol = 0.85f)
        {
            MusicVolume = Mathf.Clamp01(musicVol);
            SfxVolume = Mathf.Clamp01(sfxVol);
            _currentTrack = null;
            EnsureAudioSources();
            ApplyMusicVolumes();
        }

        public void SetMusicVolume(float volume)
        {
            MusicVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(MusicVolumePrefKey, MusicVolume);
            PlayerPrefs.Save();
            ApplyMusicVolumes();
        }

        public void SetSfxVolume(float volume)
        {
            SfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(SfxVolumePrefKey, SfxVolume);
            PlayerPrefs.Save();
        }

        public AudioClip GetMusicClip(MusicTrack track)
        {
            return track switch
            {
                MusicTrack.MenuTown => musicMenuTown,
                MusicTrack.Exploration => musicExploration,
                MusicTrack.ArenaBoss => musicArenaBoss,
                MusicTrack.SurvivalNight => musicSurvivalNight,
                _ => musicMenuTown
            };
        }

        public AudioClip GetSfxClip(SfxId id)
        {
            return id switch
            {
                SfxId.Hit => sfxHit,
                SfxId.CritHit => sfxCritHit,
                SfxId.Jump => sfxJump,
                SfxId.MineChop => sfxMineChop,
                SfxId.Pickup => sfxPickup,
                SfxId.ComboSuccess => sfxComboSuccess,
                SfxId.ComboFail => sfxComboFail,
                SfxId.EggHatch => sfxEggHatch,
                SfxId.ChestOpen => sfxChestOpen,
                SfxId.LevelUp => sfxLevelUp,
                _ => null
            };
        }

        public static MusicTrack ResolveTrackForScene(string sceneName)
        {
            return sceneName switch
            {
                "03_Exploration" => MusicTrack.Exploration,
                "04_Arena" => MusicTrack.ArenaBoss,
                "05_Survival" => MusicTrack.Exploration, // Switches to SurvivalNight at nightfall
                _ => MusicTrack.MenuTown
            };
        }

        public void PlayMusicForScene(string sceneName)
        {
            PlayMusic(ResolveTrackForScene(sceneName), defaultCrossfadeSeconds);
        }

        public void PlayMusic(MusicTrack track, float crossfadeSeconds = -1f)
        {
            if (_currentTrack.HasValue && _currentTrack.Value == track)
            {
                return;
            }

            _currentTrack = track;
            AudioClip clip = GetMusicClip(track);
            if (clip == null)
            {
                return;
            }

            EnsureAudioSources();
            float fadeTime = crossfadeSeconds >= 0f ? crossfadeSeconds : defaultCrossfadeSeconds;

            AudioSource outgoing = _usingSourceA ? _musicSourceA : _musicSourceB;
            AudioSource incoming = _usingSourceA ? _musicSourceB : _musicSourceA;
            _usingSourceA = !_usingSourceA;

            incoming.clip = clip;
            incoming.loop = true;
            incoming.volume = 0f;
            if (Application.isPlaying)
            {
                incoming.Play();
            }

            if (!Application.isPlaying || fadeTime <= 0.01f || !outgoing.isPlaying)
            {
                outgoing.Stop();
                outgoing.volume = 0f;
                incoming.volume = MusicVolume;
                return;
            }

            if (_crossfadeRoutine != null)
            {
                StopCoroutine(_crossfadeRoutine);
            }
            _crossfadeRoutine = StartCoroutine(CrossfadeRoutine(outgoing, incoming, fadeTime));
        }

        public float PlaySFX(SfxId id, float volumeScale = 1f)
        {
            AudioClip clip = GetSfxClip(id);
            return PlaySFXClip(clip, volumeScale);
        }

        public float PlaySFXWithPitch(SfxId id, float volumeScale, float explicitPitch)
        {
            AudioClip clip = GetSfxClip(id);
            float pitch = Mathf.Clamp(explicitPitch, 0.5f, 2.0f);
            if (clip == null || !Application.isPlaying)
            {
                return pitch;
            }

            EnsureAudioSources();
            AudioSource src = _sfxPool[_sfxPoolCursor];
            _sfxPoolCursor = (_sfxPoolCursor + 1) % _sfxPool.Length;

            src.pitch = pitch;
            src.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * volumeScale));
            return pitch;
        }

        public float PlaySFXClip(AudioClip clip, float volumeScale = 1f)
        {
            float pitch = SampleRandomPitch();
            if (clip == null || !Application.isPlaying)
            {
                return pitch;
            }

            EnsureAudioSources();
            AudioSource src = _sfxPool[_sfxPoolCursor];
            _sfxPoolCursor = (_sfxPoolCursor + 1) % _sfxPool.Length;

            src.pitch = pitch;
            src.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * volumeScale));
            return pitch;
        }

        public static float SampleRandomPitch()
        {
            return Random.Range(MinSfxPitch, MaxSfxPitch);
        }

        private IEnumerator CrossfadeRoutine(AudioSource outgoing, AudioSource incoming, float duration)
        {
            float elapsed = 0f;
            float startOutVol = outgoing.volume;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                outgoing.volume = Mathf.Lerp(startOutVol, 0f, t);
                incoming.volume = Mathf.Lerp(0f, MusicVolume, t);
                yield return null;
            }

            outgoing.Stop();
            outgoing.volume = 0f;
            incoming.volume = MusicVolume;
            _crossfadeRoutine = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PlayMusicForScene(scene.name);
        }

        private void LoadVolumesFromPrefs()
        {
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumePrefKey, 0.7f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePrefKey, 0.85f));
        }

        public static MusicTrack ResolveTrackForBiome(BiomeIdentityType biome, bool isBossEncounter, bool isNight)
        {
            if (isBossEncounter) return MusicTrack.ArenaBoss;
            if (isNight || biome == BiomeIdentityType.Darklands || biome == BiomeIdentityType.InfernoDepths)
            {
                return MusicTrack.SurvivalNight;
            }
            return MusicTrack.Exploration;
        }

        public void PlayFootstep(FootstepSurfaceType surface)
        {
            AudioClip clip = sfxPickup != null ? sfxPickup : sfxHit;
            if (clip == null || _sfxPool == null || _sfxPool.Length == 0) return;

            float pitch = surface switch
            {
                FootstepSurfaceType.Stone => Random.Range(1.05f, 1.15f),
                FootstepSurfaceType.Snow => Random.Range(0.80f, 0.90f),
                FootstepSurfaceType.Wood => Random.Range(0.92f, 1.02f),
                FootstepSurfaceType.Ash => Random.Range(0.75f, 0.86f),
                _ => Random.Range(0.95f, 1.05f)
            };

            AudioSource src = _sfxPool[_sfxPoolCursor];
            _sfxPoolCursor = (_sfxPoolCursor + 1) % _sfxPool.Length;
            src.pitch = pitch;
            src.volume = 1f;
            src.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * 0.30f));
        }

        private void ApplyMusicVolumes()
        {
            if (_musicSourceA == null || _musicSourceB == null) return;
            AudioSource active = _usingSourceA ? _musicSourceA : _musicSourceB;
            if (active.isPlaying)
            {
                active.volume = MusicVolume;
            }
        }

        private void EnsureAudioSources()
        {
            if (_musicSourceA == null)
            {
                _musicSourceA = gameObject.AddComponent<AudioSource>();
                _musicSourceA.playOnAwake = false;
                _musicSourceA.loop = true;
                _musicSourceA.spatialBlend = 0f;
            }
            if (_musicSourceB == null)
            {
                _musicSourceB = gameObject.AddComponent<AudioSource>();
                _musicSourceB.playOnAwake = false;
                _musicSourceB.loop = true;
                _musicSourceB.spatialBlend = 0f;
            }

            if (_sfxPool == null || _sfxPool.Length != SfxPoolSize)
            {
                _sfxPool = new AudioSource[SfxPoolSize];
                for (int i = 0; i < SfxPoolSize; i++)
                {
                    var sfx = gameObject.AddComponent<AudioSource>();
                    sfx.playOnAwake = false;
                    sfx.loop = false;
                    sfx.spatialBlend = 0f;
                    _sfxPool[i] = sfx;
                }
            }
        }
    }
}
