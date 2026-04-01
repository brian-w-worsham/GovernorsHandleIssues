using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace GovernorsHandleIssues
{
    /// <summary>
    /// Campaign behavior that allows governors to automatically resolve
    /// settlement issues on a daily basis. Garrison troops are consumed
    /// in the process, and the governor earns skill XP.
    /// </summary>
    public class GovernorsHandleIssuesBehavior : CampaignBehaviorBase
    {
        /// <summary>Minimum garrison troops required to attempt resolving an issue.</summary>
        internal const int MinGarrisonForResolution = 10;

        /// <summary>Base number of garrison troops wounded or killed per resolved issue.</summary>
        internal const int BaseTroopCost = 3;

        /// <summary>Base gold reward per resolved issue.</summary>
        internal const int BaseGoldReward = 200;

        /// <summary>Base XP reward for the governor per resolved issue.</summary>
        internal const int BaseXpReward = 50;

        /// <summary>
        /// Registers event listeners. Hooks into the daily settlement tick
        /// to process issue resolution.
        /// </summary>
        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener(this, OnDailyTickSettlement);
        }

        /// <summary>
        /// Synchronizes persistent data for save/load. This behavior has no
        /// persistent state, so this is a no-op.
        /// </summary>
        public override void SyncData(IDataStore dataStore) { }

        /// <summary>
        /// Called once per day for each settlement. If the settlement is owned
        /// by the player, has a governor, has garrison troops, and has active
        /// issues, the governor will attempt to resolve them.
        /// </summary>
        internal void OnDailyTickSettlement(Settlement settlement)
        {
            if (!IsEligibleSettlement(settlement))
                return;

            Hero governor = settlement.Town.Governor;
            MobileParty garrison = settlement.Town.GarrisonParty;

            var issues = FindIssuesForSettlement(settlement);
            if (issues.Count == 0)
                return;

            foreach (var issueEntry in issues)
            {
                if (garrison == null || garrison.MemberRoster.TotalManCount < MinGarrisonForResolution)
                {
                    InformationManager.DisplayMessage(
                        new InformationMessage(
                            $"Governors Handle Issues: {settlement.Name} — Not enough garrison troops to resolve issues.",
                            Colors.Yellow));
                    break;
                }

                ResolveIssue(settlement, governor, garrison, issueEntry.Key, issueEntry.Value);
            }
        }

        /// <summary>
        /// Checks whether a settlement is eligible for governor issue resolution:
        /// must be player-owned, a town or castle, and have a governor.
        /// </summary>
        internal static bool IsEligibleSettlement(Settlement settlement)
        {
            if (settlement == null)
                return false;

            if (settlement.OwnerClan != Clan.PlayerClan)
                return false;

            if (!settlement.IsTown && !settlement.IsCastle)
                return false;

            if (settlement.Town?.Governor == null)
                return false;

            return true;
        }

        /// <summary>
        /// Finds all active issues linked to the given settlement or its
        /// bound villages that are not already being resolved by a quest.
        /// </summary>
        internal static List<KeyValuePair<Hero, IssueBase>> FindIssuesForSettlement(Settlement settlement)
        {
            var result = new List<KeyValuePair<Hero, IssueBase>>();

            if (Campaign.Current?.IssueManager?.Issues == null)
                return result;

            // Collect relevant settlement IDs (the main settlement + bound villages)
            var relevantSettlements = new HashSet<Settlement> { settlement };
            if (settlement.BoundVillages != null)
            {
                foreach (var village in settlement.BoundVillages)
                {
                    if (village.Settlement != null)
                        relevantSettlements.Add(village.Settlement);
                }
            }

            foreach (var kvp in Campaign.Current.IssueManager.Issues)
            {
                IssueBase issue = kvp.Value;

                // Skip issues already being handled by a quest or alternative solution
                if (issue.IsSolvingWithQuest || issue.IsSolvingWithAlternative)
                    continue;

                // Only handle ongoing issues not already tied to a quest
                if (!issue.IsOngoingWithoutQuest)
                    continue;

                // Match issues to settlements
                if (issue.IssueSettlement != null && relevantSettlements.Contains(issue.IssueSettlement))
                {
                    result.Add(kvp);
                }
            }

            return result;
        }

        /// <summary>
        /// Resolves a single issue: applies troop losses to the garrison,
        /// grants gold to the player, awards XP to the governor, and
        /// completes the issue.
        /// </summary>
        internal static void ResolveIssue(
            Settlement settlement,
            Hero governor,
            MobileParty garrison,
            Hero issueOwner,
            IssueBase issue)
        {
            try
            {
                string issueName = issue.Title?.ToString() ?? "Unknown Issue";

                // Apply troop casualties to the garrison
                int troopsLost = ApplyGarrisonCasualties(garrison);

                // Complete the issue as if the AI lord resolved it
                issue.CompleteIssueWithAiLord(governor);

                // Give gold reward to the player
                int goldReward = BaseGoldReward;
                Hero.MainHero.ChangeHeroGold(goldReward);

                // Give XP to the governor
                governor.AddSkillXp(DefaultSkills.Steward, BaseXpReward);

                InformationManager.DisplayMessage(
                    new InformationMessage(
                        $"Governors Handle Issues: {governor.Name} resolved \"{issueName}\" in {settlement.Name}. " +
                        $"({troopsLost} troop(s) lost, +{goldReward} gold)",
                        Colors.Green));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(
                    new InformationMessage(
                        $"Governors Handle Issues: Failed to resolve issue in {settlement.Name}: {ex.Message}",
                        Colors.Red));
            }
        }

        /// <summary>
        /// Removes a small number of troops from the garrison roster to
        /// simulate casualties incurred while resolving the issue.
        /// Higher-tier troops have a better chance of surviving (being wounded
        /// instead of killed).
        /// Returns the number of troops removed.
        /// </summary>
        internal static int ApplyGarrisonCasualties(MobileParty garrison)
        {
            TroopRoster roster = garrison.MemberRoster;
            int troopsToRemove = Math.Min(BaseTroopCost, roster.TotalManCount - 1);
            int troopsRemoved = 0;

            // Remove from lowest-tier troops first
            for (int i = roster.Count - 1; i >= 0 && troopsRemoved < troopsToRemove; i--)
            {
                TroopRosterElement element = roster.GetElementCopyAtIndex(i);
                if (element.Number <= 0)
                    continue;

                int toRemoveFromElement = Math.Min(element.Number, troopsToRemove - troopsRemoved);

                // Higher tier troops are more likely to be wounded instead of killed
                int tier = element.Character?.Tier ?? 0;
                if (tier >= 4)
                {
                    // Elite troops get wounded instead of killed
                    roster.AddToCountsAtIndex(i, 0, toRemoveFromElement, 0, false);
                }
                else
                {
                    roster.AddToCountsAtIndex(i, -toRemoveFromElement, 0, 0, true);
                }

                troopsRemoved += toRemoveFromElement;
            }

            return troopsRemoved;
        }
    }
}
