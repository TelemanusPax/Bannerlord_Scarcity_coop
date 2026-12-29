namespace ScarcityAndSteel.Core.Settings
{
    // The Merchant's Guild: a store at the training field's place that never runs out of gear.
    public static partial class K
    {
        public const string Guild = "guild.enabled";
        public const string GuildPrice = "guild.price";
        public const string GuildSellPrice = "guild.sell_price";
        public const string GuildMounts = "guild.mounts";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterGuild()
        {
            const string a = AreaNames.Guild;
            Bool(a, K.Guild, true, "Merchant's Guild",
                "The training field of the campaign's start is a Merchant's Guild: a store with every weapon, armour and piece of " +
                "clothing of every culture, as many as you like. In sandbox and co-op campaigns, which have no training field, the " +
                "Guild stands at the same place on the map. Off = the store is closed. Not in Middle-earth.");
            Float(a, K.GuildPrice, 100, 10, 1000, "Guild prices (%)",
                "What the Guild asks, as a share of an item's standard value. 100 = the standard price, whatever the towns ask today.");
            Float(a, K.GuildSellPrice, 25, 0, 100, "Guild buys at (%)",
                "What the Guild pays for your goods, as a share of their standard value. It takes them only against what you buy at the same time and never hands out coin.");
            Bool(a, K.GuildMounts, true, "Guild sells mounts and harness",
                "Horses, camels and their armour are in the store, too, noble breeds included.");
        }
    }
}
