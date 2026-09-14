using System;
using System.Collections.Generic;
using System.Text;

namespace ObjectsPreview.Models
{
    internal enum WeaponBuildIssueKind
    {
        CreationFailed,
        NoCompatibleSlot,
        RequiredPartConflict,
        InstallationRejected
    }

    internal sealed class WeaponBuildIssue
    {
        internal string TemplateId;
        internal WeaponBuildIssueKind Kind;
    }

    internal sealed class WeaponBuildReport
    {
        internal int RequiredCount;
        internal int InstalledCount;
        internal string Failure;
        internal readonly List<WeaponBuildIssue> Issues = new List<WeaponBuildIssue>();

        internal string Format(Func<string, string> localize)
        {
            if (!string.IsNullOrEmpty(Failure))
            {
                return "推荐预览生成失败：" + Failure + "\n正在显示默认武器预览。";
            }
            var text = new StringBuilder();
            text.Append("推荐预览配件：").Append(InstalledCount).Append('/').Append(RequiredCount);
            if (Issues.Count > 0)
            {
                text.Append("\n未装入推荐预览：");
                foreach (WeaponBuildIssue issue in Issues)
                {
                    string name = localize != null ? localize(issue.TemplateId) : issue.TemplateId;
                    text.Append("\n• ").Append(string.IsNullOrEmpty(name) ? issue.TemplateId : name)
                        .Append("：").Append(DescribeIssue(issue.Kind));
                }
            }
            text.Append("\n以上为推荐预览的组装结果；能否提交仍以任务条件检查为准。");
            return text.ToString();
        }

        private static string DescribeIssue(WeaponBuildIssueKind kind)
        {
            switch (kind)
            {
                case WeaponBuildIssueKind.CreationFailed:
                    return "无法创建配件，请检查模板或配方数据";
                case WeaponBuildIssueKind.RequiredPartConflict:
                    return "兼容槽位被另一必需配件占用";
                case WeaponBuildIssueKind.InstallationRejected:
                    return "安装被拒绝，原有配件已保留";
                default:
                    return "未找到兼容槽位，可能缺少前置配件或型号不兼容";
            }
        }
    }
}
