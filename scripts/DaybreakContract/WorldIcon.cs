// Only used by CI. Daybreak 2.4.1 provides the actual UI at runtime.
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Daybreak.Common.Features.InfoIcons;

public abstract class InfoIcon : ModTexturedType
{
    public abstract LocalizedText Description { get; }
    public abstract float Priority { get; }
    public sealed override void SetupContent() => throw new System.NotSupportedException();
}

public abstract class WorldIcon : InfoIcon
{
    protected sealed override void Register() => throw new System.NotSupportedException();
    public abstract bool IsVisible(WorldFileData worldFile);
}
