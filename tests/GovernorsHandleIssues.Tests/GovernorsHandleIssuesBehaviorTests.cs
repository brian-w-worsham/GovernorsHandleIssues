using GovernorsHandleIssues;
using Xunit;

namespace GovernorsHandleIssues.Tests
{
    /// <summary>
    /// Unit tests for <see cref="GovernorsHandleIssuesBehavior"/>.
    /// Note: Full integration testing requires a running Bannerlord campaign
    /// (Settlement, Hero, IssueManager, etc.). These tests verify guard logic
    /// and constants.
    /// </summary>
    public class GovernorsHandleIssuesBehaviorTests
    {
        /// <summary>
        /// Verifies that the behavior can be instantiated without errors.
        /// </summary>
        [Fact]
        public void CanInstantiateBehavior()
        {
            var behavior = new GovernorsHandleIssuesBehavior();
            Assert.NotNull(behavior);
        }

        /// <summary>
        /// Verifies that a null settlement is not eligible.
        /// </summary>
        [Fact]
        public void IsEligibleSettlement_NullSettlement_ReturnsFalse()
        {
            bool result = GovernorsHandleIssuesBehavior.IsEligibleSettlement(null);
            Assert.False(result);
        }

        /// <summary>
        /// Verifies that the minimum garrison threshold is reasonable.
        /// </summary>
        [Fact]
        public void MinGarrisonForResolution_IsPositive()
        {
            Assert.True(GovernorsHandleIssuesBehavior.MinGarrisonForResolution > 0);
        }

        /// <summary>
        /// Verifies that the troop cost per issue is less than the minimum garrison.
        /// </summary>
        [Fact]
        public void BaseTroopCost_IsLessThanMinGarrison()
        {
            Assert.True(GovernorsHandleIssuesBehavior.BaseTroopCost < GovernorsHandleIssuesBehavior.MinGarrisonForResolution);
        }

        /// <summary>
        /// Verifies that the gold reward is a positive amount.
        /// </summary>
        [Fact]
        public void BaseGoldReward_IsPositive()
        {
            Assert.True(GovernorsHandleIssuesBehavior.BaseGoldReward > 0);
        }

        /// <summary>
        /// Verifies that the XP reward is a positive amount.
        /// </summary>
        [Fact]
        public void BaseXpReward_IsPositive()
        {
            Assert.True(GovernorsHandleIssuesBehavior.BaseXpReward > 0);
        }

        /// <summary>
        /// Verifies that the issue cooldown window is a positive number of days.
        /// </summary>
        [Fact]
        public void IssueCooldownDays_IsPositive()
        {
            Assert.True(GovernorsHandleIssuesBehavior.IssueCooldownDays > 0);
        }

        /// <summary>
        /// Verifies that completing a null issue is a safe no-op.
        /// </summary>
        [Fact]
        public void CompleteIssue_NullIssue_DoesNotThrow()
        {
            GovernorsHandleIssuesBehavior.CompleteIssue(null);
        }

        /// <summary>
        /// Verifies that null issues do not enter the alternative-solution pipeline.
        /// </summary>
        [Fact]
        public void CanUseAlternativeSolutionPipeline_NullIssue_ReturnsFalse()
        {
            Assert.False(GovernorsHandleIssuesBehavior.CanUseAlternativeSolutionPipeline(null));
        }

        /// <summary>
        /// Verifies that null issues fall back to the configured gold reward.
        /// </summary>
        [Fact]
        public void GetIssueGoldReward_NullIssue_ReturnsFallback()
        {
            Assert.Equal(GovernorsHandleIssuesBehavior.BaseGoldReward, GovernorsHandleIssuesBehavior.GetIssueGoldReward(null));
        }

        /// <summary>
        /// Verifies that null issues fall back to the configured governor XP reward.
        /// </summary>
        [Fact]
        public void GetGovernorRewardXp_NullIssue_ReturnsFallback()
        {
            Assert.Equal(GovernorsHandleIssuesBehavior.BaseXpReward, GovernorsHandleIssuesBehavior.GetGovernorRewardXp(null, null));
        }

        /// <summary>
        /// Verifies that null issue names are formatted safely for notifications.
        /// </summary>
        [Fact]
        public void GetIssueName_NullIssue_ReturnsFallback()
        {
            Assert.Equal("Unknown Issue", GovernorsHandleIssuesBehavior.GetIssueName(null));
        }

        /// <summary>
        /// Verifies that null locations are formatted safely for notifications.
        /// </summary>
        [Fact]
        public void GetIssueLocationDescription_NullValues_ReturnsFallback()
        {
            Assert.Equal("Unknown Location", GovernorsHandleIssuesBehavior.GetIssueLocationDescription(null, null));
        }

        /// <summary>
        /// Verifies that null issue resolution inputs default to success so the
        /// caller can keep using the legacy completion path safely.
        /// </summary>
        [Fact]
        public void RollResolutionSuccess_NullInputs_ReturnsTrue()
        {
            Assert.True(GovernorsHandleIssuesBehavior.RollResolutionSuccess(null, null));
        }

        /// <summary>
        /// Verifies that OnDailyTickSettlement does not throw when called
        /// with a null settlement (should be a no-op).
        /// </summary>
        [Fact]
        public void OnDailyTickSettlement_NullSettlement_DoesNotThrow()
        {
            var behavior = new GovernorsHandleIssuesBehavior();
            behavior.OnDailyTickSettlement(null);
        }
    }
}
