using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using Diz.Binding;
using DynamicMaps.Data;
using EFT;
using EFT.Interactive;
using EFT.Quests;
using HarmonyLib;
using UnityEngine;

namespace DynamicMaps.Utils;

public static class QuestUtils
{
	private const string _questCategory = "Quest";

	private const string _questImagePath = "Markers/quest.png";

	private static Vector2 _questPivot;

	private static Color _questColor;

	public static List<TriggerWithId> TriggersWithIds;

	public static List<LootItem> QuestItems;

	internal static void TryCaptureQuestData()
	{
		GameWorld instance = Singleton<GameWorld>.Instance;
		if (TriggersWithIds == null)
		{
			TriggersWithIds = Object.FindObjectsOfType<TriggerWithId>().ToList();
		}
		if (QuestItems == null)
		{
			QuestItems = (from i in Traverse.Create((object)instance).Field("LootItems").Field("_iteration")
					.GetValue<List<LootItem>>()
				where i.Item.QuestItem
				select i).ToList();
		}
	}

	internal static void DiscardQuestData()
	{
		if (TriggersWithIds != null)
		{
			TriggersWithIds.Clear();
			TriggersWithIds = null;
		}
		if (QuestItems != null)
		{
			QuestItems.Clear();
			QuestItems = null;
		}
	}

	internal static IEnumerable<MapMarkerDef> GetMarkerDefsForPlayer(Player player)
	{
		if (TriggersWithIds == null || QuestItems == null)
		{
			Plugin.Log.LogWarning((object)$"TriggersWithIds null: {TriggersWithIds == null} or QuestItems null: {QuestItems == null}");
			return null;
		}
		List<MapMarkerDef> list = new List<MapMarkerDef>();
		foreach (QuestDataClass incompleteQuest in GetIncompleteQuests(player))
		{
			list.AddRange(GetMarkerDefsForQuest(player, incompleteQuest));
		}
		return list;
	}

	internal static IEnumerable<MapMarkerDef> GetMarkerDefsForQuest(Player player, QuestDataClass quest)
	{
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		List<MapMarkerDef> list = new List<MapMarkerDef>();
		foreach (Condition incompleteQuestCondition in GetIncompleteQuestConditions(player, quest))
		{
			string questName = quest.Template.NameLocaleKey.BSGLocalized();
			string conditionDescription = incompleteQuestCondition.id.BSGLocalized();
			foreach (Vector3 item in GetPositionsForCondition(incompleteQuestCondition, questName, conditionDescription))
			{
				bool flag = false;
				foreach (MapMarkerDef item2 in list)
				{
					if (MathUtils.ApproxEquals(item2.Position.x, item.x) && MathUtils.ApproxEquals(item2.Position.y, item.y) && MathUtils.ApproxEquals(item2.Position.z, item.z))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					list.Add(CreateQuestMapMarkerDef(item, questName, conditionDescription));
				}
			}
		}
		return list;
	}

	private static IEnumerable<Vector3> GetPositionsForCondition(Condition condition, string questName, string conditionDescription)
	{
		ConditionZone val = (ConditionZone)(object)((condition is ConditionZone) ? condition : null);
		if (val == null)
		{
			ConditionLaunchFlare val2 = (ConditionLaunchFlare)(object)((condition is ConditionLaunchFlare) ? condition : null);
			if (val2 == null)
			{
				ConditionVisitPlace val3 = (ConditionVisitPlace)(object)((condition is ConditionVisitPlace) ? condition : null);
				if (val3 == null)
				{
					ConditionInZone val4 = (ConditionInZone)(object)((condition is ConditionInZone) ? condition : null);
					if (val4 == null)
					{
						ConditionFindItem val5 = (ConditionFindItem)(object)((condition is ConditionFindItem) ? condition : null);
						if (val5 == null)
						{
							ConditionExitName val6 = (ConditionExitName)(object)((condition is ConditionExitName) ? condition : null);
							if (val6 == null)
							{
								ConditionCounterCreator val7 = (ConditionCounterCreator)(object)((condition is ConditionCounterCreator) ? condition : null);
								if (val7 == null)
								{
									yield break;
								}
								foreach (Vector3 item in GetPositionsForConditionCreator(val7, questName, conditionDescription))
								{
									yield return item;
								}
							}
							else
							{
								ExfiltrationPoint val8 = Singleton<GameWorld>.Instance.ExfiltrationController.ExfiltrationPoints.FirstOrDefault((ExfiltrationPoint e) => e.Settings.Name == val6.exitName);
								if ((Object)(object)val8 != (Object)null)
								{
									yield return MathUtils.ConvertToMapPosition(((Component)val8).transform);
								}
							}
							yield break;
						}
						foreach (Vector3 positionsForQuestItem in GetPositionsForQuestItems(((ConditionMultipleTargets)val5).target, questName, conditionDescription))
						{
							yield return positionsForQuestItem;
						}
						yield break;
					}
					string[] zoneIds = val4.zoneIds;
					foreach (string zoneId in zoneIds)
					{
						foreach (Vector3 item2 in GetPositionsForZoneId(zoneId, questName, conditionDescription))
						{
							yield return item2;
						}
					}
					yield break;
				}
				foreach (Vector3 item3 in GetPositionsForZoneId(((ConditionOneTarget)val3).target, questName, conditionDescription))
				{
					yield return item3;
				}
				yield break;
			}
			foreach (Vector3 item4 in GetPositionsForZoneId(val2.zoneID, questName, conditionDescription))
			{
				yield return item4;
			}
			yield break;
		}
		foreach (Vector3 item5 in GetPositionsForZoneId(val.zoneId, questName, conditionDescription))
		{
			yield return item5;
		}
	}

