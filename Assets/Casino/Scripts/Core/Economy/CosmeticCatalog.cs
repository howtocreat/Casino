using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    public enum CosmeticCategory { CardBack, TableTheme, ChipStyle, CardFace, AvatarFrame, PartyEffect, BgmTrack }
    public enum CosmeticRarity { Common, Rare, Epic, Legendary }

    [Flags]
    public enum CosmeticAcquisition { Free = 1, DirectSale = 2, TreasureDraw = 4, Starlight = 8 }

    public sealed class CosmeticItem
    {
        public string Id { get; }
        public CosmeticCategory Category { get; }
        public CosmeticRarity Rarity { get; }
        public CosmeticAcquisition Acquisition { get; }
        public long? JincanPrice { get; }
        public int? StarlightPrice => !Acquisition.HasFlag(CosmeticAcquisition.Starlight) ? null :
            Rarity == CosmeticRarity.Legendary ? 240 : 80;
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

    public sealed class InteractionProp
    {
        public string Id { get; }
        public string Name { get; }
        public CosmeticRarity Rarity { get; }
        public int JincanPrice { get; }

        internal InteractionProp(string id, string name, CosmeticRarity rarity, int jincanPrice)
        {
            Id = id;
            Name = name;
            Rarity = rarity;
            JincanPrice = jincanPrice;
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
            PavilionSale("back-artdeco-sun", CosmeticCategory.CardBack, CosmeticRarity.Rare, 40, "鎏金旭日", "放射金线环绕装饰艺术菱框。"),
            PavilionSale("back-jade-lotus", CosmeticCategory.CardBack, CosmeticRarity.Epic, 90, "金蕊翠莲", "翡翠底纹衬托对称莲瓣与金蕊。"),
            PavilionSale("back-obsidian-guilloche", CosmeticCategory.CardBack, CosmeticRarity.Epic, 110, "曜石扭索", "曜石底配双层扭索菱格与四角金徽。"),
            Legendary("back-imperial-dragon", CosmeticCategory.CardBack, "御龙金鳞", "绯红龙鳞纹环绕金色龙徽与鎏金双框。"),

            Free("table-green-felt", CosmeticCategory.TableTheme, "传统翠绿呢绒", "搭配深木桌沿的经典翠绿桌布。"),
            new CosmeticItem("table-jade-teahouse", CosmeticCategory.TableTheme, CosmeticRarity.Epic,
                CosmeticAcquisition.DirectSale | CosmeticAcquisition.TreasureDraw | CosmeticAcquisition.Starlight,
                240, "青玉茶轩", "茶席灯影映在青玉色桌布上。"),
            Legendary("table-golden-banquet", CosmeticCategory.TableTheme, "金殿夜宴", "金色吊灯与深红帷幕环绕宴会牌桌。"),
            Legendary("table-glass-ocean", CosmeticCategory.TableTheme, "琉璃幻海", "蓝紫色琉璃灯影衬出海底牌桌。"),
            Legendary("table-obsidian-vip", CosmeticCategory.TableTheme, "黑金贵宾厅", "黑曜石色桌面嵌有低调的金色细线。"),
            PavilionSale("table-emerald-macau", CosmeticCategory.TableTheme, CosmeticRarity.Rare, 60, "澳门祖母绿", "深祖母绿台呢配双重金边。"),
            PavilionSale("table-velvet-burgundy", CosmeticCategory.TableTheme, CosmeticRarity.Epic, 120, "绯酒丝绒", "酒红丝绒台呢嵌有八角暗金纹。"),
            Legendary("table-obsidian-gold", CosmeticCategory.TableTheme, "曜金星轨", "曜石桌面上交叠着鎏金椭圆星轨。"),

            Free("chips-ceramic", CosmeticCategory.ChipStyle, "经典陶瓷", "磨砂陶瓷筹码配简洁面额标记。"),
            Sale("chips-crystal", CosmeticCategory.ChipStyle, CosmeticRarity.Rare, 90, "剔透水晶", "透亮的水晶质感与切面高光。"),
            Sale("chips-obsidian", CosmeticCategory.ChipStyle, CosmeticRarity.Epic, 180, "黑金曜石", "黑曜石纹理配金色筹码边沿。"),
            Sale("chips-jade", CosmeticCategory.ChipStyle, CosmeticRarity.Epic, 220, "翡翠玉牌", "采用翠玉色和浅色雕纹的筹码。"),
            PavilionSale("chip-ivory-brass", CosmeticCategory.ChipStyle, CosmeticRarity.Rare, 45, "象牙铜齿", "象牙白芯围着十二枚黄铜边齿。"),
            PavilionSale("chip-jade-enamel", CosmeticCategory.ChipStyle, CosmeticRarity.Epic, 95, "翡翠珐琅", "翡翠珐琅芯围着金环点阵。"),
            Legendary("chip-obsidian-crown", CosmeticCategory.ChipStyle, "曜金王冠", "黑金双环环抱几何皇冠。"),

            Free("faces-ivory", CosmeticCategory.CardFace, "经典象牙", "象牙色牌面配经典花色符号。"),
            Sale("faces-four-color", CosmeticCategory.CardFace, CosmeticRarity.Rare, 80, "专业四色牌", "四种牌面花色各有独立配色。"),
            Sale("faces-black-gold", CosmeticCategory.CardFace, CosmeticRarity.Epic, 160, "黑金尊享", "深色牌面配金色边框和高对比符号。"),
            PavilionSale("faces-gilded-serif", CosmeticCategory.CardFace, CosmeticRarity.Epic, 100, "鎏金象牙", "暖象牙底与鎏金细框衬托墨黑和绯红花色。"),
            Legendary("faces-midnight-royal", CosmeticCategory.CardFace, "午夜王庭", "深蓝牌面配香槟金、冰蓝、翡翠和绯红四色。"),

            Free("frame-classic", CosmeticCategory.AvatarFrame, "素雅头像框", "细线八角边框。"),
            Sale("frame-lantern", CosmeticCategory.AvatarFrame, CosmeticRarity.Epic, 160, "限定流光·灯海", "暖色流光沿头像边框环绕。"),
            Sale("frame-pearl", CosmeticCategory.AvatarFrame, CosmeticRarity.Epic, 160, "限定流光·月珠", "冷白色珠光沿头像边框环绕。"),
            PavilionSale("frame-champagne-oct", CosmeticCategory.AvatarFrame, CosmeticRarity.Rare, 50, "香槟八角", "香槟金微光掠过双线八角框。"),
            PavilionSale("frame-amethyst-prism", CosmeticCategory.AvatarFrame, CosmeticRarity.Epic, 110, "紫晶棱镜", "皇家紫的切面八角框点缀四颗星芒。"),
            Legendary("frame-celestial-gold", CosmeticCategory.AvatarFrame, "天璇鎏金", "四角菱星围绕带旋转光弧的鎏金双环。"),

            Free("party-effect-standard", CosmeticCategory.PartyEffect, "标准互动", "使用联机的基础互动表现。"),
            Sale("party-effect-dragon", CosmeticCategory.PartyEffect, CosmeticRarity.Epic, 200, "金龙贺岁", "金龙跃过牌桌，留下节庆流光。"),
            Sale("party-effect-champagne", CosmeticCategory.PartyEffect, CosmeticRarity.Epic, 160, "香槟雨", "香槟色气泡化作短暂的庆祝光效。"),
            PavilionSale("effect-jade-sparks", CosmeticCategory.PartyEffect, CosmeticRarity.Epic, 100, "翠金飞星", "翡翠与金色火星沿轨迹迸射。"),
            Legendary("effect-solar-flare", CosmeticCategory.PartyEffect, "烈阳双旋", "交织的鎏金双螺旋拖出烈日尾迹。"),

            Free("bgm-lisboa", CosmeticCategory.BgmTrack, "葡京雅韵", "温暖的澳门休闲爵士。"),
            Sale("bgm-cotai", CosmeticCategory.BgmTrack, CosmeticRarity.Rare, 90, "路氹夜色", "适合深夜大堂的低音与缓拍。"),
            Sale("bgm-nam-van", CosmeticCategory.BgmTrack, CosmeticRarity.Rare, 90, "南湾爵士", "轻快钢琴与刷镲伴奏。")
        });

        public static IReadOnlyList<InteractionProp> Props { get; } = Array.AsReadOnly(new[]
        {
            new InteractionProp("prop-folding-fan", "折扇拍打", CosmeticRarity.Rare, 35),
            new InteractionProp("prop-champagne-toast", "敬香槟", CosmeticRarity.Rare, 45),
            new InteractionProp("prop-jade-thumbsup", "翡翠点赞", CosmeticRarity.Epic, 75),
            new InteractionProp("prop-golden-ingot", "招财金元宝", CosmeticRarity.Epic, 95)
        });

        private static readonly Dictionary<string, CosmeticItem> ById =
            Items.ToDictionary(item => item.Id, StringComparer.Ordinal);
        private static readonly Dictionary<string, InteractionProp> PropsById =
            Props.ToDictionary(item => item.Id, StringComparer.Ordinal);

        private static readonly Dictionary<CosmeticCategory, CosmeticItem> Defaults =
            Items.Where(item => item.Acquisition == CosmeticAcquisition.Free).ToDictionary(item => item.Category);

        public static bool TryGet(string id, out CosmeticItem item) => ById.TryGetValue(id ?? string.Empty, out item);
        public static bool TryGetProp(string id, out InteractionProp prop) => PropsById.TryGetValue(id ?? string.Empty, out prop);
        public static string NormalizeId(CosmeticCategory category, string id) =>
            TryGet(id, out CosmeticItem item) && item.Category == category ? item.Id : GetDefault(category).Id;
        public static CosmeticItem GetDefault(CosmeticCategory category) => Defaults[category];

        private static CosmeticItem Free(string id, CosmeticCategory category, string name, string description) =>
            new CosmeticItem(id, category, CosmeticRarity.Common, CosmeticAcquisition.Free, 0, name, description);

        private static CosmeticItem Sale(string id, CosmeticCategory category, CosmeticRarity rarity,
            long price, string name, string description) =>
            new CosmeticItem(id, category, rarity, CosmeticAcquisition.DirectSale |
                (rarity == CosmeticRarity.Epic ? CosmeticAcquisition.Starlight : 0), price, name, description);

        private static CosmeticItem PavilionSale(string id, CosmeticCategory category, CosmeticRarity rarity,
            long price, string name, string description) =>
            new CosmeticItem(id, category, rarity, CosmeticAcquisition.DirectSale | CosmeticAcquisition.TreasureDraw |
                (rarity == CosmeticRarity.Epic ? CosmeticAcquisition.Starlight : 0), price, name, description);

        private static CosmeticItem Legendary(string id, CosmeticCategory category, string name, string description) =>
            new CosmeticItem(id, category, CosmeticRarity.Legendary,
                CosmeticAcquisition.TreasureDraw | CosmeticAcquisition.Starlight, null, name, description);
    }
}
