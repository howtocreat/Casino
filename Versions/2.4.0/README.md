# Casino 2.4.0 · Phase 2A

This source update adds the permanent JinCan account, cosmetic catalog, and Treasure draw engine in `Casino.Core`. The new shop model simulates seven JinCan-only packs at USD 0.00 actual charge. JinCan exchanges at 1 to 10 QM. The catalog includes 25 Demo cosmetics across seven slots. Treasure supports single and five-pull draws, a tenth-pull legendary guarantee, and automatic duplicate refunds.

`account.json` is independent of solo-session checkpoints. It records the JinCan balance, owned and equipped cosmetics, draw pity, and claimed honor rewards. Solo and LAN awards share the account for the save root. The core automatically credits unclaimed unlocked honors, including eligible existing save data. Debug resets clear honor progress and preserve the permanent reward receipts.

The existing Unity shop screen uses its previous checkout flow. The [Phase 2B API reference](../../Docs/ACCOUNT-ECONOMY.md) lists the public interfaces, odds, transaction semantics, and data needed by the UI integration. The source archive is `Casino-2.4.0-source.zip`. Open the extracted directory with Unity 6000.6.9f1 or use its `Play-Casino.cmd`. The project-root Windows executable remains the existing build.

## Verification

- Windows and .NET SDK 11.0.100. `Tools/TestCore.ps1` passed all 33 suites, including eight economy suites. Those suites cover account persistence and corruption recovery, exchange, cosmetic purchases and loadout, honor reward deduplication, the published drop rates, hard pity, currency conservation, failed transaction rollback, and concurrent writes.
- Unity 6000.6.9f1. `Tools/TestFloor.ps1` passed all 10 suites. The editor lobby smoke also passed with isolated saves, exercising the solo menu, profiles, 10 games, 86 tables, settings, honors, and 12 mode switches.
- This phase was verified from source and the editor. The 2.4.0 Windows player package and Phase 2B shop UI integration remain pending.
