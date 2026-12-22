using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public static class IconUI
    {
        internal static RectTransform Area(Transform parent, string name, float left = 0, float bottom = 0,
            float right = 1, float top = 1, float inset = 0)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            SetArea(rt, left, bottom, right, top, inset);
            return rt;
        }

        internal static void SetArea(RectTransform rt, float left, float bottom, float right, float top, float inset = 0)
        {
            rt.anchorMin = new Vector2(left, bottom);
            rt.anchorMax = new Vector2(right, top);
            rt.offsetMin = Vector2.one * inset;
            rt.offsetMax = -rt.offsetMin;
        }

        internal static TextMeshProUGUI Label(RectTransform rt, float size, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.alignment = alignment;
            label.color = UIStyleToolkit.ParchmentBright;
            label.raycastTarget = false;
            label.text = string.Empty;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = 11;
            label.overflowMode = TextOverflowModes.Truncate;
            return label;
        }

        public static void Action(Button button, Sprite sprite, float size = 26)
        {
            if (button == null || sprite == null) return;
            Leading(button.GetComponentInChildren<TextMeshProUGUI>(true), sprite, size);
        }

        // Anchor to the label so layout groups and accessibility scaling retain control of the row.
        public static void Leading(TextMeshProUGUI label, Sprite sprite, float size = 26)
        {
            if (label == null) return;
            var child = label.transform.Find("LeadingIcon");
            if (child == null && sprite == null) return;
            var image = child != null ? child.GetComponent<Image>()
                : Area(label.transform, "LeadingIcon", 0, .5f, 0, .5f).gameObject.AddComponent<Image>();
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.rectTransform.anchoredPosition = new Vector2(size * .5f + 4, 0);
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = sprite;
            image.enabled = sprite != null;
            var margin = label.margin;
            margin.x = sprite != null ? size + 10 : 0;
            label.margin = margin;
        }
    }

    // Reuse the same cells when inventory, rewards or destinations change.
    internal sealed class IconRow
    {
        private readonly RectTransform _root;
        private readonly List<TextMeshProUGUI> _cells = new();
        private readonly float _size;
        private int _count;

        public IconRow(RectTransform root, float size)
        {
            _root = root;
            _size = size;
        }

        public void Add(Sprite sprite, string value, Color? tint = null)
        {
            if (_count == _cells.Count)
                _cells.Add(IconUI.Label(IconUI.Area(_root, "IconValue"), 17));
            var cell = _cells[_count++];
            cell.color = tint ?? UIStyleToolkit.ParchmentBright;
            cell.text = value;
            IconUI.Leading(cell, sprite, _size);
        }

        public void Layout()
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                _cells[i].gameObject.SetActive(i < _count);
                if (i < _count)
                    IconUI.SetArea(_cells[i].rectTransform, i / (float)_count, 0, (i + 1f) / _count, 1, 1);
            }
            _count = 0;
        }
    }
}
