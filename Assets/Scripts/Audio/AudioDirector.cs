using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace ParryKnight
{
    // Headless gain layer (no AudioMixer yet: mixers can only be authored in the Editor UI).
    // Every source multiplies its volume through these two values; the pause menu's sliders set them.
    // Statics reset each time Play mode starts; within a session they persist across scene reloads.
    [AutoStaticsCleanup]
    public static partial class AudioGain
    {
        const string MusicKey = "pk.music", SfxKey = "pk.sfx";
        static float? music, sfx;

        public static float Music
        {
            get => music ??= PlayerPrefs.GetFloat(MusicKey, 0.8f);
            set { music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, music.Value); }
        }

        public static float Sfx
        {
            get => sfx ??= PlayerPrefs.GetFloat(SfxKey, 0.9f);
            set { sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, sfx.Value); }
        }
    }

    public class AudioDirector : MonoBehaviour
    {
        public GameLoop loop;
        [Range(0f, 1f)] public float ambientVolume = 0.55f;
        public int voices = 10;

        public AudioClip swing, hit, clang, clangPerfect, hurt, jump, land, glint, growl, boom,
                         guardBreak, win, lose, click, ambient;

        AudioSource[] pool;
        AudioSource ambientSource;
        int next;
        float duck = 1f;

        public AudioSource AmbientSource => ambientSource;

        void Awake()
        {
            swing = SynthSfx.Swing();
            hit = SynthSfx.Hit();
            clang = SynthSfx.Clang(false);
            clangPerfect = SynthSfx.Clang(true);
            hurt = SynthSfx.Hurt();
            jump = SynthSfx.Jump();
            land = SynthSfx.Land();
            glint = SynthSfx.Glint();
            growl = SynthSfx.Growl();
            boom = SynthSfx.Boom();
            guardBreak = SynthSfx.Arpeggio("guard_break", new[] { 523.25f, 659.25f, 783.99f }, 0.12f, 0.45f);
            win = SynthSfx.Arpeggio("win", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.16f, 0.45f);
            lose = SynthSfx.Arpeggio("lose", new[] { 392f, 311.13f, 261.63f, 196f }, 0.22f, 0.45f);
            click = SynthSfx.Click();
            ambient = SynthSfx.AmbientBed();

            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f; // 2D game: no spatialization
            }

            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.clip = ambient;
            ambientSource.loop = true;
            ambientSource.playOnAwake = false;
            ambientSource.spatialBlend = 0f;
        }

        void Start()
        {
            ambientSource.volume = ambientVolume * AudioGain.Music;
            ambientSource.Play();
            if (loop != null) loop.StateChanged += s => duck = s == RunState.Paused ? 0.5f : 1f; // about -6 dB while paused
        }

        void Update()
        {
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, ambientVolume * AudioGain.Music * duck, Time.unscaledDeltaTime * 2f);
        }

        public void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (clip == null) return;
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.PlayOneShot(clip, volume * AudioGain.Sfx);
        }

        public void Click() => Play(click, 0.8f, 0.02f);
    }
}
