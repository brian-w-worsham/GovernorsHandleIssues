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
