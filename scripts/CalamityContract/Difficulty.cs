// Compile-time surface for clean CI builds without a Workshop library.
// The mod loads Calamity 2.2.4's implementation through its existing weak reference.
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.Localization;
using Terraria.ModLoader;
using System.Collections.Generic;

namespace CalamityMod.Systems
{
    public abstract class DifficultyMode : ModType
    {
        public enum FTWDisplayMode { Always, OnlyForTheWorthy, NotForTheWorthy }
        public virtual FTWDisplayMode GetForTheWorthyDisplay => default;
        public abstract bool Enabled { get; set; }
        public abstract Asset<Texture2D> Texture { get; }
        public abstract Asset<Texture2D> TextureDisabled { get; }
        public abstract Asset<Texture2D> OutlineTexture { get; }
        public abstract SoundStyle ActivationSound { get; }
        public abstract int BackBoneGameModeID { get; }
        public abstract float DifficultyScale { get; }
        public new abstract LocalizedText Name { get; }
        public abstract Color ChatTextColor { get; }
        public abstract LocalizedText ShortDescription { get; }
        public abstract LocalizedText ExpandedDescription { get; }
        public abstract bool IsBasedOn(DifficultyMode mode);
        protected sealed override void Register() => throw new System.NotSupportedException();
    }

    public class DifficultyModeSystem
    {
        public static List<DifficultyMode> Difficulties = null!;
        public static DifficultyMode GetCurrentDifficulty => throw new System.NotSupportedException();
        public static void CalculateDifficultyData() => throw new System.NotSupportedException();
        public static void AlignJourneyDifficultySlider() => throw new System.NotSupportedException();
    }
}

namespace CalamityMod.World
{
    public class CalamityWorld
    {
        public static bool revenge, death;
    }
}

namespace CalamityMod.UI.ModeIndicator
{
    public class ModeIndicatorUI
    {
        public static void SwitchToDifficulty(CalamityMod.Systems.DifficultyMode mode, bool broadcast)
            => throw new System.NotSupportedException();
        public static void GetLockStatus(out LocalizedText text, out bool locked)
            => throw new System.NotSupportedException();
    }
}
