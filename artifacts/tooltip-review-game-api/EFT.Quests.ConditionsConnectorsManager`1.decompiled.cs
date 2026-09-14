using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Comfort.Common;
using EFT.Counters;
using EFT.HandBook;
using EFT.InventoryLogic;
using UnityEngine;

namespace EFT.Quests;

public abstract class ConditionsConnectorsManager<TConditional> where TConditional : IConditional
{
	[Serializable]
	[CompilerGenerated]
	public class CG_Class3567
	{
		public static readonly CG_Class3567 CG_Class3567<!0> = new CG_Class3567();

		public static Func<ConditionProgressChecker, double> func_0;

		public static Func<string, string> func_1;

		public static Func<string, string> func_2;

		public static Func<Quest, bool> func_3;

		public static Func<Quest, IEnumerable<KeyValuePair<EQuestStatus, ConditionCollection>>> func_4;

		public static Func<KeyValuePair<EQuestStatus, ConditionCollection>, IEnumerable<Condition>> func_5;

		public double method_0(ConditionProgressChecker _)
		{
			return 0.0;
		}

		public string method_1(string x)
		{
			return x;
		}

		public string method_2(string x)
		{
			return x;
		}

		public bool method_3(Quest x)
		{
			if (x == null)
			{
				return false;
			}
			return x.QuestStatus == EQuestStatus.Success;
		}

		public IEnumerable<KeyValuePair<EQuestStatus, ConditionCollection>> method_4(Quest x)
		{
			return x.Conditions;
		}

		public IEnumerable<Condition> method_5(KeyValuePair<EQuestStatus, ConditionCollection> x)
		{
			return x.Value;
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionVisitPlace
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionVisitPlace condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.EftStats.OverallCounters.OnCounterChanged -= delegate(CountersCollection.Identifier counter)
			{
				CountersCollection.Identifier identifier = new CountersCollection.Identifier(CounterValueType.Long, CounterTag.TriggerVisited, condition.target);
				if (counter == identifier)
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return ConditionsConnectorsManager.Profile.EftStats.OverallCounters.GetInt(CounterTag.TriggerVisited, condition.target);
		}

		public void method_4(CountersCollection.Identifier counter)
		{
			CountersCollection.Identifier identifier = new CountersCollection.Identifier(CounterValueType.Long, CounterTag.TriggerVisited, condition.target);
			if (counter == identifier)
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionStatistic
	{
		public ConditionStatistic condition;

		public CountersCollection countersCollection;

		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public double method_0(ConditionProgressChecker _)
		{
			return (float)(condition.byTag ? ((double)countersCollection.GetAllLong(condition.CounterTag)) : countersCollection.Get(condition.Counter));
		}

		public void method_1(ConditionProgressChecker _)
		{
			countersCollection.OnCounterChanged -= delegate(CountersCollection.Identifier counter)
			{
				if (condition.byTag ? counter.Contains(condition.CounterTag.ToString()) : (counter == condition.Counter))
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_2(CountersCollection.Identifier counter)
		{
			if (condition.byTag ? counter.Contains(condition.CounterTag.ToString()) : (counter == condition.Counter))
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionCompletedCondition
	{
		public TConditional conditional;

		public ConditionCompleteCondition condition;

		public double method_0(ConditionProgressChecker _)
		{
			return conditional.CompletedConditions.Contains(condition.target) ? 1 : 0;
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionExamineItem
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public ConditionExamineItem condition;

		public double method_0(ConditionProgressChecker _)
		{
			return ConditionsConnectorsManager._inventoryController.Examined(condition.target) ? 1 : 0;
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionLaunchFlare
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public ConditionLaunchFlare condition;

		public double method_0(ConditionProgressChecker _)
		{
			return ConditionsConnectorsManager._inventoryController.Examined(condition.zoneID) ? 1 : 0;
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionLeaveItemAtLocation<U> where U : ConditionZone
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public U condition;

		public TConditional conditional;

		public EQuestStatus status;

		public Func<DroppedItem, bool> func_0;

		public Predicate<DroppedItem> predicate_0;

		public double method_0(ConditionProgressChecker _)
		{
			return ConditionsConnectorsManager.Profile.EftStats.DroppedItems.Count((DroppedItem x) => x.Equals(condition.target, condition.zoneId));
		}

		public bool method_1(DroppedItem x)
		{
			return x.Equals(condition.target, condition.zoneId);
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.OnItemZoneDropped -= delegate(string item, string zone)
			{
				if (condition.target.Contains(item) && !(zone != condition.zoneId))
				{
					ConditionsConnectorsManager.Profile.EftStats.DroppedItems.Add(new DroppedItem(conditional.Id, item, zone));
					ConditionsConnectorsManager.OnConditionValueChanged(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_3(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.EftStats.DroppedItems.RemoveAll((DroppedItem x) => x.Equals(condition.target, condition.zoneId));
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public bool method_4(DroppedItem x)
		{
			return x.Equals(condition.target, condition.zoneId);
		}

		public void method_5(string item, string zone)
		{
			if (condition.target.Contains(item) && !(zone != condition.zoneId))
			{
				ConditionsConnectorsManager.Profile.EftStats.DroppedItems.Add(new DroppedItem(conditional.Id, item, zone));
				ConditionsConnectorsManager.OnConditionValueChanged(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionTraderStanding
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionTraderStanding condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.OnTraderStandingChanged -= delegate(Profile.TraderInfo traderInfo)
			{
				if (traderInfo.Id == condition.target)
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return (float)ConditionsConnectorsManager.Profile.GetTraderStanding(condition.target);
		}

		public void method_4(Profile.TraderInfo traderInfo)
		{
			if (traderInfo.Id == condition.target)
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionTraderLoyalty
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public ConditionTraderLoyalty condition;

		public TConditional conditional;

		public EQuestStatus status;

		public double method_0(ConditionProgressChecker _)
		{
			return ConditionsConnectorsManager.Profile.GetTraderLoyalty(condition.target);
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.OnTraderLoyaltyChanged -= delegate(Profile.TraderInfo traderInfo)
			{
				if (traderInfo.Id == condition.target)
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return ConditionsConnectorsManager.Profile.GetTraderLoyalty(condition.target);
		}

		public void method_4(Profile.TraderInfo traderInfo)
		{
			if (traderInfo.Id == condition.target)
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionSellItemToTrader
	{
		public TaskConditionCounter counter;

		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionSellItemToTrader condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			counter.OnValueChanged -= delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return counter.Value;
		}

		public void method_4(TaskConditionCounter taskConditionCounter)
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionCounterCreator
	{
		public TaskConditionCounter counter;

		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionCounterCreator condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			counter.OnValueChanged -= delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return counter.Value;
		}

		public void method_4(TaskConditionCounter _)
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionSkill
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionSkill condition;

		public Skill skill;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.Skills.OnSkillLevelChanged -= delegate(BaseSkill baseSkill)
			{
				if (skill.Id == baseSkill.Id)
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return skill.Level;
		}

		public void method_4(BaseSkill baseSkill)
		{
			if (skill.Id == baseSkill.Id)
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionLevel
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionLevel condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.Info.OnLevelChanged -= delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return ConditionsConnectorsManager.Profile.Info.Level;
		}

		public void method_4(int level, int diff)
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionGlobalVariableValue
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public ConditionGlobalVariableValue condition;

		public TConditional conditional;

		public EQuestStatus status;

		public double method_0(ConditionProgressChecker _)
		{
			return method_2();
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.Profile.ProfileVariables.OnVariableChanged -= delegate(MongoID variableId, int variableValue)
			{
				if (!(variableId != (MongoID)condition.target))
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public float method_2()
		{
			return ConditionsConnectorsManager.Profile.ProfileVariables.GetVariableValue(condition.target);
		}

		public void method_3(MongoID variableId, int variableValue)
		{
			if (!(variableId != (MongoID)condition.target))
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}

		public void method_4(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionHandoverItem
	{
		public TaskConditionCounter counter;

		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionHandoverItem condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			counter.OnValueChanged -= delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return counter.Value;
		}

		public void method_4(TaskConditionCounter taskConditionCounter)
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionFindItem
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionFindItem condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager._inventoryController.AddItemEvent -= delegate(AddItemEventArgs eventArgs)
			{
				if (eventArgs.Status == CommandStatus.Succeed && ConditionsConnectorsManager<TConditional>.ContainsPass(eventArgs.Item, (ConditionItem)condition, Singleton<IBaseHandbook>.Instance))
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
			ConditionsConnectorsManager._inventoryController.RemoveItemEvent -= delegate(RemoveItemEventArgs eventArgs)
			{
				if (eventArgs.Status == CommandStatus.Succeed && condition.target.Contains(eventArgs.Item.StringTemplateId))
				{
					ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return ConditionsConnectorsManager.GetFindItemConditionCount(conditional, condition);
		}

		public void method_4(AddItemEventArgs eventArgs)
		{
			if (eventArgs.Status == CommandStatus.Succeed && ConditionsConnectorsManager<TConditional>.ContainsPass(eventArgs.Item, (ConditionItem)condition, Singleton<IBaseHandbook>.Instance))
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}

		public void method_5(RemoveItemEventArgs eventArgs)
		{
			if (eventArgs.Status == CommandStatus.Succeed && condition.target.Contains(eventArgs.Item.StringTemplateId))
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionWeaponAssembly
	{
		public TaskConditionCounter counter;

		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional conditional;

		public EQuestStatus status;

		public ConditionWeaponAssembly condition;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			counter.OnValueChanged -= delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(conditional, status, condition);
		}

		public float method_3()
		{
			return counter.Value;
		}

		public void method_4(TaskConditionCounter taskConditionCounter)
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
		}
	}

	[CompilerGenerated]
	public class CG_GetFindItemConditionCount
	{
		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public ConditionFindItem condition;

		public Func<ConditionQuest, Quest> func_0;

		public Func<ConditionMultipleTargets, bool> func_1;

		public Func<KeyValuePair<EQuestStatus, ConditionCollection>, IEnumerable<ConditionMultipleTargets>> func_2;

		public Quest method_0(ConditionQuest x)
		{
			return ConditionsConnectorsManager._questBook.GetConditional(x.target);
		}

		public IEnumerable<ConditionMultipleTargets> method_1(KeyValuePair<EQuestStatus, ConditionCollection> x)
		{
			return from questCondition in x.Value.OfType<ConditionMultipleTargets>()
				where Enumerable.SequenceEqual(condition.target, questCondition.target)
				select questCondition;
		}

		public bool method_2(ConditionMultipleTargets questCondition)
		{
			return Enumerable.SequenceEqual(condition.target, questCondition.target);
		}
	}

	[CompilerGenerated]
	public class CG_ContainsPass
	{
		public IBaseHandbook handbook;

		public Item item;

		public bool method_0(string t)
		{
			return handbook.IsChildOf(item.TemplateId, t);
		}

		public bool method_1(string t)
		{
			return handbook.IsChildOf(item.TemplateId, t);
		}
	}

	[CompilerGenerated]
	public class CG_TestConditionsExcept
	{
		public Condition exceptCondition;

		public TConditional conditional;

		public bool method_0(Condition x)
		{
			return x != exceptCondition;
		}

		public bool method_1(Condition condition)
		{
			if (!conditional.ProgressCheckers[condition].Test())
			{
				if (condition is ConditionCounterCreator)
				{
					return !conditional.CompletedConditions.Contains(condition.id);
				}
				return false;
			}
			return true;
		}
	}

	[CompilerGenerated]
	public class CG_ManageConditionsConnections
	{
		public TConditional conditional;

		public Predicate<TConditional> predicate_0;

		public bool method_0(TConditional data)
		{
			return data.Id == conditional.Id;
		}
	}

	[CompilerGenerated]
	public class CG_ConnectConditionQuest
	{
		public Quest conditionQuest;

		public ConditionsConnectorsManager<TConditional> ConditionsConnectorsManager;

		public TConditional quest;

		public EQuestStatus status;

		public ConditionQuest condition;

		public ConditionProgressChecker conditionHandler;

		public double method_0(ConditionProgressChecker _)
		{
			return method_3();
		}

		public void method_1(ConditionProgressChecker _)
		{
			conditionQuest.OnStatusChanged -= delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(this.quest, status, condition, arg4: true);
			};
		}

		public void method_2(ConditionProgressChecker _)
		{
			ConditionsConnectorsManager.ForceReset(quest, status, condition);
		}

		public float method_3()
		{
			if (!condition.statuses.Contains(conditionQuest.QuestStatus))
			{
				return 0f;
			}
			int availableAfter = condition.availableAfter;
			if (availableAfter <= 0)
			{
				return 1f;
			}
			if (!conditionQuest.StatusStartTimestamps.TryGetValue(conditionQuest.QuestStatus, out var value))
			{
				return 0f;
			}
			DateTime dateTime = DateTimeExtensions.UniversalDateTimeFromUnixTime(value).Add(TimeSpan.FromSeconds(availableAfter));
			if (DateTimeExtensions.UtcNow >= dateTime)
			{
				return 1f;
			}
			double totalSeconds = (dateTime - DateTimeExtensions.UtcNow).TotalSeconds;
			IEnumerator timer = StaticManager.Instance.StartBehaviourTimer((float)totalSeconds, delegate
			{
				ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(quest, status, condition, arg4: true);
			});
			conditionHandler.OnDisconnect += delegate
			{
				StaticManager.Instance.StopBehaviourTimer(ref timer);
			};
			return 0f;
		}

		public void method_4()
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(quest, status, condition, arg4: true);
		}

		public void method_5(Quest _, bool __)
		{
			ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(quest, status, condition, arg4: true);
		}
	}

	[CompilerGenerated]
	public class CG_Class3589
	{
		public IEnumerator timer;

		public void method_0(ConditionProgressChecker _)
		{
			StaticManager.Instance.StopBehaviourTimer(ref timer);
		}
	}

	public Action<TConditional, EQuestStatus, Condition, bool> OnConditionValueChanged;

	[NonSerialized]
	public Profile Profile;

	[NonSerialized]
	public QuestBook _questBook;

	[NonSerialized]
	public InventoryController _inventoryController;

	[NonSerialized]
	public Dictionary<string, List<TConditional>> _missedQuestsPendingConditions = new Dictionary<string, List<TConditional>>();

	public ConditionsConnectorsManager(Profile profile, InventoryController inventoryController, QuestBook questBook)
	{
		Profile = profile;
		_inventoryController = inventoryController;
		_questBook = questBook;
	}

	public virtual void InvokeConditionsConnector(TConditional conditional, EQuestStatus status, Condition condition)
	{
		if (!(condition is ConditionTraderStanding condition2))
		{
			if (!(condition is ConditionTraderLoyalty condition3))
			{
				if (!(condition is ConditionSellItemToTrader condition4))
				{
					if (!(condition is ConditionCounterCreator condition5))
					{
						if (!(condition is ConditionSkill condition6))
						{
							if (!(condition is ConditionLevel condition7))
							{
								if (!(condition is ConditionPrestigeLevel condition8))
								{
									if (!(condition is ConditionGlobalVariableValue condition9))
									{
										if (!(condition is ConditionQuest condition10))
										{
											if (!(condition is ConditionHandoverItem condition11))
											{
												if (!(condition is ConditionFindItem condition12))
												{
													if (!(condition is ConditionWeaponAssembly condition13))
													{
														if (!(condition is ConditionVisitPlace condition14))
														{
															if (!(condition is ConditionStatistic condition15))
															{
																if (!(condition is ConditionCompleteCondition condition16))
																{
																	if (!(condition is ConditionExamineItem condition17))
																	{
																		if (!(condition is ConditionLeaveItemAtLocation condition18))
																		{
																			if (!(condition is ConditionPlaceBeacon condition19))
																			{
																				if (!(condition is ConditionLaunchFlare condition20))
																				{
																					if (!(condition is ConditionBlock) && !(condition is ConditionHideoutArea))
																					{
																						Debug.LogError("Condition with type [" + condition.GetType()?.ToString() + "] has not been found in dictionary.");
																					}
																				}
																				else
																				{
																					ConnectConditionLaunchFlare(conditional, condition20);
																				}
																			}
																			else
																			{
																				ConnectConditionLeaveItemAtLocation(conditional, status, condition19);
																			}
																		}
																		else
																		{
																			ConnectConditionLeaveItemAtLocation(conditional, status, condition18);
																		}
																	}
																	else
																	{
																		ConnectConditionExamineItem(conditional, condition17);
																	}
																}
																else
																{
																	ConnectConditionCompletedCondition(conditional, condition16);
																}
															}
															else
															{
																ConnectConditionStatistic(conditional, status, condition15);
															}
														}
														else
														{
															ConnectConditionVisitPlace(conditional, status, condition14);
														}
													}
													else
													{
														ConnectConditionWeaponAssembly(conditional, status, condition13);
													}
												}
												else
												{
													ConnectConditionFindItem(conditional, status, condition12);
												}
											}
											else
											{
												ConnectConditionHandoverItem(conditional, status, condition11);
											}
										}
										else
										{
											ConnectConditionQuest(conditional, status, condition10);
										}
									}
									else
									{
										ConnectConditionGlobalVariableValue(conditional, status, condition9);
									}
								}
								else
								{
									ConnectConditionPrestigeLevel(conditional, status, condition8);
								}
							}
							else
							{
								ConnectConditionLevel(conditional, status, condition7);
							}
						}
						else
						{
							ConnectConditionSkill(conditional, status, condition6);
						}
					}
					else
					{
						ConnectConditionCounterCreator(conditional, status, condition5);
					}
				}
				else
				{
					ConnectConditionSellItemToTrader(conditional, status, condition4);
				}
			}
			else
			{
				ConnectConditionTraderLoyalty(conditional, status, condition3);
			}
		}
		else
		{
			ConnectConditionTraderStanding(conditional, status, condition2);
		}
	}

	public void ConnectCondition(TConditional conditional, EQuestStatus status, Condition condition)
	{
		try
		{
			InvokeConditionsConnector(conditional, status, condition);
		}
		catch (KeyNotFoundException)
		{
			Debug.LogError("Condition with type [" + condition.GetType()?.ToString() + "] has not been found in dictionary.");
		}
	}

	public void ManageConditionsConnections(TConditional conditional)
	{
		if (conditional.Conditions.IsNullOrEmpty())
		{
			return;
		}
		conditional.DisconnectConditions();
		List<string> list = new List<string>();
		foreach (var (text2, list3) in _missedQuestsPendingConditions)
		{
			if (text2 == conditional.Id)
			{
				list.Add(text2);
				foreach (TConditional item in list3)
				{
					foreach (var (status, conditionCollection2) in item.Conditions)
					{
						foreach (Condition item2 in conditionCollection2)
						{
							if (item2 is ConditionQuest conditionQuest && !(conditionQuest.target != text2))
							{
								ConnectCondition(item, status, item2);
							}
						}
					}
				}
			}
			else
			{
				list3.RemoveAll((TConditional data) => data.Id == conditional.Id);
				if (list3.Count == 0)
				{
					list.Add(text2);
				}
			}
		}
		foreach (string item3 in list)
		{
			_missedQuestsPendingConditions.Remove(item3);
		}
		foreach (EQuestStatus item4 in new List<EQuestStatus>(conditional.CurrentStatusTransitions) { conditional.QuestStatus })
		{
			if (!conditional.Conditions.ContainsKey(item4))
			{
				continue;
			}
			foreach (Condition item5 in conditional.Conditions[item4])
			{
				ConnectCondition(conditional, item4, item5);
				Condition[] visibilityConditions = item5.VisibilityConditions;
				foreach (Condition condition in visibilityConditions)
				{
					ConnectCondition(conditional, item4, condition);
				}
			}
		}
	}

	public void ConnectConditionQuest(TConditional quest, EQuestStatus status, ConditionQuest condition)
	{
		CG_ConnectConditionQuest CS$<>8__locals34 = new CG_ConnectConditionQuest();
		CS$<>8__locals34.ConditionsConnectorsManager = this;
		CS$<>8__locals34.quest = quest;
		CS$<>8__locals34.status = status;
		CS$<>8__locals34.condition = condition;
		CS$<>8__locals34.conditionHandler = CS$<>8__locals34.quest.ProgressCheckers[CS$<>8__locals34.condition];
		CS$<>8__locals34.conditionQuest = _questBook.GetConditional(CS$<>8__locals34.condition.target);
		if (CS$<>8__locals34.conditionQuest == null)
		{
			Debug.LogWarning("<b>Quest.</b> Can't find condition for target " + CS$<>8__locals34.condition.target + " quest id: " + CS$<>8__locals34.quest.Id);
			if (!_missedQuestsPendingConditions.TryGetValue(CS$<>8__locals34.condition.target, out var value))
			{
				value = new List<TConditional>();
				_missedQuestsPendingConditions.Add(CS$<>8__locals34.condition.target, value);
			}
			value.Add(CS$<>8__locals34.quest);
			CS$<>8__locals34.conditionHandler.SetCurrentValueGetter((ConditionProgressChecker _) => 0.0);
			return;
		}
		CS$<>8__locals34.conditionHandler.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals34.method_3());
		CS$<>8__locals34.conditionQuest.OnStatusChanged += delegate
		{
			CS$<>8__locals34.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals34.quest, CS$<>8__locals34.status, CS$<>8__locals34.condition, arg4: true);
		};
		CS$<>8__locals34.conditionHandler.OnDisconnect += delegate
		{
			CS$<>8__locals34.conditionQuest.OnStatusChanged -= delegate
			{
				CS$<>8__locals34.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals34.quest, CS$<>8__locals34.status, CS$<>8__locals34.condition, arg4: true);
			};
		};
		CS$<>8__locals34.conditionHandler.OnReset += delegate
		{
			CS$<>8__locals34.ConditionsConnectorsManager.ForceReset(CS$<>8__locals34.quest, CS$<>8__locals34.status, CS$<>8__locals34.condition);
		};
	}

	public void ConnectConditionVisitPlace(TConditional conditional, EQuestStatus status, ConditionVisitPlace condition)
	{
		CG_ConnectConditionVisitPlace CS$<>8__locals22 = new CG_ConnectConditionVisitPlace();
		CS$<>8__locals22.ConditionsConnectorsManager = this;
		CS$<>8__locals22.conditional = conditional;
		CS$<>8__locals22.status = status;
		CS$<>8__locals22.condition = condition;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals22.conditional.ProgressCheckers[CS$<>8__locals22.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals22.method_3());
		Profile.EftStats.OverallCounters.OnCounterChanged += delegate(CountersCollection.Identifier counter)
		{
			CountersCollection.Identifier identifier = new CountersCollection.Identifier(CounterValueType.Long, CounterTag.TriggerVisited, CS$<>8__locals22.condition.target);
			if (counter == identifier)
			{
				CS$<>8__locals22.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals22.conditional, CS$<>8__locals22.status, CS$<>8__locals22.condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals22.ConditionsConnectorsManager.Profile.EftStats.OverallCounters.OnCounterChanged -= delegate(CountersCollection.Identifier counter)
			{
				CountersCollection.Identifier identifier = new CountersCollection.Identifier(CounterValueType.Long, CounterTag.TriggerVisited, CS$<>8__locals22.condition.target);
				if (counter == identifier)
				{
					CS$<>8__locals22.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals22.conditional, CS$<>8__locals22.status, CS$<>8__locals22.condition, arg4: true);
				}
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals22.ConditionsConnectorsManager.ForceReset(CS$<>8__locals22.conditional, CS$<>8__locals22.status, CS$<>8__locals22.condition);
		};
	}

	public void ConnectConditionStatistic(TConditional conditional, EQuestStatus status, ConditionStatistic condition)
	{
		ConditionProgressChecker conditionProgressChecker = conditional.ProgressCheckers[condition];
		CountersCollection countersCollection = (condition.resetOnSessionEnd ? Profile.EftStats.SessionCounters : Profile.EftStats.OverallCounters);
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => (float)(condition.byTag ? ((double)countersCollection.GetAllLong(condition.CounterTag)) : countersCollection.Get(condition.Counter)));
		countersCollection.OnCounterChanged += delegate(CountersCollection.Identifier counter)
		{
			if (condition.byTag ? counter.Contains(condition.CounterTag.ToString()) : (counter == condition.Counter))
			{
				OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			countersCollection.OnCounterChanged -= delegate(CountersCollection.Identifier counter)
			{
				if (condition.byTag ? counter.Contains(condition.CounterTag.ToString()) : (counter == condition.Counter))
				{
					OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		};
	}

	public void ConnectConditionCompletedCondition(TConditional conditional, ConditionCompleteCondition condition)
	{
		conditional.ProgressCheckers[condition].SetCurrentValueGetter((ConditionProgressChecker _) => conditional.CompletedConditions.Contains(condition.target) ? 1 : 0);
	}

	public void ConnectConditionExamineItem(TConditional conditional, ConditionExamineItem condition)
	{
		conditional.ProgressCheckers[condition].SetCurrentValueGetter((ConditionProgressChecker _) => _inventoryController.Examined(condition.target) ? 1 : 0);
	}

	public void ConnectConditionLaunchFlare(TConditional conditional, ConditionLaunchFlare condition)
	{
		conditional.ProgressCheckers[condition].SetCurrentValueGetter((ConditionProgressChecker _) => _inventoryController.Examined(condition.zoneID) ? 1 : 0);
	}

	public void ConnectConditionLeaveItemAtLocation<U>(TConditional conditional, EQuestStatus status, U condition) where U : ConditionZone
	{
		ConditionProgressChecker conditionProgressChecker = conditional.ProgressCheckers[condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => Profile.EftStats.DroppedItems.Count((DroppedItem x) => x.Equals(condition.target, condition.zoneId)));
		Profile.OnItemZoneDropped += delegate(string item, string zone)
		{
			if (condition.target.Contains(item) && !(zone != condition.zoneId))
			{
				Profile.EftStats.DroppedItems.Add(new DroppedItem(conditional.Id, item, zone));
				OnConditionValueChanged(conditional, status, condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			Profile.OnItemZoneDropped -= delegate(string item, string zone)
			{
				if (condition.target.Contains(item) && !(zone != condition.zoneId))
				{
					Profile.EftStats.DroppedItems.Add(new DroppedItem(conditional.Id, item, zone));
					OnConditionValueChanged(conditional, status, condition, arg4: true);
				}
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			Profile.EftStats.DroppedItems.RemoveAll((DroppedItem x) => x.Equals(condition.target, condition.zoneId));
			ForceReset(conditional, status, condition);
		};
	}

	public void ConnectConditionTraderStanding(TConditional conditional, EQuestStatus status, ConditionTraderStanding condition)
	{
		CG_ConnectConditionTraderStanding CS$<>8__locals22 = new CG_ConnectConditionTraderStanding();
		CS$<>8__locals22.ConditionsConnectorsManager = this;
		CS$<>8__locals22.conditional = conditional;
		CS$<>8__locals22.status = status;
		CS$<>8__locals22.condition = condition;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals22.conditional.ProgressCheckers[CS$<>8__locals22.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals22.method_3());
		Profile.OnTraderStandingChanged += delegate(Profile.TraderInfo traderInfo)
		{
			if (traderInfo.Id == CS$<>8__locals22.condition.target)
			{
				CS$<>8__locals22.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals22.conditional, CS$<>8__locals22.status, CS$<>8__locals22.condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals22.ConditionsConnectorsManager.Profile.OnTraderStandingChanged -= delegate(Profile.TraderInfo traderInfo)
			{
				if (traderInfo.Id == CS$<>8__locals22.condition.target)
				{
					CS$<>8__locals22.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals22.conditional, CS$<>8__locals22.status, CS$<>8__locals22.condition, arg4: true);
				}
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals22.ConditionsConnectorsManager.ForceReset(CS$<>8__locals22.conditional, CS$<>8__locals22.status, CS$<>8__locals22.condition);
		};
	}

	public void ConnectConditionTraderLoyalty(TConditional conditional, EQuestStatus status, ConditionTraderLoyalty condition)
	{
		ConditionProgressChecker conditionProgressChecker = conditional.ProgressCheckers[condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => Profile.GetTraderLoyalty(condition.target));
		Profile.OnTraderLoyaltyChanged += delegate(Profile.TraderInfo traderInfo)
		{
			if (traderInfo.Id == condition.target)
			{
				OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			Profile.OnTraderLoyaltyChanged -= delegate(Profile.TraderInfo traderInfo)
			{
				if (traderInfo.Id == condition.target)
				{
					OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
				}
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			ForceReset(conditional, status, condition);
		};
	}

	public void ConnectConditionSellItemToTrader(TConditional conditional, EQuestStatus status, ConditionSellItemToTrader condition)
	{
		CG_ConnectConditionSellItemToTrader CS$<>8__locals24 = new CG_ConnectConditionSellItemToTrader();
		CS$<>8__locals24.ConditionsConnectorsManager = this;
		CS$<>8__locals24.conditional = conditional;
		CS$<>8__locals24.status = status;
		CS$<>8__locals24.condition = condition;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals24.conditional.ProgressCheckers[CS$<>8__locals24.condition];
		CS$<>8__locals24.counter = Profile.GetTaskConditionCounter(CS$<>8__locals24.conditional, CS$<>8__locals24.condition.id);
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals24.method_3());
		CS$<>8__locals24.counter.OnValueChanged += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals24.counter.OnValueChanged -= delegate
			{
				CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.ForceReset(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition);
		};
	}

	public void ConnectConditionCounterCreator(TConditional conditional, EQuestStatus status, ConditionCounterCreator condition)
	{
		CG_ConnectConditionCounterCreator CS$<>8__locals32 = new CG_ConnectConditionCounterCreator();
		CS$<>8__locals32.ConditionsConnectorsManager = this;
		CS$<>8__locals32.conditional = conditional;
		CS$<>8__locals32.status = status;
		CS$<>8__locals32.condition = condition;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals32.conditional.ProgressCheckers[CS$<>8__locals32.condition];
		CS$<>8__locals32.counter = CS$<>8__locals32.conditional.ConditionCountersManager.GetCounter(CS$<>8__locals32.condition.id);
		if (CS$<>8__locals32.counter == null)
		{
			CS$<>8__locals32.conditional.ConditionCountersManager.LoadConditionCounters();
			CS$<>8__locals32.counter = CS$<>8__locals32.conditional.ConditionCountersManager.GetCounter(CS$<>8__locals32.condition.id);
		}
		if (CS$<>8__locals32.counter == null)
		{
			Debug.LogWarning($"Counter with id {CS$<>8__locals32.condition.id} can't be found for quest {CS$<>8__locals32.conditional.Id}");
			return;
		}
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals32.method_3());
		CS$<>8__locals32.counter.OnValueChanged += delegate
		{
			CS$<>8__locals32.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals32.conditional, CS$<>8__locals32.status, CS$<>8__locals32.condition, arg4: true);
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals32.counter.OnValueChanged -= delegate
			{
				CS$<>8__locals32.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals32.conditional, CS$<>8__locals32.status, CS$<>8__locals32.condition, arg4: true);
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals32.ConditionsConnectorsManager.ForceReset(CS$<>8__locals32.conditional, CS$<>8__locals32.status, CS$<>8__locals32.condition);
		};
	}

	public void ConnectConditionSkill(TConditional conditional, EQuestStatus status, ConditionSkill condition)
	{
		CG_ConnectConditionSkill CS$<>8__locals24 = new CG_ConnectConditionSkill();
		CS$<>8__locals24.ConditionsConnectorsManager = this;
		CS$<>8__locals24.conditional = conditional;
		CS$<>8__locals24.status = status;
		CS$<>8__locals24.condition = condition;
		CS$<>8__locals24.skill = Profile.Skills.GetSkill((ESkillId)Enum.Parse(typeof(ESkillId), CS$<>8__locals24.condition.target));
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals24.conditional.ProgressCheckers[CS$<>8__locals24.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals24.method_3());
		Profile.Skills.OnSkillLevelChanged += delegate(BaseSkill baseSkill)
		{
			if (CS$<>8__locals24.skill.Id == baseSkill.Id)
			{
				CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.Profile.Skills.OnSkillLevelChanged -= delegate(BaseSkill baseSkill)
			{
				if (CS$<>8__locals24.skill.Id == baseSkill.Id)
				{
					CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
				}
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.ForceReset(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition);
		};
	}

	public void ConnectConditionLevel(TConditional conditional, EQuestStatus status, ConditionLevel condition)
	{
		CG_ConnectConditionLevel CS$<>8__locals20 = new CG_ConnectConditionLevel();
		CS$<>8__locals20.ConditionsConnectorsManager = this;
		CS$<>8__locals20.conditional = conditional;
		CS$<>8__locals20.status = status;
		CS$<>8__locals20.condition = condition;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals20.conditional.ProgressCheckers[CS$<>8__locals20.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals20.method_3());
		Profile.Info.OnLevelChanged += delegate
		{
			CS$<>8__locals20.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals20.conditional, CS$<>8__locals20.status, CS$<>8__locals20.condition, arg4: true);
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals20.ConditionsConnectorsManager.Profile.Info.OnLevelChanged -= delegate
			{
				CS$<>8__locals20.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals20.conditional, CS$<>8__locals20.status, CS$<>8__locals20.condition, arg4: true);
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals20.ConditionsConnectorsManager.ForceReset(CS$<>8__locals20.conditional, CS$<>8__locals20.status, CS$<>8__locals20.condition);
		};
	}

	public void ConnectConditionPrestigeLevel(TConditional conditional, EQuestStatus status, ConditionPrestigeLevel condition)
	{
		conditional.ProgressCheckers[condition].SetCurrentValueGetter((ConditionProgressChecker _) => Profile.Info.PrestigeLevel);
	}

	public void ConnectConditionGlobalVariableValue(TConditional conditional, EQuestStatus status, ConditionGlobalVariableValue condition)
	{
		CG_ConnectConditionGlobalVariableValue CS$<>8__locals18 = new CG_ConnectConditionGlobalVariableValue();
		CS$<>8__locals18.ConditionsConnectorsManager = this;
		CS$<>8__locals18.condition = condition;
		CS$<>8__locals18.conditional = conditional;
		CS$<>8__locals18.status = status;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals18.conditional.ProgressCheckers[CS$<>8__locals18.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals18.method_2());
		Profile.ProfileVariables.OnVariableChanged += delegate(MongoID variableId, int variableValue)
		{
			if (!(variableId != (MongoID)CS$<>8__locals18.condition.target))
			{
				CS$<>8__locals18.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals18.conditional, CS$<>8__locals18.status, CS$<>8__locals18.condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals18.ConditionsConnectorsManager.Profile.ProfileVariables.OnVariableChanged -= delegate(MongoID variableId, int variableValue)
			{
				if (!(variableId != (MongoID)CS$<>8__locals18.condition.target))
				{
					CS$<>8__locals18.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals18.conditional, CS$<>8__locals18.status, CS$<>8__locals18.condition, arg4: true);
				}
			};
		};
	}

	public void ConnectConditionHandoverItem(TConditional conditional, EQuestStatus status, ConditionHandoverItem condition)
	{
		CG_ConnectConditionHandoverItem CS$<>8__locals24 = new CG_ConnectConditionHandoverItem();
		CS$<>8__locals24.ConditionsConnectorsManager = this;
		CS$<>8__locals24.conditional = conditional;
		CS$<>8__locals24.status = status;
		CS$<>8__locals24.condition = condition;
		CS$<>8__locals24.counter = Profile.GetTaskConditionCounter(CS$<>8__locals24.conditional, CS$<>8__locals24.condition.id);
		CS$<>8__locals24.counter.OnValueChanged += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
		};
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals24.conditional.ProgressCheckers[CS$<>8__locals24.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals24.method_3());
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals24.counter.OnValueChanged -= delegate
			{
				CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.ForceReset(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition);
		};
	}

	public void ConnectConditionFindItem(TConditional conditional, EQuestStatus status, ConditionFindItem condition)
	{
		CG_ConnectConditionFindItem CS$<>8__locals33 = new CG_ConnectConditionFindItem();
		CS$<>8__locals33.ConditionsConnectorsManager = this;
		CS$<>8__locals33.conditional = conditional;
		CS$<>8__locals33.status = status;
		CS$<>8__locals33.condition = condition;
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals33.conditional.ProgressCheckers[CS$<>8__locals33.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals33.method_3());
		_inventoryController.AddItemEvent += delegate(AddItemEventArgs eventArgs)
		{
			if (eventArgs.Status == CommandStatus.Succeed && ContainsPass(eventArgs.Item, CS$<>8__locals33.condition, Singleton<IBaseHandbook>.Instance))
			{
				CS$<>8__locals33.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals33.conditional, CS$<>8__locals33.status, CS$<>8__locals33.condition, arg4: true);
			}
		};
		_inventoryController.RemoveItemEvent += delegate(RemoveItemEventArgs eventArgs)
		{
			if (eventArgs.Status == CommandStatus.Succeed && CS$<>8__locals33.condition.target.Contains(eventArgs.Item.StringTemplateId))
			{
				CS$<>8__locals33.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals33.conditional, CS$<>8__locals33.status, CS$<>8__locals33.condition, arg4: true);
			}
		};
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals33.ConditionsConnectorsManager._inventoryController.AddItemEvent -= delegate(AddItemEventArgs eventArgs)
			{
				if (eventArgs.Status == CommandStatus.Succeed && ContainsPass(eventArgs.Item, CS$<>8__locals33.condition, Singleton<IBaseHandbook>.Instance))
				{
					CS$<>8__locals33.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals33.conditional, CS$<>8__locals33.status, CS$<>8__locals33.condition, arg4: true);
				}
			};
			CS$<>8__locals33.ConditionsConnectorsManager._inventoryController.RemoveItemEvent -= delegate(RemoveItemEventArgs eventArgs)
			{
				if (eventArgs.Status == CommandStatus.Succeed && CS$<>8__locals33.condition.target.Contains(eventArgs.Item.StringTemplateId))
				{
					CS$<>8__locals33.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals33.conditional, CS$<>8__locals33.status, CS$<>8__locals33.condition, arg4: true);
				}
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals33.ConditionsConnectorsManager.ForceReset(CS$<>8__locals33.conditional, CS$<>8__locals33.status, CS$<>8__locals33.condition);
		};
	}

	public void ConnectConditionWeaponAssembly(TConditional conditional, EQuestStatus status, ConditionWeaponAssembly condition)
	{
		CG_ConnectConditionWeaponAssembly CS$<>8__locals24 = new CG_ConnectConditionWeaponAssembly();
		CS$<>8__locals24.ConditionsConnectorsManager = this;
		CS$<>8__locals24.conditional = conditional;
		CS$<>8__locals24.status = status;
		CS$<>8__locals24.condition = condition;
		CS$<>8__locals24.counter = Profile.GetTaskConditionCounter(CS$<>8__locals24.conditional, CS$<>8__locals24.condition.id);
		CS$<>8__locals24.counter.OnValueChanged += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
		};
		ConditionProgressChecker conditionProgressChecker = CS$<>8__locals24.conditional.ProgressCheckers[CS$<>8__locals24.condition];
		conditionProgressChecker.SetCurrentValueGetter((ConditionProgressChecker _) => CS$<>8__locals24.method_3());
		conditionProgressChecker.OnDisconnect += delegate
		{
			CS$<>8__locals24.counter.OnValueChanged -= delegate
			{
				CS$<>8__locals24.ConditionsConnectorsManager.OnConditionValueChanged?.Invoke(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition, arg4: true);
			};
		};
		conditionProgressChecker.OnReset += delegate
		{
			CS$<>8__locals24.ConditionsConnectorsManager.ForceReset(CS$<>8__locals24.conditional, CS$<>8__locals24.status, CS$<>8__locals24.condition);
		};
	}

	public virtual int GetFindItemConditionCount(TConditional conditional, ConditionFindItem condition)
	{
		Inventory inventory = _inventoryController.Inventory;
		foreach (KeyValuePair<EQuestStatus, ConditionCollection> condition2 in conditional.Conditions)
		{
			if (!conditional.CurrentStatusTransitions.Contains(condition2.Key))
			{
				continue;
			}
			foreach (ConditionMultipleTargets item in condition2.Value.OfType<ConditionMultipleTargets>())
			{
				if (!(item.GetType() == condition.GetType()) && (!(item is ConditionItem conditionItem) || (conditionItem.minDurability == condition.minDurability && conditionItem.maxDurability == condition.maxDurability)) && item != condition && item.target.OrderBy((string x) => x).SequenceEqual(condition.target.OrderBy((string x) => x)))
				{
					ConditionProgressChecker conditionProgressChecker = conditional.ProgressCheckers[item];
					if (item.value.ApproxEquals(condition.value) && (conditionProgressChecker.Test() || conditional.CompletedConditions.Contains(item.id)))
					{
						return (int)Math.Round(item.value);
					}
					int itemsForConditionCount = GetItemsForConditionCount(inventory, condition);
					double currentValue = conditionProgressChecker.CurrentValue;
					return (int)Math.Round((double)itemsForConditionCount + currentValue);
				}
			}
			using IEnumerator<ConditionMultipleTargets> enumerator2 = (from x in condition2.Value.OfType<ConditionQuest>()
				select _questBook.GetConditional(x.target) into x
				where x != null && x.QuestStatus == EQuestStatus.Success
				select x).SelectMany((Quest x) => x.Conditions).SelectMany((KeyValuePair<EQuestStatus, ConditionCollection> x) => from questCondition in x.Value.OfType<ConditionMultipleTargets>()
				where Enumerable.SequenceEqual(condition.target, questCondition.target)
				select questCondition).GetEnumerator();
			if (!enumerator2.MoveNext())
			{
				continue;
			}
			return (int)Math.Round(enumerator2.Current.value);
		}
		return GetItemsForConditionCount(inventory, condition);
	}

	public virtual int GetItemsForConditionCount(Inventory inventory, ConditionFindItem condition)
	{
		int num = 0;
		foreach (Item item in GetItemsForConditionIEnumerable(inventory, condition))
		{
			num += item.StackObjectsCount;
		}
		return num;
	}

	public static IEnumerable<Item> GetItemsForConditionIEnumerable(Inventory inventory, ConditionItem condition)
	{
		IEnumerable<Item> playerItems = inventory.GetPlayerItems(EPlayerItems.AllExceptHideoutStashes);
		IBaseHandbook instance = Singleton<IBaseHandbook>.Instance;
		foreach (Item item in playerItems)
		{
			if (item != null && CheckForValidParent(item) && FindInItemPass(item, condition) && CheckItemPredicate(inventory, condition, item) && ContainsPass(item, condition, instance) && VitalPartsAcceptable(item) && CheckRecodableComponent(item, condition))
			{
				yield return item;
			}
		}
	}

	public static bool CheckForValidParent(Item item)
	{
		return !(item.CurrentAddress?.Container is StackSlot);
	}

	public static bool ContainsPass(Item item, ConditionItem condition, IBaseHandbook handbook)
	{
		if (condition is ConditionFindItem conditionFindItem)
		{
			if (!condition.target.Contains(item.StringTemplateId))
			{
				if (conditionFindItem.TargetIsCategory)
				{
					return condition.target.Any((string t) => handbook.IsChildOf(item.TemplateId, t));
				}
				return false;
			}
			return true;
		}
		if (!condition.target.Contains(item.StringTemplateId))
		{
			return condition.target.Any((string t) => handbook.IsChildOf(item.TemplateId, t));
		}
		return true;
	}

	public static bool CheckItemPredicate(Inventory inventory, ConditionItem condition, Item currentItem)
	{
		float num = condition.minDurability;
		float num2 = condition.maxDurability;
		if (num > 0f || num2 > 0f)
		{
			if (currentItem.TryGetItemComponent<RepairableComponent>(out var component) && (component.Durability < num * (float)component.TemplateDurability / 100f || component.Durability > num2 * (float)component.TemplateDurability / 100f))
			{
				return false;
			}
			if (currentItem.TryGetItemComponent<FoodDrinkComponent>(out var component2) && (component2.HpPercent < num * component2.MaxResource / 100f || component2.HpPercent > num2 * component2.MaxResource / 100f))
			{
				return false;
			}
			if (currentItem.TryGetItemComponent<MedKitComponent>(out var component3) && (component3.HpResource < num * (float)component3.MaxHpResource / 100f || component3.HpResource > num2 * (float)component3.MaxHpResource / 100f))
			{
				return false;
			}
			if (currentItem.TryGetItemComponent<ResourceComponent>(out var component4) && (component4.Value < num * component4.MaxResource / 100f || component4.Value > num2 * component4.MaxResource / 100f))
			{
				return false;
			}
			if (currentItem.TryGetItemComponent<ArmorHolderComponent>(out var component5))
			{
				float num3 = 0f;
				float num4 = 0f;
				int num5 = 0;
				if (currentItem.TryGetItemComponent<RepairableComponent>(out var component6))
				{
					num3 += component6.Durability;
					num4 += component6.MaxDurability;
					num5++;
				}
				if (component5.LockedArmorPlates.IsNullOrEmpty())
				{
					return true;
				}
				foreach (ArmorPlate lockedArmorPlate in component5.LockedArmorPlates)
				{
					if (lockedArmorPlate.TryGetItemComponent<RepairableComponent>(out var component7))
					{
						num3 += component7.Durability;
						num4 += component7.MaxDurability;
						num5++;
					}
				}
				if (num5 == 0)
				{
					return false;
				}
				float num6 = num3 / num4 * 100f;
				if (num6 < num || num6 > num2)
				{
					return false;
				}
			}
		}
		if (currentItem.TryGetItemComponent<DogtagComponent>(out var component8) && (component8 == null || component8.Level < condition.dogtagLevel || inventory.Equipment.GetSlot(EquipmentSlot.Dogtag).ContainedItem == currentItem))
		{
			return false;
		}
		return true;
	}

	public static bool FindInItemPass(Item item, ConditionItem condition)
	{
		if (condition.onlyFoundInRaid)
		{
			return item.MarkedAsSpawnedInSession;
		}
		return true;
	}

	public static bool VitalPartsAcceptable(Item item)
	{
		if (item is CompoundItem compoundItem && !(item is Mod))
		{
			return !compoundItem.MissingVitalParts.Any();
		}
		return true;
	}

	public static bool CheckRecodableComponent(Item item, ConditionItem conditionItem)
	{
		if (!(item is IRecodableItem recodableItem))
		{
			return true;
		}
		return recodableItem.IsEncoded() == conditionItem.isEncoded;
	}

	public bool TestConditionsExcept(TConditional conditional, Condition exceptCondition)
	{
		return (from x in conditional.Conditions.SelectMany((KeyValuePair<EQuestStatus, ConditionCollection> x) => x.Value)
			where x != exceptCondition
			select x).All((Condition condition) => conditional.ProgressCheckers[condition].Test() || (condition is ConditionCounterCreator && !conditional.CompletedConditions.Contains(condition.id)));
	}

	public void ForceReset(TConditional conditional, EQuestStatus status, Condition condition)
	{
		conditional.CompletedConditions.Remove(condition.id);
		if (Profile.TaskConditionCounters.TryGetValue(condition.id, out var value))
		{
			value.Value = 0;
		}
		else
		{
			OnConditionValueChanged?.Invoke(conditional, status, condition, arg4: true);
		}
	}

	public void ClearConditions(TConditional conditional)
	{
		conditional.ConditionCountersManager.Clear();
		for (int num = Profile.EftStats.DroppedItems.Count - 1; num >= 0; num--)
		{
			DroppedItem droppedItem = Profile.EftStats.DroppedItems[num];
			if (!(droppedItem.QuestId != (MongoID)conditional.Id) && Profile.EftStats.DroppedItems.Contains(droppedItem))
			{
				Profile.EftStats.DroppedItems.Remove(droppedItem);
			}
		}
		for (int num2 = Profile.EftStats.FoundInRaidItems.Count - 1; num2 >= 0; num2--)
		{
			FoundInRaidItem foundInRaidItem = Profile.EftStats.FoundInRaidItems[num2];
			if (!(foundInRaidItem.QuestId != (MongoID)conditional.Id) && Profile.EftStats.FoundInRaidItems.Contains(foundInRaidItem))
			{
				Profile.EftStats.FoundInRaidItems.Remove(foundInRaidItem);
			}
		}
	}

	[CompilerGenerated]
	public double CG_ConnectConditionPrestigeLevel(ConditionProgressChecker _)
	{
		return Profile.Info.PrestigeLevel;
	}
}
