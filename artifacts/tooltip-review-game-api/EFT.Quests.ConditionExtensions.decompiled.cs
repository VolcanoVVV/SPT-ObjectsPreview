namespace EFT.Quests;

public static class ConditionExtensions
{
	public static void Log(this ConditionProgressChecker conditionProgressChecker, string text)
	{
		QuestLogger.Instance.LogCondition(conditionProgressChecker.Condition, text);
	}
}
