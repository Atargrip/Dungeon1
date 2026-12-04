using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DungeonJam.EditorTools
{
    // Процедурные звуки-заглушки: синтез → 16-бит WAV в Assets/_Game/Audio/Generated → SoundLibrary.
    // Свои клипы: перетащите их в запись SoundLibrary — при пересборке они НЕ перезаписываются
    // (заменяются только клипы, лежащие в папке Generated).
    public static class ProceduralAudio
    {
        public const string AudioDir = "Assets/_Game/Audio/Generated";
        public const string LibraryPath = "Assets/_Game/Resources/SoundLibrary.asset";
        private const int SR = 44100;

        private enum Wave { Sine, Square, Saw, Tri }
        private enum Pass { Low, Band, High }

        private class Spec
        {
            public SoundId id;
            public float volume, jitter, cooldown;
            public bool music;
            public Func<int, float[]>[] variants;
        }

        [MenuItem("Tools/Dungeon/Generate Audio")]
        public static void GenerateFromMenu()
        {
            Generate();
            AssetDatabase.SaveAssets();
            Debug.Log("[DungeonTemplate] Звуки сгенерированы: " + AudioDir);
        }

        public static SoundLibrary Generate()
        {
            EnsureFolder(AudioDir);
            EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));

            var specs = Specs();
            var generated = new Dictionary<SoundId, List<string>>();
            foreach (var s in specs)
            {
                var paths = new List<string>();
                for (int v = 0; v < s.variants.Length; v++)
                {
                    string path = $"{AudioDir}/{s.id}{(s.variants.Length > 1 ? "_" + (v + 1) : "")}.wav";
                    float[] data = s.variants[v](v);
                    Normalize(data, s.music ? 0.8f : 0.9f);
                    WriteWav(Path.GetFullPath(path), data);
                    paths.Add(path);
                }
                generated[s.id] = paths;
            }
            AssetDatabase.Refresh();

            foreach (var s in specs)
            foreach (var path in generated[s.id])
            {
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;
                imp.forceToMono = true;
                var settings = imp.defaultSampleSettings;
                settings.loadType = s.music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = s.music ? 0.6f : 0.8f;
                imp.defaultSampleSettings = settings;
                imp.SaveAndReimport();
            }

            var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            var old = new Dictionary<SoundId, SoundLibrary.Entry>();
            if (lib.entries != null) foreach (var e in lib.entries) if (e != null) old[e.id] = e;

            var entries = new List<SoundLibrary.Entry>();
            foreach (var s in specs)
            {
                var clips = new List<AudioClip>();
                foreach (var path in generated[s.id]) clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
                if (old.TryGetValue(s.id, out var e))
                {
                    if (IsGeneratedOnly(e.clips)) e.clips = clips.ToArray();
                    entries.Add(e);
                }
                else entries.Add(new SoundLibrary.Entry { id = s.id, clips = clips.ToArray(), volume = s.volume, pitchJitter = s.jitter, cooldown = s.cooldown });
            }
            lib.entries = entries.ToArray();
            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static bool IsGeneratedOnly(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return true;
            foreach (var c in clips)
                if (c != null && !AssetDatabase.GetAssetPath(c).StartsWith(AudioDir)) return false;
            return true;
        }

        // =====================================================================
        // Каталог звуков
        // =====================================================================
        private static List<Spec> Specs()
        {
            var list = new List<Spec>();
            void Add(SoundId id, float vol, float jitter, float cooldown, params Func<int, float[]>[] v) =>
                list.Add(new Spec { id = id, volume = vol, jitter = jitter, cooldown = cooldown, variants = v });
            void Music(SoundId id, float vol, Func<int, float[]> f) =>
                list.Add(new Spec { id = id, volume = vol, music = true, variants = new[] { f } });

            Add(SoundId.UiMove, 0.5f, 0.03f, 0.02f, _ => UiMove());
            Add(SoundId.UiConfirm, 0.55f, 0f, 0.05f, _ => UiConfirm());
            Add(SoundId.UiBack, 0.5f, 0f, 0.05f, _ => UiBack());
            Add(SoundId.TypeBlip, 0.35f, 0.04f, 0.03f, _ => TypeBlip());
            Add(SoundId.TutorialTick, 0.6f, 0f, 0.1f, _ => TutorialTick());
            Add(SoundId.Swing, 0.55f, 0.08f, 0.04f, v => Swing(v), v => Swing(v), v => Swing(v));
            Add(SoundId.Shoot, 0.45f, 0.08f, 0.04f, v => Shoot(v), v => Shoot(v));
            Add(SoundId.Fireball, 0.5f, 0.08f, 0.05f, _ => Fireball());
            Add(SoundId.Explosion, 0.7f, 0.1f, 0.06f, v => Explosion(v), v => Explosion(v));
            Add(SoundId.Hit, 0.55f, 0.12f, 0.035f, v => Hit(v), v => Hit(v), v => Hit(v));
            Add(SoundId.Crit, 0.65f, 0.06f, 0.05f, _ => Crit());
            Add(SoundId.EnemyDie, 0.6f, 0.12f, 0.05f, v => EnemyDie(v), v => EnemyDie(v));
            Add(SoundId.PlayerHurt, 0.6f, 0.08f, 0.15f, _ => PlayerHurt());
            Add(SoundId.PlayerDown, 0.75f, 0f, 0.3f, _ => PlayerDown());
            Add(SoundId.Revive, 0.7f, 0f, 0.3f, _ => Revive());
            Add(SoundId.Dash, 0.45f, 0.1f, 0.05f, _ => Dash());
            Add(SoundId.AbilityWarrior, 0.75f, 0.05f, 0.1f, _ => AbilityWarrior());
            Add(SoundId.AbilityArcher, 0.6f, 0.05f, 0.1f, _ => AbilityArcher());
            Add(SoundId.AbilityMage, 0.75f, 0.05f, 0.1f, _ => AbilityMage());
            Add(SoundId.Coin, 0.35f, 0.05f, 0.04f, v => Coin(v), v => Coin(v));
            Add(SoundId.ItemPickup, 0.55f, 0f, 0.08f, _ => ItemPickup());
            Add(SoundId.Equip, 0.6f, 0.04f, 0.1f, _ => Equip());
            Add(SoundId.ChestOpen, 0.7f, 0f, 0.2f, _ => ChestOpen());
            Add(SoundId.PortalOpen, 0.7f, 0f, 0.5f, _ => PortalOpen());
            Add(SoundId.PortalEnter, 0.7f, 0f, 0.5f, _ => PortalEnter());
            Add(SoundId.LevelUp, 0.6f, 0f, 0.2f, _ => LevelUp());
            Add(SoundId.Perk, 0.6f, 0f, 0.1f, _ => Perk());
            Add(SoundId.BossRoar, 0.85f, 0.04f, 0.6f, _ => BossRoar());
            Add(SoundId.Shatter, 0.95f, 0f, 1f, _ => Shatter());
            Add(SoundId.Fall, 0.75f, 0f, 1f, _ => Fall());
            Add(SoundId.Victory, 0.8f, 0f, 1f, _ => Victory());
            Add(SoundId.Defeat, 0.8f, 0f, 1f, _ => Defeat());

            Music(SoundId.MusicMenu, 0.55f, _ => MusicMenu());
            Music(SoundId.MusicPrologue, 0.6f, _ => MusicPrologue());
            Music(SoundId.MusicExplore, 0.5f, _ => MusicExplore());
            Music(SoundId.MusicBoss, 0.6f, _ => MusicBoss());
            Music(SoundId.Ambient, 0.35f, _ => Ambient());

            // Погода арен: зацикленные фоны и короткие звуки окружения.
            Music(SoundId.AmbMeadow, 0.5f, _ => AmbMeadow());
            Music(SoundId.AmbCave, 0.55f, _ => AmbCave());
            Music(SoundId.AmbWind, 0.3f, _ => AmbWind());
            Music(SoundId.AmbRain, 0.55f, _ => AmbRain());
            Add(SoundId.Drip, 0.35f, 0.15f, 0.2f, v => Drip(v), v => Drip(v), v => Drip(v));
            Add(SoundId.Thunder, 0.8f, 0.05f, 4f, v => Thunder(v), v => Thunder(v));
            Add(SoundId.Footstep, 0.18f, 0.15f, 0.08f, v => Footstep(v), v => Footstep(v), v => Footstep(v));
            Add(SoundId.FootSnow, 0.22f, 0.12f, 0.08f, v => FootSnow(v), v => FootSnow(v), v => FootSnow(v));
            Add(SoundId.Splash, 0.3f, 0.12f, 0.1f, v => Splash(v), v => Splash(v));
            Add(SoundId.DiceHit, 0.5f, 0.15f, 0.06f, v => DiceHit(v), v => DiceHit(v), v => DiceHit(v));

            // Живность карты (громкость по расстоянию задаёт AudioManager.PlayAtDistance).
            Add(SoundId.Baa, 0.45f, 0.1f, 0.6f, v => Bleat(v, 210f, 8f, 1000f), v => Bleat(v, 240f, 7f, 1100f), v => Bleat(v, 190f, 9f, 900f));
            Add(SoundId.GoatBleat, 0.45f, 0.1f, 0.6f, v => Bleat(v, 320f, 13f, 1500f), v => Bleat(v, 360f, 15f, 1700f));
            Add(SoundId.Cluck, 0.4f, 0.12f, 0.25f, v => Cluck(v), v => Cluck(v), v => Cluck(v));
            Add(SoundId.Chirp, 0.3f, 0.1f, 0.2f, v => Chirp(v), v => Chirp(v), v => Chirp(v));
            Add(SoundId.BatSqueak, 0.25f, 0.1f, 0.3f, v => BatSqueak(v), v => BatSqueak(v));
            Add(SoundId.Gull, 0.4f, 0.08f, 0.8f, v => Gull(v), v => Gull(v));
            Add(SoundId.BirdFlap, 0.35f, 0.1f, 0.3f, v => BirdFlap(v), v => BirdFlap(v));
            return list;
        }

        // =====================================================================
        // Эффекты
        // =====================================================================
        private static float[] UiMove()
        {
            var b = Buf(0.06f);
            Tone(b, 0f, 0.05f, _ => 900f, Wave.Tri, 0.6f, 0.002f, 0.02f);
            return b;
        }

        private static float[] UiConfirm()
        {
            var b = Buf(0.22f);
            Tone(b, 0f, 0.07f, _ => 660f, Wave.Square, 0.25f, 0.002f, 0.04f);
            Tone(b, 0.06f, 0.15f, _ => 990f, Wave.Square, 0.25f, 0.002f, 0.06f);
            return b;
        }

        private static float[] UiBack()
        {
            var b = Buf(0.2f);
            Tone(b, 0f, 0.07f, _ => 660f, Wave.Square, 0.22f, 0.002f, 0.04f);
            Tone(b, 0.06f, 0.13f, _ => 440f, Wave.Square, 0.22f, 0.002f, 0.05f);
            return b;
        }

        private static float[] TypeBlip()
        {
            var b = Buf(0.06f);
            Tone(b, 0f, 0.05f, _ => 520f, Wave.Tri, 0.6f, 0.002f, 0.025f);
            Tone(b, 0f, 0.05f, _ => 520f, Wave.Square, 0.12f, 0.002f, 0.02f);
            return b;
        }

        private static float[] TutorialTick()
        {
            var b = Buf(0.3f);
            Tone(b, 0f, 0.08f, _ => 784f, Wave.Tri, 0.5f, 0.002f, 0.05f);
            Tone(b, 0.07f, 0.22f, _ => 1175f, Wave.Tri, 0.5f, 0.002f, 0.09f);
            return b;
        }

        private static float[] Swing(int v)
        {
            var r = new System.Random(10 + v);
            var b = Buf(0.22f);
            float hi = 2400f + v * 400f, lo = 500f + v * 120f;
            Noise(b, 0f, 0.2f, 0.9f, 0.015f, 0.06f, Pass.Band, t => Mathf.Lerp(hi, lo, t / 0.2f), 0.7f, r);
            return b;
        }

        private static float[] Shoot(int v)
        {
            var r = new System.Random(20 + v);
            var b = Buf(0.18f);
            Noise(b, 0f, 0.12f, 0.6f, 0.005f, 0.04f, Pass.Band, t => Mathf.Lerp(3200f, 1500f, t / 0.12f), 0.9f, r);
            Tone(b, 0f, 0.12f, t => 190f + v * 15f, Wave.Tri, 0.45f, 0.001f, 0.05f);
            Tone(b, 0f, 0.08f, t => Mathf.Lerp(1400f, 500f, t / 0.08f), Wave.Tri, 0.2f, 0.001f, 0.03f);
            return b;
        }

        private static float[] Fireball()
        {
            var r = new System.Random(30);
            var b = Buf(0.45f);
            Noise(b, 0f, 0.42f, 0.8f, 0.06f, 0.15f, Pass.Low, t => Mathf.Lerp(500f, 1600f, t / 0.42f), 0f, r);
            Tone(b, 0f, 0.35f, t => Mathf.Lerp(240f, 110f, t / 0.35f), Wave.Sine, 0.5f, 0.02f, 0.12f);
            return b;
        }

        private static float[] Explosion(int v)
        {
            var r = new System.Random(40 + v);
            var b = Buf(1f);
            Noise(b, 0f, 0.95f, 1f, 0.004f, 0.22f, Pass.Low, t => Mathf.Lerp(2200f, 160f, Mathf.Sqrt(t / 0.95f)), 0f, r);
            Tone(b, 0f, 0.6f, t => Mathf.Lerp(115f, 34f, t / 0.6f), Wave.Sine, 1f, 0.002f, 0.18f);
            for (int i = 0; i < 14; i++)
                Noise(b, (float)r.NextDouble() * 0.5f, 0.02f, 0.25f, 0.001f, 0.006f, Pass.Band, _ => 3000f, 1f, r);
            Reverb(b, 0.18f, 0.6f, false);
            return b;
        }

        private static float[] Hit(int v)
        {
            var r = new System.Random(50 + v);
            var b = Buf(0.14f);
            Noise(b, 0f, 0.07f, 0.9f, 0.001f, 0.022f, Pass.Band, _ => 1600f + v * 350f, 0.8f, r);
            Tone(b, 0f, 0.1f, t => Mathf.Lerp(230f + v * 20f, 80f, t / 0.1f), Wave.Sine, 0.9f, 0.001f, 0.045f);
            return b;
        }

        private static float[] Crit()
        {
            var b = Hit(1);
            var r = new System.Random(55);
            var c = Buf(0.25f);
            Array.Copy(b, c, b.Length);
            Tone(c, 0f, 0.16f, t => Mathf.Lerp(1700f, 1250f, t / 0.16f), Wave.Square, 0.22f, 0.001f, 0.07f);
            Noise(c, 0f, 0.08f, 0.35f, 0.001f, 0.03f, Pass.High, _ => 5000f, 0.8f, r);
            return c;
        }

        private static float[] EnemyDie(int v)
        {
            var r = new System.Random(60 + v);
            var b = Buf(0.5f);
            for (int i = 0; i < 9; i++)
                Noise(b, (float)r.NextDouble() * 0.32f, 0.03f, 0.55f, 0.001f, 0.008f, Pass.Band, _ => 2200f + (float)r.NextDouble() * 2200f, 1.2f, r);
            Tone(b, 0f, 0.3f, t => Mathf.Lerp(320f - v * 40f, 60f, t / 0.3f), Wave.Square, 0.2f, 0.002f, 0.12f);
            Tone(b, 0f, 0.2f, t => Mathf.Lerp(140f, 50f, t / 0.2f), Wave.Sine, 0.6f, 0.002f, 0.08f);
            return b;
        }

        private static float[] PlayerHurt()
        {
            var r = new System.Random(70);
            var b = Buf(0.25f);
            Tone(b, 0f, 0.2f, t => Mathf.Lerp(280f, 140f, t / 0.2f), Wave.Saw, 0.35f, 0.003f, 0.08f);
            Noise(b, 0f, 0.1f, 0.6f, 0.001f, 0.035f, Pass.Band, _ => 1000f, 0.8f, r);
            Tone(b, 0f, 0.12f, t => Mathf.Lerp(150f, 60f, t / 0.12f), Wave.Sine, 0.7f, 0.001f, 0.05f);
            return b;
        }

        private static float[] PlayerDown()
        {
            var b = Buf(1.1f);
            Tone(b, 0f, 1f, t => Mathf.Lerp(540f, 90f, t), Wave.Tri, 0.6f, 0.01f, 0.45f);
            Tone(b, 0f, 1f, t => Mathf.Lerp(270f, 45f, t), Wave.Sine, 0.5f, 0.01f, 0.5f);
            Reverb(b, 0.25f, 0.7f, false);
            return b;
        }

        private static float[] Revive()
        {
            var b = Buf(0.8f);
            float[] notes = { 72, 76, 79, 84 };
            for (int i = 0; i < notes.Length; i++)
            {
                float f = Midi(notes[i]);
                Tone(b, i * 0.08f, 0.45f, _ => f, Wave.Tri, 0.45f, 0.003f, 0.18f);
            }
            Reverb(b, 0.3f, 0.7f, false);
            return b;
        }

        private static float[] Dash()
        {
            var r = new System.Random(80);
            var b = Buf(0.26f);
            Noise(b, 0f, 0.24f, 0.9f, 0.04f, 0.07f, Pass.Band, t => Mathf.Lerp(350f, 2800f, t / 0.24f), 1.1f, r);
            return b;
        }

        private static float[] AbilityWarrior()
        {
            var r = new System.Random(90);
            var b = Buf(0.8f);
            Noise(b, 0f, 0.2f, 0.6f, 0.03f, 0.06f, Pass.Band, t => Mathf.Lerp(400f, 2500f, t / 0.2f), 1f, r);
            Tone(b, 0.18f, 0.5f, t => Mathf.Lerp(95f, 38f, t / 0.5f), Wave.Sine, 1f, 0.002f, 0.18f);
            Noise(b, 0.18f, 0.5f, 0.8f, 0.002f, 0.12f, Pass.Low, t => Mathf.Lerp(1500f, 200f, t / 0.5f), 0f, r);
            Tone(b, 0.18f, 0.5f, _ => 620f, Wave.Sine, 0.18f, 0.001f, 0.2f);
            Tone(b, 0.18f, 0.5f, _ => 931f, Wave.Sine, 0.12f, 0.001f, 0.15f);
            Reverb(b, 0.15f, 0.6f, false);
            return b;
        }

        private static float[] AbilityArcher()
        {
            var b = Buf(0.4f);
            for (int i = 0; i < 4; i++)
            {
                var s = Shoot(i % 2);
                Mix(b, s, i * 0.045f, 0.7f);
            }
            return b;
        }

        private static float[] AbilityMage()
        {
            var r = new System.Random(100);
            var b = Buf(1f);
            Noise(b, 0f, 0.9f, 1f, 0.12f, 0.3f, Pass.Low, t => 300f + 1800f * Mathf.Sin(Mathf.Clamp01(t / 0.9f) * Mathf.PI), 0f, r);
            Tone(b, 0f, 0.6f, t => Mathf.Lerp(130f, 520f, t / 0.6f), Wave.Saw, 0.15f, 0.08f, 0.2f);
            Tone(b, 0.05f, 0.6f, t => Mathf.Lerp(90f, 40f, t / 0.6f), Wave.Sine, 0.8f, 0.01f, 0.2f);
            for (int i = 0; i < 18; i++)
                Noise(b, 0.1f + (float)r.NextDouble() * 0.6f, 0.02f, 0.3f, 0.001f, 0.006f, Pass.Band, _ => 3500f, 1.2f, r);
            Reverb(b, 0.2f, 0.65f, false);
            return b;
        }

        private static float[] Coin(int v)
        {
            var b = Buf(0.25f);
            float k = v == 0 ? 1f : 1.06f;
            Tone(b, 0f, 0.06f, _ => 988f * k, Wave.Square, 0.25f, 0.001f, 0.05f);
            Tone(b, 0.05f, 0.18f, _ => 1319f * k, Wave.Square, 0.25f, 0.001f, 0.08f);
            return b;
        }

        private static float[] ItemPickup()
        {
            var b = Buf(0.45f);
            float[] notes = { 76, 81, 88 };
            for (int i = 0; i < notes.Length; i++)
            {
                float f = Midi(notes[i]);
                Tone(b, i * 0.06f, 0.25f, _ => f, Wave.Tri, 0.5f, 0.002f, 0.1f);
            }
            Reverb(b, 0.2f, 0.6f, false);
            return b;
        }

        private static float[] Equip()
        {
            var r = new System.Random(110);
            var b = Buf(0.6f);
            Noise(b, 0f, 0.02f, 0.5f, 0.001f, 0.006f, Pass.High, _ => 4000f, 0.8f, r);
            Tone(b, 0f, 0.55f, _ => 1180f, Wave.Sine, 0.35f, 0.001f, 0.22f);
            Tone(b, 0f, 0.45f, _ => 1824f, Wave.Sine, 0.25f, 0.001f, 0.16f);
            Tone(b, 0f, 0.35f, _ => 2630f, Wave.Sine, 0.18f, 0.001f, 0.1f);
            Tone(b, 0f, 0.15f, t => Mathf.Lerp(300f, 120f, t / 0.15f), Wave.Sine, 0.5f, 0.001f, 0.05f);
            return b;
        }

        private static float[] ChestOpen()
        {
            var r = new System.Random(120);
            var b = Buf(1.1f);
            // Скрип: серия щелчков с меняющейся частотой.
            float t0 = 0f;
            while (t0 < 0.45f)
            {
                Noise(b, t0, 0.012f, 0.4f, 0.001f, 0.004f, Pass.Band, _ => 700f, 2f, r);
                t0 += Mathf.Lerp(0.012f, 0.03f, t0 / 0.45f);
            }
            Tone(b, 0f, 0.45f, t => 110f + 30f * Mathf.Sin(t * 20f), Wave.Saw, 0.08f, 0.05f, 0.2f);
            float[] notes = { 84, 88, 91, 96 };
            for (int i = 0; i < notes.Length; i++)
            {
                float f = Midi(notes[i]);
                Tone(b, 0.45f + i * 0.07f, 0.4f, _ => f, Wave.Sine, 0.3f, 0.002f, 0.15f);
            }
            Reverb(b, 0.25f, 0.7f, false);
            return b;
        }

        private static float[] PortalOpen()
        {
            var b = Buf(2f);
            float[] notes = { 69, 73, 76, 81 };
            foreach (var n in notes)
            {
                float f = Midi(n);
                Tone(b, 0f, 1.8f, t => f * (1f + 0.006f * Mathf.Sin(t * 30f)), Wave.Sine, 0.25f, 0.35f, 0.7f);
            }
            Tone(b, 0f, 0.9f, t => Mathf.Lerp(200f, 1200f, t / 0.9f), Wave.Tri, 0.12f, 0.1f, 0.4f);
            Reverb(b, 0.4f, 0.82f, false);
            return b;
        }

        private static float[] PortalEnter()
        {
            var r = new System.Random(130);
            var b = Buf(0.9f);
            Noise(b, 0f, 0.7f, 0.8f, 0.15f, 0.2f, Pass.Band, t => Mathf.Lerp(300f, 4200f, t / 0.7f), 1f, r);
            Tone(b, 0f, 0.7f, t => Mathf.Lerp(300f, 1500f, t / 0.7f), Wave.Sine, 0.3f, 0.1f, 0.25f);
            Reverb(b, 0.3f, 0.75f, false);
            return b;
        }

        private static float[] LevelUp()
        {
            var b = Buf(1.2f);
            float[] notes = { 72, 76, 79, 84 };
            for (int i = 0; i < notes.Length; i++)
            {
                float f = Midi(notes[i]);
                Tone(b, i * 0.07f, i == 3 ? 0.7f : 0.15f, _ => f, Wave.Square, 0.18f, 0.002f, i == 3 ? 0.3f : 0.07f);
                Tone(b, i * 0.07f, 0.5f, _ => f * 2f, Wave.Sine, 0.12f, 0.002f, 0.2f);
            }
            Reverb(b, 0.35f, 0.75f, false);
            return b;
        }

        private static float[] Perk()
        {
            var b = Buf(1.4f);
            foreach (var n in new float[] { 79, 83, 86 }) Bell(b, 0f, Midi(n), 0.3f, 0.5f);
            Reverb(b, 0.35f, 0.75f, false);
            return b;
        }

        private static float[] BossRoar()
        {
            var r = new System.Random(140);
            var b = Buf(1.8f);
            foreach (var f in new[] { 68f, 71.5f, 102f })
                Tone(b, 0f, 1.7f, t => f * (1f - 0.15f * t / 1.7f), Wave.Saw, 0.35f, 0.15f, 0.6f);
            for (int i = 0; i < b.Length; i++) b[i] *= 0.7f + 0.3f * Mathf.Sin(i / (float)SR * 2f * Mathf.PI * 17f);
            Noise(b, 0f, 1.6f, 0.5f, 0.1f, 0.5f, Pass.Low, _ => 380f, 0f, r);
            Filter(b, Pass.Low, _ => 1100f, 0.5f);
            Reverb(b, 0.3f, 0.8f, false);
            return b;
        }

        private static float[] Shatter()
        {
            var r = new System.Random(150);
            var b = Buf(2.4f);
            Noise(b, 0f, 0.4f, 0.9f, 0.001f, 0.08f, Pass.High, _ => 3500f, 0.7f, r);
            for (int i = 0; i < 50; i++)
            {
                float f = 1800f + (float)r.NextDouble() * 4500f;
                float at = (float)(r.NextDouble() * r.NextDouble()) * 0.9f;
                Tone(b, at, 0.3f, _ => f, Wave.Sine, 0.12f + (float)r.NextDouble() * 0.1f, 0.001f, 0.04f + (float)r.NextDouble() * 0.12f);
            }
            Tone(b, 0f, 1.2f, t => Mathf.Lerp(80f, 28f, t / 1.2f), Wave.Sine, 1f, 0.003f, 0.4f);
            Tone(b, 0.05f, 1.5f, t => Mathf.Lerp(600f, 140f, t / 1.5f), Wave.Saw, 0.12f, 0.05f, 0.5f);
            Reverb(b, 0.45f, 0.85f, false);
            return b;
        }

        private static float[] Fall()
        {
            var r = new System.Random(160);
            var b = Buf(2f);
            Tone(b, 0f, 1.8f, t => 1500f * Mathf.Pow(0.08f, t / 1.8f), Wave.Sine, 0.4f, 0.05f, 1.2f);
            Noise(b, 0f, 1.9f, 0.6f, 0.6f, 0.8f, Pass.Band, t => Mathf.Lerp(500f, 1200f, t / 1.9f), 0.6f, r);
            Reverb(b, 0.3f, 0.75f, false);
            return b;
        }

        private static float[] Victory()
        {
            var b = Buf(3f);
            float[] notes = { 72, 76, 79, 84 };
            for (int i = 0; i < notes.Length; i++)
            {
                float f = Midi(notes[i]);
                bool last = i == notes.Length - 1;
                Tone(b, i * 0.16f, last ? 2f : 0.3f, _ => f, Wave.Saw, 0.16f, 0.01f, last ? 0.9f : 0.15f);
                Tone(b, i * 0.16f, last ? 2f : 0.3f, _ => f * 1.003f, Wave.Square, 0.08f, 0.01f, last ? 0.9f : 0.15f);
            }
            foreach (var n in new float[] { 60, 64, 67 }) Tone(b, 0.48f, 2.2f, _ => Midi(n), Wave.Tri, 0.25f, 0.05f, 1f);
            Filter(b, Pass.Low, _ => 3500f, 0.6f);
            Reverb(b, 0.4f, 0.82f, false);
            return b;
        }

        private static float[] Defeat()
        {
            var b = Buf(3.4f);
            float[] notes = { 69, 65, 62, 57 };
            for (int i = 0; i < notes.Length; i++)
            {
                float f = Midi(notes[i]);
                Tone(b, i * 0.45f, i == 3 ? 1.8f : 0.6f, _ => f, Wave.Tri, 0.45f, 0.02f, i == 3 ? 0.9f : 0.3f);
            }
            Tone(b, 0f, 3.2f, _ => Midi(33), Wave.Saw, 0.12f, 0.3f, 1.5f);
            Filter(b, Pass.Low, _ => 1200f, 0.6f);
            Reverb(b, 0.4f, 0.85f, false);
            return b;
        }

        // =====================================================================
        // Музыка (бесшовные петли)
        // =====================================================================
        private class Song
        {
            public float[] buf;
            public float beat;
            public Song(float bpm, int bars) { beat = 60f / bpm; buf = Buf(bars * 4 * beat); }
            public float T(float beats) => beats * beat;
        }

        private static float[] MusicExplore()
        {
            var s = new Song(84f, 8);
            var r = new System.Random(200);
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 53, 57, 60 },
                               new[] { 50, 53, 57 }, new[] { 50, 53, 57 }, new[] { 52, 56, 59 }, new[] { 52, 56, 59 } };
            var pad = new float[s.buf.Length];
            for (int bar = 0; bar < 8; bar++)
            {
                var c = chords[bar];
                float t0 = s.T(bar * 4);
                // Бас
                ToneW(s.buf, t0, s.T(2.5f), Midi(c[0] - 12), Wave.Sine, 0.5f, 0.02f, 1.2f);
                ToneW(s.buf, t0 + s.T(2.5f), s.T(1.5f), Midi(c[0] - 12), Wave.Sine, 0.35f, 0.02f, 0.6f);
                // Подложка
                foreach (var n in c) ToneW(pad, t0, s.T(4.2f), Midi(n), Wave.Saw, 0.08f, 0.6f, 3f);
                // Арпеджио
                int[] pattern = { 0, 1, 2, 1, 0, 2, 1, 2 };
                for (int i = 0; i < 8; i++)
                {
                    if (bar % 2 == 1 && i >= 6) continue;
                    ToneW(s.buf, t0 + s.T(i * 0.5f), s.T(0.6f), Midi(c[pattern[i]] + 12), Wave.Tri, 0.12f, 0.004f, 0.22f);
                }
                // Тихая бочка и хэты
                Kick(s.buf, t0, 0.35f);
                Kick(s.buf, t0 + s.T(2), 0.25f);
                for (int i = 0; i < 4; i++) Hat(s.buf, t0 + s.T(i + 0.5f), 0.05f, r);
                if (bar % 4 == 0) BellW(s.buf, t0, Midi(c[2] + 24), 0.12f, 1.2f);
            }
            Filter(pad, Pass.Low, _ => 900f, 0.7f, true);
            Mix(s.buf, pad, 0f, 1f);
            Reverb(s.buf, 0.35f, 0.82f, true);
            return s.buf;
        }

        private static float[] MusicBoss()
        {
            var s = new Song(132f, 8);
            var r = new System.Random(210);
            int[][] chords = { new[] { 50, 53, 57 }, new[] { 46, 50, 53 }, new[] { 43, 46, 50 }, new[] { 45, 49, 52 },
                               new[] { 50, 53, 57 }, new[] { 46, 50, 53 }, new[] { 43, 46, 50 }, new[] { 45, 49, 52 } };
            var bass = new float[s.buf.Length];
            var pad = new float[s.buf.Length];
            for (int bar = 0; bar < 8; bar++)
            {
                var c = chords[bar];
                float t0 = s.T(bar * 4);
                for (int i = 0; i < 8; i++)
                    ToneW(bass, t0 + s.T(i * 0.5f), s.T(0.45f), Midi(c[0] - 12 + (i == 7 ? 12 : 0)), Wave.Saw, 0.35f, 0.003f, 0.12f);
                foreach (var n in c) ToneW(pad, t0, s.T(4.1f), Midi(n), Wave.Saw, 0.07f, 0.2f, 2f);
                // Стаккато-аккорды
                float[] stabs = { 0f, 1.5f, 3f };
                foreach (var st in stabs)
                    foreach (var n in c) ToneW(s.buf, t0 + s.T(st), s.T(0.3f), Midi(n + 12), Wave.Square, 0.05f, 0.003f, 0.08f);
                for (int i = 0; i < 4; i++)
                {
                    Kick(s.buf, t0 + s.T(i), 0.7f);
                    if (i % 2 == 1) Snare(s.buf, t0 + s.T(i), 0.45f, r);
                }
                for (int i = 0; i < 8; i++) Hat(s.buf, t0 + s.T(i * 0.5f), i % 2 == 1 ? 0.12f : 0.06f, r);
                if (bar == 3 || bar == 7) for (int i = 0; i < 4; i++) Snare(s.buf, t0 + s.T(3f + i * 0.25f), 0.25f, r);
            }
            Filter(bass, Pass.Low, _ => 700f, 0.8f, true);
            Filter(pad, Pass.Low, _ => 1400f, 0.7f, true);
            Mix(s.buf, bass, 0f, 1f);
            Mix(s.buf, pad, 0f, 1f);
            Reverb(s.buf, 0.2f, 0.75f, true);
            return s.buf;
        }

        private static float[] MusicPrologue()
        {
            var s = new Song(112f, 8);
            var r = new System.Random(220);
            int[][] chords = { new[] { 48, 52, 55 }, new[] { 43, 47, 50 }, new[] { 45, 48, 52 }, new[] { 41, 45, 48 },
                               new[] { 48, 52, 55 }, new[] { 43, 47, 50 }, new[] { 41, 45, 48 }, new[] { 43, 47, 50 } };
            var brass = new float[s.buf.Length];
            for (int bar = 0; bar < 8; bar++)
            {
                var c = chords[bar];
                float t0 = s.T(bar * 4);
                ToneW(s.buf, t0, s.T(4f), Midi(c[0] - 12), Wave.Tri, 0.4f, 0.01f, 1.5f);
                float[] rhythm = { 0f, 1.5f, 2f, 3f };
                float[] lens = { 1.4f, 0.4f, 0.9f, 0.9f };
                for (int i = 0; i < rhythm.Length; i++)
                    foreach (var n in c)
                    {
                        ToneW(brass, t0 + s.T(rhythm[i]), s.T(lens[i]), Midi(n + 12), Wave.Saw, 0.08f, 0.03f, 0.5f);
                        ToneW(brass, t0 + s.T(rhythm[i]), s.T(lens[i]), Midi(n + 12) * 1.004f, Wave.Saw, 0.05f, 0.03f, 0.5f);
                    }
                // Литавры
                Tom(s.buf, t0, 0.7f);
                Tom(s.buf, t0 + s.T(1.5f), 0.45f);
                Tom(s.buf, t0 + s.T(2f), 0.55f);
                Snare(s.buf, t0 + s.T(3f), 0.25f, r);
                if (bar % 2 == 1) for (int i = 0; i < 4; i++) Snare(s.buf, t0 + s.T(3.5f + i * 0.125f), 0.15f, r);
                // Мелодия
                int[] mel = { c[2] + 12, c[1] + 12, c[2] + 12, c[0] + 24 };
                for (int i = 0; i < 4; i++)
                    ToneW(s.buf, t0 + s.T(i), s.T(0.9f), Midi(mel[(i + bar) % 4]), Wave.Square, 0.05f, 0.01f, 0.35f);
            }
            Filter(brass, Pass.Low, _ => 1800f, 0.6f, true);
            Mix(s.buf, brass, 0f, 1f);
            Reverb(s.buf, 0.3f, 0.8f, true);
            return s.buf;
        }

        private static float[] MusicMenu()
        {
            var s = new Song(66f, 8);
            int[][] chords = { new[] { 57, 60, 64 }, new[] { 52, 55, 59 }, new[] { 53, 57, 60 }, new[] { 52, 55, 59 },
                               new[] { 57, 60, 64 }, new[] { 50, 53, 57 }, new[] { 53, 57, 60 }, new[] { 52, 56, 59 } };
            var pad = new float[s.buf.Length];
            int[] melody = { 76, 72, 71, 72, 76, 77, 76, 75 };
            for (int bar = 0; bar < 8; bar++)
            {
                var c = chords[bar];
                float t0 = s.T(bar * 4);
                foreach (var n in c) ToneW(pad, t0, s.T(4.3f), Midi(n), Wave.Saw, 0.09f, 1.2f, 4f);
                ToneW(s.buf, t0, s.T(4f), Midi(c[0] - 24), Wave.Sine, 0.4f, 0.4f, 3f);
                BellW(s.buf, t0 + s.T(bar % 2 == 0 ? 0f : 1f), Midi(melody[bar]), 0.16f, 2f);
                if (bar % 2 == 1) BellW(s.buf, t0 + s.T(2.5f), Midi(melody[bar] - 5), 0.1f, 1.5f);
            }
            Filter(pad, Pass.Low, _ => 700f, 0.7f, true);
            Mix(s.buf, pad, 0f, 1f);
            Reverb(s.buf, 0.45f, 0.86f, true);
            return s.buf;
        }

        private static float[] Ambient()
        {
            const float len = 24f;
            var b = Buf(len);
            var r = new System.Random(230);
            float w = 2f * Mathf.PI / len;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float a1 = 0.6f + 0.4f * Mathf.Sin(w * 2f * t);
                float a2 = 0.5f + 0.5f * Mathf.Sin(w * 3f * t + 1f);
                b[i] += Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.25f * a1 + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.12f * a2;
            }
            var wind = BrownBed(len, 231, t => 320f + 120f * Gust(w, t), 0.7f);
            float wmax = 0.0001f;
            foreach (var x in wind) wmax = Mathf.Max(wmax, Mathf.Abs(x));
            for (int i = 0; i < wind.Length; i++) wind[i] *= (0.3f + 0.7f * Gust(w, i / (float)SR)) / wmax;
            Mix(b, wind, 0f, 0.18f);
            for (int i = 0; i < 7; i++)
            {
                float at = (float)r.NextDouble() * len;
                float f = 1300f + (float)r.NextDouble() * 900f;
                ToneW(b, at, 0.25f, f, Wave.Sine, 0.1f, 0.001f, 0.06f, -0.6f);
            }
            Reverb(b, 0.5f, 0.86f, true);
            return b;
        }

        // =====================================================================
        // Погода арен
        // =====================================================================
        /// <summary>Шумовая подложка длиной len, бесшовная: фильтр с заворотом, модуляции — целым числом периодов.</summary>
        private static float[] Bed(float len, int seed, Pass pass, Func<float, float> cutoff, float q, float amp)
        {
            var b = Buf(len);
            var r = new System.Random(seed);
            for (int i = 0; i < b.Length; i++) b[i] = Rand(r) * amp;
            Filter(b, pass, cutoff, q, true);
            return b;
        }

        private static float[] AmbMeadow()
        {
            const float len = 20f;
            float w = 2f * Mathf.PI / len;
            var b = Bed(len, 301, Pass.Band, t => 380f + 120f * Mathf.Sin(w * 2f * t), 0.6f, 0.35f); // лёгкий ветерок
            for (int i = 0; i < b.Length; i++) b[i] *= 0.6f + 0.4f * Mathf.Sin(w * 3f * (i / (float)SR));
            var r = new System.Random(302);
            // Птицы: короткие трели с переливом.
            for (int k = 0; k < 14; k++)
            {
                float at = 0.5f + (float)r.NextDouble() * (len - 3f);
                float f = 2600f + (float)r.NextDouble() * 1800f;
                int notes = 2 + r.Next(5);
                for (int n = 0; n < notes; n++)
                {
                    float nf = f * (1f + (float)(r.NextDouble() - 0.5) * 0.25f);
                    ToneW(b, at + n * 0.09f, 0.08f, nf, Wave.Sine, 0.12f, 0.005f, 0.04f, (float)(r.NextDouble() - 0.3) * 0.5f);
                }
            }
            // Кузнечики: пачки высоких щелчков.
            for (int k = 0; k < 8; k++)
            {
                float at = (float)r.NextDouble() * (len - 2f);
                for (int n = 0; n < 18; n++) Noise(b, at + n * 0.035f, 0.012f, 0.06f, 0.001f, 0.006f, Pass.High, _ => 6500f, 1f, r);
            }
            Reverb(b, 0.25f, 0.7f, true);
            return b;
        }

        private static float[] AmbCave()
        {
            const float len = 24f;
            float w = 2f * Mathf.PI / len;
            var b = Bed(len, 311, Pass.Low, t => 140f + 40f * Mathf.Sin(w * 2f * t), 0.7f, 0.9f); // гул
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                b[i] += Mathf.Sin(2f * Mathf.PI * 41f * t) * 0.12f * (0.6f + 0.4f * Mathf.Sin(w * 3f * t));
            }
            var r = new System.Random(312);
            for (int k = 0; k < 9; k++)
            {
                float at = (float)r.NextDouble() * (len - 2f);
                ToneW(b, at, 0.07f, 900f + (float)r.NextDouble() * 700f, Wave.Sine, 0.22f, 0.001f, 0.03f, 0.8f);
            }
            Reverb(b, 0.65f, 0.92f, true);
            return b;
        }

        // Ветер: «коричневый» шум (низы, без шипения) под мягким lowpass, медленные порывы и тихий узкий свист на пиках.
        // Раньше был белый шум через почти открытый bandpass — звучал как помехи.
        private static float[] AmbWind()
        {
            const float len = 24f;
            float w = 2f * Mathf.PI / len;
            var b = BrownBed(len, 321, t => 380f + 160f * Gust(w, t), 0.7f);
            var r = new System.Random(322);
            // Свист: узкий резонанс (q 12), частота плывёт за порывом, слышен только на пиках.
            var whistle = new float[b.Length];
            for (int i = 0; i < whistle.Length; i++) whistle[i] = Rand(r);
            Filter(whistle, Pass.Band, t => 620f + 220f * Gust(w, t), 12f, true);
            // Шорох: белый шум, дважды через lowpass ~900 Гц (−24 дБ/окт) — «шшш» порыва без верхнего шипения.
            var whoosh = new float[b.Length];
            for (int i = 0; i < whoosh.Length; i++) whoosh[i] = Rand(r);
            Filter(whoosh, Pass.Low, t => 650f + 450f * Gust(w, t), 0.7f, true);
            Filter(whoosh, Pass.Low, t => 900f, 0.7f, true);
            float bm = Peak(b), wm = Peak(whoosh), sm = Peak(whistle);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float g = Gust(w, t);
                b[i] = b[i] / bm * (0.3f + 0.7f * g) + whoosh[i] / wm * 0.6f * g * g + whistle[i] / sm * 0.04f * g * g * g;
            }
            Reverb(b, 0.12f, 0.6f, true);
            return b;
        }

        private static float Peak(float[] b)
        {
            float m = 0.0001f;
            foreach (var x in b) m = Mathf.Max(m, Mathf.Abs(x));
            return m;
        }

        /// <summary>Сила порыва 0..1: плавные «вдохи» 4–8 с, бесшовно на длине петли (целые периоды).</summary>
        private static float Gust(float w, float t)
        {
            float g = 0.5f + 0.28f * Mathf.Sin(w * 3f * t) + 0.16f * Mathf.Sin(w * 5f * t + 1.3f) + 0.06f * Mathf.Sin(w * 11f * t + 0.4f);
            g = Mathf.Clamp01(g);
            return g * g * (3f - 2f * g);
        }

        /// <summary>Бесшовный «коричневый» шум (интеграл белого с утечкой) под lowpass — мягкий гул без верхов.</summary>
        private static float[] BrownBed(float len, int seed, Func<float, float> cutoff, float q)
        {
            var b = Buf(len);
            var r = new System.Random(seed);
            float acc = 0f;
            for (int p = 0; p < 2; p++)               // второй проход — чтобы конец петли совпал с началом
            for (int i = 0; i < b.Length; i++)
            {
                acc = acc * 0.996f + Rand(r) * 0.06f;
                if (p == 1) b[i] = acc;
            }
            Filter(b, Pass.Low, cutoff, q, true);
            Filter(b, Pass.High, _ => 90f, 0.7f, true);   // инфрабас не слышен, но съедает громкость
            float mean = 0f;
            foreach (var x in b) mean += x;
            mean /= b.Length;
            for (int i = 0; i < b.Length; i++) b[i] -= mean;
            return b;
        }

        private static float[] AmbRain()
        {
            const float len = 16f;
            var b = Bed(len, 331, Pass.High, _ => 1800f, 0.7f, 0.6f);
            var body = Bed(len, 332, Pass.Low, _ => 900f, 0.7f, 0.5f);
            Mix(b, body, 0f, 0.7f);
            var r = new System.Random(333);
            for (int k = 0; k < 260; k++)
                Noise(b, (float)r.NextDouble() * (len - 0.05f), 0.02f, 0.15f + (float)r.NextDouble() * 0.2f, 0.001f, 0.008f, Pass.Band,
                    _ => 2500f + (float)r.NextDouble() * 3000f, 1.2f, r);
            Reverb(b, 0.2f, 0.6f, true);
            return b;
        }

        private static float[] Drip(int v)
        {
            var b = Buf(1.2f);
            ToneW(b, 0f, 0.08f, 1000f + v * 260f, Wave.Sine, 0.6f, 0.001f, 0.035f, 0.9f);
            Reverb(b, 0.6f, 0.9f, false);
            return b;
        }

        private static float[] Thunder(int v)
        {
            var b = Buf(4f);
            var r = new System.Random(340 + v);
            Noise(b, 0f, 0.25f, 0.9f, 0.005f, 0.15f, Pass.Low, _ => 1800f, 0.7f, r);
            Noise(b, 0.05f, 3.8f, 1f, 0.2f, 1.2f, Pass.Low, t => Mathf.Lerp(420f, 90f, Mathf.Clamp01(t / 3f)), 0.8f, r);
            for (int k = 0; k < 6; k++) Noise(b, 0.3f + (float)r.NextDouble() * 1.8f, 0.5f, 0.5f, 0.05f, 0.3f, Pass.Low, _ => 200f, 0.8f, r);
            Reverb(b, 0.4f, 0.9f, false);
            return b;
        }

        private static float[] Footstep(int v)
        {
            var b = Buf(0.15f);
            var r = new System.Random(350 + v);
            Noise(b, 0f, 0.1f, 1f, 0.002f, 0.025f, Pass.Low, _ => 500f + v * 120f, 0.8f, r);
            Noise(b, 0f, 0.05f, 0.3f, 0.001f, 0.01f, Pass.Band, _ => 2400f, 1f, r);
            return b;
        }

        private static float[] FootSnow(int v)
        {
            var b = Buf(0.22f);
            var r = new System.Random(360 + v);
            for (int k = 0; k < 14; k++)
                Noise(b, k * 0.011f + (float)r.NextDouble() * 0.006f, 0.02f, 0.6f, 0.001f, 0.008f, Pass.Band, _ => 1800f + (float)r.NextDouble() * 1600f, 1.4f, r);
            Noise(b, 0f, 0.15f, 0.5f, 0.005f, 0.05f, Pass.Low, _ => 400f, 0.8f, r);
            return b;
        }

        private static float[] Splash(int v)
        {
            var b = Buf(0.5f);
            var r = new System.Random(370 + v);
            Noise(b, 0f, 0.4f, 1f, 0.004f, 0.12f, Pass.Band, t => Mathf.Lerp(2200f, 900f, t / 0.4f), 0.9f, r);
            for (int k = 0; k < 5; k++) ToneW(b, 0.02f + (float)r.NextDouble() * 0.2f, 0.05f, 1200f + (float)r.NextDouble() * 900f, Wave.Sine, 0.15f, 0.001f, 0.02f, 0.6f);
            return b;
        }

        private static float[] DiceHit(int v)
        {
            var b = Buf(0.25f);
            var r = new System.Random(380 + v);
            Noise(b, 0f, 0.06f, 0.8f, 0.0005f, 0.012f, Pass.Band, _ => 1800f + v * 500f, 1.5f, r);
            ToneW(b, 0f, 0.12f, 900f + v * 230f, Wave.Tri, 0.35f, 0.0005f, 0.03f);
            ToneW(b, 0f, 0.12f, 1530f + v * 310f, Wave.Sine, 0.2f, 0.0005f, 0.02f);
            return b;
        }

        // =====================================================================
        // Живность
        // =====================================================================
        /// <summary>Блеяние: пилообразный тон с дрожью (tremolo) через полосовой фильтр — «бе-е-е».</summary>
        private static float[] Bleat(int v, float f, float tremolo, float formant)
        {
            var b = Buf(0.9f);
            float dur = 0.55f + v * 0.08f;
            Tone(b, 0f, dur, t => f * (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 5f * t) - 0.08f * t), Wave.Saw, 0.7f, 0.04f, 0.6f);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                b[i] *= 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * tremolo * t);
            }
            var dry = (float[])b.Clone();
            Filter(b, Pass.Band, _ => formant, 1.1f);
            Mix(b, dry, 0f, 0.15f);
            Reverb(b, 0.15f, 0.5f, false);
            return b;
        }

        private static float[] Cluck(int v)
        {
            var b = Buf(0.6f);
            int n = 2 + v % 2;
            for (int k = 0; k < n; k++)
            {
                float at = k * (0.11f + v * 0.02f);
                float f = 560f + v * 40f + (k == n - 1 && v == 2 ? 240f : 0f);
                Tone(b, at, 0.07f, t => f * (1f - 2.5f * t), Wave.Square, 0.5f, 0.003f, 0.03f);
            }
            Filter(b, Pass.Band, _ => 1300f, 0.9f);
            return b;
        }

        private static float[] Chirp(int v)
        {
            var b = Buf(0.5f);
            int n = 2 + v;
            float f0 = 3000f + v * 400f;
            for (int k = 0; k < n; k++)
            {
                float at = k * 0.075f;
                float f = f0 * (1f + 0.08f * (k % 2));
                Tone(b, at, 0.055f, t => f * (1f + 6f * t), Wave.Sine, 0.4f, 0.003f, 0.03f);
            }
            Reverb(b, 0.12f, 0.4f, false);
            return b;
        }

        private static float[] BatSqueak(int v)
        {
            var b = Buf(0.35f);
            for (int k = 0; k < 3; k++)
                Tone(b, k * 0.07f, 0.03f, t => (6400f + v * 700f) * (1f - 8f * t), Wave.Sine, 0.35f, 0.002f, 0.015f);
            Reverb(b, 0.4f, 0.8f, false);
            return b;
        }

        /// <summary>Чайка: протяжное «кии-оу» с падением высоты и пара коротких «ха».</summary>
        private static float[] Gull(int v)
        {
            var b = Buf(1.1f);
            Tone(b, 0f, 0.42f, t => Mathf.Lerp(1500f + v * 120f, 950f, t / 0.42f), Wave.Saw, 0.5f, 0.02f, 0.3f);
            for (int k = 0; k < 2 + v; k++)
                Tone(b, 0.5f + k * 0.14f, 0.09f, t => 1250f - 900f * t, Wave.Saw, 0.35f, 0.005f, 0.05f);
            Filter(b, Pass.Band, _ => 1800f, 0.7f);
            Reverb(b, 0.25f, 0.7f, false);
            return b;
        }

        private static float[] BirdFlap(int v)
        {
            var b = Buf(0.5f);
            var r = new System.Random(390 + v);
            for (int k = 0; k < 4 + v; k++)
                Noise(b, k * 0.065f, 0.05f, 0.8f - k * 0.1f, 0.004f, 0.02f, Pass.Band, _ => 700f + (float)r.NextDouble() * 300f, 0.8f, r);
            return b;
        }

        // =====================================================================
        // Синтез
        // =====================================================================
        private static float[] Buf(float sec) => new float[Mathf.CeilToInt(sec * SR)];
        private static float Midi(float m) => 440f * Mathf.Pow(2f, (m - 69f) / 12f);
        private static float Rand(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        private static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / Mathf.Max(0.0001f, decay));

        private static float Osc(Wave w, double phase)
        {
            float f = (float)(phase - Math.Floor(phase));
            switch (w)
            {
                case Wave.Square: return f < 0.5f ? 1f : -1f;
                case Wave.Saw: return 2f * f - 1f;
                case Wave.Tri: return 4f * Mathf.Abs(f - 0.5f) - 1f;
                default: return Mathf.Sin(2f * Mathf.PI * f);
            }
        }

        /// <summary>Тон с огибающей. glideFrom — множитель частоты в начале (для «капель»), 0 — без глайда.</summary>
        private static void Tone(float[] b, float start, float dur, Func<float, float> freq, Wave w, float amp, float attack, float decay, bool wrap = false)
        {
            int s0 = Mathf.RoundToInt(start * SR), n = Mathf.RoundToInt(dur * SR);
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                int idx = s0 + i;
                if (wrap) idx %= b.Length;
                else if (idx >= b.Length) break;
                float t = i / (float)SR;
                ph += freq(t) / SR;
                float tail = Mathf.Clamp01((dur - t) / 0.006f);
                b[idx] += Osc(w, ph) * amp * Env(t, attack, decay) * tail;
            }
        }

        private static void ToneW(float[] b, float start, float dur, float f, Wave w, float amp, float attack, float decay, float glide = 0f)
        {
            if (glide != 0f) Tone(b, start, dur, t => f * (1f + glide * Mathf.Min(1f, t / dur)), w, amp, attack, decay, true);
            else Tone(b, start, dur, _ => f, w, amp, attack, decay, true);
        }

        private static void Bell(float[] b, float start, float f, float amp, float decay)
        {
            Tone(b, start, decay * 4f, _ => f, Wave.Sine, amp, 0.002f, decay);
            Tone(b, start, decay * 3f, _ => f * 2.76f, Wave.Sine, amp * 0.35f, 0.002f, decay * 0.5f);
            Tone(b, start, decay * 2f, _ => f * 5.4f, Wave.Sine, amp * 0.15f, 0.002f, decay * 0.25f);
        }

        private static void BellW(float[] b, float start, float f, float amp, float decay)
        {
            Tone(b, start, decay * 4f, _ => f, Wave.Sine, amp, 0.002f, decay, true);
            Tone(b, start, decay * 3f, _ => f * 2.76f, Wave.Sine, amp * 0.3f, 0.002f, decay * 0.5f, true);
        }

        private static void Kick(float[] b, float start, float amp)
        {
            Tone(b, start, 0.3f, t => 45f + 90f * Mathf.Exp(-t * 30f), Wave.Sine, amp, 0.001f, 0.12f, true);
        }

        private static void Tom(float[] b, float start, float amp)
        {
            Tone(b, start, 0.6f, t => 70f + 50f * Mathf.Exp(-t * 12f), Wave.Sine, amp, 0.002f, 0.25f, true);
        }

        private static void Snare(float[] b, float start, float amp, System.Random r)
        {
            Noise(b, start, 0.2f, amp, 0.001f, 0.06f, Pass.Band, _ => 1900f, 0.6f, r, true);
            Tone(b, start, 0.1f, _ => 190f, Wave.Sine, amp * 0.6f, 0.001f, 0.04f, true);
        }

        private static void Hat(float[] b, float start, float amp, System.Random r)
        {
            Noise(b, start, 0.05f, amp, 0.001f, 0.015f, Pass.High, _ => 6000f, 0.7f, r, true);
        }

        /// <summary>Фильтрованный шум (фильтр Чемберлина, частота может меняться во времени).</summary>
        private static void Noise(float[] b, float start, float dur, float amp, float attack, float decay, Pass pass,
            Func<float, float> cutoff, float q, System.Random r, bool wrap = false)
        {
            int s0 = Mathf.RoundToInt(start * SR), n = Mathf.RoundToInt(dur * SR);
            float low = 0f, band = 0f, damp = Mathf.Clamp(q <= 0f ? 1.2f : 1f / q, 0.1f, 1.9f);
            for (int i = 0; i < n; i++)
            {
                int idx = s0 + i;
                if (wrap) idx %= b.Length;
                else if (idx >= b.Length) break;
                float t = i / (float)SR;
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff(t), SR / 6.5f) / SR);
                float x = Rand(r);
                low += f * band;
                float high = x - low - damp * band;
                band += f * high;
                float y = pass == Pass.Low ? low : pass == Pass.Band ? band : high;
                float tail = Mathf.Clamp01((dur - t) / 0.006f);
                b[idx] += y * amp * Env(t, attack, decay) * tail;
            }
        }

        /// <summary>Фильтр всего буфера. loop — прогон дважды, чтобы петля была бесшовной.</summary>
        private static void Filter(float[] b, Pass pass, Func<float, float> cutoff, float q, bool loop = false)
        {
            float low = 0f, band = 0f, damp = Mathf.Clamp(1f / Mathf.Max(0.05f, q), 0.1f, 1.9f);
            int passes = loop ? 2 : 1;
            var src = (float[])b.Clone();
            for (int p = 0; p < passes; p++)
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff(t), SR / 6.5f) / SR);
                low += f * band;
                float high = src[i] - low - damp * band;
                band += f * high;
                if (p == passes - 1) b[i] = pass == Pass.Low ? low : pass == Pass.Band ? band : high;
            }
        }

        /// <summary>Простой ревербератор: 4 гребенчатых фильтра с затуханием + 2 all-pass.</summary>
        private static void Reverb(float[] b, float mix, float room, bool loop)
        {
            int[] combs = { 1557, 1617, 1491, 1422 };
            int[] alls = { 556, 441 };
            var wet = new float[b.Length];
            int passes = loop ? 2 : 1;
            foreach (int d in combs)
            {
                var line = new float[d];
                int pos = 0;
                float store = 0f;
                for (int p = 0; p < passes; p++)
                for (int i = 0; i < b.Length; i++)
                {
                    float y = line[pos];
                    store = y * 0.75f + store * 0.25f;
                    line[pos] = b[i] + store * room;
                    pos = (pos + 1) % d;
                    if (p == passes - 1) wet[i] += y * 0.25f;
                }
            }
            foreach (int d in alls)
            {
                var line = new float[d];
                int pos = 0;
                for (int p = 0; p < passes; p++)
                for (int i = 0; i < wet.Length; i++)
                {
                    float buf = line[pos];
                    float input = wet[i];
                    float y = -input + buf;
                    line[pos] = input + buf * 0.5f;
                    pos = (pos + 1) % d;
                    if (p == passes - 1) wet[i] = y;
                }
            }
            for (int i = 0; i < b.Length; i++) b[i] = b[i] * (1f - mix * 0.5f) + wet[i] * mix;
        }

        private static void Mix(float[] dst, float[] src, float start, float gain)
        {
            int s0 = Mathf.RoundToInt(start * SR);
            for (int i = 0; i < src.Length; i++)
            {
                int idx = s0 + i;
                if (idx >= dst.Length) break;
                dst[idx] += src[i] * gain;
            }
        }

        private static void Normalize(float[] b, float peak)
        {
            float max = 0.0001f;
            foreach (var x in b) max = Mathf.Max(max, Mathf.Abs(x));
            float k = peak / max;
            for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Tanh(b[i] * k * 1.1f) / (float)Math.Tanh(1.1f);
        }

        private static void WriteWav(string path, float[] data)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(SR);
                w.Write(SR * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(bytes);
                foreach (var x in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(x * 32767f), -32768, 32767));
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
