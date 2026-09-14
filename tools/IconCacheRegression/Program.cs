using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using ObjectsPreview.UI;
using UnityEngine;

// Exercise the actual queue source with a controllable renderer and a single
// thread context, without starting Unity or loading game assets.
namespace UnityEngine { public class Sprite { } }
namespace Comfort.Common { public static class Singleton<T> where T : new() { public static T Instance = new T(); } }
namespace EFT.InventoryLogic { public class Item { public string TemplateId; } }
namespace EFT { public class ItemFactory { public Item GetPresetItem(string id) => new Item { TemplateId = id }; } }
namespace ObjectsPreview { public static class ObjectsPreviewPlugin { public static void LogDebug(string message) { } } }
namespace EFT.UI.DragAndDrop
{
    public static class ItemViewFactory
    {
        public static readonly Queue<Item> Started = new Queue<Item>();
        public static TaskCompletionSource<Sprite> Pending;
        public static int Active;
        public static int MaxActive;
        public static async Task<Sprite> GetItemSpriteAsync(Item item, int scale)
        {
            Started.Enqueue(item);
            Active++;
            MaxActive = Math.Max(MaxActive, Active);
            Pending = new TaskCompletionSource<Sprite>();
            try { return await Pending.Task; }
            finally { Active--; }
        }
    }
}

internal sealed class PumpContext : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> _work = new ConcurrentQueue<Action>();
    public override void Post(SendOrPostCallback callback, object state) => _work.Enqueue(() => callback(state));
    public void Until(Func<bool> done)
    {
        var timer = Stopwatch.StartNew();
        while (!done())
        {
            if (timer.Elapsed.TotalSeconds > 5) throw new Exception("Queue test timed out");
            if (_work.TryDequeue(out Action work)) work();
            else Thread.Sleep(1);
        }
    }
}

internal static class Program
{
    private static int _passed;
    private static readonly PumpContext Context = new PumpContext();
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        _passed++;
    }
    private static Item Next()
    {
        Context.Until(() => ItemViewFactory.Started.Count > 0);
        return ItemViewFactory.Started.Dequeue();
    }
    private static void Finish(Sprite sprite) => ItemViewFactory.Pending.SetResult(sprite);

    public static void Main()
    {
        SynchronizationContext.SetSynchronizationContext(Context);
        int visibleCallbacks = 0;
        ItemIconCache.Request("background", null, false);
        ItemIconCache.Request("visible", sprite => visibleCallbacks++, true);
        ItemIconCache.Request("visible", sprite => visibleCallbacks++, true);
        Check(Next().TemplateId == "visible", "visible batch must precede prefetch");
        var cached = new Sprite();
        Finish(cached);
        Context.Until(() => visibleCallbacks == 2);
        Check(ItemIconCache.TryGet("visible", out Sprite result) && result == cached, "render result shared by template");
        Check(Next().TemplateId == "background", "duplicate request renders only once");
        Finish(new Sprite());
        bool completed = false;
        ItemIconCache.Request("visible", sprite => completed = sprite == cached);
        Check(completed, "cached callback completes synchronously");
        ItemIconCache.Request("visible", sprite => throw new Exception("bad subscriber"));
        Check(true, "cached subscriber exceptions are isolated");

        var custom = new Item { TemplateId = "visible" };
        Sprite customSprite = null;
        ItemIconCache.RequestInstance(custom, sprite => customSprite = sprite);
        Check(ReferenceEquals(Next(), custom), "custom build retains its instance");
        Finish(new Sprite());
        Context.Until(() => customSprite != null);
        Check(ItemIconCache.TryGet("visible", out result) && result == cached && result != customSprite,
            "custom builds never overwrite template sprites");

        int failureCallbacks = 0;
        ItemIconCache.Request("broken", sprite => { Check(sprite == null, "failed icon returns null"); failureCallbacks++; });
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Check(Next().TemplateId == "broken", "failed icon retry stays in queue");
            Finish(null);
        }
        Context.Until(() => failureCallbacks == 1);
        ItemIconCache.Request("broken", sprite => failureCallbacks++);
        Check(failureCallbacks == 2, "failure cooldown prevents repeated renders on every page turn");
        var failed = (Dictionary<string, DateTime>)typeof(ItemIconCache)
            .GetField("FailedUntil", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        failed["broken"] = DateTime.UtcNow.AddSeconds(-1);
        ItemIconCache.Request("broken", sprite => failureCallbacks++);
        Check(Next().TemplateId == "broken", "failed template can recover after cooldown");
        Finish(new Sprite());
        Context.Until(() => failureCallbacks == 3);

        bool oldCallback = false;
        ItemIconCache.Request("old", sprite => oldCallback = true);
        Check(Next().TemplateId == "old", "shutdown fixture starts rendering");
        ItemIconCache.ShutdownCache();
        bool newCallback = false;
        ItemIconCache.Request("new", sprite => newCallback = true, true);
        Finish(new Sprite());
        Check(Next().TemplateId == "new", "new generation resumes after old render releases camera");
        Check(!oldCallback && !ItemIconCache.TryGet("old", out result), "shutdown drops stale callback and cache entry");
        Finish(new Sprite());
        Context.Until(() => newCallback);
        Check(ItemViewFactory.MaxActive == 1, "all template and instance rendering remains serial");
        bool emptyCompleted = false;
        ItemIconCache.Request(null, sprite => emptyCompleted = sprite == null);
        Check(emptyCompleted, "invalid template releases waiting page slot");
        Console.WriteLine("PASS: " + _passed + " icon queue assertions (fake renderer; native rendering requires game).");
    }
}
