using System.Collections.Generic;
using EFT.Quests;

namespace ObjectsPreview.Models
{
    internal enum ObjectiveConditionRole
    {
        Structural,
        Primary,
        Target,
        Location,
        Equipment,
        Status,
        Time,
        Progress,
        Dependency,
        Failure,
        Unknown
    }

    internal enum ObjectiveConditionScope
    {
        Completion,
        Visibility,
        Failure
    }

    /// <summary>
    /// One node in the original quest condition tree.  The node deliberately
    /// keeps the game condition object so existing specialist renderers can
    /// continue to use the authoritative client data while the presentation
    /// layer reasons about role, scope and nesting without selecting one
    /// mutually-exclusive objective kind.
    /// </summary>
    internal sealed class ObjectiveConditionNode
    {
        internal Condition Condition;
        internal string TypeName;
        internal string DisplayName;
        internal ObjectiveConditionRole Role;
        internal ObjectiveConditionScope Scope;
        internal int Priority;
        internal bool IsKnown;
        internal bool IsStructural;
        internal readonly List<ObjectiveConditionNode> Children =
            new List<ObjectiveConditionNode>();
    }

    internal sealed class ObjectiveConditionComposition
    {
        internal ObjectiveConditionNode Root;
        internal readonly List<ObjectiveConditionNode> CompletionNodes =
            new List<ObjectiveConditionNode>();
        internal readonly List<ObjectiveConditionNode> VisibilityNodes =
            new List<ObjectiveConditionNode>();
        internal readonly List<ObjectiveConditionNode> FailureNodes =
            new List<ObjectiveConditionNode>();
        internal readonly List<string> UnknownConditionTypes =
            new List<string>();

        internal bool HasUnknownConditions => UnknownConditionTypes.Count > 0;
        internal bool HasVisibilityDependencies => VisibilityNodes.Count > 0;
    }
}
