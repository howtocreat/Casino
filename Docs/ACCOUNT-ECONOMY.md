# v3.1.0 账户和经济系统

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
AccountResultCode AccountLedger.BuyProp(string propId);
AccountResultCode AccountLedger.ClaimHonorReward(AchievementTracker tracker, string honorId);
TreasureDrawResult AccountLedger.DrawTreasure(int count, Random random = null);

const int JincanExchange.QmPerJincan = 10;
JincanExchangeResult JincanExchange.Evaluate(long jincanBalance, long jincanAmount, decimal qmBalance);
IReadOnlyList<JincanPack> JincanShop.Packs { get; }
int HonorJincanRewards.AmountFor(AchievementTier tier);
```

- `AccountAssets` 提供金灿余额、已拥有及已穿戴外观、已拥有道具、保底计数、定轨、星辉、抽奖历史和成就领奖凭据。读取返回快照，成功操作后重新读取即可刷新。v3.0.0 的 schema 1 账本可直接读取，下一次成功写入时保存为 schema 2。
- `AccountLoadSource` 有 `NewAccount`、`Primary`、`Backup` 和 `Corrupt`。主文件损坏时读取上一次有效快照，下一次成功写入时恢复主文件。两份都不可读时可展示默认外观并提示恢复存档，资产操作会抛出 `InvalidDataException`。遇到较新 schema 时会抛出 `NotSupportedException`。系统读写失败会抛出文件异常，调用方可提示重试。金额、保底、外观与领奖凭据在同一次账本替换中提交。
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
- `CosmeticCategory` 有 `CardBack`、`TableTheme`、`ChipStyle`、`CardFace`、`AvatarFrame`、`PartyEffect`、`BgmTrack`。`CosmeticRarity` 有 `Common`、`Rare`、`Epic`、`Legendary`。`CosmeticAcquisition` 是标记枚举，包含 `Free`、`DirectSale`、`TreasureDraw` 和 `Starlight`。
- 使用商品 ID 绑定自定义素材。购买只解锁，穿戴单独执行。每个外观只写入对应分类的槽位。外观数据用于展示和音效。

## 藏宝阁

```csharp
const int TreasureEngine.SingleDrawCost = 60;
const int TreasureEngine.FiveDrawCost = 270;
const int TreasureEngine.TenDrawCost = 540;
const int TreasureEngine.FirstSoftPity = 45;
const int TreasureEngine.LegendaryPityLimit = 60;
const int TreasureEngine.EpicPityLimit = 10;
const int TreasureEngine.HistoryLimit = 50;
IReadOnlyList<TreasureOdds> TreasureEngine.BaseOdds { get; }
```

- 基础概率为传说外观 1.2%、史诗外观 8.0%、稀有外观 24.8%、金灿返还 66.0%。每次获得 2 星辉，重复稀有、史诗、传说再分别给 10、25、80 星辉。支持兑换的史诗和传说外观分别需要 80 和 240 星辉。
- 从连续未出传说后的第 45 抽起提高传说概率，第 60 抽必出。每 10 抽至少出史诗或传说。选择定轨后，若下一次传说未命中目标，再下一次传说必命中。更换定轨目标会重置定轨点。
- `TreasureDrawResult.Prizes` 按出奖顺序排列，每条记录包含保底、定轨、重复、返还和星辉信息。整批扣款、奖励和历史一次提交。生产调用省略 `random`，核心使用加密随机数。测试可以传入 `Random` 复现序列。

## 联机道具

- 房主发送买断道具时检查本机账本的解锁记录。发送消耗品时，在通过数量、目标和冷却校验后扣除相应金灿。房主也可在玩家名片里授予访客买断道具的房间使用权，或购买并授予单次消耗道具。
- 访客的可用次数由房主保管，并只同步给对应访客。发送成功后消耗对应次数。当前房间的授权与座位一起保留至有效的重连。
