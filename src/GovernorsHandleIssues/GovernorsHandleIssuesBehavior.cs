using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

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

        /// <summary>Cooldown applied after an issue is settled.</summary>
        internal const int IssueCooldownDays = 90;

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
            if (!TryGetResolutionContext(settlement, out Settlement governorSettlement, out Hero governor, out MobileParty garrison))
                return;

            var issues = FindIssuesForSettlement(settlement);
            if (issues.Count == 0)
                return;

            foreach (IssueBase issue in issues)
            {
                if (garrison == null || garrison.MemberRoster.TotalManCount < MinGarrisonForResolution)
                {
                    InformationManager.DisplayMessage(
                        new InformationMessage(
                            $"Governors Handle Issues: Not enough garrison troops in {governorSettlement.Name} to resolve \"{GetIssueName(issue)}\" in {GetIssueLocationDescription(issue, settlement)}.",
                            Colors.Yellow));
                    break;
                }

                ResolveIssue(governorSettlement, governor, garrison, issue);
            }
        }

        /// <summary>
        /// Resolves the settlement and governor context used for issue handling.
        /// Town and castle issues are handled directly, while village issues are
        /// handled by the governor of the bound town or castle.
        /// </summary>
        internal static bool TryGetResolutionContext(
            Settlement settlement,
            out Settlement governorSettlement,
            out Hero governor,
            out MobileParty garrison)
        {
            governorSettlement = null;
            governor = null;
            garrison = null;

            if (settlement == null)
                return false;

            if (settlement.OwnerClan != Clan.PlayerClan)
                return false;

            if (settlement.IsVillage)
            {
                Settlement boundSettlement = settlement.Village?.Bound;
                Hero boundGovernor = boundSettlement?.Town?.Governor;
                MobileParty boundGarrison = boundSettlement?.Town?.GarrisonParty;

                if (boundSettlement == null || boundGovernor == null)
                    return false;

                governorSettlement = boundSettlement;
                governor = boundGovernor;
                garrison = boundGarrison;
                return true;
            }

            if (!settlement.IsTown && !settlement.IsCastle)
                return false;

            if (settlement.Town?.Governor == null)
                return false;

            governorSettlement = settlement;
            governor = settlement.Town.Governor;
            garrison = settlement.Town.GarrisonParty;
            return true;
        }

        /// <summary>
        /// Finds all active issues for the current settlement tick using the same
        /// settlement lookup API as the original mod.
        /// </summary>
        internal static List<IssueBase> FindIssuesForSettlement(Settlement settlement)
        {
            var result = new List<IssueBase>();

            if (settlement == null || Campaign.Current?.IssueManager == null)
                return result;

            IEnumerable<IssueBase> issues;

            try
            {
                issues = IssueManager.GetIssuesInSettlement(settlement, true).ToList();
            }
            catch
            {
                return result;
            }

            foreach (IssueBase issue in issues)
            {
                if (issue == null)
                    continue;

                // Skip issues already being handled by a quest or alternative solution
                if (issue.IsSolvingWithQuest || issue.IsSolvingWithAlternative)
                    continue;

                result.Add(issue);
            }

            return result;
        }

        /// <summary>
        /// Attempts to resolve a single issue, then applies the corresponding
        /// reward and consequence pipeline before reporting the outcome.
        /// </summary>
        internal static void ResolveIssue(
            Settlement settlement,
            Hero governor,
            MobileParty garrison,
            IssueBase issue)
        {
            string governorName = governor?.Name?.ToString() ?? "Unknown Governor";
            string issueName = GetIssueName(issue);
            string issueLocation = GetIssueLocationDescription(issue, settlement);

            try
            {
                bool succeeded = RollResolutionSuccess(issue, governor);

                // The original mod settles issues through the legacy cancel path
                // instead of CompleteIssueWithAiLord.
                CompleteIssue(issue);

                // Apply troop casualties to the garrison after the issue is cleared.
                int troopsLost = ApplyGarrisonCasualties(garrison);

                ApplyResolutionOutcome(issue, governor, succeeded);

                if (!succeeded)
                {
                    InformationManager.DisplayMessage(
                        new InformationMessage(
                            $"Governors Handle Issues: {governorName} failed to solve \"{issueName}\" in {issueLocation}. " +
                            $"({troopsLost} troop(s) lost)",
                            Colors.Red));
                    return;
                }

                InformationManager.DisplayMessage(
                    new InformationMessage(
                        $"Governors Handle Issues: {governorName} solved \"{issueName}\" in {issueLocation}. " +
                        $"({troopsLost} troop(s) lost)",
                        Colors.Green));
            }
            catch (Exception ex)
            {
                InformationManager.DisplayMessage(
                    new InformationMessage(
                        $"Governors Handle Issues: {governorName} failed to solve \"{issueName}\" in {issueLocation}: {ex.Message}",
                        Colors.Red));
            }
        }

        /// <summary>
        /// Returns the display name for the issue shown in player messages.
        /// </summary>
        /// <param name="issue">The issue being resolved.</param>
        /// <returns>A human-readable issue name.</returns>
        internal static string GetIssueName(IssueBase issue)
        {
            return issue?.Title?.ToString() ?? "Unknown Issue";
        }

        /// <summary>
        /// Returns the issue location using the issue settlement when available,
        /// including whether it is a town, castle, or village.
        /// </summary>
        /// <param name="issue">The issue being resolved.</param>
        /// <param name="fallbackSettlement">The governor settlement used as a fallback.</param>
        /// <returns>A human-readable settlement description.</returns>
        internal static string GetIssueLocationDescription(IssueBase issue, Settlement fallbackSettlement)
        {
            Settlement issueSettlement = issue?.IssueSettlement ?? fallbackSettlement;
            string settlementName = issueSettlement?.Name?.ToString() ?? "Unknown Location";

            if (issueSettlement == null)
                return settlementName;

            if (issueSettlement.IsVillage)
                return $"the village of {settlementName}";

            if (issueSettlement.IsCastle)
                return $"the castle of {settlementName}";

            if (issueSettlement.IsTown)
                return $"the town of {settlementName}";

            return settlementName;
        }

        /// <summary>
        /// Determines whether the governor succeeds when the issue has a gameplay
        /// failure risk, following the original mod's skill-based failure formula.
        /// </summary>
        /// <param name="issue">The issue being resolved.</param>
        /// <param name="governor">The governor attempting the resolution.</param>
        /// <returns><c>true</c> when the governor succeeds; otherwise, <c>false</c>.</returns>
        internal static bool RollResolutionSuccess(IssueBase issue, Hero governor)
        {
            if (issue == null || governor == null)
                return true;

            if (!issue.IsThereAlternativeSolution || !issue.AlternativeSolutionHasFailureRisk)
                return true;

            try
            {
                (SkillObject skill, int requiredSkill) = issue.GetAlternativeSolutionSkill(governor);
                if (skill == null)
                    return true;

                int governorSkill = governor.GetSkillValue(skill);
                float failureChance = MBMath.ClampFloat(
                    (float)((requiredSkill - governorSkill) * 0.5 / 100.0),
                    0f,
                    0.9f);

                return MBRandom.RandomFloat > failureChance;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>
        /// Completes an issue using the legacy settlement flow and applies a cooldown
        /// for the issue owner, which mirrors how the original mod clears issues.
        /// </summary>
        /// <param name="issue">The issue to complete.</param>
        internal static void CompleteIssue(IssueBase issue)
        {
            if (issue == null)
                return;

            if (Campaign.Current?.IssueManager != null && issue.IssueOwner != null)
            {
                Campaign.Current.IssueManager.AddIssueCoolDownData(
                    issue.GetType(),
                    new HeroRelatedIssueCoolDownData(issue.IssueOwner, CampaignTime.DaysFromNow(IssueCooldownDays)));
            }

            issue.CompleteIssueWithCancel((TextObject)null);
        }

        /// <summary>
        /// Applies success or failure rewards and consequences after an issue has
        /// been cleared from the campaign.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="governor">The governor who handled the issue.</param>
        /// <param name="succeeded"><c>true</c> when the resolution succeeded.</param>
        internal static void ApplyResolutionOutcome(IssueBase issue, Hero governor, bool succeeded)
        {
            if (issue == null)
                return;

            if (CanUseAlternativeSolutionPipeline(issue))
            {
                InvokeIssueConsequence(issue, governor, succeeded);
                ApplyIssueOwnerRelation(issue, succeeded);

                if (succeeded)
                {
                    ApplyIssueGoldReward(issue);
                    ApplyGovernorSkillReward(issue, governor);
                }

                return;
            }

            if (!succeeded)
                return;

            if (Hero.MainHero != null)
                Hero.MainHero.ChangeHeroGold(BaseGoldReward);

            governor?.AddSkillXp(DefaultSkills.Steward, BaseXpReward);
        }

        /// <summary>
        /// Checks whether a settlement is eligible for governor issue resolution.
        /// </summary>
        internal static bool IsEligibleSettlement(Settlement settlement)
        {
            return TryGetResolutionContext(settlement, out _, out _, out _);
        }

        /// <summary>
        /// Determines whether the issue exposes the alternative-solution hooks
        /// used by the original mod's consequence pipeline.
        /// </summary>
        /// <param name="issue">The issue being resolved.</param>
        /// <returns><c>true</c> when the alternative-solution pipeline can be used.</returns>
        internal static bool CanUseAlternativeSolutionPipeline(IssueBase issue)
        {
            return issue != null && issue.IsThereAlternativeSolution;
        }

        /// <summary>
        /// Invokes the quest's built-in success or failure consequence method under
        /// a tracked context so Harmony patches can attribute the result correctly.
        /// </summary>
        /// <param name="issue">The issue being resolved.</param>
        /// <param name="governor">The governor who handled the issue.</param>
        /// <param name="succeeded"><c>true</c> to invoke success consequences.</param>
        internal static void InvokeIssueConsequence(IssueBase issue, Hero governor, bool succeeded)
        {
            if (!CanUseAlternativeSolutionPipeline(issue) || governor == null)
                return;

            GovernorIssueResolutionContext.Begin(governor, issue, succeeded);

            try
            {
                string methodName = succeeded
                    ? "AlternativeSolutionEndWithSuccessConsequence"
                    : "AlternativeSolutionEndWithFailureConsequence";

                AccessTools.Method(issue.GetType(), methodName)?.Invoke(issue, Array.Empty<object>());
            }
            catch
            {
                // Keep issue resolution robust even when a specific quest consequence fails.
            }
            finally
            {
                GovernorIssueResolutionContext.End();
            }
        }

        /// <summary>
        /// Applies the relation change with the issue owner that Bannerlord exposes
        /// on the issue definition itself.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="succeeded"><c>true</c> when the resolution succeeded.</param>
        internal static void ApplyIssueOwnerRelation(IssueBase issue, bool succeeded)
        {
            if (issue?.IssueOwner == null)
                return;

            int relationChange = issue.RelationshipChangeWithIssueOwner;
            if (succeeded && relationChange <= 0)
                return;

            if (!succeeded && relationChange == 0)
                return;

            ChangeRelationAction.ApplyPlayerRelation(issue.IssueOwner, relationChange, true, true);
        }

        /// <summary>
        /// Applies the issue's gold reward using the same action system the game
        /// uses for alternative solutions.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        internal static void ApplyIssueGoldReward(IssueBase issue)
        {
            int goldReward = GetIssueGoldReward(issue);
            if (goldReward <= 0 || Hero.MainHero == null)
                return;

            GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, goldReward, false);
        }

        /// <summary>
        /// Returns the issue-specific gold reward when it is exposed; otherwise
        /// falls back to the mod's default reward.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <returns>The gold reward to apply.</returns>
        internal static int GetIssueGoldReward(IssueBase issue)
        {
            return GetIssueIntegerProperty(issue, "RewardGold", BaseGoldReward);
        }

        /// <summary>
        /// Applies the governor skill XP reward using the issue's alternative
        /// solution skill and reward values when available.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="governor">The governor who handled the issue.</param>
        internal static void ApplyGovernorSkillReward(IssueBase issue, Hero governor)
        {
            if (governor == null)
                return;

            SkillObject rewardSkill = GetGovernorRewardSkill(issue, governor);
            float rewardXp = GetGovernorRewardXp(issue, governor);

            if (rewardSkill == null || rewardXp <= 0f)
                return;

            governor.AddSkillXp(rewardSkill, rewardXp);
        }

        /// <summary>
        /// Returns the skill that should receive governor XP for the issue.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="governor">The governor who handled the issue.</param>
        /// <returns>The skill to reward.</returns>
        internal static SkillObject GetGovernorRewardSkill(IssueBase issue, Hero governor)
        {
            if (issue == null || governor == null)
                return DefaultSkills.Steward;

            try
            {
                SkillObject rewardSkill = issue.GetAlternativeSolutionSkill(governor).Item1;
                return rewardSkill ?? DefaultSkills.Steward;
            }
            catch
            {
                return DefaultSkills.Steward;
            }
        }

        /// <summary>
        /// Returns the governor XP reward for the issue using the quest reward XP
        /// and troop requirement data when the game exposes them.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="governor">The governor who handled the issue.</param>
        /// <returns>The amount of skill XP to award.</returns>
        internal static float GetGovernorRewardXp(IssueBase issue, Hero governor)
        {
            int baseRewardXp = GetIssueIntegerProperty(issue, "CompanionSkillRewardXP", BaseXpReward);
            int troopRequirement = GetIssueTroopRequirement(issue, governor);

            if (troopRequirement <= 0)
                return baseRewardXp;

            return baseRewardXp * Math.Max(1f, troopRequirement * 0.1f);
        }

        /// <summary>
        /// Returns the troop requirement the game associates with the issue's
        /// alternative solution.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="governor">The governor who handled the issue.</param>
        /// <returns>The troop requirement, or a fallback value.</returns>
        internal static int GetIssueTroopRequirement(IssueBase issue, Hero governor)
        {
            if (issue == null || governor == null)
                return BaseTroopCost;

            try
            {
                if (issue.AlternativeSolutionHasScaledRequiredTroops && Campaign.Current?.Models?.IssueModel != null)
                {
                    return Campaign.Current.Models.IssueModel.GetTroopsRequiredForHero(governor, issue);
                }

                return GetIssueIntegerProperty(issue, "AlternativeSolutionBaseNeededMenCount", BaseTroopCost);
            }
            catch
            {
                return BaseTroopCost;
            }
        }

        /// <summary>
        /// Reads an integer property from an issue via reflection, returning a
        /// fallback value when the property is unavailable.
        /// </summary>
        /// <param name="issue">The resolved issue.</param>
        /// <param name="propertyName">The property name to read.</param>
        /// <param name="fallbackValue">The fallback value to use.</param>
        /// <returns>The reflected property value or the fallback.</returns>
        internal static int GetIssueIntegerProperty(IssueBase issue, string propertyName, int fallbackValue)
        {
            if (issue == null || string.IsNullOrWhiteSpace(propertyName))
                return fallbackValue;

            try
            {
                object value = AccessTools.Property(issue.GetType(), propertyName)?.GetValue(issue);
                return value is int integerValue ? integerValue : fallbackValue;
            }
            catch
            {
                return fallbackValue;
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
