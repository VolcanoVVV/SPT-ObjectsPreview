using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // One large image and two to four reusable cells, regardless of candidate count.
    internal sealed class ItemTooltipCarousel : MonoBehaviour
    {
#if IL2CPP
        public ItemTooltipCarousel(System.IntPtr pointer) : base(pointer) { }
#endif
        private IList<ObjectiveTooltipVisualPage> _items;
        private IList<Image> _icons;
        private IList<TMP_Text> _names;
        private Image _preview;
        private TMP_Text _title;
        private TMP_Text _counter;
        private TMP_Text _range;
        private int _index;
        private int _pageStart = -1;
        private readonly TooltipPageLoadState _load = new TooltipPageLoadState();

        internal void Initialize(IList<ObjectiveTooltipVisualPage> items,
            IList<Image> icons, IList<TMP_Text> names, Image preview,
            TMP_Text title, TMP_Text counter, TMP_Text range)
        {
            _items = items;
            _icons = icons;
            _names = names;
            _preview = preview;
            _title = title;
            _counter = counter;
            _range = range;
            ShowCurrent();
        }

        private void ShowCurrent()
        {
            int start = _index / _icons.Count * _icons.Count;
            int count = Math.Min(_icons.Count, _items.Count - start);
            _title.text = _items[_index].Title;
            _counter.text = (_index + 1) + "/" + _items.Count;
            _preview.sprite = _items[_index].Sprite;
            _preview.enabled = _preview.sprite != null;
            if (start == _pageStart)
            {
                _load.RestartInterval(Time.unscaledTime, Settings.ItemRotationInterval);
                return;
            }
            _pageStart = start;
            int version = _load.Begin(count, Time.unscaledTime, Settings.ItemRotationInterval);
            _range.text = TooltipLayout.Range(start, _icons.Count, _items.Count);
            for (int slot = 0; slot < _icons.Count; slot++)
            {
                Image icon = _icons[slot];
                TMP_Text name = _names[slot];
                icon.transform.parent.gameObject.SetActive(slot < count);
                if (slot >= count) continue;
                int itemIndex = start + slot;
                ObjectiveTooltipVisualPage item = _items[itemIndex];
                icon.sprite = null;
                icon.enabled = false;
                name.text = item.Title;
                name.gameObject.SetActive(true);
                if (item.Sprite != null)
                {
                    Apply(itemIndex, icon, name, item.Sprite, version);
                }
                else
                {
                    ItemIconCache.Request(item.TemplateId,
                        sprite => Apply(itemIndex, icon, name, sprite, version), true);
                }
            }

            // Request only the next page, without retaining UI callbacks.
            if (_items.Count > _icons.Count)
            {
                int next = start + _icons.Count;
                if (next >= _items.Count) next = 0;
                for (int i = next; i < Math.Min(next + _icons.Count, _items.Count); i++)
                    if (_items[i].Sprite == null) ItemIconCache.Request(_items[i].TemplateId, null, false);
            }
        }

        private void Apply(int index, Image icon, TMP_Text name, Sprite sprite, int version)
        {
            if (this == null || !isActiveAndEnabled || version != _load.Version) return;
            if (sprite != null)
            {
                _items[index].Sprite = sprite;
                icon.sprite = sprite;
                icon.enabled = true;
                name.gameObject.SetActive(false);
                if (index == _index)
                {
                    _preview.sprite = sprite;
                    _preview.enabled = true;
                }
            }
            _load.Complete(version, Time.unscaledTime, Settings.ItemRotationInterval);
        }

        private void Update()
        {
            if (_items == null || _items.Count <= 1 || !_load.CanAdvance(Time.unscaledTime)) return;
            _index = (_index + 1) % _items.Count;
            ShowCurrent();
        }
    }
}