	private static IEnumerable<Vector3> GetPositionsForConditionCreator(ConditionCounterCreator conditionCreator, string questName, string conditionDescription)
	{
		ConditionCounterTemplate templateConditions = conditionCreator._templateConditions;
		foreach (Condition item in (BindableList<Condition>)(object)templateConditions.Conditions)
		{
			foreach (Vector3 item2 in GetPositionsForCondition(item, questName, conditionDescription))
			{
				yield return item2;
			}
		}
	}

	private static IEnumerable<Vector3> GetPositionsForZoneId(string zoneId, string questName, string conditionDescription)
	{
		List<TriggerWithId> triggersWithIds = TriggersWithIds;
		IEnumerable<TriggerWithId> enumerable = ((triggersWithIds != null) ? triggersWithIds.GetZoneTriggers(zoneId) : null);
		foreach (TriggerWithId item in enumerable)
		{
			yield return MathUtils.ConvertToMapPosition(((Component)item).transform.position);
		}
	}

	private static IEnumerable<Vector3> GetPositionsForQuestItems(IEnumerable<string> questItemIds, string questName, string conditionDescription)
	{
		foreach (string questItemId in questItemIds)
		{
			IEnumerable<LootItem> enumerable = QuestItems?.Where((LootItem i) => i.TemplateId == questItemId);
			foreach (LootItem item in enumerable)
			{
				yield return MathUtils.ConvertToMapPosition(((Component)item).transform.position);
			}
		}
	}

	private static IEnumerable<Condition> GetIncompleteQuestConditions(Player player, QuestDataClass quest)
	{
		object obj;
		if (quest == null)
		{
			obj = null;
		}
		else
		{
			QuestTemplate template = quest.Template;
			obj = ((template != null) ? template.Conditions : null);
		}
		if (obj == null)
		{
			Plugin.Log.LogError((object)"GetIncompleteQuestConditions: quest.Template.Conditions is null, skipping quest");
			yield break;
		}
		if (!((Dictionary<EQuestStatus, ConditionCollection>)(object)quest.Template.Conditions).TryGetValue((EQuestStatus)3, out ConditionCollection value) || value == null)
		{
			Plugin.Log.LogError((object)("Quest " + quest.Template.NameLocaleKey.BSGLocalized() + " doesn't have conditions marked AvailableForFinish, skipping it"));
			yield break;
		}
		foreach (Condition item in (BindableList<Condition>)(object)value)
		{
			if (item == null)
			{
				Plugin.Log.LogWarning((object)("Quest " + quest.Template.NameLocaleKey.BSGLocalized() + " has null condition, skipping it"));
			}
			else if (!IsConditionCompleted(player, quest, item))
			{
				yield return item;
			}
		}
	}

	private static IEnumerable<QuestDataClass> GetIncompleteQuests(Player player)
	{
		QuestController questController = player.QuestController;
		if (questController == null)
		{
			Plugin.Log.LogError((object)$"Not able to get quests for player: {player.Id}, questController is null");
			yield break;
		}
		QuestBook quests = questController.Quests;
		if (quests == null)
		{
			Plugin.Log.LogError((object)$"Not able to get quests for player: {player.Id}, quests is null");
			yield break;
		}
		List<QuestDataClass> list_ = quests.list_1;
		if (list_ == null)
		{
			Plugin.Log.LogError((object)$"Not able to get quests for player: {player.Id}, questsList is null");
			yield break;
		}
		foreach (QuestDataClass item in list_)
		{
			object obj;
			if (item == null)
			{
				obj = null;
			}
			else
			{
				QuestTemplate template = item.Template;
				obj = ((template != null) ? template.Conditions : null);
			}
			if (obj != null && (int)item.Status == 2)
			{
				yield return item;
			}
		}
	}

	private static bool IsConditionCompleted(Player player, QuestDataClass questData, Condition condition)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		if (condition.IsNecessary && !questData.CompletedConditions.Contains(condition.id))
		{
			return false;
		}
		QuestController questController = player.QuestController;
		if (questController == null)
		{
			return false;
		}
		QuestBook quests = questController.Quests;
		if (quests == null)
		{
			return false;
		}
		return ((Conditional<Quest>)(object)((ConditionalBook<Quest>)(object)quests).GetConditional(questData.Id))?.IsConditionDone(condition) ?? false;
	}

	private static IEnumerable<TriggerWithId> GetZoneTriggers(this IEnumerable<TriggerWithId> triggerWithIds, string zoneId)
	{
		return triggerWithIds.Where((TriggerWithId t) => t.Id == zoneId);
	}

	private static MapMarkerDef CreateQuestMapMarkerDef(Vector3 position, string questName, string conditionDescription)
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		return new MapMarkerDef
		{
			Category = "Quest",
			Color = _questColor,
			ImagePath = "Markers/quest.png",
			Position = position,
			Pivot = _questPivot,
			Text = questName
		};
	}

	static QuestUtils()
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		_questPivot = new Vector2(0.5f, 0f);
		_questColor = Color.green;
	}
}
