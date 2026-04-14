using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HarmonyLib;
using Helpers;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v1;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base;
using MCM.Abstractions.Base.PerSave;
using SandBox.CampaignBehaviors;
using SandBox.Issues;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

[assembly: CompilationRelaxations(8)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: Debuggable(DebuggableAttribute.DebuggingModes.Default | DebuggableAttribute.DebuggingModes.DisableOptimizations | DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints | DebuggableAttribute.DebuggingModes.EnableEditAndContinue)]
[assembly: AssemblyTitle("GovernorsHandleIssues")]
[assembly: AssemblyDescription("")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("")]
[assembly: AssemblyProduct("GovernorsHandleIssues")]
[assembly: AssemblyCopyright("Copyright ©  2020")]
[assembly: AssemblyTrademark("")]
[assembly: ComVisible(false)]
[assembly: Guid("c4d9bf14-3031-47fb-b101-5ac554dd264b")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace GovernorsHandleIssues
{
	public class GovernorConstructionBehavior : CampaignBehaviorBase
	{
		private static readonly GHISettings _settings = new GHISettings();

		public bool GovChangedConstChance = _settings.onGovChangedConstChance != 0f && MBRandom.RandomFloat <= _settings.onGovChangedConstChance;

		private Dictionary<Settlement, bool> _playerQueues = new Dictionary<Settlement, bool>();

		public override void RegisterEvents()
		{
			CampaignEvents.WeeklyTickEvent.AddNonSerializedListener((object)this, (Action)OnWeeklyTick);
			CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener((object)this, (Action<Settlement>)OnDailyTickSettlement);
		}

		public override void SyncData(IDataStore dataStore)
		{
			dataStore.SyncData<Dictionary<Settlement, bool>>("_playerQueues", ref _playerQueues);
		}

		private void AddGoldToReserves()
		{
			//IL_0115: Unknown result type (might be due to invalid IL or missing references)
			//IL_011f: Expected O, but got Unknown
			//IL_011f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0129: Expected O, but got Unknown
			foreach (Settlement item in (List<Settlement>)(object)Settlement.All)
			{
				if (item.Town == null || (!item.IsTown && !item.IsCastle))
				{
					continue;
				}
				Clan ownerClan = item.OwnerClan;
				if (ownerClan == null)
				{
					continue;
				}
				int num = (item.IsCastle ? (_settings.reserveMin / 2 * ownerClan.Tier) : (_settings.reserveMin * ownerClan.Tier));
				if (ownerClan.Gold >= num * 5 && num > 0)
				{
					ownerClan.Leader.ChangeHeroGold(-num);
					Town town = item.Town;
					town.BoostBuildingProcess += num;
					if (_settings.debugMode)
					{
						MBTextManager.SetTextVariable("GOLD", num);
						MBTextManager.SetTextVariable("SETTLEMENT", ((SettlementComponent)item.Town).Name, false);
						string text = "{=GHI4YK0q6PCL}{GOLD}{GOLD_ICON} transferred to {SETTLEMENT}{.o} reserve.";
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject(text, (Dictionary<string, object>)null)).ToString()));
					}
				}
			}
		}

		private void OnWeeklyTick()
		{
			//IL_008e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0093: Unknown result type (might be due to invalid IL or missing references)
			//IL_009d: Expected O, but got Unknown
			try
			{
				if (Hero.MainHero != null && Hero.MainHero.IsAlive && _settings.handleConstructions && _settings.goldtoReserves && _settings.weeklyGoldChance != 0f && MBRandom.RandomFloat <= _settings.weeklyGoldChance)
				{
					AddGoldToReserves();
				}
			}
			catch (Exception ex)
			{
				if (_settings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage(ex.Message.ToString(), Colors.Red));
				}
			}
		}

		private void OnDailyTickSettlement(Settlement settlement)
		{
			//IL_007b: Unknown result type (might be due to invalid IL or missing references)
			//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
			//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
			//IL_00bb: Expected O, but got Unknown
			try
			{
				if (Hero.MainHero != null && Hero.MainHero.IsAlive && ShouldManageConsts(settlement) && _settings.dailyConstChance != 0f && MBRandom.RandomFloat <= _settings.dailyConstChance)
				{
					ManageConstQueue(settlement);
				}
			}
			catch (Exception ex)
			{
				if (_settings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("An error occured on daily tick for {SETT}: ", (Dictionary<string, object>)null).SetTextVariable("SETT", settlement.Name))?.ToString() + ex.Message.ToString(), Colors.Red));
				}
			}
		}

		public bool ShouldManageConsts(Settlement settlement)
		{
			return settlement != null && settlement.Town != null && settlement.Town.Governor != null && (settlement.IsTown || settlement.IsCastle) && settlement.OwnerClan != null && ((settlement.OwnerClan == Hero.MainHero.Clan) ? _settings.handleConstructions : (_settings.handleConstructions && _settings.constForAI));
		}

		public void ManageConstQueue(Settlement settlement)
		{
			//IL_00f9: Unknown result type (might be due to invalid IL or missing references)
			//IL_0103: Expected O, but got Unknown
			//IL_0103: Unknown result type (might be due to invalid IL or missing references)
			//IL_0108: Unknown result type (might be due to invalid IL or missing references)
			//IL_0112: Expected O, but got Unknown
			//IL_022b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0235: Expected O, but got Unknown
			//IL_0235: Unknown result type (might be due to invalid IL or missing references)
			//IL_023a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0244: Expected O, but got Unknown
			//IL_036e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0378: Expected O, but got Unknown
			//IL_0378: Unknown result type (might be due to invalid IL or missing references)
			//IL_0382: Expected O, but got Unknown
			Town town = settlement.Town;
			if (town == null)
			{
				return;
			}
			List<Building> list = town.BuildingsInProgress.Where((Building b) => !b.BuildingType.IsDailyProject).ToList();
			int count = list.Count;
			if (HasPlayerQueue(settlement, list) && count >= 2)
			{
				_playerQueues[settlement] = true;
				return;
			}
			int num = 2 - count;
			if (num <= 0)
			{
				return;
			}
			MBTextManager.SetTextVariable("SETTLEMENT", settlement.Name, false);
			List<Building> buildings = GetBuildings(town);
			if (buildings.Count == 0)
			{
				if ((_settings.logHandledConsToChat && town.OwnerClan == Hero.MainHero.Clan) || _settings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIrhulSKatb}All building levels are max in {SETTLEMENT}.", (Dictionary<string, object>)null)).ToString(), Colors.Yellow));
				}
				return;
			}
			int num2 = 0;
			using List<Building>.Enumerator enumerator = buildings.GetEnumerator();
			if (!enumerator.MoveNext())
			{
				return;
			}
			Building current = enumerator.Current;
			Building building = current;
			if (num2 >= num)
			{
				return;
			}
			if (!list.Any((Building b) => b.BuildingType == building.BuildingType))
			{
				town.BuildingsInProgress.Enqueue(building);
				num2++;
				if (_settings.debugMode || (settlement.OwnerClan == Hero.MainHero.Clan && _settings.logHandledConsToChat))
				{
					MBTextManager.SetTextVariable("GOV", (town.Governor.Name != (TextObject)null) ? town.Governor.Name : null, false);
					MBTextManager.SetTextVariable("NAME", building.Name, false);
					MBTextManager.SetTextVariable("COST", building.GetConstructionCost());
					InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIZkr7ugpBc}{NAME} queued in {SETTLEMENT} by {GOV}. Cost: {COST}{GOLD_ICON}", (Dictionary<string, object>)null)).ToString(), Colors.Green));
				}
				if (town.Governor != null && _settings.governorsGainXP)
				{
					float num3 = MBRandom.RandomInt(60, 2850);
					SkillObject val = ((MBRandom.RandomFloat >= 0.4f) ? DefaultSkills.Engineering : DefaultSkills.Leadership);
					int skillValue = town.Governor.GetSkillValue(val);
					town.Governor.AddSkillXp(val, num3);
					if (_settings.debugMode && skillValue < town.Governor.GetSkillValue(val))
					{
						MBTextManager.SetTextVariable("PLURAL", (town.Governor.GetSkillValue(val) - skillValue > 1) ? 1 : 0);
						MBTextManager.SetTextVariable("GAINED_POINTS", town.Governor.GetSkillValue(val) - skillValue);
						MBTextManager.SetTextVariable("SKILL_NAME", (object)val);
						MBTextManager.SetTextVariable("UPDATED_SKILL_LEVEL", town.Governor.GetSkillValue(val));
						StringHelpers.SetCharacterProperties("HERO", town.Governor.CharacterObject, (TextObject)null, false);
						MBTextManager.SetTextVariable("LINK", town.Governor.Name, false);
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=EMVLtu5L}{HERO.LINK} gained {?PLURAL}{GAINED_POINTS} skill points{?}a skill point{\\?} in {SKILL_NAME} and is now {UPDATED_SKILL_LEVEL}.", (Dictionary<string, object>)null)).ToString()));
					}
				}
			}
			else if (num2 > 0)
			{
				_playerQueues[settlement] = false;
			}
		}

		private bool HasPlayerQueue(Settlement settlement, List<Building> currentQueue)
		{
			if (_playerQueues.ContainsKey(settlement))
			{
				if (currentQueue.Count >= 2)
				{
					return _playerQueues[settlement];
				}
				_playerQueues[settlement] = false;
				return false;
			}
			if (currentQueue.Count > 0)
			{
				List<Building> buildings = GetBuildings(settlement.Town);
				if (buildings.Count > 0)
				{
					Building val = currentQueue[0];
					Building val2 = buildings.FirstOrDefault((Building b) => !currentQueue.Any((Building q) => q.BuildingType == b.BuildingType));
					if (val2 != null && val.GetConstructionCost() > val2.GetConstructionCost())
					{
						return true;
					}
				}
			}
			return false;
		}

		private List<Building> GetBuildings(Town town)
		{
			return (from b in (IEnumerable<Building>)town.Buildings
				where b != null && !b.BuildingType.IsDailyProject && b.BuildingProgress <= 0f && b.CurrentLevel < 3
				orderby b.BuildingProgress descending, b.GetConstructionCost() descending
				select b).ToList();
		}
	}
	internal class GovernorsBosstModel : DefaultBuildingConstructionModel
	{
		private static readonly GHISettings _settings = new GHISettings();

		internal DefaultBuildingConstructionModel _defaultModel = new DefaultBuildingConstructionModel();

		public override int GetBoostCost(Town town)
		{
			if (_settings.handleConstructions)
			{
				bool num;
				if (town.OwnerClan != Hero.MainHero.Clan)
				{
					if (!_settings.boostConstructions)
					{
						goto IL_006e;
					}
					num = _settings.boostForAI;
				}
				else
				{
					num = _settings.boostConstructions;
				}
				if (num)
				{
					return ((SettlementComponent)town).IsCastle ? _settings.castleBoostCost : _settings.townBoostCost;
				}
			}
			goto IL_006e;
			IL_006e:
			return ((BuildingConstructionModel)_defaultModel).GetBoostCost(town);
		}

		public override int GetBoostAmount(Town town)
		{
			if (_settings.handleConstructions)
			{
				bool num;
				if (town.OwnerClan != Hero.MainHero.Clan)
				{
					if (!_settings.boostConstructions)
					{
						goto IL_0118;
					}
					num = _settings.boostForAI;
				}
				else
				{
					num = _settings.boostConstructions;
				}
				if (num)
				{
					float num2 = ((BuildingConstructionModel)this).GetBoostCost(town);
					float num3 = num2 * _settings.constMultiplier * 0.1f;
					int num4 = (((SettlementComponent)town).IsCastle ? _settings.castleBoostBonus : _settings.townBoostBonus);
					float num5 = 0f;
					if (town.Governor != null && town.Governor.GetPerkValue(Steward.Relocation))
					{
						num5 += Steward.Relocation.SecondaryBonus;
					}
					if (town.Governor != null && town.Governor.GetPerkValue(Trade.SpringOfGold))
					{
						num5 += Trade.SpringOfGold.SecondaryBonus;
					}
					return (int)Math.Max(num4 + (int)((float)num4 * num5), num3 + (float)(int)(num3 * num5));
				}
			}
			goto IL_0118;
			IL_0118:
			return ((BuildingConstructionModel)_defaultModel).GetBoostAmount(town);
		}
	}
	internal sealed class GHISettings
	{
		private bool _handleConstructions = true;

		private bool _constForAI = false;

		private bool _logHandledIssuesToChat = true;

		private bool _logHandledConsToChat = true;

		private bool _govNotifications = false;

		private bool _autoResolveAcceptedQuests = false;

		private bool _resolveIssuesForAI = false;

		private bool _debugMode = false;

		private bool _enableQuestResolutionMode = true;

		private bool _governorSkillCheck = false;

		private bool _questsCanFail = true;

		private bool _troopsCanBeKilled = true;

		private bool _governorsGainXP = true;

		private bool _troopsGainXP = true;

		private bool _successConsequences = true;

		private bool _failureConsequences = true;

		private bool _oldSchoolResolutionForNoAlternative = true;

		private bool _oldSchoolResolutionForDisabledIssues = false;

		private float _goldAwardPercent = 0.5f;

		private float _relationAwardPercent = 0.75f;

		private float _renownAwardPercent = 1f;

		private float _casualtyScaling = 1f;

		private float _skillCheckScaling = 1f;

		private float _traitScaling = 0.35f;

		private float _issueFrequencyPercent = 0.4f;

		private int _issueCooldownDays = 90;

		private int _notificationFrequencyDays = 2;

		private bool _goldNotifications = true;

		private bool _relationChangeNotifications = false;

		private bool _renownGainNotifications = false;

		private bool _showSuccessChance = false;

		private bool _TraitXPNotifications = false;

		private bool _enableTraitXP = true;

		private bool _mercyPatch = true;

		private bool _blockNegative = false;

		private bool _TraitXPToPlayer = true;

		private bool _destroyHideouts = false;

		private bool _goldtoReserves = false;

		private int _reserveMin = 50;

		private float _dailyConstChance = 0.02f;

		private float _onGovChangedConstChance = 0.05f;

		private float _onLevelupChance = 0.15f;

		private float _weeklyGoldChance = 0.04f;

		private float _onGovChangedGoldChance = 0.1f;

		private bool _boostConstructions = false;

		private bool _boostForAI = false;

		private float _constMultiplier = 1f;

		private int _townBoostCost = 500;

		private int _townBoostBonus = 50;

		private int _castleBoostCost = 250;

		private int _castleBoostBonus = 20;

		public bool handleConstructions
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _handleConstructions : PerSaveSettings<GHISettingsMCM>.Instance.handleConstructions;
			}
			set
			{
				_handleConstructions = value;
			}
		}

		public bool constForAI
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _constForAI : PerSaveSettings<GHISettingsMCM>.Instance.constForAI;
			}
			set
			{
				_constForAI = value;
			}
		}

		public bool logHandledIssuesToChat
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _logHandledIssuesToChat : PerSaveSettings<GHISettingsMCM>.Instance.logHandledIssuesToChat;
			}
			set
			{
				_logHandledIssuesToChat = value;
			}
		}

		public bool logHandledConsToChat
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _logHandledConsToChat : PerSaveSettings<GHISettingsMCM>.Instance.logHandledConsToChat;
			}
			set
			{
				_logHandledConsToChat = value;
			}
		}

		public bool govNotifications
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _govNotifications : PerSaveSettings<GHISettingsMCM>.Instance.govNotifications;
			}
			set
			{
				_govNotifications = value;
			}
		}

		public bool autoResolveAcceptedQuests
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _autoResolveAcceptedQuests : PerSaveSettings<GHISettingsMCM>.Instance.autoResolveAcceptedQuests;
			}
			set
			{
				_autoResolveAcceptedQuests = value;
			}
		}

		public bool resolveIssuesForAI
		{
			get
			{
				return ((PerSaveSettings<GHISettingsMCM>.Instance == null) ? _resolveIssuesForAI : PerSaveSettings<GHISettingsMCM>.Instance.resolveIssuesForAI) && ((List<Settlement>)(object)Clan.PlayerClan.Settlements).Count >= 0;
			}
			set
			{
				_resolveIssuesForAI = value;
			}
		}

		public bool debugMode
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _debugMode : PerSaveSettings<GHISettingsMCM>.Instance.debugMode;
			}
			set
			{
				_debugMode = value;
			}
		}

		public bool enableQuestResolutionMode
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _enableQuestResolutionMode : PerSaveSettings<GHISettingsMCM>.Instance.enableQuestResolutionMode;
			}
			set
			{
				_enableQuestResolutionMode = value;
			}
		}

		public bool governorSkillCheck
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _governorSkillCheck : PerSaveSettings<GHISettingsMCM>.Instance.governorSkillCheck;
			}
			set
			{
				_governorSkillCheck = value;
			}
		}

		public bool questsCanFail
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _questsCanFail : PerSaveSettings<GHISettingsMCM>.Instance.questsCanFail;
			}
			set
			{
				_questsCanFail = value;
			}
		}

		public bool troopsCanBeKilled
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _troopsCanBeKilled : PerSaveSettings<GHISettingsMCM>.Instance.troopsCanBeKilled;
			}
			set
			{
				_troopsCanBeKilled = value;
			}
		}

		public bool governorsGainXP
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _governorsGainXP : PerSaveSettings<GHISettingsMCM>.Instance.governorsGainXP;
			}
			set
			{
				_governorsGainXP = value;
			}
		}

		public bool troopsGainXP
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _troopsGainXP : PerSaveSettings<GHISettingsMCM>.Instance.troopsGainXP;
			}
			set
			{
				_troopsGainXP = value;
			}
		}

		public bool successConsequences
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _successConsequences : PerSaveSettings<GHISettingsMCM>.Instance.successConsequences;
			}
			set
			{
				_successConsequences = value;
			}
		}

		public bool failureConsequences
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _failureConsequences : PerSaveSettings<GHISettingsMCM>.Instance.failureConsequences;
			}
			set
			{
				_failureConsequences = value;
			}
		}

		public bool oldSchoolResolutionForNoAlternative
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _oldSchoolResolutionForNoAlternative : PerSaveSettings<GHISettingsMCM>.Instance.oldSchoolResolutionForNoAlternative;
			}
			set
			{
				_oldSchoolResolutionForNoAlternative = value;
			}
		}

		public bool oldSchoolResolutionForDisabledIssues
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _oldSchoolResolutionForDisabledIssues : PerSaveSettings<GHISettingsMCM>.Instance.oldSchoolResolutionForDisabledIssues;
			}
			set
			{
				_oldSchoolResolutionForDisabledIssues = value;
			}
		}

		public float goldAwardPercent
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _goldAwardPercent : PerSaveSettings<GHISettingsMCM>.Instance.goldAwardPercent;
			}
			set
			{
				_goldAwardPercent = value;
			}
		}

		public float relationAwardPercent
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _relationAwardPercent : PerSaveSettings<GHISettingsMCM>.Instance.relationAwardPercent;
			}
			set
			{
				_relationAwardPercent = value;
			}
		}

		public float renownAwardPercent
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _renownAwardPercent : PerSaveSettings<GHISettingsMCM>.Instance.renownAwardPercent;
			}
			set
			{
				_renownAwardPercent = value;
			}
		}

		public float casualtyScaling
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _casualtyScaling : PerSaveSettings<GHISettingsMCM>.Instance.casualtyScaling;
			}
			set
			{
				_casualtyScaling = value;
			}
		}

		public float skillCheckScaling
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _skillCheckScaling : PerSaveSettings<GHISettingsMCM>.Instance.skillCheckScaling;
			}
			set
			{
				_skillCheckScaling = value;
			}
		}

		public float traitScaling
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _traitScaling : PerSaveSettings<GHISettingsMCM>.Instance.traitScaling;
			}
			set
			{
				_traitScaling = value;
			}
		}

		public float issueFrequencyPercent
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _issueFrequencyPercent : PerSaveSettings<GHISettingsMCM>.Instance.issueFrequencyPercent;
			}
			set
			{
				_issueFrequencyPercent = value;
			}
		}

		public int issueCooldownDays
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _issueCooldownDays : PerSaveSettings<GHISettingsMCM>.Instance.issueCooldownDays;
			}
			set
			{
				_issueCooldownDays = value;
			}
		}

		public int notificationFrequencyDays
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _notificationFrequencyDays : PerSaveSettings<GHISettingsMCM>.Instance.notificationFrequencyDays;
			}
			set
			{
				_notificationFrequencyDays = value;
			}
		}

		public bool goldNotifications
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _goldNotifications : PerSaveSettings<GHISettingsMCM>.Instance.goldNotifications;
			}
			set
			{
				_goldNotifications = value;
			}
		}

		public bool relationChangeNotifications
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _relationChangeNotifications : PerSaveSettings<GHISettingsMCM>.Instance.relationChangeNotifications;
			}
			set
			{
				_relationChangeNotifications = value;
			}
		}

		public bool renownGainNotifications
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _renownGainNotifications : PerSaveSettings<GHISettingsMCM>.Instance.renownGainNotifications;
			}
			set
			{
				_renownGainNotifications = value;
			}
		}

		public bool showSuccessChance
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _showSuccessChance : PerSaveSettings<GHISettingsMCM>.Instance.showSuccessChance;
			}
			set
			{
				_showSuccessChance = value;
			}
		}

		public bool TraitXPNotifications
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _TraitXPNotifications : PerSaveSettings<GHISettingsMCM>.Instance.TraitXPNotifications;
			}
			set
			{
				_TraitXPNotifications = value;
			}
		}

		public bool enableTraitXP
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _enableTraitXP : PerSaveSettings<GHISettingsMCM>.Instance.enableTraitXP;
			}
			set
			{
				_enableTraitXP = value;
			}
		}

		public bool mercyPatch
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _mercyPatch : PerSaveSettings<GHISettingsMCM>.Instance.mercyPatch;
			}
			set
			{
				_mercyPatch = value;
			}
		}

		public bool blockNegative
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _blockNegative : PerSaveSettings<GHISettingsMCM>.Instance.blockNegative;
			}
			set
			{
				_blockNegative = value;
			}
		}

		public bool TraitXPToPlayer
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _TraitXPToPlayer : PerSaveSettings<GHISettingsMCM>.Instance.TraitXPToPlayer;
			}
			set
			{
				_TraitXPToPlayer = value;
			}
		}

		public bool destroyHideouts
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _destroyHideouts : PerSaveSettings<GHISettingsMCM>.Instance.destroyHideouts;
			}
			set
			{
				_destroyHideouts = value;
			}
		}

		public bool goldtoReserves
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _goldtoReserves : PerSaveSettings<GHISettingsMCM>.Instance.goldtoReserves;
			}
			set
			{
				_goldtoReserves = value;
			}
		}

		public int reserveMin
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _reserveMin : PerSaveSettings<GHISettingsMCM>.Instance.reserveMin;
			}
			set
			{
				_reserveMin = value;
			}
		}

		public float dailyConstChance
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _dailyConstChance : PerSaveSettings<GHISettingsMCM>.Instance.dailyConstChance;
			}
			set
			{
				_dailyConstChance = value;
			}
		}

		public float onGovChangedConstChance
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _onGovChangedConstChance : PerSaveSettings<GHISettingsMCM>.Instance.onGovChangedConstChance;
			}
			set
			{
				_onGovChangedConstChance = value;
			}
		}

		public float onLevelupChance
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _onLevelupChance : PerSaveSettings<GHISettingsMCM>.Instance.onLevelupChance;
			}
			set
			{
				_onLevelupChance = value;
			}
		}

		public float weeklyGoldChance
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _weeklyGoldChance : PerSaveSettings<GHISettingsMCM>.Instance.weeklyGoldChance;
			}
			set
			{
				_weeklyGoldChance = value;
			}
		}

		public float onGovChangedGoldChance
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _onGovChangedGoldChance : PerSaveSettings<GHISettingsMCM>.Instance.onGovChangedGoldChance;
			}
			set
			{
				_onGovChangedGoldChance = value;
			}
		}

		public bool boostConstructions
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _boostConstructions : PerSaveSettings<GHISettingsMCM>.Instance.boostConstructions;
			}
			set
			{
				_boostConstructions = value;
			}
		}

		public bool boostForAI
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _boostForAI : PerSaveSettings<GHISettingsMCM>.Instance.boostForAI;
			}
			set
			{
				_boostForAI = value;
			}
		}

		public float constMultiplier
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _constMultiplier : PerSaveSettings<GHISettingsMCM>.Instance.constMultiplier;
			}
			set
			{
				_constMultiplier = value;
			}
		}

		public int townBoostCost
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _townBoostCost : PerSaveSettings<GHISettingsMCM>.Instance.townBoostCost;
			}
			set
			{
				_townBoostCost = value;
			}
		}

		public int townBoostBonus
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _townBoostBonus : PerSaveSettings<GHISettingsMCM>.Instance.townBoostBonus;
			}
			set
			{
				_townBoostBonus = value;
			}
		}

		public int castleBoostCost
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _castleBoostCost : PerSaveSettings<GHISettingsMCM>.Instance.castleBoostCost;
			}
			set
			{
				_castleBoostCost = value;
			}
		}

		public int castleBoostBonus
		{
			get
			{
				return (PerSaveSettings<GHISettingsMCM>.Instance == null) ? _castleBoostBonus : PerSaveSettings<GHISettingsMCM>.Instance.castleBoostBonus;
			}
			set
			{
				_castleBoostBonus = value;
			}
		}

		public bool AutoResolveEnabledForQuestType(IssueBase issue)
		{
			if (PerSaveSettings<GHISettingsMCM>.Instance == null)
			{
				return true;
			}
			Type type = ((object)issue).GetType();
			if (!PerSaveSettings<GHISettingsMCM>.Instance.ArtisanCantSellProductsAtAFairPrice && type == typeof(ArtisanCantSellProductsAtAFairPriceIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.ArtisanOverpricedGoods && type == typeof(ArtisanOverpricedGoodsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.BettingFraud && type == typeof(BettingFraudIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.CapturedByBountyHunters && type == typeof(CapturedByBountyHuntersIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.CaravanAmbush && type == typeof(CaravanAmbushIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.EscortMerchantCaravan && type == typeof(EscortMerchantCaravanIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.ExtortionByDeserters && type == typeof(ExtortionByDesertersIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.GangLeaderNeedsRecruits && type == typeof(GangLeaderNeedsRecruitsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.SpecialWeaponOrder && type == typeof(GangLeaderNeedsSpecialWeaponsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.GangLeaderNeedsToOffloadStolenGoods && type == typeof(GangLeaderNeedsToOffloadStolenGoodsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.GangLeaderNeedsWeapons && type == typeof(GangLeaderNeedsWeaponsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.HeadmanNeedsGrain && type == typeof(HeadmanNeedsGrainIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.HeadmanNeedsToDeliverAHerd && type == typeof(HeadmanNeedsToDeliverAHerdIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.HeadmanVillageNeedsDraughtAnimals && type == typeof(HeadmanVillageNeedsDraughtAnimalsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.LandLordCompanyOfTrouble && type == typeof(LandLordCompanyOfTroubleIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.LandlordNeedsAccessToVillageCommons && type == typeof(LandlordNeedsAccessToVillageCommonsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.LandLordNeedsManualLaborers && type == typeof(LandLordNeedsManualLaborersIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.LandLordTheArtOfTheTrade && type == typeof(LandLordTheArtOfTheTradeIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.LandlordTrainingForRetainers && type == typeof(LandlordTrainingForRetainersIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.MerchantArmyOfPoachers && type == typeof(MerchantArmyOfPoachersIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.MerchantNeedsHelpWithOutlaws && type == typeof(MerchantNeedsHelpWithOutlawsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.NearbyBanditBase && type == typeof(NearbyBanditBaseIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.VillageNeedsTools && type == typeof(VillageNeedsToolsIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.FamilyFeud && type == typeof(FamilyFeudIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.NotableWantsDaughterFound && type == typeof(NotableWantsDaughterFoundIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.RivalGangMovingIn && type == typeof(RivalGangMovingInIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.RuralNotableInnAndOut && type == typeof(RuralNotableInnAndOutIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.TheSpyParty && type == typeof(TheSpyPartyIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.SnareTheWealthy && type == typeof(SnareTheWealthyIssue))
			{
				return false;
			}
			if (!PerSaveSettings<GHISettingsMCM>.Instance.VillageNeedsCraftingMaterials && type == typeof(VillageNeedsCraftingMaterialsIssue))
			{
				return false;
			}
			return true;
		}
	}
	internal sealed class GHISettingsMCM : AttributePerSaveSettings<GHISettingsMCM>
	{
		private bool _useStandardOptionScreen = false;

		public override string Id => "GovernorsHandleIssues_v1";

		public override string DisplayName => "Governors Handle Issues";

		public override string FolderName => "GovernorsHandleIssues";

		[SettingPropertyBool("{=GHIjHuLKGJmf}Governor Change Notifications", RequireRestart = false, Order = 1, HintText = "{=GHIKdCkmjg0g}Displays a text of log of governor changes in the chat box.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 0)]
		public bool govNotifications { get; set; } = false;

		[SettingPropertyBool("{=GHIDJSDN7P6B}Governors Gain XP", Order = 2, RequireRestart = false, HintText = "{=GHIDEqrred0D}Governors gain experience from successful missions or constructions. One of the quest's required skills will be chosen to increase, or Charm if there are no requirements.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 3)]
		public bool governorsGainXP { get; set; } = true;

		[SettingProperty("{=GHIdAFDIGyUg}Log Handled Issues to Chat", RequireRestart = false, Order = 3, HintText = "{=GHIwQcXz9OMZ}Displays a text log of resolved issues in the chat box.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 0)]
		public bool logHandledIssuesToChat { get; set; } = true;

		[SettingProperty("{=GHIhGrrr1RXk}Log Handled Constructions to Chat", RequireRestart = false, Order = 4, HintText = "{=GHIa4NuQDM30}Displays a text log of building progress in the chat box.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 0)]
		public bool logHandledConsToChat { get; set; } = true;

		[SettingProperty("{=GHIu479VJcyI}Auto Resolve Accepted Quests", RequireRestart = false, Order = 5, HintText = "{=GHIuH3h5b1sU}Governors will resolve quests even if you've accepted them.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 0)]
		public bool autoResolveAcceptedQuests { get; set; } = false;

		[SettingProperty("{=GHIzGRrUupd8}AI Clan Governors Handle Issues", RequireRestart = false, Order = 6, HintText = "{=GHIpUpFzMN0l}All the settings enabled/disabled here will apply to the AI as well. No issues will be resolved for the AI until the player owns at least one settlement.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 0)]
		public bool resolveIssuesForAI { get; set; } = false;

		[SettingProperty("{=GHI2JjOX08wI}Debug Mode", RequireRestart = false, Order = 7, HintText = "{=GHIHYi41UEnF}Logs exceptions and such.")]
		[SettingPropertyGroup("{=GHIUeMIrohy9}General Settings", GroupOrder = 0)]
		public bool debugMode { get; set; } = false;

		[SettingPropertyBool("{=GHIqlExnAON7}Handle Constructions", Order = 0, RequireRestart = false, IsToggle = true, HintText = "{=GHIrjtYw1cj1}Enable this to allow governors to handle constructions in towns & castles.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions", GroupOrder = 1)]
		public bool handleConstructions { get; set; } = true;

		[SettingPropertyBool("{=GHIvHB1OYQdj}Apply For AI", Order = 1, RequireRestart = false, HintText = "{=GHIXRiMuPh1C}Enables handle constructions behavior for AI clan settlements.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions", GroupOrder = 1)]
		public bool constForAI { get; set; } = false;

		[SettingPropertyFloatingInteger("{=GHIiqPDj2YGq}Daily Chance", 0f, 1f, "#0%", Order = 2, RequireRestart = false, HintText = "{=GHIfUjg3h2Xi}Daily chance of governors to enqueue constructions.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions", GroupOrder = 1)]
		public float dailyConstChance { get; set; } = 0.02f;

		[SettingPropertyFloatingInteger("{=GHInZyyUaCwv}On Governor Change Chance", 0f, 1f, "#0%", Order = 3, RequireRestart = false, HintText = "{=GHIxN7SKqY3y}Chance of enqueue constructions upon governor change action.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions", GroupOrder = 1)]
		public float onGovChangedConstChance { get; set; } = 0.05f;

		[SettingPropertyFloatingInteger("{=GHIris2xk5b9}On Building Leveled Up Chance", 0f, 1f, "#0%", Order = 4, RequireRestart = false, HintText = "{=GHIf7D9CtPHZ}Chance of enqueue constructions upon a building leveled up.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions", GroupOrder = 1)]
		public float onLevelupChance { get; set; } = 0.15f;

		[SettingPropertyBool("{=GHIpEgZ2PaXZ}Add Gold To Reserves", Order = 0, RequireRestart = false, IsToggle = true, HintText = "{=GHIE2vLttKkt}If enabled, clan leaders can add gold to town/castle reserves.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIpEgZ2PaXZ}Add Gold To Reserves", GroupOrder = 0)]
		public bool goldtoReserves { get; set; } = false;

		[SettingPropertyInteger("{=GHIY3YUzWtI3}Base Gold Amount", 0, 300, "#0", Order = 1, RequireRestart = false, HintText = "{=GHIMj4IBzaJp}Base amount of gold to be added to the reserve by clan leaders. (Gold amount is also depends on clan tier)")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIpEgZ2PaXZ}Add Gold To Reserves", GroupOrder = 0)]
		public int reserveMin { get; set; } = 50;

		[SettingPropertyFloatingInteger("{=GHIU90Ulahxq}Weekly Chance", 0f, 1f, "#0%", Order = 1, RequireRestart = false, HintText = "{=GHIP3PG8lO6j}Weekly chance of gold addition to reserves.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIpEgZ2PaXZ}Add Gold To Reserves", GroupOrder = 0)]
		public float weeklyGoldChance { get; set; } = 0.04f;

		[SettingPropertyFloatingInteger("{=GHInZyyUaCwv}On Governor Change Chance", 0f, 1f, "#0%", Order = 2, RequireRestart = false, HintText = "{=GHIFTvL31C2v}Chance of gold addition to reserves upon governor change action.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIpEgZ2PaXZ}Add Gold To Reserves", GroupOrder = 0)]
		public float onGovChangedGoldChance { get; set; } = 0.1f;

		[SettingPropertyBool("{=GHIqvxgCMEcQ}Boost Constructions", Order = 0, RequireRestart = false, IsToggle = true, HintText = "{=GHIEZGn4Lg1B}Enable this to configure town/castle construction boosts from reserve.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public bool boostConstructions { get; set; } = false;

		[SettingPropertyBool("{=GHIvHB1OYQdj}Apply For AI", Order = 1, RequireRestart = false, HintText = "{=GHIsWfNnMXRb}Enables construction boost configurations for AI clan settlements.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public bool boostForAI { get; set; } = false;

		[SettingPropertyFloatingInteger("{=GHIs4VCo8rBG}Boost Multiplier", 0f, 10f, "#0%", Order = 2, RequireRestart = false, HintText = "{=GHIRD452SZAb}Town/castle boost multiplier. (Boost cost * boost multiplier = boost amount)")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public float constMultiplier { get; set; } = 1f;

		[SettingPropertyInteger("{=GHIjLKzHWzza}Town Boost Cost", 0, 1500, "#0", Order = 3, RequireRestart = false, HintText = "{=GHIIw9VnOeXD}Amount of daily gold to be used to boost constructions for towns.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public int townBoostCost { get; set; } = 500;

		[SettingPropertyInteger("{=GHI9U6lPriqU}Base Town Boost Bonus", 0, 250, "#0", Order = 4, RequireRestart = false, HintText = "{=GHIXS4Wqf3bA}Minimum town construction boost amount.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public int townBoostBonus { get; set; } = 50;

		[SettingPropertyInteger("{=GHI532DP4Tua}Castle Boost Cost", 0, 750, "#0", Order = 5, RequireRestart = false, HintText = "{=GHIi2DNhPQns}Amount of daily gold to be used to boost constructions for castles.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public int castleBoostCost { get; set; } = 250;

		[SettingPropertyInteger("{=GHIFHjuzL4R9}Base Castle Boost Bonus", 0, 100, "#0", Order = 6, RequireRestart = false, HintText = "{=GHIu9G6gHHiE}Minimum castle construction boost amount.")]
		[SettingPropertyGroup("{=GHIqlExnAON7}Handle Constructions/{=GHIqvxgCMEcQ}Boost Constructions", GroupOrder = 1)]
		public int castleBoostBonus { get; set; } = 20;

		[SettingPropertyBool("{=GHI5QP2RLzPJ}Quest Resolution Mode", RequireRestart = false, IsToggle = true, HintText = "{=GHI3iLmG2XPs}Enables quest rewards in addition to auto resolving quests.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool enableQuestResolutionMode { get; set; } = true;

		[SettingPropertyBool("{=GHI1pyFWwGZR}Governor Skill Check", Order = 0, RequireRestart = false, HintText = "{=GHIr4tLFUhJn}Require governors to pass the quest's skill check. Same as the 'send troops' skill check requirements when manually accepting the quest.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool governorSkillCheck { get; set; } = false;

		[SettingPropertyBool("{=GHI4ffYUrKEq}Quests Can Fail", Order = 1, RequireRestart = false, HintText = "{=GHIiZX7n2BYI}Quests initiated by governors to solve issues can fail. The failure chance is the same as the 'send troops' failure chance. It scales down with the relevant governor skills for the issue.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool questsCanFail { get; set; } = true;

		[SettingPropertyBool("{=GHIcxsjMfspO}Troops Can Be Killed", Order = 2, RequireRestart = false, HintText = "{=GHI30miU3Hwy}Your garrison troops can be killed on missions, even if they succeed.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool troopsCanBeKilled { get; set; } = true;

		[SettingPropertyBool("{=GHIGx5MU8sMp}Troops Gain XP", Order = 5, RequireRestart = false, HintText = "{=GHIcTkPHTXRW}Your garrison troops gain experience from successful missions.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool troopsGainXP { get; set; } = true;

		[SettingPropertyBool("{=GHIvXEA4CFfM}Success Rewards", Order = 6, RequireRestart = false, HintText = "{=GHIqK0M3jy8Q}Rewards involve relation gains, notable power gains/losses, settlement prosperity, additional quest-specific skillups, renown gains, and goods.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool successConsequences { get; set; } = true;

		[SettingPropertyBool("{=GHIRck8dwJnq}Failure Consequences", Order = 7, RequireRestart = false, HintText = "{=GHIfPWwEpY2q}Consequences of failure are usually a penalty to whatever you would have been rewarded.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool failureConsequences { get; set; } = true;

		[SettingPropertyBool("{=GHIgJx1Xh3Bv}Auto Resolve Issues That Cannot Be Solved By Companions", Order = 8, RequireRestart = false, HintText = "{=GHI9IssGwMMP}If a quest has no companion resolution option, this enables auto resolving the quest in legacy mode (no rewards/consequences).")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool oldSchoolResolutionForNoAlternative { get; set; } = true;

		[SettingPropertyBool("{=GHI71ITDpfOn}Auto Resolve Disabled Issue Types", Order = 9, RequireRestart = false, HintText = "{=GHIgCG1X34SC}Auto resolves issue types that are disabled in the section below in legacy mode (no rewards/consequences).")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool oldSchoolResolutionForDisabledIssues { get; set; } = false;

		[SettingPropertyBool("{=GHIpT79tUD53}Destroy Hideouts", Order = 10, RequireRestart = false, HintText = "{=GHI8JUMwZrxA}Remove hideouts upon successfully completing quests that involve destroying hideouts.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode", GroupOrder = 3)]
		public bool destroyHideouts { get; set; } = false;

		[SettingPropertyFloatingInteger("{=GHIWPIJC1J4s}Issue Generation Frequency", 0f, 1f, "#0%", Order = 0, RequireRestart = false, HintText = "{=GHIjyh5Z9aMT}Since your governor resolves issues quickly, the game keeps churning them out pretty fast. It's a bit excessive, so this setting turns it down. If you want the game to keep generating issues at normal speed, set this to 100%. Only affects settlements where governors are resolving issues.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHILAccWe5MI}Issue Generation", GroupOrder = 0)]
		public float issueFrequencyPercent { get; set; } = 0.4f;

		[SettingPropertyInteger("{=GHIAnp4g5fcv}Issue Cooldown", 30, 168, "{=GHIKyyuW228J}0 Days", Order = 1, RequireRestart = false, HintText = "{=GHICXddKOHEv}Minimum number of days to wait before generating the same issue for the same notable again.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHILAccWe5MI}Issue Generation", GroupOrder = 0)]
		public int issueCooldownDays { get; set; } = 90;

		[SettingPropertyFloatingInteger("{=GHIbcNlkUmhJ}Gold Rewards", 0f, 1f, "#0%", Order = 0, RequireRestart = false, HintText = "{=GHI0YLQYFHLG}Percentage of normal reward gold to award for governor quest completion.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIDXHQUxlVG}Difficulty Scaling", GroupOrder = 1)]
		public float goldAwardPercent { get; set; } = 0.5f;

		[SettingPropertyFloatingInteger("{=GHIhmENhU2un}Relation Rewards", 0f, 1f, "#0%", Order = 1, RequireRestart = false, HintText = "{=GHIsHK8a1F6M}Percentage of normal relation to award for governor quest completion. Note: this scaling is applied before any bonuses you might get from perks.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIDXHQUxlVG}Difficulty Scaling", GroupOrder = 1)]
		public float relationAwardPercent { get; set; } = 0.75f;

		[SettingPropertyFloatingInteger("{=GHIG2pIBXMaA}Renown Rewards", 0f, 1f, "#0%", Order = 2, RequireRestart = false, HintText = "{=GHIil8Cu134V}Percentage of normal renown to award for governor quest completion.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIDXHQUxlVG}Difficulty Scaling", GroupOrder = 1)]
		public float renownAwardPercent { get; set; } = 1f;

		[SettingPropertyFloatingInteger("{=GHI3BHKZKiZU}Mission Casualties", 0.1f, 2f, "#0%", Order = 3, RequireRestart = false, HintText = "{=GHI9WrjPBqgq}Percentage of normal casualties during missions.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIDXHQUxlVG}Difficulty Scaling", GroupOrder = 1)]
		public float casualtyScaling { get; set; } = 1f;

		[SettingPropertyFloatingInteger("{=GHI3pQUGjAil}Required Governor Skills", 0.1f, 1.2f, "#0%", Order = 4, RequireRestart = false, HintText = "{=GHIRSPmstMc1}If the governor skill check is enabled, use this to scale down the minimum required skills.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIDXHQUxlVG}Difficulty Scaling", GroupOrder = 1)]
		public float skillCheckScaling { get; set; } = 1f;

		[SettingPropertyFloatingInteger("{=GHI7wlppwvGp}Trait XP Rewards", 0.1f, 2f, "#0%", Order = 5, RequireRestart = false, HintText = "{=GHIjParhXtfv}Percentage of normal trait XP award for quest completion.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIDXHQUxlVG}Difficulty Scaling", GroupOrder = 1)]
		public float traitScaling { get; set; } = 0.35f;

		[SettingPropertyInteger("{=GHIdUh1RP2Gv}Notification Frequency", 1, 100, "{=GHIKyyuW228J}0 Days", Order = 0, RequireRestart = false, HintText = "{=GHInyWe06a5K}How often you will be notified when governors need help with a quest for some reason.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHImdRGfdvFj}Notifications", GroupOrder = 2)]
		public int notificationFrequencyDays { get; set; } = 2;

		[SettingPropertyBool("{=GHIp7XtVivMp}Gold Notifications", Order = 1, RequireRestart = false, HintText = "{=GHIuVjN7o09D}Whether or not to display the notification for getting quest reward gold. You'll get the gold either way.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHImdRGfdvFj}Notifications", GroupOrder = 2)]
		public bool goldNotifications { get; set; } = true;

		[SettingPropertyBool("{=GHIxdzeucQPR}Relation Change Notifications", Order = 2, RequireRestart = false, HintText = "{=GHIxsABlmbFD}Display notifications for relation changes with notables.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHImdRGfdvFj}Notifications", GroupOrder = 2)]
		public bool relationChangeNotifications { get; set; } = false;

		[SettingPropertyBool("{=GHIcv9nKbfHS}Renown Notifications", Order = 3, RequireRestart = false, HintText = "{=GHIeA4BEJfOm}Display notifications for renown gain.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHImdRGfdvFj}Notifications", GroupOrder = 2)]
		public bool renownGainNotifications { get; set; } = false;

		[SettingPropertyBool("{=GHIZFpSHMBwe}Trait XP Notifications", Order = 4, RequireRestart = false, HintText = "{=GHIcVHxuUBf4}Display notifications for trait XP gain.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHImdRGfdvFj}Notifications", GroupOrder = 2)]
		public bool TraitXPNotifications { get; set; } = false;

		[SettingPropertyBool("{=GHIwC8HCBkSm}Show Success Chance", Order = 5, RequireRestart = false, HintText = "{=GHI03jc6oIWt}Display the success chance for quests.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHImdRGfdvFj}Notifications", GroupOrder = 2)]
		public bool showSuccessChance { get; set; } = false;

		[SettingPropertyBool("{=GHIj7Dcf1bOp}Enable Trait XP Gain", Order = 1, RequireRestart = false, IsToggle = true, HintText = "{=GHIG4KuhfdiD}Allow trait XP to be awarded for quests completed by your governor.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIGFA2IlBo0}Trait XP", GroupOrder = 3)]
		public bool enableTraitXP { get; set; } = true;

		[SettingPropertyBool("{=GHI1pogdf6jp}Grant Trait XP To Player", Order = 0, RequireRestart = false, HintText = "{=GHIvPAe9NKfn}Instead of granting the trait XP to governor, grant it to player hero.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIGFA2IlBo0}Trait XP", GroupOrder = 3)]
		public bool TraitXPToPlayer { get; set; } = true;

		[SettingPropertyBool("{=GHIHbzsBXDe1}Mercy Patch", Order = 1, RequireRestart = false, HintText = "{=GHIwkURvakkC}The quest 'Landlord Needs Access To Village Commons' gives -20 Mercy on success. There is no quest that grants positive Mercy, so over time you lose Mercy by doing quests. This patches the issue. Only affects quest if completed by your governor.")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIGFA2IlBo0}Trait XP", GroupOrder = 3)]
		public bool mercyPatch { get; set; } = true;

		[SettingPropertyBool("{=GHItLdq5CMbO}Block Negative Trait XP", Order = 2, RequireRestart = false, HintText = "{=GHI5ERH9AAjv}Negative trait XP will be blocked if enabled. (Trait XP won't change.)")]
		[SettingPropertyGroup("{=GHI5QP2RLzPJ}Quest Resolution Mode/{=GHIGFA2IlBo0}Trait XP", GroupOrder = 3)]
		public bool blockNegative { get; set; } = false;

		[SettingProperty("{=GHIq6ixaP5Rg}Artisan Cant Sell Products At A Fair Price", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool ArtisanCantSellProductsAtAFairPrice { get; set; } = true;

		[SettingProperty("{=GHIWSBCr84ED}Overpriced Raw Materials", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool ArtisanOverpricedGoods { get; set; } = true;

		[SettingProperty("{=GHIPcpSKWxCO}Betting Fraud", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool BettingFraud { get; set; } = true;

		[SettingProperty("{=GHIUrmBVvAz3}Captured By Bounty Hunters", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool CapturedByBountyHunters { get; set; } = true;

		[SettingProperty("{=GHIGHgmQnML9}Caravan Ambush", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool CaravanAmbush { get; set; } = true;

		[SettingProperty("{=GHI49ciDdcL7}Escort Merchant Caravan", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool EscortMerchantCaravan { get; set; } = true;

		[SettingProperty("{=GHIZUmxsoOFY}Extortion By Deserters", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool ExtortionByDeserters { get; set; } = true;

		[SettingProperty("{=GHIWu05SJNPb}Gang Leader Needs Recruits", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool GangLeaderNeedsRecruits { get; set; } = true;

		[SettingProperty("{=GHIK15LL4T6}Special Weapon Order", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool SpecialWeaponOrder { get; set; } = true;

		[SettingProperty("{=GHI4qOEPxplY}Gang Leader Needs To Offload Stolen Goods", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool GangLeaderNeedsToOffloadStolenGoods { get; set; } = true;

		[SettingProperty("{=GHIkcjNNaHoL}Gang Leader Needs Weapons", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool GangLeaderNeedsWeapons { get; set; } = true;

		[SettingProperty("{=GHIEibMN2q8c}Headman Needs Grain Seeds", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool HeadmanNeedsGrain { get; set; } = true;

		[SettingProperty("{=GHIOdn2xQzZj}Headman Needs To Deliver A Herd", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool HeadmanNeedsToDeliverAHerd { get; set; } = true;

		[SettingProperty("{=GHIPyjSMzoSE}Village Needs Draught Animals", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool HeadmanVillageNeedsDraughtAnimals { get; set; } = true;

		[SettingProperty("{=GHI8mwNdnoov}Company Of Trouble", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool LandLordCompanyOfTrouble { get; set; } = true;

		[SettingProperty("{=GHIbMZaTqmNh}Landlord Needs Access To Village Commons", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool LandlordNeedsAccessToVillageCommons { get; set; } = true;

		[SettingProperty("{=GHINmN8W2Xa1}Landlord Needs Manual Laborers", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool LandLordNeedsManualLaborers { get; set; } = true;

		[SettingProperty("{=GHIK89cuc3iS}The Art Of The Trade", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool LandLordTheArtOfTheTrade { get; set; } = true;

		[SettingProperty("{=GHIIXdSaj12A}Train troops for Notable", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool LandlordTrainingForRetainers { get; set; } = true;

		[SettingProperty("{=GHIMu1uNcFsu}Army Of Poachers", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool MerchantArmyOfPoachers { get; set; } = true;

		[SettingProperty("{=GHIF5aN52deg}Needs Help With Brigands", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool MerchantNeedsHelpWithOutlaws { get; set; } = true;

		[SettingProperty("{=GHIEqLMw2KrD}Nearby Bandit Base", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool NearbyBanditBase { get; set; } = true;

		[SettingProperty("{=GHIS9fwEXGsj}Village Needs Tools", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool VillageNeedsTools { get; set; } = true;

		[SettingProperty("{=GHIYvfGyckFS}Family Feud", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool FamilyFeud { get; set; } = true;

		[SettingProperty("{=GHIDrM1dOUtz}Notable Wants Daughter Found", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool NotableWantsDaughterFound { get; set; } = true;

		[SettingProperty("{=GHIpQESyMCGg}Rival Gang Moving In", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool RivalGangMovingIn { get; set; } = true;

		[SettingProperty("{=GHIOyEmgGOLL}Inn And Out", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool RuralNotableInnAndOut { get; set; } = true;

		[SettingProperty("{=GHI9RkfnmYId}The Spy Among Us", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool TheSpyParty { get; set; } = true;

		[SettingProperty("{=GHIm28IEXbOk}Snare The Wealthy", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool SnareTheWealthy { get; set; } = true;

		[SettingProperty("{=GHIHpAtnMLuf}Village Needs Crafting Materials", RequireRestart = false, HintText = "{=GHIpOmZYyBEw}Enable or disable auto resolution.")]
		[SettingPropertyGroup("{=GHIRr7ysgTpW}Enable or Disable Issue Types", GroupOrder = 5)]
		public bool VillageNeedsCraftingMaterials { get; set; } = true;

		public bool UseStandardOptionScreen
		{
			get
			{
				return _useStandardOptionScreen;
			}
			set
			{
				if (_useStandardOptionScreen != value)
				{
					_useStandardOptionScreen = value;
					((BaseSettings)this).OnPropertyChanged("UseStandardOptionScreen");
				}
			}
		}
	}
	internal class GovernorsHandleIssuesCampaignBehavior : CampaignBehaviorBase
	{
		private readonly GHISettings _settings;

		private readonly Color Color = Color.ConvertStringToColor("#03fcf8ff");

		internal Dictionary<Type, List<SkillObject>> SkillCache = new Dictionary<Type, List<SkillObject>>();

		internal List<(EquipmentElement, int)> _equipmentToRemove = new List<(EquipmentElement, int)>();

		internal bool CallingSuccessConsequence { get; private set; } = false;

		internal bool CallingFailureConsequence { get; private set; } = false;

		internal bool SolvingForAI { get; private set; } = false;

		internal IssueBase CurrentIssue { get; private set; } = null;

		internal Hero CurrentGovernor { get; private set; } = null;

		public override void RegisterEvents()
		{
			CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener((object)this, (Action<Settlement>)HandleSettlementIssues);
			CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener((object)this, (Action<CampaignGameStarter>)OnSessionLaunched);
			CampaignEvents.MobilePartyCreated.AddNonSerializedListener((object)this, (Action<MobileParty>)OnMobilePartyCreated);
		}

		internal GovernorsHandleIssuesCampaignBehavior()
		{
			//IL_0006: Unknown result type (might be due to invalid IL or missing references)
			//IL_000b: Unknown result type (might be due to invalid IL or missing references)
			_settings = new GHISettings();
		}

		private void OnMobilePartyCreated(MobileParty party)
		{
			//IL_0019: Unknown result type (might be due to invalid IL or missing references)
			//IL_0023: Expected O, but got Unknown
			//IL_0031: Unknown result type (might be due to invalid IL or missing references)
			//IL_003b: Expected O, but got Unknown
			if (party.IsMainParty)
			{
				party.ItemRoster.RosterUpdatedEvent -= new RosterUpdatedEventDelegate(OnInventoryUpdated);
				party.ItemRoster.RosterUpdatedEvent += new RosterUpdatedEventDelegate(OnInventoryUpdated);
			}
		}

		private void OnSessionLaunched(CampaignGameStarter obj)
		{
			//IL_001f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0029: Expected O, but got Unknown
			//IL_003b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0045: Expected O, but got Unknown
			if (MobileParty.MainParty != null)
			{
				MobileParty.MainParty.ItemRoster.RosterUpdatedEvent -= new RosterUpdatedEventDelegate(OnInventoryUpdated);
				MobileParty.MainParty.ItemRoster.RosterUpdatedEvent += new RosterUpdatedEventDelegate(OnInventoryUpdated);
			}
		}

		protected void OnInventoryUpdated(ItemRosterElement item, int count)
		{
			//IL_0030: Unknown result type (might be due to invalid IL or missing references)
			if ((CallingSuccessConsequence || CallingFailureConsequence) && SolvingForAI && count > 0)
			{
				_equipmentToRemove.Add((((ItemRosterElement)(ref item)).EquipmentElement, -count));
			}
		}

		private void HandleSettlementIssues(Settlement settlement)
		{
			Hero val = null;
			Settlement val2 = null;
			SolvingForAI = false;
			if (settlement == null)
			{
				return;
			}
			if (settlement.OwnerClan != Clan.PlayerClan)
			{
				if (!_settings.resolveIssuesForAI)
				{
					return;
				}
				SolvingForAI = true;
			}
			if (settlement.IsTown && settlement.Town != null)
			{
				if (settlement.Town.Governor == null)
				{
					return;
				}
				val = settlement.Town.Governor;
				val2 = settlement;
			}
			else
			{
				if (!settlement.IsVillage || settlement.Village == null)
				{
					return;
				}
				Settlement bound = settlement.Village.Bound;
				object obj;
				if (bound == null)
				{
					obj = null;
				}
				else
				{
					Town town = bound.Town;
					obj = ((town != null) ? town.Governor : null);
				}
				if (obj == null)
				{
					return;
				}
				val = bound.Town.Governor;
				val2 = bound;
			}
			if (val.IsPrisoner || !val.IsActive || !val.IsAlive || val.IsChild || val.IsDead)
			{
				return;
			}
			List<IssueBase> list = IssueManager.GetIssuesInSettlement(settlement, true).ToList();
			foreach (IssueBase item in list)
			{
				CurrentGovernor = null;
				CurrentIssue = null;
				if (item == null || (!_settings.autoResolveAcceptedQuests && (item.IsSolvingWithQuest || item.IsSolvingWithAlternative)))
				{
					continue;
				}
				if (!_settings.AutoResolveEnabledForQuestType(item))
				{
					if (_settings.oldSchoolResolutionForDisabledIssues)
					{
						DoOldSchoolMode(item, val, ((object)settlement.Name)?.ToString());
					}
				}
				else if (!_settings.enableQuestResolutionMode || !DoQuestResolutionMode(item, val2))
				{
					DoOldSchoolMode(item, val, ((object)settlement.Name)?.ToString());
				}
			}
			CurrentGovernor = null;
			CurrentIssue = null;
			SolvingForAI = false;
		}

		private bool DoQuestResolutionMode(IssueBase issue, Settlement settlement)
		{
			//IL_035d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0362: Unknown result type (might be due to invalid IL or missing references)
			//IL_02f6: Unknown result type (might be due to invalid IL or missing references)
			//IL_02fd: Expected O, but got Unknown
			//IL_0340: Unknown result type (might be due to invalid IL or missing references)
			//IL_0345: Unknown result type (might be due to invalid IL or missing references)
			//IL_034f: Expected O, but got Unknown
			//IL_03a3: Unknown result type (might be due to invalid IL or missing references)
			//IL_03aa: Expected O, but got Unknown
			//IL_03ed: Unknown result type (might be due to invalid IL or missing references)
			//IL_03f2: Unknown result type (might be due to invalid IL or missing references)
			//IL_03fc: Expected O, but got Unknown
			//IL_0452: Unknown result type (might be due to invalid IL or missing references)
			//IL_0459: Expected O, but got Unknown
			//IL_049c: Unknown result type (might be due to invalid IL or missing references)
			//IL_04a1: Unknown result type (might be due to invalid IL or missing references)
			//IL_04ab: Expected O, but got Unknown
			//IL_05ae: Unknown result type (might be due to invalid IL or missing references)
			//IL_05b5: Expected O, but got Unknown
			//IL_0616: Unknown result type (might be due to invalid IL or missing references)
			//IL_061b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0625: Expected O, but got Unknown
			//IL_0507: Unknown result type (might be due to invalid IL or missing references)
			//IL_050e: Expected O, but got Unknown
			//IL_0562: Unknown result type (might be due to invalid IL or missing references)
			//IL_0567: Unknown result type (might be due to invalid IL or missing references)
			//IL_0571: Expected O, but got Unknown
			//IL_0687: Unknown result type (might be due to invalid IL or missing references)
			//IL_068c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0696: Expected O, but got Unknown
			//IL_08e3: Unknown result type (might be due to invalid IL or missing references)
			//IL_08ea: Expected O, but got Unknown
			//IL_0a01: Unknown result type (might be due to invalid IL or missing references)
			//IL_0a08: Expected O, but got Unknown
			//IL_0a1f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0a24: Unknown result type (might be due to invalid IL or missing references)
			//IL_0a2e: Expected O, but got Unknown
			//IL_09b8: Unknown result type (might be due to invalid IL or missing references)
			//IL_09b1: Unknown result type (might be due to invalid IL or missing references)
			//IL_09bd: Unknown result type (might be due to invalid IL or missing references)
			//IL_09c7: Expected O, but got Unknown
			object obj;
			if (settlement == null)
			{
				obj = null;
			}
			else
			{
				Town town = settlement.Town;
				obj = ((town != null) ? town.Governor : null);
			}
			Hero val = (Hero)obj;
			if (issue == null || val == null || issue.IsSolvingWithAlternative || issue.AlternativeSolutionSentTroops.Count > 0)
			{
				return true;
			}
			CurrentGovernor = val;
			CurrentIssue = issue;
			string text = ((val.Name == (TextObject)null) ? "-" : ((object)val.Name).ToString());
			Hero issueOwner = issue.IssueOwner;
			Village val2 = ((((issueOwner != null) ? issueOwner.CurrentSettlement : null) != null && issueOwner.CurrentSettlement.IsVillage) ? issueOwner.CurrentSettlement.Village : null);
			string text2 = ((issue.Title == (TextObject)null) ? "-" : ((object)issue.Title).ToString());
			string text3 = ((((issueOwner != null) ? issueOwner.FirstName : null) == (TextObject)null) ? "-" : ((object)issueOwner.FirstName).ToString());
			Town town2 = settlement.Town;
			string text4 = ((((town2 != null) ? ((SettlementComponent)town2).Name : null) == (TextObject)null) ? "-" : ((object)((SettlementComponent)settlement.Town).Name).ToString());
			object obj2;
			if (issueOwner != null)
			{
				Settlement currentSettlement = issueOwner.CurrentSettlement;
				if (((currentSettlement == null) ? null : ((object)currentSettlement.Name)?.ToString()) != null)
				{
					obj2 = ((object)issueOwner.CurrentSettlement.Name).ToString();
					goto IL_0161;
				}
			}
			obj2 = "-";
			goto IL_0161;
			IL_0161:
			string text5 = (string)obj2;
			TroopRoster val3 = null;
			object obj3;
			if (settlement == null)
			{
				obj3 = null;
			}
			else
			{
				Town town3 = settlement.Town;
				if (town3 == null)
				{
					obj3 = null;
				}
				else
				{
					MobileParty garrisonParty = ((Fief)town3).GarrisonParty;
					obj3 = ((garrisonParty != null) ? garrisonParty.MemberRoster : null);
				}
			}
			if (obj3 == null)
			{
				return true;
			}
			val3 = ((Fief)settlement.Town).GarrisonParty.MemberRoster;
			IssueModel issueModel = Campaign.Current.Models.IssueModel;
			int num = val3.TotalRegulars - val3.TotalWoundedRegulars;
			int num2 = (issue.AlternativeSolutionHasScaledRequiredTroops ? issueModel.GetTroopsRequiredForHero(val, issue) : ((int)AccessTools.Property(((object)issue).GetType(), "AlternativeSolutionBaseNeededMenCount").GetValue(issue)));
			(int, int) casualtyForHero = GetCasualtyForHero(issue, val, num2);
			int num3 = (_settings.troopsCanBeKilled ? MBRandom.RandomInt(casualtyForHero.Item1, casualtyForHero.Item2 + 1) : 0);
			float totalXP = (float)(1000.0 + 500.0 * (double)issueModel.GetIssueDifficultyMultiplier());
			if (num3 > 0)
			{
				num3 = (int)Math.Round((float)num3 * 1.11f * _settings.casualtyScaling, MidpointRounding.AwayFromZero);
			}
			if (!issue.AlternativeSolutionHasCasualties)
			{
				num3 = 0;
			}
			if (num2 <= 3)
			{
				num2 = 5;
			}
			if (num2 - num3 < 2)
			{
				num3 = num2 - 2;
			}
			int num4 = num2 - num3;
			if (settlement.Town.IsUnderSiege)
			{
				if (TimeToUpdatePlayer(issue, _settings.notificationFrequencyDays))
				{
					TextObject val4 = new TextObject("{=GHIqXB72vzBu}{GOVERNOR} is currently unable to resolve {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME} because the settlement is under siege.", (Dictionary<string, object>)null);
					val4.SetTextVariable("GOVERNOR", text);
					val4.SetTextVariable("QUEST_NAME", text2);
					val4.SetTextVariable("NOTABLE_NAME", text3);
					val4.SetTextVariable("PLACE_NAME", text5);
					InformationManager.DisplayMessage(new InformationMessage(((object)val4).ToString(), Color));
				}
				return true;
			}
			if (val2 != null && ((object)val2.VillageState/*cast due to .constrained prefix*/).Equals((object)(VillageStates)1))
			{
				if (TimeToUpdatePlayer(issue, _settings.notificationFrequencyDays))
				{
					TextObject val5 = new TextObject("{=GHItxurJeNzG}{GOVERNOR} is currently unable to resolve {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME} because the village is being raided.", (Dictionary<string, object>)null);
					val5.SetTextVariable("GOVERNOR", text);
					val5.SetTextVariable("QUEST_NAME", text2);
					val5.SetTextVariable("NOTABLE_NAME", text3);
					val5.SetTextVariable("PLACE_NAME", text5);
					InformationManager.DisplayMessage(new InformationMessage(((object)val5).ToString(), Color));
				}
				return true;
			}
			if (!issue.IsThereAlternativeSolution)
			{
				if (_settings.oldSchoolResolutionForNoAlternative)
				{
					return false;
				}
				if (TimeToUpdatePlayer(issue, _settings.notificationFrequencyDays))
				{
					TextObject val6 = new TextObject("{=GHItZFukPZRB}{GOVERNOR} requests your help with {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME} because it requires your personal attention.", (Dictionary<string, object>)null);
					val6.SetTextVariable("GOVERNOR", text);
					val6.SetTextVariable("QUEST_NAME", text2);
					val6.SetTextVariable("NOTABLE_NAME", text3);
					val6.SetTextVariable("PLACE_NAME", text5);
					InformationManager.DisplayMessage(new InformationMessage(((object)val6).ToString(), Color));
				}
				return true;
			}
			if (_settings.governorSkillCheck)
			{
				(bool, string) tuple = GovernorMeetsQuestSkillRequirements(issue, val);
				if (!tuple.Item1)
				{
					if (TimeToUpdatePlayer(issue, _settings.notificationFrequencyDays))
					{
						TextObject val7 = new TextObject("{=GHImPQyIAmzX}{GOVERNOR} could not resolve {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME} because they lack the required skill(s).", (Dictionary<string, object>)null);
						val7.SetTextVariable("GOVERNOR", text);
						val7.SetTextVariable("QUEST_NAME", text2);
						val7.SetTextVariable("NOTABLE_NAME", text3);
						val7.SetTextVariable("PLACE_NAME", text5);
						InformationManager.DisplayMessage(new InformationMessage(((object)val7).ToString() + " " + tuple.Item2, Color));
					}
					return true;
				}
			}
			if (num2 > num)
			{
				if (TimeToUpdatePlayer(issue, _settings.notificationFrequencyDays))
				{
					TextObject val8 = new TextObject("{=GHIrKbsl00c6}{GOVERNOR} could not resolve {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME} because there are not enough troops in the garrison. (Have {TROOPS}; Need {NEEDED_TROOPS})", (Dictionary<string, object>)null);
					val8.SetTextVariable("GOVERNOR", text);
					val8.SetTextVariable("QUEST_NAME", text2);
					val8.SetTextVariable("NOTABLE_NAME", text3);
					val8.SetTextVariable("PLACE_NAME", text5);
					val8.SetTextVariable("TROOPS", num);
					val8.SetTextVariable("NEEDED_TROOPS", num2);
					InformationManager.DisplayMessage(new InformationMessage(((object)val8).ToString(), Color));
				}
				return true;
			}
			float num5 = (issue.AlternativeSolutionHasFailureRisk ? GetFailureChance(issue, val) : 0f);
			int num6 = (int)AccessTools.Property(((object)issue).GetType(), "RewardGold").GetValue(issue);
			Campaign.Current.IssueManager.AddIssueCoolDownData(((object)issue).GetType(), (IssueCoolDownData)new HeroRelatedIssueCoolDownData(issue.IssueOwner, CampaignTime.DaysFromNow((float)_settings.issueCooldownDays)));
			issue.CompleteIssueWithCancel((TextObject)null);
			int num7 = 0;
			if (num3 > 0)
			{
				num7 = WoundNumberOfMenRandomly(val3, num3, 1.1f);
				num3 -= num7;
				num4 = num2 - num3;
			}
			bool flag = true;
			if (!_settings.questsCanFail || (double)MBRandom.RandomFloat > (double)num5)
			{
				if (_settings.successConsequences)
				{
					CallEndWithSuccessConsequence(issue);
					CustomSuccessConsequences(issue);
				}
				SkillObject lowestSkill = GetLowestSkill(issue, val);
				int num8 = (int)AccessTools.Property(((object)issue).GetType(), "CompanionSkillRewardXP").GetValue(issue);
				if (_settings.governorsGainXP && lowestSkill != null && num8 > 0)
				{
					val.AddSkillXp(lowestSkill, (float)num8 * ((float)num2 * 0.1f));
				}
				if (_settings.troopsGainXP)
				{
					ApplyXPToGarrison(val3, totalXP);
				}
				if (num6 > 0 && _settings.successConsequences)
				{
					GiveGoldAction.ApplyBetweenCharacters((Hero)null, SolvingForAI ? val : Hero.MainHero, (int)((float)num6 * _settings.goldAwardPercent), !_settings.goldNotifications);
				}
			}
			else
			{
				if (_settings.failureConsequences)
				{
					CallEndWithFailureConsequence(issue);
				}
				flag = false;
			}
			if (((flag && _settings.successConsequences) || (!flag && _settings.failureConsequences)) && issue.IssueOwner != null && ((flag && issue.RelationshipChangeWithIssueOwner > 0) || !flag))
			{
				int num9 = (int)Math.Round((float)issue.RelationshipChangeWithIssueOwner * _settings.relationAwardPercent, MidpointRounding.AwayFromZero);
				if (SolvingForAI)
				{
					ChangeRelationAction.ApplyRelationChangeBetweenHeroes(val, issue.IssueOwner, num9, false);
				}
				else
				{
					ChangeRelationAction.ApplyPlayerRelation(issue.IssueOwner, num9, true, _settings.relationChangeNotifications);
				}
			}
			if (_settings.logHandledIssuesToChat && !SolvingForAI)
			{
				TextObject val9 = new TextObject("{=GHI58QIAZ8fp}{GOVERNOR} has {?SUCCEEDED}resolved{?}failed to resolve{\\?} {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME}.{?CASUALTIES} Out of the {TOTAL_TROOPS} they dispatched,{?}{\\?} {SURVIVORS} garrison troops came back safe and sound. {?WOUNDED}{WOUNDED_COUNT} troops were wounded during the mission.{?}{\\?}", (Dictionary<string, object>)null);
				if (val9 != (TextObject)null)
				{
					val9.SetTextVariable("GOVERNOR", text);
					val9.SetTextVariable("SUCCEEDED", flag ? 1 : 0);
					val9.SetTextVariable("QUEST_NAME", text2);
					val9.SetTextVariable("NOTABLE_NAME", text3);
					val9.SetTextVariable("PLACE_NAME", text5);
					val9.SetTextVariable("CASUALTIES", (num2 > num4) ? 1 : 0);
					val9.SetTextVariable("TOTAL_TROOPS", num2);
					val9.SetTextVariable("SURVIVORS", num4);
					val9.SetTextVariable("WOUNDED", (num7 > 0) ? 1 : 0);
					val9.SetTextVariable("WOUNDED_COUNT", num7);
					InformationManager.DisplayMessage(new InformationMessage(((object)val9).ToString(), flag ? Colors.Green : Colors.Red));
				}
			}
			if (_settings.showSuccessChance && !SolvingForAI)
			{
				int num10 = (int)((1f - num5) * 100f);
				TextObject val10 = new TextObject("{=GHIgE5wq5k0L}Success chance for quest was {SUCCESS}%", (Dictionary<string, object>)null);
				val10.SetTextVariable("SUCCESS", num10);
				InformationManager.DisplayMessage(new InformationMessage(((object)val10).ToString(), Color));
			}
			return true;
		}

		private void CustomSuccessConsequences(IssueBase issue)
		{
			//IL_0987: Unknown result type (might be due to invalid IL or missing references)
			//IL_098c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0996: Expected O, but got Unknown
			//IL_007f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0086: Expected O, but got Unknown
			//IL_07c4: Unknown result type (might be due to invalid IL or missing references)
			//IL_07ce: Expected O, but got Unknown
			//IL_07ce: Unknown result type (might be due to invalid IL or missing references)
			//IL_07d8: Expected O, but got Unknown
			//IL_0790: Unknown result type (might be due to invalid IL or missing references)
			//IL_079a: Expected O, but got Unknown
			//IL_079a: Unknown result type (might be due to invalid IL or missing references)
			//IL_07a4: Expected O, but got Unknown
			//IL_082e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0838: Expected O, but got Unknown
			//IL_0838: Unknown result type (might be due to invalid IL or missing references)
			//IL_0842: Expected O, but got Unknown
			//IL_07f9: Unknown result type (might be due to invalid IL or missing references)
			//IL_0803: Expected O, but got Unknown
			//IL_0803: Unknown result type (might be due to invalid IL or missing references)
			//IL_080d: Expected O, but got Unknown
			//IL_0865: Unknown result type (might be due to invalid IL or missing references)
			//IL_086f: Expected O, but got Unknown
			//IL_086f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0879: Expected O, but got Unknown
			//IL_0893: Unknown result type (might be due to invalid IL or missing references)
			//IL_089d: Expected O, but got Unknown
			//IL_089d: Unknown result type (might be due to invalid IL or missing references)
			//IL_08a7: Expected O, but got Unknown
			//IL_093a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0944: Expected O, but got Unknown
			//IL_0945: Unknown result type (might be due to invalid IL or missing references)
			//IL_094a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0954: Expected O, but got Unknown
			//IL_0407: Unknown result type (might be due to invalid IL or missing references)
			//IL_0411: Expected O, but got Unknown
			//IL_0411: Unknown result type (might be due to invalid IL or missing references)
			//IL_041b: Expected O, but got Unknown
			//IL_0363: Unknown result type (might be due to invalid IL or missing references)
			//IL_036d: Expected O, but got Unknown
			//IL_036d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0377: Expected O, but got Unknown
			Type type = ((object)issue).GetType();
			if (!_settings.destroyHideouts)
			{
				return;
			}
			Type typeFromHandle = typeof(NearbyBanditBaseIssue);
			Type typeFromHandle2 = typeof(CapturedByBountyHuntersIssue);
			if (!(type == typeFromHandle) && !(type == typeFromHandle2))
			{
				return;
			}
			try
			{
				bool flag = ((type == typeFromHandle) ? true : false);
				Settlement val = (Settlement)AccessTools.Field(((object)issue).GetType(), flag ? "_targetHideout" : "_hideout").GetValue(issue);
				Settlement issueSettlement = issue.IssueSettlement;
				Town val2 = (flag ? issueSettlement.Village.TradeBound.Town : issueSettlement.Town);
				if (val == null)
				{
					return;
				}
				int num = 0;
				int num2 = 0;
				int num3 = 0;
				int count = ((List<MobileParty>)(object)val.Parties).Count;
				int num4 = val.SettlementComponent.Gold + ((SettlementComponent)val.Hideout).Gold;
				for (int num5 = ((List<MobileParty>)(object)val.Parties).Count - 1; num5 >= 0; num5--)
				{
					MobileParty val3 = ((List<MobileParty>)(object)val.Parties)[num5];
					if (val3 != null && !val3.IsLordParty && !val3.IsMainParty)
					{
						val3.IsActive = false;
						val3.IsVisible = false;
						val3.AttachedTo = null;
						num4 += val3.ItemRoster.TotalValue + val3.ItemRoster.TradeGoodsTotalValue + val3.PartyTradeGold;
						num2 += (flag ? (num4 / 2) : (num4 / 3));
						num3 += (flag ? (num4 / 2) : (2 * num4 / 3));
						for (int num6 = val3.PrisonRoster.Count - 1; num6 >= 0; num6--)
						{
							if (val3.PrisonRoster.GetElementNumber(num6) > 0)
							{
								CharacterObject characterAtIndex = val3.PrisonRoster.GetCharacterAtIndex(num6);
								if (((BasicCharacterObject)characterAtIndex).IsHero && !((BasicCharacterObject)characterAtIndex).IsPlayerCharacter)
								{
									int num7 = (int)Math.Round((float)MBRandom.RandomInt(2, 4) * _settings.relationAwardPercent, MidpointRounding.AwayFromZero);
									MBTextManager.SetTextVariable("GOV", (CurrentGovernor != null) ? CurrentGovernor.Name : null, false);
									MBTextManager.SetTextVariable("SURVIVOR", (((BasicCharacterObject)characterAtIndex).Name != (TextObject)null) ? ((BasicCharacterObject)characterAtIndex).Name : null, false);
									MBTextManager.SetTextVariable("RELATION", num7);
									MBTextManager.SetTextVariable("MALEFEMALE", (!CurrentGovernor.IsFemale) ? 1 : 0);
									if (val2.Governor.IsFriend(characterAtIndex.HeroObject) || val2.Governor.IsNeutral(characterAtIndex.HeroObject))
									{
										EndCaptivityAction.ApplyByReleasedAfterBattle(characterAtIndex.HeroObject);
										ChangeRelationAction.ApplyRelationChangeBetweenHeroes(CurrentGovernor, characterAtIndex.HeroObject, num7, true);
										if (MBRandom.RandomFloat > 0.7f)
										{
											ChangeRelationAction.ApplyRelationChangeBetweenHeroes(CurrentGovernor.Clan.Leader, characterAtIndex.HeroObject, num7 - 1, true);
										}
										if (_settings.debugMode || (_settings.relationChangeNotifications && CurrentGovernor.Clan == Hero.MainHero.Clan))
										{
											InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHI10lo1YoQN}{GOV} freed {SURVIVOR} from captivity and {?MALEFEMALE}his{?}her{\\?} relation is increased by {RELATION} with {SURVIVOR}.", (Dictionary<string, object>)null)).ToString()));
										}
									}
									if (val2.Governor.IsEnemy(characterAtIndex.HeroObject))
									{
										TakePrisonerAction.Apply(((PartyComponent)((Fief)val2).GarrisonPartyComponent).Party, characterAtIndex.HeroObject);
										if (_settings.debugMode || (_settings.relationChangeNotifications && CurrentGovernor.Clan == Hero.MainHero.Clan))
										{
											MBTextManager.SetTextVariable("TOWN", ((SettlementComponent)val2).Name, false);
											InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIwZTAeL34L}{SURVIVOR} has been taken prisoner by {GOV} and sent to {TOWN}.", (Dictionary<string, object>)null)).ToString()));
										}
									}
								}
								if (val3.PrisonRoster.GetCharacterAtIndex(num6).Tier >= 2 && !((BasicCharacterObject)characterAtIndex).IsHero)
								{
									((Fief)val2).GarrisonParty.AddElementToMemberRoster(characterAtIndex, num6 + 1, false);
								}
							}
							val3.PrisonRoster.Clear();
						}
						for (int num8 = val3.MemberRoster.Count - 1; num8 >= 0; num8--)
						{
							if (val3.MemberRoster.GetElementNumber(num8) > 0)
							{
								TroopRoster memberRoster = val3.MemberRoster;
								num += memberRoster.TotalManCount;
								int num9 = ((Fief)val2).GarrisonParty.Party.PrisonerSizeLimit - ((Fief)val2).GarrisonParty.PrisonRoster.Count;
								if (num9 >= num)
								{
									((Fief)val2).GarrisonParty.Party.AddPrisoners(memberRoster);
									((Fief)val2).GarrisonParty.Party.PrisonRoster.WoundNumberOfNonHeroTroopsRandomly(MBRandom.RandomInt(memberRoster.TotalHealthyCount / 2, memberRoster.TotalHealthyCount));
								}
								if (num > num9)
								{
									((Fief)val2).GarrisonParty.Party.AddPrisoner(memberRoster.GetCharacterAtIndex(num8), num9 - num);
									num += num9 - num;
								}
								MBTextManager.SetTextVariable("PARTY", ((Fief)val2).GarrisonParty.Party.Name, false);
								val3.MemberRoster.Clear();
							}
						}
						val3.ItemRoster.Clear();
						val3.RemovePartyLeader();
						val3.CurrentSettlement = null;
						List<Settlement> list = new List<Settlement>();
						if (val3.CurrentSettlement != null)
						{
							list.Add(val3.CurrentSettlement);
						}
						else if ((val3.IsBandit || val3.IsPatrolParty) && val3.HomeSettlement != null)
						{
							list.Add(val3.HomeSettlement);
						}
						foreach (Settlement item in list)
						{
							item.SettlementComponent.OnRelatedPartyRemoved(val3);
						}
						val.IsVisible = false;
					}
				}
				int num10 = (int)((float)num2 * _settings.goldAwardPercent);
				int num11 = (int)((float)num3 * _settings.goldAwardPercent);
				if (!flag)
				{
					((SettlementComponent)val2).ChangeGold(num10);
					val2.BoostBuildingProcess += num11;
				}
				if (flag)
				{
					((SettlementComponent)val2).ChangeGold(num10 / 2);
					((SettlementComponent)issueSettlement.Village).ChangeGold(num10 / 2);
					val2.BoostBuildingProcess += num11;
				}
				if (!_settings.debugMode)
				{
					return;
				}
				MBTextManager.SetTextVariable("COUNT", num);
				MBTextManager.SetTextVariable("GOLD", num11);
				MBTextManager.SetTextVariable("SETTLEMENT", flag ? ((SettlementComponent)val2).Name : ((SettlementComponent)val2).Name, false);
				if (num > 0)
				{
					MBTextManager.SetTextVariable("PLURAL", (num > 1) ? 1 : 0);
					InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIKcYluJuhF}{COUNT} bandit{?PLURAL}s{?}{\\?} has been taken prisoner by {PARTY}.", (Dictionary<string, object>)null)).ToString()));
				}
				if (!flag)
				{
					if (num11 > 0)
					{
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHI4YK0q6PCL}{GOLD}{GOLD_ICON} transferred to {SETTLEMENT}{.o} reserve.", (Dictionary<string, object>)null)).ToString()));
					}
					if (num10 > 0)
					{
						MBTextManager.SetTextVariable("GOLD2", num10);
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIkJmliP3sz}{GOLD2}{GOLD_ICON} added to {SETTLEMENT}.", (Dictionary<string, object>)null)).ToString()));
					}
				}
				if (flag)
				{
					if (num11 > 0)
					{
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHI4YK0q6PCL}{GOLD}{GOLD_ICON} transferred to {SETTLEMENT}{.o} reserve.", (Dictionary<string, object>)null)).ToString()));
					}
					if (num10 > 0)
					{
						MBTextManager.SetTextVariable("GOLD2", num10 / 2);
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIkJmliP3sz}{GOLD2}{GOLD_ICON} added to {SETTLEMENT}.", (Dictionary<string, object>)null)).ToString()));
						MBTextManager.SetTextVariable("SETTLEMENT", issueSettlement.Name, false);
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIkJmliP3sz}{GOLD2}{GOLD_ICON} added to {SETTLEMENT}.", (Dictionary<string, object>)null)).ToString()));
					}
				}
				MBTextManager.SetTextVariable("ISSUE", (issue.Title == (TextObject)null) ? "-" : ((object)issue.Title).ToString(), false);
				MBTextManager.SetTextVariable("SETTLEMENT", ((MBObjectBase)issue.IssueSettlement).GetName(), false);
				MBTextManager.SetTextVariable("ISVILLAGE", flag ? 1 : 0);
				MBTextManager.SetTextVariable("COUNT", count);
				MBTextManager.SetTextVariable("PLURAL", (count > 1) ? 1 : 0);
				MBTextManager.SetTextVariable("PARTIES", (count != 0) ? 1 : 0);
				InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIRlPesRPMM}Succesfully destroyed a hideout{?PARTIES} and {COUNT} bandit {?PLURAL}parties{?}party{\\?}{?}{\\?} during {ISSUE}{?ISVILLAGE}{?} Near {SETTLEMENT}{\\?}.", (Dictionary<string, object>)null)).ToString(), Color));
			}
			catch (Exception ex)
			{
				if (_settings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage("GHI Exception: " + ex, Colors.Red));
				}
			}
		}

		private SkillObject GetLowestSkill(IssueBase issue, Hero governor)
		{
			Type type = ((object)issue).GetType();
			SkillObject result = null;
			int num = int.MaxValue;
			List<SkillObject> list;
			if (!SkillCache.ContainsKey(type))
			{
				list = GetIssueSkillList(issue);
				SkillCache.Add(type, list);
			}
			else
			{
				list = SkillCache[type];
			}
			foreach (SkillObject item in list)
			{
				int skillValue = governor.GetSkillValue(item);
				if (skillValue < num)
				{
					num = skillValue;
					result = item;
				}
			}
			return result;
		}

		private List<SkillObject> GetIssueSkillList(IssueBase issue)
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Expected O, but got Unknown
			Hero val = new Hero();
			List<SkillObject> list = new List<SkillObject>();
			foreach (SkillObject item2 in (List<SkillObject>)(object)Game.Current.ObjectManager.GetObjectTypeList<SkillObject>())
			{
				val.SetSkillValue(item2, 10);
				SkillObject item = issue.GetAlternativeSolutionSkill(val).Item1;
				list.Add(item);
				val.SetSkillValue(item2, 0);
			}
			return list.Distinct().ToList();
		}

		private void ApplyXPToGarrison(TroopRoster garrison, float totalXP)
		{
			//IL_005b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0060: Unknown result type (might be due to invalid IL or missing references)
			//IL_0065: Unknown result type (might be due to invalid IL or missing references)
			//IL_0098: Unknown result type (might be due to invalid IL or missing references)
			List<TroopRosterElement> list = ((List<TroopRosterElement>)(object)garrison.GetTroopRoster()).FindAll((Predicate<TroopRosterElement>)((TroopRosterElement x) => x.Character.UpgradeTargets.Length != 0 && !((BasicCharacterObject)x.Character).IsHero));
			int num = MBRandom.RandomInt(1, list.Count + 1);
			int num2 = (int)((double)totalXP / (double)num);
			for (int num3 = 0; num3 < num; num3++)
			{
				if (list.Count <= 0)
				{
					break;
				}
				List<(TroopRosterElement, float)> list2 = new List<(TroopRosterElement, float)>();
				foreach (TroopRosterElement item in list)
				{
					TroopRosterElement current = item;
					list2.Add((current, ((TroopRosterElement)(ref current)).Number));
				}
				int num4 = garrison.FindIndexOfTroop(MBRandom.ChooseWeighted<TroopRosterElement>((IReadOnlyList<ValueTuple<TroopRosterElement, float>>)list2).Character);
				garrison.SetElementXp(num4, num2 + garrison.GetElementXp(num4));
			}
		}

		private (int, int) GetCasualtyForHero(IssueBase issue, Hero governor, int totalMen)
		{
			(SkillObject, int) alternativeSolutionSkill = issue.GetAlternativeSolutionSkill(governor);
			int skillValue = governor.GetSkillValue(alternativeSolutionSkill.Item1);
			float num = 0.8f;
			if (skillValue != 0)
			{
				num = (float)(alternativeSolutionSkill.Item2 / skillValue) * 0.1f;
			}
			float num2 = MBMath.ClampFloat(num, 0.12f, 0.55f);
			int num3 = MathF.Ceiling((float)totalMen * num2);
			return (MBMath.ClampInt(2 * (num3 / 3), 1, Math.Min(num3, MBRandom.RandomInt(17, 24))), MBMath.ClampInt(3 * (num3 / 4), 1, Math.Min(num3, MBRandom.RandomInt(18, 25))));
		}

		private float GetFailureChance(IssueBase issue, Hero governor)
		{
			(SkillObject, int) alternativeSolutionSkill = issue.GetAlternativeSolutionSkill(governor);
			return MBMath.ClampFloat((float)((double)(alternativeSolutionSkill.Item2 - governor.GetSkillValue(alternativeSolutionSkill.Item1)) * 0.5 / 100.0), 0f, 0.9f);
		}

		private int WoundNumberOfMenRandomly(TroopRoster troops, int count, float woundedChance)
		{
			//IL_002d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0032: Unknown result type (might be due to invalid IL or missing references)
			//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
			//IL_00cd: Unknown result type (might be due to invalid IL or missing references)
			int num = troops.TotalRegulars - troops.TotalWoundedRegulars;
			int num2 = 0;
			int num3 = 0;
			while (num2 < count && num > 0)
			{
				foreach (FlattenedTroopRosterElement item in troops.ToFlattenedRoster())
				{
					FlattenedTroopRosterElement current = item;
					int num4 = ((((FlattenedTroopRosterElement)(ref current)).Troop.Tier <= 0 || ((FlattenedTroopRosterElement)(ref current)).Troop.Tier > 10) ? 1 : ((FlattenedTroopRosterElement)(ref current)).Troop.Tier);
					woundedChance *= (float)num4 * 0.1f;
					if (!((BasicCharacterObject)((FlattenedTroopRosterElement)(ref current)).Troop).IsHero && !((FlattenedTroopRosterElement)(ref current)).IsWounded && !((FlattenedTroopRosterElement)(ref current)).IsKilled)
					{
						if (woundedChance > MBRandom.RandomFloat)
						{
							num2++;
							num3++;
							num--;
							troops.WoundTroop(((FlattenedTroopRosterElement)(ref current)).Troop, 1, default(UniqueTroopDescriptor));
						}
						else
						{
							troops.AddToCounts(((FlattenedTroopRosterElement)(ref current)).Troop, 0, false, 0, 0, true, -1);
							num2++;
						}
					}
				}
			}
			return num3;
		}

		private void CallEndWithSuccessConsequence(IssueBase issue)
		{
			//IL_0055: Unknown result type (might be due to invalid IL or missing references)
			//IL_005a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0064: Expected O, but got Unknown
			CallingSuccessConsequence = true;
			try
			{
				AccessTools.Method(((object)issue).GetType(), "AlternativeSolutionEndWithSuccessConsequence", (Type[])null, (Type[])null).Invoke(issue, new object[0]);
			}
			catch (Exception ex)
			{
				if (_settings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage("GHI Exception: " + ex, Colors.Red));
				}
			}
			CallingSuccessConsequence = false;
			ClearAIGearRewards();
		}

		private void CallEndWithFailureConsequence(IssueBase issue)
		{
			//IL_0055: Unknown result type (might be due to invalid IL or missing references)
			//IL_005a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0064: Expected O, but got Unknown
			CallingFailureConsequence = true;
			try
			{
				AccessTools.Method(((object)issue).GetType(), "AlternativeSolutionEndWithFailureConsequence", (Type[])null, (Type[])null).Invoke(issue, new object[0]);
			}
			catch (Exception ex)
			{
				if (_settings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage("GHI Exception: " + ex, Colors.Red));
				}
			}
			CallingFailureConsequence = false;
			ClearAIGearRewards();
		}

		private void ClearAIGearRewards()
		{
			//IL_0028: Unknown result type (might be due to invalid IL or missing references)
			for (int num = _equipmentToRemove.Count - 1; num >= 0; num--)
			{
				MobileParty.MainParty.ItemRoster.AddToCounts(_equipmentToRemove[num].Item1, _equipmentToRemove[num].Item2);
				_equipmentToRemove.RemoveAt(num);
			}
		}

		private bool TimeToUpdatePlayer(IssueBase issue, int freq_in_days)
		{
			if (SolvingForAI)
			{
				return false;
			}
			if ((int)((CampaignTime)(ref issue.IssueCreationTime)).ElapsedDaysUntilNow % freq_in_days < 1)
			{
				return true;
			}
			return false;
		}

		private (bool, string) GovernorMeetsQuestSkillRequirements(IssueBase issue, Hero governor)
		{
			(SkillObject, int) alternativeSolutionSkill = issue.GetAlternativeSolutionSkill(governor);
			int num = (int)Math.Round((float)alternativeSolutionSkill.Item2 * _settings.skillCheckScaling, MidpointRounding.AwayFromZero);
			if (governor.GetSkillValue(alternativeSolutionSkill.Item1) < num)
			{
				string[] obj = new string[5] { "(", null, null, null, null };
				var (val, _) = alternativeSolutionSkill;
				obj[1] = ((val == null) ? null : ((object)((PropertyObject)val).Name)?.ToString());
				obj[2] = " [";
				obj[3] = num.ToString();
				obj[4] = "])";
				string item = string.Concat(obj);
				return (false, item);
			}
			return (true, "");
		}

		private void DoOldSchoolMode(IssueBase issue, Hero governor, string placeName)
		{
			//IL_0035: Unknown result type (might be due to invalid IL or missing references)
			//IL_003a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0044: Expected O, but got Unknown
			//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
			//IL_00fc: Expected O, but got Unknown
			//IL_013c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0141: Unknown result type (might be due to invalid IL or missing references)
			//IL_014b: Expected O, but got Unknown
			if (_settings.enableQuestResolutionMode)
			{
				Campaign.Current.IssueManager.AddIssueCoolDownData(((object)issue).GetType(), (IssueCoolDownData)new HeroRelatedIssueCoolDownData(issue.IssueOwner, CampaignTime.DaysFromNow((float)_settings.issueCooldownDays)));
			}
			issue.CompleteIssueWithCancel((TextObject)null);
			if (!SolvingForAI)
			{
				Hero issueOwner = issue.IssueOwner;
				string text = ((governor.Name == (TextObject)null) ? "-" : ((object)governor.Name).ToString());
				string text2 = ((((issueOwner != null) ? issueOwner.FirstName : null) == (TextObject)null) ? "-" : ((object)issueOwner.FirstName).ToString());
				string text3 = ((issue.Title == (TextObject)null) ? "-" : ((object)issue.Title).ToString());
				placeName = ((placeName == null) ? "-" : placeName);
				if (_settings.logHandledIssuesToChat)
				{
					TextObject val = new TextObject("{=GHIxupEQh3AF}{GOVERNOR} settled {QUEST_NAME} for {NOTABLE_NAME} in {PLACE_NAME}.", (Dictionary<string, object>)null);
					val.SetTextVariable("GOVERNOR", text);
					val.SetTextVariable("QUEST_NAME", text3);
					val.SetTextVariable("NOTABLE_NAME", text2);
					val.SetTextVariable("PLACE_NAME", placeName);
					InformationManager.DisplayMessage(new InformationMessage(((object)val).ToString(), Color));
				}
			}
		}

		public override void SyncData(IDataStore dataStore)
		{
		}
	}
	public class SubModule : MBSubModuleBase
	{
		internal static GovernorsHandleIssuesCampaignBehavior Behavior;

		internal static GovernorConstructionBehavior Behavior1;

		protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
		{
			//IL_002e: Unknown result type (might be due to invalid IL or missing references)
			//IL_003f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0050: Unknown result type (might be due to invalid IL or missing references)
			if (game.GameType is Campaign)
			{
				Behavior1 = new GovernorConstructionBehavior();
				Behavior = new GovernorsHandleIssuesCampaignBehavior();
				((CampaignGameStarter)gameStarterObject).AddModel<BuildingConstructionModel>((MBGameModel<BuildingConstructionModel>)(object)new GovernorsBosstModel());
				((CampaignGameStarter)gameStarterObject).AddBehavior((CampaignBehaviorBase)(object)Behavior1);
				((CampaignGameStarter)gameStarterObject).AddBehavior((CampaignBehaviorBase)(object)Behavior);
			}
		}

		protected override void OnBeforeInitialModuleScreenSetAsRoot()
		{
			//IL_0028: Unknown result type (might be due to invalid IL or missing references)
			//IL_0032: Expected O, but got Unknown
			//IL_0007: Unknown result type (might be due to invalid IL or missing references)
			try
			{
				new Harmony("carbon.governorshandleissues").PatchAll();
			}
			catch (Exception ex)
			{
				Console.WriteLine(((object)new TextObject("GHI Exception: " + ex.Message, (Dictionary<string, object>)null)).ToString());
			}
		}
	}
}
namespace GovernorsHandleIssues.Patches
{
	[HarmonyPatch(typeof(DefaultNotificationsCampaignBehavior), "OnBuildingLevelChanged")]
	internal class OnLevelChangedPatch
	{
		private static bool Prefix(Town town, Building building, int levelChange)
		{
			//IL_0277: Unknown result type (might be due to invalid IL or missing references)
			//IL_0291: Unknown result type (might be due to invalid IL or missing references)
			//IL_0296: Unknown result type (might be due to invalid IL or missing references)
			//IL_02a0: Expected O, but got Unknown
			//IL_006a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0074: Expected O, but got Unknown
			//IL_0088: Unknown result type (might be due to invalid IL or missing references)
			//IL_008d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0097: Expected O, but got Unknown
			//IL_01ee: Unknown result type (might be due to invalid IL or missing references)
			//IL_01f8: Expected O, but got Unknown
			//IL_01f8: Unknown result type (might be due to invalid IL or missing references)
			//IL_0202: Expected O, but got Unknown
			GHISettings gHISettings = new GHISettings();
			try
			{
				if (levelChange > 0)
				{
					if (gHISettings.debugMode || (gHISettings.logHandledConsToChat && town.OwnerClan == Hero.MainHero.Clan))
					{
						MBTextManager.SetTextVariable("BUILDING", building.Name, false);
						MBTextManager.SetTextVariable("LEVEL", building.CurrentLevel);
						InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIpWCWors5M}{BUILDING}{.o} level increased to {LEVEL} in {SETTLEMENT}.", (Dictionary<string, object>)null)).ToString(), new Color(0f, 1f, 0f, 1f)));
					}
					if (town != null && ((SettlementComponent)town).Settlement.OwnerClan != null && town.Governor != null && gHISettings.governorsGainXP)
					{
						float num = MBRandom.RandomInt(80, 2150);
						SkillObject val = ((MBRandom.RandomFloat >= 0.4f) ? DefaultSkills.Engineering : DefaultSkills.Steward);
						int skillValue = town.Governor.GetSkillValue(val);
						town.Governor.AddSkillXp(val, num);
						if ((gHISettings.debugMode || (gHISettings.logHandledConsToChat && town.OwnerClan == Hero.MainHero.Clan)) && skillValue < town.Governor.GetSkillValue(val))
						{
							MBTextManager.SetTextVariable("PLURAL", (town.Governor.GetSkillValue(val) - skillValue > 1) ? 1 : 0);
							MBTextManager.SetTextVariable("GAINED_POINTS", town.Governor.GetSkillValue(val) - skillValue);
							MBTextManager.SetTextVariable("SKILL_NAME", (object)val);
							MBTextManager.SetTextVariable("UPDATED_SKILL_LEVEL", town.Governor.GetSkillValue(val));
							StringHelpers.SetCharacterProperties("HERO", town.Governor.CharacterObject, (TextObject)null, false);
							MBTextManager.SetTextVariable("LINK", town.Governor.Name, false);
							InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=EMVLtu5L}{HERO.LINK} gained {?PLURAL}{GAINED_POINTS} skill points{?}a skill point{\\?} in {SKILL_NAME} and is now {UPDATED_SKILL_LEVEL}.", (Dictionary<string, object>)null)).ToString()));
						}
					}
					if ((SubModule.Behavior1.ShouldManageConsts(((SettlementComponent)town).Settlement) && gHISettings.onLevelupChance != 0f) || MBRandom.RandomFloat <= gHISettings.onLevelupChance)
					{
						SubModule.Behavior1.ManageConstQueue(((SettlementComponent)town).Settlement);
					}
				}
			}
			catch (Exception ex)
			{
				if (gHISettings.debugMode)
				{
					InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("An error occured on construction for {TOWN}: " + ex.Message, (Dictionary<string, object>)null).SetTextVariable("TOWN", ((SettlementComponent)town).Name)).ToString(), Colors.Red));
				}
			}
			return false;
		}
	}
	[HarmonyPatch(typeof(CampaignEvents), "OnGovernorChanged")]
	internal class GovernorChangedPatch
	{
		private static bool Prefix(Town fortification, Hero oldGovernor, Hero newGovernor)
		{
			//IL_03d3: Unknown result type (might be due to invalid IL or missing references)
			//IL_03dd: Expected O, but got Unknown
			//IL_03dd: Unknown result type (might be due to invalid IL or missing references)
			//IL_03e2: Unknown result type (might be due to invalid IL or missing references)
			//IL_03ec: Expected O, but got Unknown
			//IL_020e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0218: Expected O, but got Unknown
			//IL_0218: Unknown result type (might be due to invalid IL or missing references)
			//IL_021d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0227: Expected O, but got Unknown
			//IL_02fd: Unknown result type (might be due to invalid IL or missing references)
			//IL_0307: Expected O, but got Unknown
			//IL_0307: Unknown result type (might be due to invalid IL or missing references)
			//IL_030c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0316: Expected O, but got Unknown
			//IL_027f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0289: Expected O, but got Unknown
			//IL_0294: Unknown result type (might be due to invalid IL or missing references)
			//IL_029e: Expected O, but got Unknown
			//IL_02a3: Unknown result type (might be due to invalid IL or missing references)
			//IL_02a8: Unknown result type (might be due to invalid IL or missing references)
			//IL_02b2: Expected O, but got Unknown
			//IL_036e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0378: Expected O, but got Unknown
			//IL_0383: Unknown result type (might be due to invalid IL or missing references)
			//IL_038d: Expected O, but got Unknown
			//IL_0392: Unknown result type (might be due to invalid IL or missing references)
			//IL_0397: Unknown result type (might be due to invalid IL or missing references)
			//IL_03a1: Expected O, but got Unknown
			//IL_0187: Unknown result type (might be due to invalid IL or missing references)
			//IL_0191: Expected O, but got Unknown
			//IL_0191: Unknown result type (might be due to invalid IL or missing references)
			//IL_019b: Expected O, but got Unknown
			if (Campaign.Current == null)
			{
				return true;
			}
			if (fortification != null)
			{
				GHISettings gHISettings = new GHISettings();
				MBTextManager.SetTextVariable("SETTLEMENT", ((SettlementComponent)fortification).Settlement.Name, false);
				if (newGovernor != null)
				{
					Town governorOf = newGovernor.GovernorOf;
					object obj;
					if (governorOf == null)
					{
						obj = null;
					}
					else
					{
						PartyBase owner = ((SettlementComponent)governorOf).Owner;
						obj = ((owner != null) ? owner.Settlement : null);
					}
					if (obj != null && gHISettings.goldtoReserves)
					{
						Settlement settlement = ((SettlementComponent)governorOf).Owner.Settlement;
						Clan ownerClan = settlement.OwnerClan;
						if (SubModule.Behavior1.ShouldManageConsts(settlement))
						{
							if (gHISettings.onGovChangedGoldChance != 0f && MBRandom.RandomFloat <= gHISettings.onGovChangedGoldChance)
							{
								int num = (settlement.IsTown ? (gHISettings.reserveMin * 2 * ownerClan.Tier) : (gHISettings.reserveMin * ownerClan.Tier));
								if (ownerClan.Gold >= num * 6)
								{
									ownerClan.Leader.ChangeHeroGold(-num);
									governorOf.BoostBuildingProcess += num;
									if (gHISettings.debugMode && num > 0)
									{
										MBTextManager.SetTextVariable("GOLD", num);
										MBTextManager.SetTextVariable("SETTLEMENT", ((SettlementComponent)settlement.Town).Name, false);
										string text = "{=GHIU83w9DHdv}{GOLD}{GOLD_ICON} transferred to {SETTLEMENT}{.o} reserve upon new governor assigned.";
										InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject(text, (Dictionary<string, object>)null)).ToString()));
									}
								}
							}
							if (SubModule.Behavior1.GovChangedConstChance)
							{
								SubModule.Behavior1.ManageConstQueue(((SettlementComponent)governorOf).Settlement);
							}
						}
					}
					MBTextManager.SetTextVariable("NEWGOV", newGovernor.Name, false);
					if (oldGovernor == null)
					{
						if (!SubModule.Behavior1.ShouldManageConsts(((SettlementComponent)fortification).Settlement) && gHISettings.govNotifications)
						{
							InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIcpWamS8uw}New governor assigned in {SETTLEMENT}. ({NEWGOV})", (Dictionary<string, object>)null)).ToString(), Colors.Cyan));
						}
						if (SubModule.Behavior1.ShouldManageConsts(((SettlementComponent)fortification).Settlement) && SubModule.Behavior1.GovChangedConstChance && ((((SettlementComponent)fortification).Settlement.OwnerClan == Hero.MainHero.Clan && gHISettings.logHandledConsToChat) || gHISettings.debugMode))
						{
							InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIcpWamS8uw}New governor assigned in {SETTLEMENT}. ({NEWGOV})", (Dictionary<string, object>)null)).ToString() + " " + ((object)new TextObject("{=GHIJ1tNz75YJ}- Managing building projects.", (Dictionary<string, object>)null)).ToString(), Colors.Cyan));
						}
					}
					if (oldGovernor != null)
					{
						MBTextManager.SetTextVariable("OLDGOV", oldGovernor.Name, false);
						if (!SubModule.Behavior1.ShouldManageConsts(((SettlementComponent)fortification).Settlement) && gHISettings.govNotifications)
						{
							InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIXAj6EpYMz}Governor changed in {SETTLEMENT}. ({OLDGOV} -> {NEWGOV})", (Dictionary<string, object>)null)).ToString(), Colors.Cyan));
						}
						if (SubModule.Behavior1.ShouldManageConsts(((SettlementComponent)fortification).Settlement) && SubModule.Behavior1.GovChangedConstChance && ((((SettlementComponent)fortification).Settlement.OwnerClan == Hero.MainHero.Clan && gHISettings.logHandledConsToChat) || gHISettings.debugMode))
						{
							InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIXAj6EpYMz}Governor changed in {SETTLEMENT}. ({OLDGOV} -> {NEWGOV})", (Dictionary<string, object>)null)).ToString() + " " + ((object)new TextObject("{=GHIJ1tNz75YJ}- Managing building projects.", (Dictionary<string, object>)null)).ToString(), Colors.Cyan));
						}
					}
				}
				if (oldGovernor != null && newGovernor == null && gHISettings.govNotifications)
				{
					MBTextManager.SetTextVariable("OLDGOV", oldGovernor.Name, false);
					InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHI50gPtnnwn}Governor resigned in {SETTLEMENT}. ({OLDGOV})", (Dictionary<string, object>)null)).ToString(), Colors.Cyan));
				}
				return false;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(ChangeRelationAction), "ApplyPlayerRelation")]
	internal class ChangeRelationActionPatch
	{
		private static bool Prefix(Hero gainedRelationWith, ref int relation, bool affectRelatives, ref bool showQuickNotification)
		{
			if (Campaign.Current == null)
			{
				return true;
			}
			if (SubModule.Behavior != null && (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence))
			{
				GHISettings gHISettings = new GHISettings();
				relation = (int)Math.Round((float)relation * gHISettings.relationAwardPercent, MidpointRounding.AwayFromZero);
				if (!SubModule.Behavior.SolvingForAI && !gHISettings.relationChangeNotifications)
				{
					showQuickNotification = false;
				}
			}
			if (relation < 0 && SubModule.Behavior != null && SubModule.Behavior.CallingSuccessConsequence)
			{
				return false;
			}
			if (SubModule.Behavior != null && (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence) && SubModule.Behavior.SolvingForAI)
			{
				if (SubModule.Behavior.CurrentGovernor == null || SubModule.Behavior.CurrentIssue == null)
				{
					return false;
				}
				ChangeRelationAction.ApplyRelationChangeBetweenHeroes(SubModule.Behavior.CurrentGovernor, SubModule.Behavior.CurrentIssue.IssueOwner, relation, false);
				return false;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(Clan), "AddRenown")]
	internal class AddRenownPatch
	{
		private static bool Prefix(Clan __instance, ref float value, ref bool shouldNotify)
		{
			if (Campaign.Current == null)
			{
				return true;
			}
			if (SubModule.Behavior == null)
			{
				return true;
			}
			if (__instance != Clan.PlayerClan)
			{
				return true;
			}
			if (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence)
			{
				GHISettings gHISettings = new GHISettings();
				value = (float)Math.Round(value * gHISettings.renownAwardPercent, MidpointRounding.AwayFromZero);
				if (SubModule.Behavior.SolvingForAI)
				{
					Hero currentGovernor = SubModule.Behavior.CurrentGovernor;
					if (((currentGovernor != null) ? currentGovernor.Clan : null) == null || SubModule.Behavior.CurrentGovernor.Clan == Clan.PlayerClan)
					{
						return false;
					}
					SubModule.Behavior.CurrentGovernor.Clan.AddRenown(value, false);
					return false;
				}
				shouldNotify = gHISettings.renownGainNotifications;
			}
			return true;
		}
	}
	[HarmonyPatch(/*Could not decode attribute arguments.*/)]
	internal class AlternativeSolutionHeroPatch
	{
		private static void Postfix(IssueBase __instance, ref Hero __result)
		{
			if (Campaign.Current != null && SubModule.Behavior != null && (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence) && SubModule.Behavior.CurrentGovernor != null)
			{
				__result = SubModule.Behavior.CurrentGovernor;
			}
		}
	}
	[HarmonyPatch(typeof(GiveGoldAction), "ApplyBetweenCharacters")]
	internal class GiveGoldActionPatch
	{
		private static bool Prefix(Hero giverHero, Hero recipientHero, ref int amount, ref bool disableNotification)
		{
			//IL_0102: Unknown result type (might be due to invalid IL or missing references)
			//IL_0107: Unknown result type (might be due to invalid IL or missing references)
			//IL_0111: Expected O, but got Unknown
			if (Campaign.Current == null)
			{
				return true;
			}
			if (SubModule.Behavior == null || (!SubModule.Behavior.CallingSuccessConsequence && !SubModule.Behavior.CallingFailureConsequence))
			{
				return true;
			}
			GHISettings gHISettings = new GHISettings();
			amount = (int)((float)amount * gHISettings.goldAwardPercent);
			disableNotification = !gHISettings.goldNotifications;
			if (SubModule.Behavior.SolvingForAI && SubModule.Behavior.CurrentGovernor != null)
			{
				try
				{
					AccessTools.Method(typeof(GiveGoldAction), "ApplyInternal", (Type[])null, (Type[])null).Invoke(null, new object[7]
					{
						null,
						null,
						SubModule.Behavior.CurrentGovernor,
						null,
						amount,
						false,
						""
					});
				}
				catch (Exception ex)
				{
					if (gHISettings.debugMode)
					{
						InformationManager.DisplayMessage(new InformationMessage("GHI Exception: " + ex, Colors.Red));
					}
				}
				return false;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(GainRenownAction), "Apply")]
	internal class GainRenownActionPatch
	{
		private static bool Prefix(Hero hero, ref float renownValue, ref bool doNotNotify)
		{
			if (Campaign.Current == null)
			{
				return true;
			}
			if (SubModule.Behavior == null)
			{
				return true;
			}
			if (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence)
			{
				GHISettings gHISettings = new GHISettings();
				renownValue = (float)Math.Round(renownValue * gHISettings.renownAwardPercent, MidpointRounding.AwayFromZero);
				if (SubModule.Behavior.SolvingForAI)
				{
					Hero currentGovernor = SubModule.Behavior.CurrentGovernor;
					if (((currentGovernor != null) ? currentGovernor.Clan : null) == null)
					{
						return false;
					}
					SubModule.Behavior.CurrentGovernor.Clan.AddRenown(renownValue, false);
					return false;
				}
				doNotNotify = !gHISettings.renownGainNotifications;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(TraitLevelingHelper), "AddTraitXp")]
	internal class TraitPatcch2
	{
		private static bool Prefix(TraitObject trait, int xpAmount)
		{
			//IL_0316: Unknown result type (might be due to invalid IL or missing references)
			//IL_031b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0325: Expected O, but got Unknown
			//IL_0153: Unknown result type (might be due to invalid IL or missing references)
			//IL_017f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0184: Unknown result type (might be due to invalid IL or missing references)
			//IL_018e: Expected O, but got Unknown
			//IL_02c2: Unknown result type (might be due to invalid IL or missing references)
			//IL_02cc: Expected O, but got Unknown
			//IL_02d7: Unknown result type (might be due to invalid IL or missing references)
			//IL_02d0: Unknown result type (might be due to invalid IL or missing references)
			//IL_02dc: Unknown result type (might be due to invalid IL or missing references)
			//IL_02e6: Expected O, but got Unknown
			if (Campaign.Current != null)
			{
				if (SubModule.Behavior == null || (!SubModule.Behavior.CallingSuccessConsequence && !SubModule.Behavior.CallingFailureConsequence) || SubModule.Behavior.CurrentIssue == null || SubModule.Behavior.CurrentGovernor == null)
				{
					return true;
				}
				GHISettings gHISettings = new GHISettings();
				if (!gHISettings.enableTraitXP)
				{
					return false;
				}
				if (gHISettings.mercyPatch && ((object)SubModule.Behavior.CurrentIssue).GetType() == typeof(LandlordNeedsAccessToVillageCommonsIssue) && ((object)trait).Equals((object)DefaultTraits.Mercy))
				{
					return false;
				}
				bool flag = gHISettings.TraitXPToPlayer && !SubModule.Behavior.SolvingForAI;
				try
				{
					if (flag)
					{
						xpAmount = (int)((float)xpAmount * gHISettings.traitScaling);
						bool flag2 = false;
						Hero mainHero = Hero.MainHero;
						int propertyValue = Campaign.Current.PlayerTraitDeveloper.GetPropertyValue((PropertyObject)(object)trait);
						int traitLevel = mainHero.GetTraitLevel(trait);
						if (gHISettings.blockNegative && xpAmount < 0)
						{
							flag2 = true;
							if (gHISettings.debugMode || gHISettings.TraitXPNotifications)
							{
								InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHIVvQzYntHq}You are prevented to lose {VALUE} xp of {TRAIT} trait.", (Dictionary<string, object>)null).SetTextVariable("TRAIT", (trait != null) ? ((PropertyObject)trait).Name : null).SetTextVariable("VALUE", -xpAmount)).ToString(), Colors.Magenta));
							}
							xpAmount = 0;
						}
						if (!flag2)
						{
							int num = propertyValue + xpAmount;
							int num2 = default(int);
							int num3 = default(int);
							Campaign.Current.Models.CharacterDevelopmentModel.GetTraitLevelForTraitXp(mainHero, trait, num, ref num2, ref num3);
							Campaign.Current.PlayerTraitDeveloper.SetPropertyValue((PropertyObject)(object)trait, num3);
							if (num2 != mainHero.GetTraitLevel(trait))
							{
								mainHero.SetTraitLevel(trait, num2);
							}
							if (traitLevel != mainHero.GetTraitLevel(trait))
							{
								((CampaignEventReceiver)CampaignEventDispatcher.Instance).OnPlayerTraitChanged(trait, traitLevel);
							}
							int propertyValue2 = Campaign.Current.PlayerTraitDeveloper.GetPropertyValue((PropertyObject)(object)trait);
							MBTextManager.SetTextVariable("OLD", propertyValue);
							MBTextManager.SetTextVariable("NEW", propertyValue2);
							MBTextManager.SetTextVariable("VALUE", (xpAmount > 0) ? xpAmount : (-xpAmount));
							MBTextManager.SetTextVariable("GAINLOSS", (xpAmount >= 0) ? 1 : 0);
							MBTextManager.SetTextVariable("TRAIT", (trait != null) ? ((PropertyObject)trait).Name : null, false);
							MBTextManager.SetTextVariable("CLAN", mainHero.Clan.Name, false);
							if (gHISettings.TraitXPNotifications || gHISettings.debugMode)
							{
								InformationManager.DisplayMessage(new InformationMessage(((object)new TextObject("{=GHI5bpHA7BLS}You {?GAINLOSS}gained{?}have lost{\\?} {VALUE} xp of {TRAIT} trait. ({OLD} -> {NEW})", (Dictionary<string, object>)null)).ToString(), (xpAmount >= 0) ? Colors.Green : Colors.Red));
							}
						}
					}
					return false;
				}
				catch (Exception ex)
				{
					if (gHISettings.debugMode)
					{
						InformationManager.DisplayMessage(new InformationMessage("GHI Exception: " + ex, Colors.Red));
					}
				}
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(VillageNeedsToolsIssueQuest), "GiveTradeOrExchangeRewardToMainParty")]
	internal class VillageNeedsToolsPatch
	{
		private static bool Prefix(Hero questGiver, int gold, ItemObject exchangeItem, int exchangeItemCount)
		{
			if (Campaign.Current != null && SubModule.Behavior != null && (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence) && SubModule.Behavior.SolvingForAI)
			{
				return false;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(ChangeCrimeRatingAction), "Apply")]
	internal class CriminalRatingActionPatch
	{
		private static bool Prefix(IFaction faction, float deltaCrimeRating, bool showNotification = true)
		{
			if (Campaign.Current != null && SubModule.Behavior != null && (SubModule.Behavior.CallingSuccessConsequence || SubModule.Behavior.CallingFailureConsequence))
			{
				return false;
			}
			return true;
		}
	}
	[HarmonyPatch(typeof(IssuesCampaignBehavior), "OnSettlementDailyTick")]
	internal class OnSettlementDailyTickPatch
	{
		private static readonly MethodInfo _settlement = AccessTools.Method(typeof(IssuesCampaignBehavior), "get_settlement", (Type[])null, (Type[])null);

		private static readonly GHISettings _settings = new GHISettings();

		private static bool Prefix(IssuesCampaignBehavior __instance, Settlement settlement)
		{
			if (!_settings.enableQuestResolutionMode)
			{
				return true;
			}
			if (settlement == null)
			{
				return true;
			}
			if ((!settlement.IsTown && !settlement.IsVillage) || settlement.OwnerClan == null)
			{
				return true;
			}
			if (settlement.OwnerClan != Clan.PlayerClan && !_settings.resolveIssuesForAI)
			{
				return true;
			}
			if (settlement.IsTown && settlement.Town != null)
			{
				if (settlement.Town.Governor == null)
				{
					return true;
				}
			}
			else if (settlement.IsVillage && settlement.Village != null)
			{
				Settlement bound = settlement.Village.Bound;
				object obj;
				if (bound == null)
				{
					obj = null;
				}
				else
				{
					Town town = bound.Town;
					obj = ((town != null) ? town.Governor : null);
				}
				if (obj == null)
				{
					return true;
				}
			}
			if (_settings.issueFrequencyPercent < MBRandom.RandomFloat)
			{
				return false;
			}
			return true;
		}
	}
}
