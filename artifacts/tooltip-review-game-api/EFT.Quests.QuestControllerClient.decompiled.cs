using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.Jobs;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using JsonType;

namespace EFT.Quests;

public abstract class QuestControllerClient : QuestController
{
	[CompilerGenerated]
	public class CG_FailConditional
	{
		public QuestControllerClient QuestControllerClient;

		public Quest quest;

		public void method_0(IResult _)
		{
			QuestControllerClient.ConditionsConnectorsManager.ClearConditions(quest);
		}
	}

	[NonSerialized]
	public ConditionsConnectorsManagerClient<Quest> _conditionsConnectorsManagerClient;

	[field: NonSerialized]
	public IClientSession GInterface222_0 { get; }

	public ConditionsConnectorsManagerClient<Quest> ConditionsConnectorsManagerClient
	{
		get
		{
			return _conditionsConnectorsManagerClient;
		}
		set
		{
			if (_conditionsConnectorsManagerClient != null)
			{
				_conditionsConnectorsManagerClient.OnConditionQuestTimeExpired -= TryNotifyConditionalStatusChanged;
			}
			_conditionsConnectorsManagerClient = value;
			_conditionsConnectorsManagerClient.OnConditionQuestTimeExpired += TryNotifyConditionalStatusChanged;
		}
	}

	public QuestControllerClient(Profile profile, InventoryController inventoryController, IClientSession session)
		: base(profile, inventoryController)
	{
		_clientSession = session;
	}

	public override void Run()
	{
		base.Run();
		base.Quests.OnQuestExpired += TimeRangeExpiredHandler;
	}

	public override void TryNotifyConditionalStatusChanged(Quest quest)
	{
		if (quest.Template.CanShowNotificationsInGame)
		{
			string text = string.Empty;
			EUISoundType? soundType = null;
			bool showImmediately = false;
			switch (quest.QuestStatus)
			{
			default:
				text = null;
				break;
			case EQuestStatus.AvailableForStart:
				text = string.Format("NotifierQuestAvailableForStart".Localized(), quest.Template.Name);
				showImmediately = true;
				break;
			case EQuestStatus.Locked:
			case EQuestStatus.Started:
				soundType = EUISoundType.QuestStarted;
				showImmediately = true;
				break;
			case EQuestStatus.AvailableForFinish:
				soundType = EUISoundType.QuestCompleted;
				text = string.Format("NotifierQuestAvailableForFinish".Localized(), quest.Template.Name);
				showImmediately = true;
				break;
			case EQuestStatus.Success:
				soundType = EUISoundType.QuestFinished;
				break;
			case EQuestStatus.Fail:
			case EQuestStatus.FailRestartable:
			case EQuestStatus.MarkedAsFailed:
				soundType = EUISoundType.QuestFailed;
				text = string.Format("NotifierQuestFail".Localized(), quest.Template.Name);
				break;
			case EQuestStatus.Expired:
				soundType = EUISoundType.QuestFailed;
				break;
			}
			if (text != null && Singleton<NotificationManager>.Instantiated)
			{
				NotificationManager.DisplayNotification(new NotificationQuest
				{
					Text = text,
					SoundType = soundType,
					ShowImmediately = showImmediately
				});
			}
		}
	}

	public override void TryNotifyConditionChanged(Quest quest)
	{
		if (quest.Template.CanShowNotificationsInGame)
		{
			Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.QuestSubTrackComplete);
			NotificationManager.DisplayNotification(new NotificationQuest
			{
				Text = "Subtask completed:".Localized() + " " + quest.Template.Name
			});
		}
	}

	public override void TryToInstantComplete(Quest conditional)
	{
	}

	public override void FailConditional(Quest quest)
	{
		GInterface222_0.QuestFail(quest.Id, delegate
		{
			base.ConditionsConnectorsManager.ClearConditions(quest);
		});
	}

	public void TimeRangeExpiredHandler(DailyQuest quest)
	{
		if (quest.QuestStatus == EQuestStatus.Started || quest.QuestStatus == EQuestStatus.AvailableForFinish)
		{
			quest.SetStatus(EQuestStatus.Fail, notify: true, fromServer: false);
		}
		if (quest.QuestStatus == EQuestStatus.Locked || quest.QuestStatus == EQuestStatus.AvailableForStart || quest.QuestStatus == EQuestStatus.Expired)
		{
			base.Quests.Remove(quest);
		}
		if (quest.QuestStatus == EQuestStatus.Expired)
		{
			base.Quests.RemoveQuestTemplate(quest.Template);
		}
	}

	public override void Dispose()
	{
		base.Quests.OnQuestExpired -= TimeRangeExpiredHandler;
		ConditionsConnectorsManagerClient.OnConditionQuestTimeExpired -= TryNotifyConditionalStatusChanged;
		base.Dispose();
	}

	public async Task method_5(IEnumerable<MoveResult> rewards)
	{
		HashSet<ResourceKey> hashSet = new HashSet<ResourceKey>();
		foreach (MoveResult reward in rewards)
		{
			foreach (Item allItem in reward.Item.GetAllItems())
			{
				foreach (ResourceKey allResource in allItem.Template.AllResources)
				{
					hashSet.Add(allResource);
				}
			}
		}
		await Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Online, hashSet, JobYieldPriority.Immediate);
	}

	public void method_6(Quest quest)
	{
		if (!quest.Rewards.TryGetValue(EQuestStatus.Success, out var value) || value.IsNullOrEmpty())
		{
			return;
		}
		HashSet<MongoID> hashSet = new HashSet<MongoID>();
		foreach (QuestReward item in value)
		{
			if (item?.items != null)
			{
				FlatItem[] items = item.items;
				foreach (FlatItem flatItem in items)
				{
					hashSet.Add(flatItem._id.ToString());
				}
			}
		}
		foreach (QuestReward item2 in value)
		{
			if (item2?.items == null)
			{
				continue;
			}
			FlatItem[] items = item2.items;
			foreach (FlatItem flatItem2 in items)
			{
				if (!flatItem2.parentId.HasValue)
				{
					flatItem2.slotId = null;
				}
				else if (!flatItem2.parentId.HasValue || !hashSet.Contains(flatItem2.parentId.Value.ToString()))
				{
					flatItem2.parentId = null;
					flatItem2.slotId = null;
				}
			}
		}
	}
}
