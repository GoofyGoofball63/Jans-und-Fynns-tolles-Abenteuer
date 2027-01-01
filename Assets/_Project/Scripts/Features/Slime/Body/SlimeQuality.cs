namespace Slimes
{
    public enum SlimeQuality
    {
        High = 0,
        Medium = 1,
        Low = 2,

        /// <summary>Far away, only a few pixels large.</summary>
        Minimal = 3
    }

    public enum SlimeQualityMode
    {
        /// <summary>By distance to the camera.</summary>
        Automatic = 0,

        /// <summary>Full detail reaches much further, but distant slimes still use simpler models.</summary>
        High = 1,
        Medium = 2,
        Low = 3
    }
}
