using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace ObjectsPreview.UI
{
    // Template-level cache for rendered item icons. ItemViewFactory renders icons on
    // demand and the first render of a template can take a noticeable amount of time;
    // sharing the result across objective rows and tooltips avoids repeating the same
    // render on every rebind, and deduplicates concurrent requests for one template.
    internal static class ItemIconCache
    {
        private const int MaxAttempts = 3;
        private const int RetryDelayMilliseconds = 400;

        private sealed class RenderRequest
        {
            internal string TemplateId;
            internal int Generation;
            internal int Attempt;
        }

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        private static readonly Dictionary<string, List<Action<Sprite>>> PendingByTemplate =
            new Dictionary<string, List<Action<Sprite>>>();

        private static readonly HashSet<string> InFlight = new HashSet<string>();
        private static readonly HashSet<string> PriorityTemplates = new HashSet<string>();
        private static readonly LinkedList<RenderRequest> RenderQueue = new LinkedList<RenderRequest>();

        // ItemIconCreator renders through one shared preview camera. Different templates
        // must therefore remain serial, but an explicit queue lets a newly opened tooltip
        // promote its visible cells ahead of background/prefetch work.
        private static bool _processingQueue;
        private static int _generation;

        internal static void ShutdownCache()
        {
            _generation++;
            Sprites.Clear();
            PendingByTemplate.Clear();
            InFlight.Clear();
            PriorityTemplates.Clear();
            RenderQueue.Clear();
        }

        internal static bool TryGet(string templateId, out Sprite sprite)
        {
            if (!string.IsNullOrEmpty(templateId) && Sprites.TryGetValue(templateId, out sprite))
            {
                return sprite != null;
            }

            sprite = null;
            return false;
        }

        internal static void Request(string templateId, Action<Sprite> callback)
        {
            Request(templateId, callback, false);
        }

        internal static void Request(string templateId, Action<Sprite> callback, bool highPriority)
        {
            if (string.IsNullOrEmpty(templateId))
            {
                return;
            }

            Sprite cached;
            if (TryGet(templateId, out cached))
            {
                if (callback != null)
                {
                    callback(cached);
                }
                return;
            }

            if (callback != null)
            {
                List<Action<Sprite>> pending;
                if (!PendingByTemplate.TryGetValue(templateId, out pending))
                {
                    pending = new List<Action<Sprite>>();
                    PendingByTemplate[templateId] = pending;
                }

                if (!pending.Contains(callback))
                {
                    pending.Add(callback);
                }
            }

            if (highPriority)
            {
                PriorityTemplates.Add(templateId);
            }

            if (InFlight.Add(templateId))
            {
                RenderQueue.AddLast(new RenderRequest
                {
                    TemplateId = templateId,
                    Generation = _generation,
                    Attempt = 0
                });
            }

            ProcessQueue();
        }

        private static async void ProcessQueue()
        {
            if (_processingQueue)
            {
                return;
            }

            _processingQueue = true;
            try
            {
                while (RenderQueue.Count > 0)
                {
                    LinkedListNode<RenderRequest> selected = SelectNextRequest();
                    RenderRequest request = selected.Value;
                    RenderQueue.Remove(selected);

                    if (request.Generation != _generation || !InFlight.Contains(request.TemplateId))
                    {
                        continue;
                    }

                    Sprite sprite = await RenderOnce(request.TemplateId, request.Generation);
                    if (request.Generation != _generation)
                    {
                        continue;
                    }

                    if (sprite == null && request.Attempt + 1 < MaxAttempts)
                    {
                        request.Attempt++;
                        ScheduleRetry(request);
                        continue;
                    }

                    CompleteRequest(request.TemplateId, sprite);
                }
            }
            finally
            {
                _processingQueue = false;
                if (RenderQueue.Count > 0)
                {
                    ProcessQueue();
                }
            }
        }

        private static LinkedListNode<RenderRequest> SelectNextRequest()
        {
            LinkedListNode<RenderRequest> selected = RenderQueue.First;
            for (LinkedListNode<RenderRequest> node = RenderQueue.First;
                 node != null;
                 node = node.Next)
            {
                if (PriorityTemplates.Contains(node.Value.TemplateId))
                {
                    selected = node;
                    break;
                }
            }
            return selected;
        }

        private static async Task<Sprite> RenderOnce(string templateId, int generation)
        {
            try
            {
                if (generation != _generation)
                {
                    return null;
                }

                ItemFactory factory = Singleton<ItemFactory>.Instance;
                Item item = factory != null ? factory.GetPresetItem(templateId) : null;
                if (item == null)
                {
                    return null;
                }

                return await ItemViewFactory.GetItemSpriteAsync(item, 1);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Item icon render attempt failed for " + templateId + ": " + ex.Message);
                return null;
            }
        }

        private static async void ScheduleRetry(RenderRequest request)
        {
            await Task.Delay(RetryDelayMilliseconds);
            if (request.Generation != _generation || !InFlight.Contains(request.TemplateId))
            {
                return;
            }

            RenderQueue.AddLast(request);
            ProcessQueue();
        }

        private static void CompleteRequest(string templateId, Sprite sprite)
        {
            InFlight.Remove(templateId);
            PriorityTemplates.Remove(templateId);

            if (sprite != null)
            {
                Sprites[templateId] = sprite;
            }
            else
            {
                ObjectsPreviewPlugin.LogDebug("Item icon render gave up for template=" + templateId);
            }

            List<Action<Sprite>> callbacks;
            if (!PendingByTemplate.TryGetValue(templateId, out callbacks))
            {
                return;
            }

            PendingByTemplate.Remove(templateId);
            for (int i = 0; i < callbacks.Count; i++)
            {
                try
                {
                    callbacks[i](sprite);
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to apply cached item icon: " + ex.Message);
                }
            }
        }
    }
}
