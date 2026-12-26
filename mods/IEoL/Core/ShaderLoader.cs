using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace IEoL.Core;

internal static class ShaderLoader
{
    internal static Asset<Effect>? Request(string asset) =>
        Main.dedServ || GraphicsCapabilities.Read().SpriteBatch || !ModContent.HasAsset(asset)
            ? null : ModContent.Request<Effect>(asset, AssetRequestMode.ImmediateLoad);
}
