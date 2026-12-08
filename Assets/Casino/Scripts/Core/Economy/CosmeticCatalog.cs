using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    public enum CosmeticCategory { CardBack, TableTheme, ChipStyle, CardFace, AvatarFrame, PartyEffect, BgmTrack }
    public enum CosmeticRarity { Common, Rare, Epic, Legendary }

    [Flags]
    public enum CosmeticAcquisition { Free = 1, DirectSale = 2, TreasureDraw = 4 }

    public sealed class CosmeticItem
    {
        public string Id { get; }
        public CosmeticCategory Category { get; }
        public CosmeticRarity Rarity { get; }
        public CosmeticAcquisition Acquisition { get; }
        public long? JincanPrice { get; }
        public string Name { get; }
        public string Description { get; }

        internal CosmeticItem(string id, CosmeticCategory category, CosmeticRarity rarity,
            CosmeticAcquisition acquisition, long? jincanPrice, string name, string description)
        {
            Id = id;
            Category = category;
            Rarity = rarity;
            Acquisition = acquisition;
            JincanPrice = jincanPrice;
            Name = name;
            Description = description;
        }
    }

    public static class CosmeticCatalog
    {
        public static IReadOnlyList<CosmeticItem> Items { get; } = Array.AsReadOnly(new[]
        {
            Free("card-back-crimson", CosmeticCategory.CardBack, "雅局绛红", "深绛色底纹配俱乐部徽记。"),
            Sale("card-back-lotus", CosmeticCategory.CardBack, CosmeticRarity.Rare, 80, "翡翠莲印", "以翠玉莲花印装饰牌背。"),
            Sale("card-back-lisboa", CosmeticCategory.CardBack, CosmeticRarity.Epic, 160, "葡京金殿", "金箔色几何纹样勾勒殿堂轮廓。"),
            Sale("card-back-porcelain", CosmeticCategory.CardBack, CosmeticRarity.Epic, 240, "海丝青花", "青花瓷蓝绘出海浪与卷草纹。"),

            Free("table-green-felt", CosmeticCategory.TableTheme, "传统翠绿呢绒", "搭配深木桌沿的经典翠绿桌布。"),
            new CosmeticItem("table-jade-teahouse", CosmeticCategory.TableTheme, CosmeticRarity.Epic,
                CosmeticAcquisition.DirectSale | CosmeticAcquisition.TreasureDraw, 240, "青玉茶轩", "茶席灯影映在青玉色桌布上。"),
            LegendaryTable("table-golden-banquet", "金殿夜宴", "金色吊灯与深红帷幕环绕宴会牌桌。"),
            LegendaryTable("table-glass-ocean", "琉璃幻海", "蓝紫色琉璃灯影衬出海底牌桌。"),
            LegendaryTable("table-obsidian-vip", "黑金贵宾厅", "黑曜石色桌面嵌有低调的金色细线。"),

            Free("chips-ceramic", CosmeticCategory.ChipStyle, "经典陶瓷", "磨砂陶瓷筹码配简洁面额标记。"),
            Sale("chips-crystal", CosmeticCategory.ChipStyle, CosmeticRarity.Rare, 90, "剔透水晶", "透亮的水晶质感与切面高光。"),
            Sale("chips-obsidian", CosmeticCategory.ChipStyle, CosmeticRarity.Epic, 180, "黑金曜石", "黑曜石纹理配金色筹码边沿。"),
            Sale("chips-jade", CosmeticCategory.ChipStyle, CosmeticRarity.Epic, 220, "翡翠玉牌", "采用翠玉色和浅色雕纹的筹码。"),

            Free("faces-ivory", CosmeticCategory.CardFace, "经典象牙", "象牙色牌面配经典花色符号。"),
            Sale("faces-four-color", CosmeticCategory.CardFace, CosmeticRarity.Rare, 80, "专业四色牌", "四种牌面花色各有独立配色。"),
            Sale("faces-black-gold", CosmeticCategory.CardFace, CosmeticRarity.Epic, 160, "黑金尊享", "深色牌面配金色边框和高对比符号。"),

            Free("frame-classic", CosmeticCategory.AvatarFrame, "素雅头像框", "细线八角边框。"),
            Sale("frame-lantern", CosmeticCategory.AvatarFrame, CosmeticRarity.Epic, 160, "限定流光·灯海", "暖色流光沿头像边框环绕。"),
            Sale("frame-pearl", CosmeticCategory.AvatarFrame, CosmeticRarity.Epic, 160, "限定流光·月珠", "冷白色珠光沿头像边框环绕。"),

            Free("party-effect-standard", CosmeticCategory.PartyEffect, "标准互动", "使用联机的基础互动表现。"),
            Sale("party-effect-dragon", CosmeticCategory.PartyEffect, CosmeticRarity.Epic, 200, "金龙贺岁", "金龙跃过牌桌，留下节庆流光。"),
            Sale("party-effect-champagne", CosmeticCategory.PartyEffect, CosmeticRarity.Epic, 160, "香槟雨", "香槟色气泡化作短暂的庆祝光效。"),

            Free("bgm-lisboa", CosmeticCategory.BgmTrack, "葡京雅韵", "温暖的澳门休闲爵士。"),
            Sale("bgm-cotai", CosmeticCategory.BgmTrack, CosmeticRarity.Rare, 90, "路氹夜色", "适合深夜大堂的低音与缓拍。"),
            Sale("bgm-nam-van", CosmeticCategory.BgmTrack, CosmeticRarity.Rare, 90, "南湾爵士", "轻快钢琴与刷镲伴奏。")
        });

        private static readonly Dictionary<string, CosmeticItem> ById =
            Items.ToDictionary(item => item.Id, StringComparer.Ordinal);

        private static readonly Dictionary<CosmeticCategory, CosmeticItem> Defaults =
            Items.Where(item => item.Acquisition == CosmeticAcquisition.Free).ToDictionary(item => item.Category);

        public static bool TryGet(string id, out CosmeticItem item) => ById.TryGetValue(id ?? string.Empty, out item);
        public static CosmeticItem GetDefault(CosmeticCategory category) => Defaults[category];

        private static CosmeticItem Free(string id, CosmeticCategory category, string name, string description) =>
            new CosmeticItem(id, category, CosmeticRarity.Common, CosmeticAcquisition.Free, 0, name, description);

        private static CosmeticItem Sale(string id, CosmeticCategory category, CosmeticRarity rarity,
            long price, string name, string description) =>
            new CosmeticItem(id, category, rarity, CosmeticAcquisition.DirectSale, price, name, description);

        private static CosmeticItem LegendaryTable(string id, string name, string description) =>
            new CosmeticItem(id, CosmeticCategory.TableTheme, CosmeticRarity.Legendary,
                CosmeticAcquisition.TreasureDraw, null, name, description);
    }
}
