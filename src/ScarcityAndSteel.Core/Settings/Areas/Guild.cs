namespace ScarcityAndSteel.Core.Settings
{
    // The Merchant's Guild: a store at the training field's place that never runs out of gear.
    public static partial class K
    {
        public const string Guild = "guild.enabled";
        public const string GuildPrice = "guild.price";
        public const string GuildSellPrice = "guild.sell_price";
        public const string GuildMounts = "guild.mounts";
        public const string GuildTravels = "guild.travels";
        public const string GuildRestDays = "guild.rest_days";
        public const string GuildSpeed = "guild.speed";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterGuild()
        {
            const string a = AreaNames.Guild;
            Bool(a, K.Guild, true, "Merchant's Guild",
                "A store with every weapon, armour, piece of clothing and banner of every culture, as many as you like. In sandbox and " +
                "co-op campaigns it travels from city to city (below); in story campaigns it is the training field. Off = the store " +
                "is closed. Not in Middle-earth.");
            Float(a, K.GuildPrice, 100, 10, 1000, "Guild prices (%)",
                "What the Guild asks, as a share of an item's standard value. 100 = the standard price, whatever the towns ask today.");
            Float(a, K.GuildSellPrice, 25, 0, 100, "Guild buys at (%)",
                "What the Guild pays for your goods, as a share of their standard value. It takes them only against what you buy at the same time and never hands out coin.");
            Bool(a, K.GuildMounts, true, "Guild sells mounts and harness",
                "Horses, camels and their armour are in the store, too, noble breeds included.");
            Bool(a, K.GuildTravels, true, "Guild travels from city to city",
                "The Guild is a caravan that goes round the mainland from city to city and rests outside each. Nobody attacks it and it " +
                "needs no food. Off = it stands north of Poros. Sandbox and co-op campaigns; a story campaign's stays at the training field.");
            Float(a, K.GuildRestDays, 3, 0.5, 20, "Guild rests at each city (days)",
                "How long the Guild stays outside each of the sixteen cities on its round. Changing this moves it to another point of the round.");
            Float(a, K.GuildSpeed, 3, 1, 20, "Guild's travelling speed",
                "In the map's own measure, as shown for your party. Changing this moves the Guild to another point of its round.");
        }
    }
}
