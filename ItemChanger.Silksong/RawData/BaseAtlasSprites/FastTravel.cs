using ItemChanger.Silksong.Serialization;

namespace ItemChanger.Silksong.RawData;

internal static partial class BaseAtlasSprites
{
    public static AtlasSprite Bellway => new()
    {
        BundleName = "atlases_assets_assets/sprites/_atlases/hornet_map.spriteatlas",
        SpriteName = "pin_stag_station"
    };

    public static AtlasSprite Seaswimmer => new()
    {
        BundleName = "atlases_assets_assets/sprites/_atlases/achievement_icons_hornet_patch.spriteatlas",
        SpriteName = "achievement_patch__0002_seaswimmer"
    };

    public static AtlasSprite Ventrica => new()
    {
        BundleName = "atlases_assets_assets/sprites/_atlases/hornet_map.spriteatlas",
        SpriteName = "pin_tube_station"
    };
}
