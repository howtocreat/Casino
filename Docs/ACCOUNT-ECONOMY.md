# v2.4.0 阶段 2B 对接

`Assets/Casino/Scripts/Core/Economy/` 属于 `Casino.Core` 程序集，命名空间为 `Casino`。在启动时用游戏的存档根目录构造 `AccountLedger`。单机与同一存档根目录下的联机档位共享金灿账本，各联机档位仍有各自的成就进度。

## 账本操作

```csharp
AccountLedger(string saveDirectory);
const string AccountLedger.DefaultFileName = "account.json";
string AccountLedger.FilePath { get; }
AccountAssets AccountLedger.Read();
JincanExchangeResult AccountLedger.Exchange(long jincanAmount, decimal qmBalance);
AccountResultCode AccountLedger.SimulateRecharge(string packId);
AccountResultCode AccountLedger.BuyCosmetic(string cosmeticId);
AccountResultCode AccountLedger.EquipCosmetic(string cosmeticId);
AccountResultCode AccountLedger.ClaimHonorReward(AchievementTracker tracker, string honorId);
TreasureDrawResult AccountLedger.DrawTreasure(int count, Random random = null);

const int JincanExchange.QmPerJincan = 10;
JincanExchangeResult JincanExchange.Evaluate(long jincanBalance, long jincanAmount, decimal qmBalance);
IReadOnlyList<JincanPack> JincanShop.Packs { get; }
int HonorJincanRewards.AmountFor(AchievementTier tier);
```

- `AccountAssets` 的只读属性为 `long JincanBalance`、`IReadOnlyCollection<string> OwnedCosmetics`、`IReadOnlyDictionary<CosmeticCategory, string> Equipped`、`int PityCounter`、`IReadOnlyCollection<string> ClaimedHonorRewards`、`AccountLoadSource LoadSource`。读取返回快照，成功操作后重新读取即可刷新。
- `AccountLoadSource` 有 `NewAccount`、`Primary`、`Backup` 和 `Corrupt`。主文件损坏时读取上一次有效快照，下一次成功写入时恢复主文件。两份都不可读时可展示默认外观并提示恢复存档，资产操作会抛出 `InvalidDataException`。遇到较新 schema 时会抛出 `NotSupportedException`。系统读写失败会抛出文件异常，调用方可提示重试。金额、保底、外观与领奖凭据在同一次账本替换中提交。
- `AccountResultCode` 有 `Success`、`InsufficientJincan`、`InvalidAmount`、`BalanceOverflow`、`UnknownPack`、`UnknownCosmetic`、`NotDirectSale`、`AlreadyOwned`、`NotOwned`、`UnknownHonor`、`HonorLocked`、`HonorAlreadyClaimed`、`InvalidDrawCount`。
- `JincanExchangeResult` 的只读属性为 `AccountResultCode Code`、`long JincanSpent`、`decimal QmGranted`、`decimal QmBalanceAfter`。用 `Evaluate` 预览。确认时传入当时的单机余额，并在 `Exchange` 成功返回后将 `QmBalanceAfter` 设为当前会话余额。将此操作与其他单机余额更新串行执行，并沿用会话自身的 checkpoint 流程。返回 `InsufficientJincan` 时可打开金灿商店。独立账本仅保存永久资产，QM 会话余额仍由单机保存机制管理。
- `JincanPack` 的只读属性为 `string Id`、`int BaseJincan`、`int BonusJincan`、`int TotalJincan`、`decimal Usd`、`decimal ChargedUsd`。调用 `SimulateRecharge(pack.Id)` 后发放整包金灿。界面可以展示 `Usd` 的模拟标价和 `ChargedUsd` 的实际扣款 USD 0.00。
- 落盘的 `AchievementTracker` 在成就存档提交后自动发奖，打开已有成就存档时会为未发奖的已解锁成就补发。奖励金额依次为青铜 10、白银 25、鎏金 60、黑金 150 金灿。成就汇总重置保留账户的余额和已领奖 ID。同一 ID 在其他联机档位再次解锁也只发放一次。`ClaimHonorReward` 可用于显式重试单项。

## 外观

```csharp
IReadOnlyList<CosmeticItem> CosmeticCatalog.Items { get; }
bool CosmeticCatalog.TryGet(string id, out CosmeticItem item);
CosmeticItem CosmeticCatalog.GetDefault(CosmeticCategory category);
```

- `CosmeticItem` 的只读属性为 `string Id`、`CosmeticCategory Category`、`CosmeticRarity Rarity`、`CosmeticAcquisition Acquisition`、`long? JincanPrice`、`string Name`、`string Description`。仅抽奖商品的价格为 `null`，免费项为 0。
- `CosmeticCategory` 有 `CardBack`、`TableTheme`、`ChipStyle`、`CardFace`、`AvatarFrame`、`PartyEffect`、`BgmTrack`。`CosmeticRarity` 有 `Common`、`Rare`、`Epic`、`Legendary`。`CosmeticAcquisition` 是标记枚举，包含 `Free`、`DirectSale` 和 `TreasureDraw`。
- 使用商品 ID 绑定自定义素材。购买只解锁，穿戴单独执行。每个外观只写入对应分类的槽位。外观数据用于展示和音效。

## 藏宝阁

```csharp
const int TreasureEngine.SingleDrawCost = 60;
const int TreasureEngine.FiveDrawCost = 270;
const int TreasureEngine.LegendaryPityLimit = 10;
const int TreasureEngine.LegendaryDuplicateJincan = 120;
const int TreasureEngine.EpicDuplicateJincan = 45;
IReadOnlyList<TreasureOdds> TreasureEngine.BaseOdds { get; }
```

- `TreasureOdds` 的只读属性为 `TreasurePrizeKind Kind`、`int Percent`、`int RebateJincan`。`TreasurePrizeKind` 有 `LegendaryTableTheme`、`EpicTableTheme` 和 `JincanRebate`。
- `TreasureDrawResult` 的只读属性为 `AccountResultCode Code`、`int JincanSpent`、`int JincanReturned`、`IReadOnlyList<TreasurePrize> Prizes`。`TreasurePrize` 的只读属性为 `TreasurePrizeKind Kind`、`string CosmeticId`、`bool IsDuplicate`、`bool IsHardPity`、`int JincanReturned`。按 `Prizes` 的顺序播放出奖过程。返回成功时整批已经入账。
- 基础概率为传说背景 **5%**、史诗背景 **15%**、返 **5 金灿** **25%**、返 **10 金灿** **30%**、返 **20 金灿** **25%**。每一抽都有奖。
- `PityCounter` 是连续未出传说的抽数，取值 0–9。达到 9 后下一抽必出传说。任一传说都清零，含传说重复。出传说时在未拥有的传说背景中均匀抽选，集齐后从全部传说背景中均匀抽选。重复传说自动返 120 金灿，重复史诗返 45。
- 五连抽按顺序应用五次出奖和保底，统一扣费并提交。生产调用省略 `random`，核心使用加密随机数。测试可以传入 `Random` 来复现抽奖序列。
