using ItemChanger.Silksong.Serialization;

namespace ItemChanger.Silksong.RawData;

internal static partial class BaseAtlasSprites
{
    public static AtlasSprite Lava_Lure => new()
    {
        BundleName = "atlases_assets_assets/sprites/_atlases/inventory_patch.spriteatlas",
        SpriteName = "T_cast_reel_lure_lava"
    };

    public static AtlasSprite Lifeblood_Lure => new()
    {
        BundleName = "atlases_assets_assets/sprites/_atlases/inventory_patch.spriteatlas",
        SpriteName = "T_cast_reel_lure_locket"
    };
}
