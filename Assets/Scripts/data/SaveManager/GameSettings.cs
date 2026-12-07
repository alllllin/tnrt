using System;

namespace Data.SaveManager
{
    [Serializable]
    public struct GameSettings
    {
        public float musicVolume;
        public float sfxVolume;
        public bool isFullScreen;
        public static readonly GameSettings Default = new GameSettings
        {
            musicVolume = 1.0f,
            sfxVolume = 1.0f,
            isFullScreen = true,
        };
    }
}