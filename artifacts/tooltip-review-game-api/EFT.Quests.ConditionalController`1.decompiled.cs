using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.Prestige;
using JetBrains.Annotations;
using UnityEngine;

namespace EFT.Quests;

public abstract class ConditionalController<TConditional> : IConditionalController, IDisposable where TConditional : Conditional<TConditional>
{
	[Serializable]
	[CompilerGenerated]
	public class CG_Class3545
	{
		public static readonly CG_Class3545 CG_Class3545<!0> = new CG_Class3545();

		public static Func<Item, int> func_0;

		public static Func<QuestReward, bool> func_1;

		public static Func<QuestReward, bool> func_2;

		public static Func<Mod, string> func_3;

		public int method_0(Item item)
		{
			return item.StackObjectsCount;
		}

		public bool method_1(QuestReward reward)
		{
			return reward.type == ERewardType.AssortmentUnlock;
		}

		public bool method_2(QuestReward r)
		{
			return r.type == ERewardType.Achievement;
		}

		public string method_3(Mod x)
		{
			return x.TemplateId.ToString();
		}
	}

	[CompilerGenerated]
	public class CG_Run
	{
		public Profile.TraderInfo traderInfo;

		public ConditionalController<TConditional> ConditionalController;

		public void method_0(string templateId, int count)
		{
			ConditionalController.IncreaseSellToTraderCounter(traderInfo.Id, templateId, count);
		}

		public void method_1()
		{
			traderInfo.OnSoldToTrader -= delegate(string templateId, int count)
			{
				ConditionalController.IncreaseSellToTraderCounter(traderInfo.Id, templateId, count);
			};
		}
	}

	[CompilerGenerated]
	public class CG_CanHandoverItems
	{
		public string conditionalId;

		public MongoID conditionId;

		public bool method_0(TConditional conditional)
		{
			return conditional.Id == conditionalId;
		}

		public bool method_1(KeyValuePair<Condition, ConditionProgressChecker> checker)
		{
			return checker.Key.id == conditionId;
		}
	}

	[NonSerialized]
	[CompilerGenerated]
	public Action action_0;

	[NonSerialized]
	[CompilerGenerated]
	public Action action_1;

	[NonSerialized]
	[CompilerGenerated]
	public Action<string> _achievementUnlocked;

	public readonly Profile Profile;

	[NonSerialized]
	public InventoryController InventoryController;

	[NonSerialized]
	[CompilerGenerated]
	public ConditionsConnectorsManager<TConditional> conditionsConnectorsManager;

	[NonSerialized]
	[CompilerGenerated]
	public ConditionalBook<TConditional> conditionalBook;

	[NonSerialized]
	public bool UpdateConditionalsOnValueChanged = true;

	[NonSerialized]
	public CompositeDisposable _disposable = new CompositeDisposable();

	public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager
	{
		[CompilerGenerated]
		get
		{
			return conditionsConnectorsManager;
		}
		[CompilerGenerated]
		set
		{
			conditionsConnectorsManager = value;
		}
	}

	public ConditionalBook<TConditional> ConditionalBook
	{
		[CompilerGenerated]
		get
		{
			return conditionalBook;
		}
		[CompilerGenerated]
		set
		{
			conditionalBook = value;
		}
	}

	public virtual bool FromServer => false;

	public event Action OnConditionalStatusChanged
	{
		[CompilerGenerated]
		add
		{
			Action action = action_0;
			Action action2;
			do
			{
				action2 = action;
				Action value2 = (Action)Delegate.Combine(action2, value);
				action = Interlocked.CompareExchange(ref action_0, value2, action2);
			}
			while ((object)action != action2);
		}
		[CompilerGenerated]
		remove
		{
			Action action = action_0;
			Action action2;
			do
			{
				action2 = action;
				Action value2 = (Action)Delegate.Remove(action2, value);
				action = Interlocked.CompareExchange(ref action_0, value2, action2);
			}
			while ((object)action != action2);
		}
	}

	public event Action OnTraderAssortmentChanged
	{
		[CompilerGenerated]
		add
		{
			Action action = action_1;
			Action action2;
			do
			{
				action2 = action;
				Action value2 = (Action)Delegate.Combine(action2, value);
				action = Interlocked.CompareExchange(ref action_1, value2, action2);
			}
			while ((object)action != action2);
		}
		[CompilerGenerated]
		remove
		{
			Action action = action_1;
			Action action2;
			do
			{
				action2 = action;
				Action value2 = (Action)Delegate.Remove(action2, value);
				action = Interlocked.CompareExchange(ref action_1, value2, action2);
			}
			while ((object)action != action2);
		}
	}

	public event Action<string> AchievementUnlocked
	{
		[CompilerGenerated]
		add
		{
			Action<string> action = _achievementUnlocked;
			Action<string> action2;
			do
			{
				action2 = action;
				Action<string> value2 = (Action<string>)Delegate.Combine(action2, value);
				action = Interlocked.CompareExchange(ref _achievementUnlocked, value2, action2);
			}
			while ((object)action != action2);
		}
		[CompilerGenerated]
		remove
		{
			Action<string> action = _achievementUnlocked;
			Action<string> action2;
			do
			{
				action2 = action;
				Action<string> value2 = (Action<string>)Delegate.Remove(action2, value);
				action = Interlocked.CompareExchange(ref _achievementUnlocked, value2, action2);
			}
			while ((object)action != action2);
		}
	}

	public ConditionalController(Profile profile, InventoryController inventoryController)
	{
		Profile = profile;
		InventoryController = inventoryController;
	}

	public virtual void Init()
	{
		ConditionalBook = CreateConditionalList();
		ConditionalBook.LoadAll();
	}

	public virtual void Run()
	{
		ConditionsConnectorsManager = InitConditionsConnectorsManager();
		ConditionsConnectorsManager<TConditional> obj = ConditionsConnectorsManager;
		obj.OnConditionValueChanged = (Action<TConditional, EQuestStatus, Condition, bool>)Delegate.Combine(obj.OnConditionValueChanged, new Action<TConditional, EQuestStatus, Condition, bool>(OnConditionValueChanged));
		foreach (Profile.TraderInfo traderInfo in Profile.TradersInfo.Values)
		{
			traderInfo.OnSoldToTrader += delegate(string templateId, int count)
			{
				IncreaseSellToTraderCounter(traderInfo.Id, templateId, count);
			};
			_disposable.AddDisposable(delegate
			{
				traderInfo.OnSoldToTrader -= delegate(string templateId, int count)
				{
					IncreaseSellToTraderCounter(traderInfo.Id, templateId, count);
				};
			});
		}
		foreach (TConditional item in ConditionalBook)
		{
			ManageConditional(item);
		}
		ConditionalBook.ItemAdded += ManageConditional;
		ConditionalBook.ItemRemoved += RemovedConditionalHandlers;
	}

	public abstract ConditionsConnectorsManager<TConditional> InitConditionsConnectorsManager();

	public abstract void TryNotifyConditionalStatusChanged(TConditional conditional);

	public abstract void TryNotifyConditionChanged(TConditional achievement);

	public abstract void TryToInstantComplete(TConditional conditional);

	public virtual void OnConditionChangedHandler(TConditional conditional)
	{
		TryNotifyConditionChanged(conditional);
	}

	public abstract ConditionalBook<TConditional> CreateConditionalList();

	public virtual void FailConditional(TConditional conditional)
	{
	}

	public abstract void SetConditionalStatus(TConditional conditional, EQuestStatus status);

	public static Item[] GetItemsForCondition(Inventory inventory, ConditionItem condition)
	{
		return ConditionsConnectorsManager<Quest>.GetItemsForConditionIEnumerable(inventory, condition).ToArray();
	}

	public Item[] GetItemsForCondition(ConditionItem condition)
	{
		return GetItemsForCondition(InventoryController.Inventory, condition);
	}

	public bool CanHandoverItems(string conditionalId, MongoID conditionId, bool partialHandover = false)
	{
		TConditional val = ConditionalBook.FirstOrDefault((TConditional conditional) => conditional.Id == conditionalId);
		if (val == null)
		{
			return false;
		}
		var (condition2, conditionProgressChecker2) = val.ProgressCheckers.FirstOrDefault((KeyValuePair<Condition, ConditionProgressChecker> checker) => checker.Key.id == conditionId);
		if (!(condition2 is ConditionItem conditionItem))
		{
			return false;
		}
		if (!(conditionItem is IConditionHandoverItem))
		{
			return false;
		}
		if (val.IsConditionDone(condition2))
		{
			return false;
		}
		Item[] itemsForCondition = GetItemsForCondition(conditionItem);
		if (itemsForCondition.IsNullOrEmpty())
		{
			return false;
		}
		double currentValue = conditionProgressChecker2.CurrentValue;
		double num = (double)condition2.value - currentValue;
		int num2 = itemsForCondition.Sum((Item item) => item.StackObjectsCount);
		if (!partialHandover)
		{
			return (double)num2 >= num;
		}
		return true;
	}

	public virtual void OnConditionalStatusChangedEvent(TConditional conditional, bool notify)
	{
		action_0?.Invoke();
		ConditionsConnectorsManager.ManageConditionsConnections(conditional);
		if (notify)
		{
			TryNotifyConditionalStatusChanged(conditional);
		}
		if (conditional.ReadyToFail)
		{
			ConditionsConnectorsManager.ClearConditions(conditional);
		}
		if (conditional.InstantComplete)
		{
			TryToInstantComplete(conditional);
		}
	}

	public virtual void OnConditionValueChanged(TConditional conditional, EQuestStatus status, Condition condition, bool notify = true)
	{
		if (conditional.PlayerSide.CheckSide(Profile.Side) && UpdateConditionalsOnValueChanged)
		{
			EQuestStatus questStatus = conditional.QuestStatus;
			conditional.CheckForStatusChange(status, notify, this is QuestControllerClientGame || this is AchievementsControllerClientGame || this is PrestigeControllerClientGame, canFail: false, FailConditional);
			EQuestStatus questStatus2 = conditional.QuestStatus;
			if (questStatus != questStatus2)
			{
				NotifyRewards(conditional.Rewards, questStatus2);
			}
			conditional.UpdateConditionsVisibility();
		}
	}

	public void NotifyRewards(Dictionary<EQuestStatus, IReadOnlyList<QuestReward>> allRewards, EQuestStatus status)
	{
		if (!allRewards.TryGetValue(status, out var value))
		{
			return;
		}
		if (value.Any((QuestReward reward) => reward.type == ERewardType.AssortmentUnlock))
		{
			action_1?.Invoke();
		}
		foreach (QuestReward item in value.Where((QuestReward r) => r.type == ERewardType.Achievement))
		{
			_achievementUnlocked?.Invoke(item.target);
		}
	}

	public void ResetCurrentNullableCounters()
	{
		foreach (TConditional item in ConditionalBook)
		{
			EQuestStatus[] currentStatusTransitions = item.CurrentStatusTransitions;
			foreach (EQuestStatus key in currentStatusTransitions)
			{
				if (!item.Conditions.TryGetValue(key, out var value))
				{
					continue;
				}
				foreach (Condition item2 in value)
				{
					if (item2.resetOnSessionEnd)
					{
						smethod_0(item, item2);
					}
				}
			}
		}
	}

	public static void smethod_0(TConditional conditional, Condition condition)
	{
		if (condition is ConditionCounterCreator conditionCounterCreator)
		{
			TaskConditionCounter counter = conditional.ConditionCountersManager.GetCounter(conditionCounterCreator.id);
			if (counter == null)
			{
				try
				{
					Debug.LogErrorFormat("Cant find counter for {0} {1}", conditional, condition);
					return;
				}
				catch
				{
					Debug.LogError("Cant type exception on not found counter " + conditionCounterCreator.id);
					return;
				}
			}
			if (!conditionCounterCreator.doNotResetIfCounterCompleted || !((float)counter.Value >= counter.Template.value))
			{
				counter.Value = 0;
			}
		}
		else
		{
			conditional.ProgressCheckers[condition].Reset();
		}
	}

	public void IncreaseSellToTraderCounter(string traderId, string templateId, int count)
	{
		foreach (TConditional item in ConditionalBook)
		{
			if (item.QuestStatus != EQuestStatus.Started)
			{
				continue;
			}
			IEnumerable<ConditionSellItemToTrader> conditions = item.GetConditions<ConditionSellItemToTrader>(EQuestStatus.Fail);
			IEnumerable<ConditionSellItemToTrader> conditions2 = item.GetConditions<ConditionSellItemToTrader>(EQuestStatus.AvailableForFinish);
			foreach (ConditionSellItemToTrader item2 in conditions.Concat(conditions2))
			{
				if (item2.target.Contains(templateId) && !(item2.trader != traderId))
				{
					Profile.GetTaskConditionCounter(item, item2.id).Value += count;
				}
			}
		}
	}

	public void CheckExitConditionCounters(ExitStatus exitStatus, float pastTime, string locationId, string exitName, HealthEffects effects, List<string> zoneIds)
	{
		ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionExitStatus)).Test(exitStatus), new ConditionCheck(typeof(ConditionLocation)).Test(locationId), new ConditionCheck(typeof(ConditionExitName)).Test(exitName), new ConditionCheck(typeof(ConditionTime)).Test(pastTime), new ConditionCheck(typeof(ConditionEquipment)).Test(Profile.Inventory), new ConditionCheck(typeof(ConditionHealthEffect)).Test(effects), new ConditionCheck(typeof(ConditionInZone)).Test(zoneIds));
		ConditionalBook.ResetNullableConditions();
	}

	public void CheckMapTransitConditions(TransitController transitController)
	{
		if (transitController != null && transitController.TryGetMarathon(Profile.ProfileId, out var transit))
		{
			string[] maps = transit.maps;
			foreach (string text in maps)
			{
				ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionTransitionLocation), text).Test(text));
			}
			if (transit.count > 0)
			{
				ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionTransitionLocation), "any").Test("any"));
			}
		}
	}

	public void CheckTriggerConditionCounter(string target, HealthEffects effects, string locationId)
	{
		ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionVisitPlace), target).Test(1), new ConditionCheck(typeof(ConditionLocation)).Test(locationId), new ConditionCheck(typeof(ConditionEquipment)).Test(Profile.Inventory), new ConditionCheck(typeof(ConditionHealthEffect)).Test(effects));
		new ConditionCheck(typeof(ConditionInZone)).Test(target);
	}

	[CanBeNull]
	public HitConditionCheck CheckHitConditionCounter(string target, List<string> targetEquipment, [CanBeNull] Item weapon, EBodyPart bodyPart, float distance, string role, int hour, HealthEffects enemyEffects)
	{
		if (weapon == null)
		{
			return null;
		}
		HitConditionCheck hitConditionCheck = new HitConditionCheck();
		hitConditionCheck.TargetSide = target;
		hitConditionCheck.Weapon = weapon.TemplateId;
		hitConditionCheck.WeaponMods = ((weapon is Weapon weapon2) ? weapon2.Mods.Select((Mod x) => x.TemplateId.ToString()).ToArray() : new string[0]);
		hitConditionCheck.TargetEquipment = targetEquipment;
		hitConditionCheck.BodyPart = bodyPart;
		hitConditionCheck.Value = 1;
		hitConditionCheck.Distance = distance;
		hitConditionCheck.ScavRole = role;
		hitConditionCheck.CurrentHour = hour;
		hitConditionCheck.EnemyHealthEffects = enemyEffects;
		return hitConditionCheck;
	}

	public virtual void CheckKillConditionCounter(string target, string enemyProfileId, List<string> targetEquipment, Item weapon, EBodyPart bodyPart, string locationId, float distance, string role, int hour, HealthEffects enemyEffects, HealthEffects effects, List<string> zoneIds, string[] buffs)
	{
		HitConditionCheck hitConditionCheck = CheckHitConditionCounter(target, targetEquipment, weapon, bodyPart, distance, role, hour, enemyEffects);
		if (hitConditionCheck != null)
		{
			ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionKills)).Test(hitConditionCheck), new ConditionCheck(typeof(ConditionLocation)).Test(locationId), new ConditionCheck(typeof(ConditionEquipment)).Test(Profile.Inventory), new ConditionCheck(typeof(ConditionHealthEffect)).Test(effects), new ConditionCheck(typeof(ConditionInZone)).Test(zoneIds), new ConditionCheck(typeof(ConditionTime)).Test(GameHelper.PastTime), new ConditionCheck(typeof(ConditionHealthBuff)).Test(buffs));
		}
	}

	public virtual void CheckShotConditionCounter(string target, string enemyProfileId, List<string> targetEquipment, Item weapon, EBodyPart bodyPart, string locationId, float distance, string role, int hour, HealthEffects enemyEffects, HealthEffects effects, List<string> zoneIds, string[] buffs)
	{
		HitConditionCheck hitConditionCheck = CheckHitConditionCounter(target, targetEquipment, weapon, bodyPart, distance, role, hour, enemyEffects);
		if (hitConditionCheck != null)
		{
			ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionShots)).Test(hitConditionCheck), new ConditionCheck(typeof(ConditionLocation)).Test(locationId), new ConditionCheck(typeof(ConditionEquipment)).Test(Profile.Inventory), new ConditionCheck(typeof(ConditionHealthEffect)).Test(effects), new ConditionCheck(typeof(ConditionInZone)).Test(zoneIds), new ConditionCheck(typeof(ConditionTime)).Test(GameHelper.PastTime), new ConditionCheck(typeof(ConditionHealthBuff)).Test(buffs));
		}
	}

	public virtual void CheckHealthEffectsCounter(HealthEffects effects, string locationId, List<string> zoneIds)
	{
		ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionHealthEffect)).Test(effects), new ConditionCheck(typeof(ConditionLocation)).Test(locationId), new ConditionCheck(typeof(ConditionInZone)).Test(zoneIds));
	}

	public virtual void CheckUseItemCounter(string target, float count, string locationId, List<string> zoneIds)
	{
		ConditionalBook.TestConditions(Mathf.RoundToInt(count), new ConditionCheck(typeof(ConditionUseItem)).Test(target), new ConditionCheck(typeof(ConditionLocation)).Test(locationId), new ConditionCheck(typeof(ConditionInZone)).Test(zoneIds));
	}

	public void CheckShootFlareCounter(string zoneID)
	{
		ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionLaunchFlare)).Test(zoneID));
	}

	public void CheckUnderArtillery()
	{
		ConditionalBook.TestConditions(1, new ConditionCheck(typeof(ConditionUnderArtilleryFire)).Test(1));
	}

	public virtual void ManageConditional(TConditional conditional)
	{
		ConditionsConnectorsManager.ManageConditionsConnections(conditional);
		if (conditional.ReadyToFail)
		{
			ConditionsConnectorsManager.ClearConditions(conditional);
		}
		conditional.CheckForStatusChange(fromServer: true, canFail: false);
		conditional.OnConditionChanged -= OnConditionChangedHandler;
		conditional.OnConditionChanged += OnConditionChangedHandler;
		conditional.OnStatusChanged -= OnConditionalStatusChangedEvent;
		conditional.OnStatusChanged += OnConditionalStatusChangedEvent;
	}

	public void CallAchievementUnlockedEvent(string achId)
	{
		_achievementUnlocked?.Invoke(achId);
	}

	public void RemovedConditionalHandlers(TConditional conditional)
	{
		conditional.OnConditionChanged -= OnConditionChangedHandler;
		conditional.OnStatusChanged -= OnConditionalStatusChangedEvent;
		conditional.DisconnectConditions();
	}

	public virtual void Dispose()
	{
		ConditionsConnectorsManager<TConditional> obj = ConditionsConnectorsManager;
		obj.OnConditionValueChanged = (Action<TConditional, EQuestStatus, Condition, bool>)Delegate.Remove(obj.OnConditionValueChanged, new Action<TConditional, EQuestStatus, Condition, bool>(OnConditionValueChanged));
		_disposable.Dispose();
		ConditionalBook.ItemAdded -= ManageConditional;
		ConditionalBook.ItemRemoved -= RemovedConditionalHandlers;
		ConditionalBook.Dispose();
		foreach (TConditional item in ConditionalBook)
		{
			RemovedConditionalHandlers(item);
		}
	}
}
