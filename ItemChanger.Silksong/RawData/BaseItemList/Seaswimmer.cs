using ItemChanger.Items;
using ItemChanger.Silksong.Items;
using ItemChanger.Silksong.Serialization;

namespace ItemChanger.Silksong.RawData;

internal static partial class BaseItemList
{
    // upgrades
    public static Item Bright_Shells => ItemChangerSavedItem.Create(
        name: ItemNames.Bright_Shells,
        id: "Sub Hanging Shells",
        type: BaseGameSavedItem.ItemType.CollectableItem);
    public static Item Scourer_s_Flag => ItemChangerSavedItem.Create(
        name: ItemNames.Scourer_s_Flag,
        id: "Hornet House Flag",
        type: BaseGameSavedItem.ItemType.CollectableItem);
}