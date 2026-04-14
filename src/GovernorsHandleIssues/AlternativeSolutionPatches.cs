using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Issues;

namespace GovernorsHandleIssues
{
    /// <summary>
    /// Tracks the active issue-resolution consequence call so Harmony patches can
    /// attribute alternative-solution rewards and side effects to the governor.
    /// </summary>
    internal static class GovernorIssueResolutionContext
    {
        /// <summary>The governor currently resolving an issue consequence.</summary>
        internal static Hero CurrentGovernor { get; private set; }

        /// <summary>The issue currently applying consequences.</summary>
        internal static IssueBase CurrentIssue { get; private set; }

        /// <summary>Whether the current context is applying success consequences.</summary>
        internal static bool CallingSuccessConsequence { get; private set; }

        /// <summary>Whether the current context is applying failure consequences.</summary>
        internal static bool CallingFailureConsequence { get; private set; }

        /// <summary>
        /// Returns whether any alternative-solution consequence is currently active.
        /// </summary>
        internal static bool IsActive => CallingSuccessConsequence || CallingFailureConsequence;

        /// <summary>
        /// Begins a tracked consequence scope for an issue resolution.
        /// </summary>
        /// <param name="governor">The governor resolving the issue.</param>
        /// <param name="issue">The issue applying consequences.</param>
        /// <param name="succeeded"><c>true</c> for a success consequence.</param>
        internal static void Begin(Hero governor, IssueBase issue, bool succeeded)
        {
            CurrentGovernor = governor;
            CurrentIssue = issue;
            CallingSuccessConsequence = succeeded;
            CallingFailureConsequence = !succeeded;
        }

        /// <summary>
        /// Clears the tracked consequence scope.
        /// </summary>
        internal static void End()
        {
            CurrentGovernor = null;
            CurrentIssue = null;
            CallingSuccessConsequence = false;
            CallingFailureConsequence = false;
        }
    }

    /// <summary>
    /// Redirects the game's alternative-solution hero lookup to the active
    /// governor while issue consequences are being applied.
    /// </summary>
    [HarmonyPatch]
    internal static class AlternativeSolutionHeroPatch
    {
        /// <summary>
        /// Locates the alternative-solution hero getter on <see cref="IssueBase"/>.
        /// </summary>
        /// <returns>The getter method to patch.</returns>
        private static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(IssueBase), "AlternativeSolutionHero");
        }

        /// <summary>
        /// Replaces the alternative-solution hero with the active governor.
        /// </summary>
        /// <param name="__result">The hero selected by the game.</param>
        private static void Postfix(ref Hero __result)
        {
            if (!GovernorIssueResolutionContext.IsActive || GovernorIssueResolutionContext.CurrentGovernor == null)
                return;

            __result = GovernorIssueResolutionContext.CurrentGovernor;
        }
    }

    /// <summary>
    /// Suppresses negative player-relation changes emitted during successful
    /// quest consequences, matching the original mod's behavior.
    /// </summary>
    [HarmonyPatch(typeof(ChangeRelationAction), "ApplyPlayerRelation")]
    internal static class ChangeRelationActionPatch
    {
        /// <summary>
        /// Prevents negative relation changes during success consequences.
        /// </summary>
        /// <param name="relation">The relation delta being applied.</param>
        /// <returns><c>true</c> to allow the original method; otherwise, <c>false</c>.</returns>
        private static bool Prefix(ref int relation)
        {
            if (!GovernorIssueResolutionContext.CallingSuccessConsequence)
                return true;

            return relation >= 0;
        }
    }
}