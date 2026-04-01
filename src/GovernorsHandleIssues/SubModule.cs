using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace GovernorsHandleIssues
{
    /// <summary>
    /// Entry point for the GovernorsHandleIssues mod. Registers the campaign
    /// behavior that allows governors to automatically resolve settlement issues.
    /// </summary>
    public class SubModule : MBSubModuleBase
    {
        /// <summary>Harmony instance used to apply and revert all patches.</summary>
        private Harmony _harmony;

        /// <summary>
        /// Called when the module is first loaded. Applies Harmony patches
        /// and displays a confirmation message.
        /// </summary>
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                _harmony = new Harmony("com.governorshandleissues.bannerlord");
                _harmony.PatchAll();
                InformationManager.DisplayMessage(
                    new InformationMessage("Governors Handle Issues: Loaded successfully.", Colors.Green));
            }
            catch (System.Exception ex)
            {
                InformationManager.DisplayMessage(
                    new InformationMessage($"Governors Handle Issues load error: {ex.Message}", Colors.Red));
            }
        }

        /// <summary>
        /// Called when a game starts. Registers the <see cref="GovernorsHandleIssuesBehavior"/>
        /// so it can process settlement issues during a campaign.
        /// </summary>
        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            if (game.GameType is Campaign)
            {
                CampaignGameStarter campaignStarter = (CampaignGameStarter)gameStarterObject;
                campaignStarter.AddBehavior(new GovernorsHandleIssuesBehavior());
            }
        }

        /// <summary>
        /// Called when the module is unloaded. Reverts all Harmony patches.
        /// </summary>
        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();
            _harmony?.UnpatchAll("com.governorshandleissues.bannerlord");
        }
    }
}
