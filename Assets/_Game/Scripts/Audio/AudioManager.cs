using System.Collections.Generic;
using UnityEngine;

namespace DungeonJam
{
    // Звук: пул источников для эффектов, музыка с кроссфейдом, фоновый гул, приглушение во время диалогов.
    // Создаётся сам при первом вызове и живёт между сценами. Клипы — из Resources/SoundLibrary.
    public class AudioManager : MonoBehaviour
    {
        private const int PoolSize = 20;

        public static float MasterVolume = 1f;
        public static float MusicVolume = 0.55f;
        public static float SfxVolume = 1f;

        private static AudioManager instance;
        private SoundLibrary library;
        private readonly List<AudioSource> pool = new List<AudioSource>();
        private readonly Dictionary<SoundId, float> lastPlayed = new Dictionary<SoundId, float>();
        private AudioSource[] music = new AudioSource[2];
        private AudioSource ambient;
        private int musicIndex;
        private SoundId? currentMusic;
        private float duckTarget = 1f, duck = 1f, fadeSpeed = 1f;
        private bool slowMo;
        private int next;

        private static AudioManager Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("[Audio]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<AudioManager>();
                return instance;
            }
        }

        private void Awake()
        {
            library = Resources.Load<SoundLibrary>("SoundLibrary");
            if (library == null) Debug.LogWarning("[Audio] Нет Resources/SoundLibrary — запустите Tools > Dungeon > Build Template.");
            for (int i = 0; i < PoolSize; i++) pool.Add(NewSource("Sfx" + i, false));
            for (int i = 0; i < 2; i++)
            {
                music[i] = NewSource("Music" + i, true);
                music[i].volume = 0f;
            }
            ambient = NewSource("Ambient", true);
            ambient.volume = 0f;
        }

        private AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        // ---------------- Эффекты ----------------
        public static void Play(SoundId id, float volume = 1f, float pitch = 1f) => Instance.PlayInternal(id, volume, pitch, null);

        /// <summary>Эффект в точке мира: панорама по положению на экране.</summary>
        public static void PlayAt(SoundId id, Vector3 worldPos, float volume = 1f, float pitch = 1f) =>
            Instance.PlayInternal(id, volume, pitch, worldPos);

        /// <summary>Замедление времени (Раскол): эффекты звучат ниже.</summary>
        public static void SetSlowMo(bool on) => Instance.slowMo = on;

        /// <summary>Приглушить музыку (диалог).</summary>
        public static void Duck(bool on) => Instance.duckTarget = on ? 0.4f : 1f;

        private void PlayInternal(SoundId id, float volume, float pitch, Vector3? pos)
        {
            if (library == null) return;
            var e = library.Get(id);
            if (e == null || e.clips == null || e.clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(id, out float last) && now - last < e.cooldown) return;
            lastPlayed[id] = now;

            var clip = e.clips[Random.Range(0, e.clips.Length)];
            if (clip == null) return;
            var s = FreeSource();
            s.clip = clip;
            s.volume = Mathf.Clamp01(e.volume * volume * SfxVolume * MasterVolume);
            s.pitch = pitch * (1f + Random.Range(-e.pitchJitter, e.pitchJitter)) * (slowMo ? 0.6f : 1f);
            s.panStereo = pos.HasValue ? Pan(pos.Value) : 0f;
            s.Play();
        }

        private AudioSource FreeSource()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                var s = pool[(next + i) % pool.Count];
                if (!s.isPlaying)
                {
                    next = (next + i + 1) % pool.Count;
                    return s;
                }
            }
            var oldest = pool[next];
            next = (next + 1) % pool.Count;
            return oldest;
        }

        private static float Pan(Vector3 pos)
        {
            var cam = Camera.main;
            if (cam == null) return 0f;
            Vector3 v = cam.WorldToViewportPoint(pos);
            return Mathf.Clamp((v.x - 0.5f) * 1.1f, -0.7f, 0.7f);
        }

        // ---------------- Музыка ----------------
        /// <summary>Сменить музыку плавным кроссфейдом. null — тишина.</summary>
        public static void PlayMusic(SoundId? id, float fade = 1.5f) => Instance.SwitchMusic(id, fade);

        public static void SetAmbient(bool on) => Instance.SetAmbientInternal(on);

        /// <summary>Клип из библиотеки (для своих зацикленных источников, например погоды арены). null — нет.</summary>
        public static AudioClip Clip(SoundId id, out float volume)
        {
            volume = 0f;
            var lib = Instance.library;
            var e = lib != null ? lib.Get(id) : null;
            if (e == null || e.clips == null || e.clips.Length == 0) return null;
            volume = e.volume;
            return e.clips[Random.Range(0, e.clips.Length)];
        }

        private void SwitchMusic(SoundId? id, float fade)
        {
            if (currentMusic == id) return;
            currentMusic = id;
            fadeSpeed = 1f / Mathf.Max(0.05f, fade);
            AudioClip clip = null;
            if (id.HasValue && library != null)
            {
                var e = library.Get(id.Value);
                if (e != null && e.clips != null && e.clips.Length > 0) clip = e.clips[0];
            }
            musicIndex = 1 - musicIndex;
            var s = music[musicIndex];
            s.Stop();
            s.clip = clip;
            s.volume = 0f;
            if (clip != null) s.Play();
        }

        private void SetAmbientInternal(bool on)
        {
            if (!on) { ambient.Stop(); return; }
            if (ambient.isPlaying || library == null) return;
            var e = library.Get(SoundId.Ambient);
            if (e == null || e.clips == null || e.clips.Length == 0) return;
            ambient.clip = e.clips[0];
            ambient.volume = 0f;
            ambient.Play();
        }

        private float MusicEntryVolume(SoundId? id)
        {
            if (!id.HasValue || library == null) return 0f;
            var e = library.Get(id.Value);
            return e != null ? e.volume : 0.7f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * 2f);
            float target = MusicEntryVolume(currentMusic) * MusicVolume * MasterVolume * duck;
            for (int i = 0; i < 2; i++)
            {
                var s = music[i];
                float goal = i == musicIndex ? target : 0f;
                s.volume = Mathf.MoveTowards(s.volume, goal, dt * fadeSpeed * Mathf.Max(0.2f, target));
                s.pitch = slowMo ? 0.75f : 1f;
                if (i != musicIndex && s.isPlaying && s.volume <= 0.001f) s.Stop();
            }
            if (ambient.isPlaying)
                ambient.volume = Mathf.MoveTowards(ambient.volume, MusicEntryVolume(SoundId.Ambient) * MasterVolume, dt * 0.5f);
        }
    }
}
