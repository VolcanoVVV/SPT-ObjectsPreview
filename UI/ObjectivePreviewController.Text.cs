using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController
    {
        private string BuildFailureDetails()
        {
            string failure = _model != null
                ? QuestFailureFormatter.Build(_model.Failure, _model.MapInternalNames)
                : string.Empty;
            return string.IsNullOrEmpty(failure) ? string.Empty : "\n" + failure;
        }

        private string BuildComposedTooltip(string rawContent)
        {
            string raw = (rawContent ?? string.Empty).Trim();
            string description = _model != null && !string.IsNullOrWhiteSpace(_model.Description)
                ? _model.Description.Trim()
                : string.Empty;
            string failure = _model != null
                ? QuestFailureFormatter.Build(_model.Failure, _model.MapInternalNames).Trim()
                : string.Empty;

            raw = RemoveRenderedBlock(raw, description);
            raw = RemoveRenderedBlock(raw, failure);

            string title;
            string body;
            int firstLineEnd = raw.IndexOf('\n');
            if (string.IsNullOrWhiteSpace(raw))
            {
                string conditionName = _model != null && _model.Composition != null &&
                    _model.Composition.Root != null
                    ? _model.Composition.Root.DisplayName
                    : string.Empty;
                title = string.IsNullOrEmpty(conditionName)
                    ? "任务目标"
                    : conditionName;
                body = string.Empty;
            }
            else if (firstLineEnd < 0)
            {
                title = raw;
                body = string.Empty;
            }
            else
            {
                title = raw.Substring(0, firstLineEnd).Trim();
                body = raw.Substring(firstLineEnd + 1).Trim();
            }

            var sections = new List<string> { title };
            if (!string.IsNullOrEmpty(failure))
            {
                sections.Add(failure);
            }
            string priority = ObjectiveCompositionFormatter.BuildPriorityBlock(_model);
            if (!string.IsNullOrEmpty(priority))
            {
                sections.Add(priority);
            }
            if (!string.IsNullOrEmpty(body))
            {
                sections.Add(body);
            }
            if (!string.IsNullOrEmpty(description))
            {
                sections.Add("<color=#8F8F88>任务原文</color>\n" + description);
            }
            return string.Join("\n\n", sections.ToArray());
        }

        private static string RemoveRenderedBlock(string content, string block)
        {
            if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(block))
            {
                return content ?? string.Empty;
            }

            if (string.Equals(content.Trim(), block.Trim(), StringComparison.Ordinal))
            {
                return string.Empty;
            }

            int index = content.IndexOf(block, StringComparison.Ordinal);
            if (index < 0)
            {
                return content;
            }
            return (content.Substring(0, index) + content.Substring(index + block.Length))
                .Trim('\r', '\n', ' ');
        }

        private string BuildStatusDetails()
        {
            string status = _model != null
                ? StatusObjectiveFormatter.Build(_model.Status, true)
                : string.Empty;
            return string.IsNullOrEmpty(status) ? string.Empty : "\n" + status;
        }

        private static string SafeLocalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            try
            {
                string localized = value.Localized(null);
                return string.IsNullOrEmpty(localized) ? value : localized;
            }
            catch
            {
                return value;
            }
        }

        private void ShowCurrentTooltip()
        {
            if (_input != null)
            {
                _input.ShowTooltip();
            }
        }

        private void ShowMessageTooltip(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            RectTransform anchor = _hostIcon != null
                ? _hostIcon.rectTransform
                : (_view != null ? _view.transform as RectTransform : null);
            if (anchor != null)
            {
                UnifiedObjectiveTooltip.Show(
                    message,
                    anchor,
                    _view != null ? _view._description : null);
                return;
            }

            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Show(message, null, 0f, null);
            }
        }
    }
}
