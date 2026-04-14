# GovernorsHandleIssues — Copilot Instructions

## Project Overview

Bannerlord mod that empowers governors to automatically resolve settlement issues (quests) in player-owned towns, castles, and their bound villages. Uses a `CampaignBehaviorBase` hooked into `DailyTickSettlementEvent` to process issues each day. Garrison troops are consumed as casualties, the player receives gold, and the governor earns Steward XP. No game files are modified.

## Tech Stack

- **Language:** C# 9.0 targeting .NET Framework 4.7.2
- **Game SDK:** TaleWorlds Mount & Blade II: Bannerlord (TaleWorlds.Core, TaleWorlds.CampaignSystem, TaleWorlds.Library, TaleWorlds.MountAndBlade)
- **Patching:** Harmony 2.2.2 for runtime method patching
- **Testing:** xUnit 2.6.6
- **Nullable:** Disabled project-wide

## Build, Test & Deploy Commands

```powershell
# Build
dotnet build src\GovernorsHandleIssues\GovernorsHandleIssues.csproj -c Release

# Run tests
dotnet test tests\GovernorsHandleIssues.Tests\GovernorsHandleIssues.Tests.csproj

# Deploy to game
./deploy.ps1
```

## Architecture

| File | Role |
|------|------|
| `SubModule.cs` | Mod entry point — applies Harmony patches on load, registers `GovernorsHandleIssuesBehavior` on campaign start |
| `GovernorsHandleIssuesBehavior.cs` | `CampaignBehaviorBase` — listens for `DailyTickSettlementEvent`, finds active issues, resolves them using garrison troops |

## Reference Material

- The downloaded original mod is available under `downloaded_mod/Modules/Governors Handle Issues/` and should be treated as the reference implementation when behavior is unclear.
- The original assembly can be decompiled locally with ILSpy; the current decompiled snapshot lives at `.tools/decompiled-original/GovernorsHandleIssues.decompiled.cs`.
- Use the original `SubModule.xml` and DLL behavior to verify assumptions before changing issue-resolution logic, module metadata, or deployment behavior.

### Key Design Decisions

- **CampaignBehaviorBase pattern:** `GovernorsHandleIssuesBehavior` is registered via `CampaignGameStarter.AddBehavior()` in `OnGameStart`, not through Harmony patches. This is the standard Bannerlord API for reacting to campaign events.
- **DailyTickSettlementEvent:** Issue resolution is triggered once per day per settlement. The `OnDailyTickSettlement` callback processes each eligible settlement independently.
- **Eligibility guard chain:** `IsEligibleSettlement` checks: settlement is not null → owned by `Clan.PlayerClan` → is a town or castle → has a governor assigned via `settlement.Town.Governor`.
- **Issue filtering:** `FindIssuesForSettlement` scans `Campaign.Current.IssueManager.Issues` and matches issues whose `IssueSettlement` belongs to the town/castle or any of its `BoundVillages`. Issues already being solved (`IsSolvingWithQuest`, `IsSolvingWithAlternative`) or not ongoing (`IsOngoingWithoutQuest == false`) are skipped.
- **Legacy completion path:** The downloaded original mod does not use `CompleteIssueWithAiLord` for its core flow. It clears issues through the legacy cancel path, applies cooldown data, and layers quest consequences on top of that.
- **Garrison casualty system:** `ApplyGarrisonCasualties` iterates the roster in reverse (lowest-tier first). Tier 4+ troops are wounded (`AddToCountsAtIndex` with woundedCountChange), lower-tier troops are killed (negative countChange with `removeDepleted: true`). Always leaves at least 1 troop alive.
- **Configurable constants:** `MinGarrisonForResolution` (10), `BaseTroopCost` (3), `BaseGoldReward` (200), `BaseXpReward` (50) are `internal const` fields for easy adjustment and test access.
- **No persistent state:** `SyncData` is a no-op — the behavior has no save/load data.
- **Single Harmony ID:** `"com.governorshandleissues.bannerlord"` for clean bulk unpatching.

## Code Conventions

- **Namespace:** `GovernorsHandleIssues` at root
- **XML documentation:** All public and internal types and methods must have `<summary>`, `<param>`, and `<returns>` XML doc comments
- **Error handling:** `SubModule.OnSubModuleLoad` wraps `PatchAll()` in try-catch and displays colored messages via `InformationManager.DisplayMessage`. `ResolveIssue` wraps the entire resolution flow in try-catch to prevent a single failed issue from crashing the daily tick.
- **Player feedback:** Resolved issues displayed in green, low-garrison warnings in yellow, errors in red — all via `InformationManager.DisplayMessage`
- **Null safety:** Use `?.` and `?? "fallback"` for `Name`, `Title`, and `IssueManager` properties that may be null outside full game context

## Module Metadata

`Module/SubModule.xml` defines the mod for Bannerlord's launcher:
- **Id:** `GovernorsHandleIssues`
- **Dependencies:** Native, SandBoxCore, Sandbox, StoryMode
- **Entry point:** `GovernorsHandleIssues.SubModule`

Keep `SubModule.xml` in sync with any namespace or class name changes.

## Post-Change Workflow

After making any code changes, always follow these steps in order:

1. **Build:** `dotnet build src\GovernorsHandleIssues\GovernorsHandleIssues.csproj -c Release` — confirm the project compiles
2. **Write tests:** Add or update tests covering the new or changed code
3. **Test:** `dotnet test tests\GovernorsHandleIssues.Tests\GovernorsHandleIssues.Tests.csproj` — confirm all tests pass before proceeding
4. **Deploy:** `./deploy.ps1` — copies the built DLL and SubModule.xml to the game's module folder

Do not deploy if the build fails or any tests are failing.

## Testing Guidelines

- Tests use `InternalsVisibleTo` to access `internal` methods and constants
- `IsEligibleSettlement` can be tested with null input — should return `false` without throwing
- `OnDailyTickSettlement` should no-op safely when passed null — exercise the guard chain
- `MinGarrisonForResolution`, `BaseTroopCost`, `BaseGoldReward`, and `BaseXpReward` are verified as positive values with logical relationships (`BaseTroopCost < MinGarrisonForResolution`)
- Full integration tests (issue resolution, garrison manipulation, gold/XP rewards) require a live campaign context with valid `Settlement`, `Hero`, `MobileParty`, and `IssueManager` instances
