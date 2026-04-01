# Governors Handle Issues

A Mount & Blade II: Bannerlord mod that empowers your governors to automatically resolve settlement issues (quests) in your towns, castles, and their bound villages.

## Features

- **Automatic Issue Resolution**: Governors check for active issues daily and resolve them using garrison troops
- **Garrison Troop Costs**: Resolving issues consumes a small number of garrison troops — lower-tier troops are spent first, while elite troops (Tier 4+) are wounded instead of killed
- **Gold Rewards**: Earn gold for each issue resolved by your governors
- **Governor XP**: Governors gain Steward XP for each resolved issue
- **Village Coverage**: Governors also handle issues in villages bound to their town/castle
- **Smart Filtering**: Only processes issues not already being handled by a quest or companion
- **Save-Game Compatible**: Can be added to or removed from an existing save

## Requirements

- Mount & Blade II: Bannerlord (v1.0.0+)
- Harmony (bundled with mod)

## Installation

### Manual
1. Build the project or download a release
2. Copy the `GovernorsHandleIssues` folder to your Bannerlord `Modules` directory
3. Enable the mod in the launcher

### Using deploy.ps1
```powershell
.\deploy.ps1 -GameFolder "C:\Path\To\Bannerlord"
```

## How It Works

1. Each day, the mod checks every town and castle owned by the player
2. If the settlement has a governor and at least 10 garrison troops, it looks for active issues
3. For each issue found, the governor "resolves" it:
   - 3 garrison troops are lost (lower tier killed, higher tier wounded)
   - The player receives 200 gold
   - The governor gains 50 Steward XP
   - A notification message is displayed
4. If the garrison drops below 10 troops, issue resolution stops

## Building

```bash
dotnet build GovernorsHandleIssues.sln
```

## Testing

```bash
dotnet test GovernorsHandleIssues.sln
```

## Configuration

Currently, the mod uses the following defaults (defined as constants in `GovernorsHandleIssuesBehavior`):

| Setting | Default | Description |
|---------|---------|-------------|
| `MinGarrisonForResolution` | 10 | Minimum garrison size to attempt resolution |
| `BaseTroopCost` | 3 | Troops lost per issue resolved |
| `BaseGoldReward` | 200 | Gold earned per issue resolved |
| `BaseXpReward` | 50 | Steward XP for the governor per issue |

## License

MIT
