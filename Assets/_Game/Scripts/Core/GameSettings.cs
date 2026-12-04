using UnityEngine;

namespace DungeonJam
{
    // Настройки игрока (меню на чердаке): громкость, экран, тряска камеры. Хранятся в PlayerPrefs, не в сейве игры —
    // «Новая игра» их не сбрасывает.
    public static class GameSettings
    {
        private const string KMaster = "set.master", KMusic = "set.music", KSfx = "set.sfx";
        private const string KFull = "set.fullscreen", KResW = "set.resW", KResH = "set.resH", KShake = "set.shake";

        public static bool ScreenShake { get; private set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Load()
        {
            AudioManager.MasterVolume = PlayerPrefs.GetFloat(KMaster, 1f);
            AudioManager.MusicVolume = PlayerPrefs.GetFloat(KMusic, 0.55f);
            AudioManager.SfxVolume = PlayerPrefs.GetFloat(KSfx, 1f);
            ScreenShake = PlayerPrefs.GetInt(KShake, 1) == 1;
            if (Application.isEditor) return; // в редакторе окно Game не трогаем
            bool full = PlayerPrefs.GetInt(KFull, Screen.fullScreen ? 1 : 0) == 1;
            int w = PlayerPrefs.GetInt(KResW, 0), h = PlayerPrefs.GetInt(KResH, 0);
            if (w > 0 && h > 0) Screen.SetResolution(w, h, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            else Screen.fullScreen = full;
        }

        public static float Master { get => AudioManager.MasterVolume; set { AudioManager.MasterVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KMaster, AudioManager.MasterVolume); } }
        public static float Music { get => AudioManager.MusicVolume; set { AudioManager.MusicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KMusic, AudioManager.MusicVolume); } }
        public static float Sfx { get => AudioManager.SfxVolume; set { AudioManager.SfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KSfx, AudioManager.SfxVolume); } }

        public static void SetShake(bool on)
        {
            ScreenShake = on;
            PlayerPrefs.SetInt(KShake, on ? 1 : 0);
        }

        public static bool Fullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

        public static void SetFullscreen(bool on)
        {
            PlayerPrefs.SetInt(KFull, on ? 1 : 0);
            Screen.fullScreenMode = on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        /// <summary>Разрешения экрана без повторов по частоте, от меньшего к большему.</summary>
        public static Vector2Int[] Resolutions()
        {
            var list = new System.Collections.Generic.List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 800 && !list.Contains(v)) list.Add(v);
            }
            if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
            return list.ToArray();
        }

        public static Vector2Int CurrentResolution => new Vector2Int(Screen.width, Screen.height);

        public static void SetResolution(Vector2Int r)
        {
            PlayerPrefs.SetInt(KResW, r.x);
            PlayerPrefs.SetInt(KResH, r.y);
            Screen.SetResolution(r.x, r.y, Screen.fullScreenMode);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
