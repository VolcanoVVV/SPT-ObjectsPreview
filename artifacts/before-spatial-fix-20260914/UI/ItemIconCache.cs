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
        private static readonly TimeSpan FailureCooldown = TimeSpan.FromSeconds(30);

        private sealed class RenderRequest
        {
            internal string TemplateId;
            internal int Generation;
            internal int Attempt;
            internal Item Instance;
            internal Action<Sprite> InstanceCallback;
        }

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, DateTime> FailedUntil = new Dictionary<string, DateTime>();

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
            FailedUntil.Clear();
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
                InvokeCallback(callback, null);
                return;
            }

            Sprite cached;
            if (TryGet(templateId, out cached))
            {
                InvokeCallback(callback, cached);
                return;
            }

            if (FailedUntil.TryGetValue(templateId, out DateTime retryAt))
            {
                if (DateTime.UtcNow < retryAt)
                {
                    InvokeCallback(callback, null);
                    return;
                }
                FailedUntil.Remove(templateId);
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

        // Custom guns must share the camera queue, but must never populate the
        // template cache: another objective may need a different build of that gun.
        internal static void RequestInstance(Item item, Action<Sprite> callback)
        {
            if (item == null)
            {
                InvokeCallback(callback, null);
                return;
            }
            RenderQueue.AddLast(new RenderRequest
            {
                TemplateId = item.TemplateId,
                Instance = item,
                InstanceCallback = callback,
                Generation = _generation
            });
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
                    // Let a complete visible batch enqueue before choosing work,
                    // and yield even when the game's render task finishes inline.
                    await Task.Yield();
                    if (RenderQueue.Count == 0) break;
                    LinkedListNode<RenderRequest> selected = SelectNextRequest();
                    RenderRequest request = selected.Value;
                    RenderQueue.Remove(selected);

                    if (request.Generation != _generation ||
                        (request.Instance == null && !InFlight.Contains(request.TemplateId)))
                    {
                        continue;
                    }

                    Sprite sprite = await RenderOnce(request);
                    if (request.Generation != _generation)
                    {
                        continue;
                    }

                    if (request.Instance != null)
                    {
                        InvokeCallback(request.InstanceCallback, sprite);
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
                if (node.Value.Instance != null || PriorityTemplates.Contains(node.Value.TemplateId))
                {
                    selected = node;
                    break;
                }
            }
            return selected;
        }

        private static async Task<Sprite> RenderOnce(RenderRequest request)
        {
            try
            {
                if (request.Generation != _generation)
                {
                    return null;
                }

                ItemFactory factory = Singleton<ItemFactory>.Instance;
                Item item = request.Instance ?? (factory != null ? factory.GetPresetItem(request.TemplateId) : null);
                if (item == null)
                {
                    return null;
                }

                return await ItemViewFactory.GetItemSpriteAsync(item, 1);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Item icon render attempt failed for " + request.TemplateId + ": " + ex.Message);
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
                FailedUntil[templateId] = DateTime.UtcNow + FailureCooldown;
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
                InvokeCallback(callbacks[i], sprite);
            }
        }

        private static void InvokeCallback(Action<Sprite> callback, Sprite sprite)
        {
            try
            {
                callback?.Invoke(sprite);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to apply cached item icon: " + ex.Message);
            }
        }
    }
}
