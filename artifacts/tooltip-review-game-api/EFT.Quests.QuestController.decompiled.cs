using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT.Achievements;
using EFT.InventoryLogic;

namespace EFT.Quests;

public abstract class QuestController : ConditionalController<Quest>
{
	[CompilerGenerated]
	private Action<Quest> _onNewQuestsAdded;

	public AchievementsBook Achievements;

	[field: NonSerialized]
	public QuestBook Quests { get; set; }

	public event Action<Quest> OnNewQuestsAdded
	{
		[CompilerGenerated]
		add
		{
			Action<Quest> action = _onNewQuestsAdded;
			Action<Quest> action2;
			do
			{
				action2 = action;
				Action<Quest> value2 = (Action<Quest>)Delegate.Combine(action2, value);
				action = Interlocked.CompareExchange(ref _onNewQuestsAdded, value2, action2);
			}
			while ((object)action != action2);
		}
		[CompilerGenerated]
		remove
		{
			Action<Quest> action = _onNewQuestsAdded;
			Action<Quest> action2;
			do
			{
				action2 = action;
				Action<Quest> value2 = (Action<Quest>)Delegate.Remove(action2, value);
				action = Interlocked.CompareExchange(ref _onNewQuestsAdded, value2, action2);
			}
			while ((object)action != action2);
		}
	}

	public QuestController(Profile profile, InventoryController inventoryController)
		: base(profile, inventoryController)
	{
	}

	public override ConditionalBook<Quest> CreateConditionalList()
	{
		Quests = new QuestBook(Profile.Id, Profile.Side, Profile.QuestsData, Profile.TaskConditionCounters, Profile.Info.Type, FromServer);
		return Quests;
	}

	public abstract Task<IResult> AcceptQuest(Quest quest, bool runNetworkTransaction);

	public abstract Task<OperationResult<ConditionalFinishResult<Quest>>> FinishQuest(Quest quest, bool runNetworkTransaction);

	public abstract Task<IResult> HandoverItem(Quest quest, ConditionItem condition, Item[] items, bool runNetworkTransaction);

	public virtual bool TryExecuteTransition(Quest quest, EQuestStatus nextStatus)
	{
		return false;
	}

	public bool IsQuestForCurrentProfile(Quest quest)
	{
		return quest.Template.PlayerGroup == Profile.Side.ToPlayerGroup();
	}

	public IEnumerable<Quest> NewQuests(string traderId = null)
	{
		foreach (Quest quest in Quests)
		{
			if ((traderId.IsNullOrEmpty() || !(quest.Template.TraderId != traderId)) && quest.QuestStatus == EQuestStatus.AvailableForStart)
			{
				yield return quest;
			}
		}
	}

	public override void ManageConditional(Quest conditional)
	{
		base.ManageConditional(conditional);
		_onNewQuestsAdded?.Invoke(conditional);
	}

	public override void OnConditionalStatusChangedEvent(Quest conditional, bool notify)
	{
		base.OnConditionalStatusChangedEvent(conditional, notify);
	}
}
