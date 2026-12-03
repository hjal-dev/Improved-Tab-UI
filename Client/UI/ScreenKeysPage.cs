using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using EFT.UI;
using ImprovedTabUI.Eft;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ImprovedTabUI.UI
{
    internal sealed class ScreenKeysPage : MonoBehaviour
    {
        private const int MaxVisibleRows = 12;
        private const float ListGap = 6f;
        private const float WrenchSize = 16f;
        private const float TraderIndent = 16f;

        private static readonly float NameLeft = NavigatorWindow.Margin + UiHelpers.ButtonSize + 6f;

        private static bool _tradersOpen;

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<ScreenKeys.ScreenKey> _order = new List<ScreenKeys.ScreenKey>();

        private NavigatorWindow _window;
        private TMP_FontAsset _font;
        private RectTransform _content;
        private int _shown;

        private sealed class Row
        {
            internal GameObject Root;
            internal RectTransform NameRect;
            internal TextMeshProUGUI Name;
            internal TextMeshProUGUI KeyLabel;
            internal GameObject Arrow;
            internal RectTransform ArrowIcon;
            internal GameObject Wrench;
            internal ConfigEntry<KeyboardShortcut> Key;
            internal string TraderId;
            internal bool Capturing;
        }

        internal float Height
        {
            get { return ListGap * 2f + Mathf.Clamp(_shown, 1, MaxVisibleRows) * NavigatorRow.Height; }
        }

        internal static ScreenKeysPage Create(RectTransform parent, NavigatorWindow window, TMP_FontAsset font, float top, float bottom)
        {
            RectTransform root = UiHelpers.Rect("ScreenKeys", parent);
            UiHelpers.Stretch(root, 0f, bottom, NavigatorWindow.RowInset, top + ListGap);
            UiHelpers.Image(root, Color.clear, true);
            root.gameObject.AddComponent<RectMask2D>();

            ScreenKeysPage page = root.gameObject.AddComponent<ScreenKeysPage>();
            page._window = window;
            page._font = font;
            page._content = UiHelpers.Rect("Content", root);
            UiHelpers.TopStrip(page._content, 0f, 0f);

            VerticalLayoutGroup layout = page._content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            page._content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.content = page._content;
            scroll.viewport = root;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = NavigatorRow.Height;

            root.gameObject.SetActive(false);
            return page;
        }

        internal void Refresh()
        {
            IReadOnlyList<ScreenKeys.ScreenKey> keys = ScreenKeys.All;
            TraderOwners.Load(keys.Where(key => key.IsModded).Select(key => key.TraderId));
            BuildOrder(keys);

            while (_rows.Count < _order.Count)
            {
                _rows.Add(CreateRow());
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < _order.Count;
                _rows[i].Root.SetActive(used);

                if (used)
                {
                    Bind(_rows[i], _order[i], i);
                }
            }

            _shown = _order.Count;
        }

        private void BuildOrder(IReadOnlyList<ScreenKeys.ScreenKey> keys)
        {
            _order.Clear();

            foreach (ScreenKeys.ScreenKey key in keys)
            {
                if (key.TraderId != null)
                {
                    continue;
                }

                _order.Add(key);

                if (key.Menu == EMenuType.Trade && _tradersOpen)
                {
                    foreach (ScreenKeys.ScreenKey trader in keys)
                    {
                        if (trader.TraderId != null)
                        {
                            _order.Add(trader);
                        }
                    }
                }
            }
        }

        private void Bind(Row row, ScreenKeys.ScreenKey key, int index)
        {
            bool trader = key.TraderId != null;
            bool traders = !trader && key.Menu == EMenuType.Trade;

            row.Root.transform.SetSiblingIndex(index);
            row.Key = key.Key;
            row.TraderId = key.TraderId;
            row.Name.text = key.Name;
            row.NameRect.offsetMin = new Vector2(NameLeft + (trader ? TraderIndent : 0f), row.NameRect.offsetMin.y);
            row.KeyLabel.text = row.Capturing ? "?" : KeyText(row.Key);
            row.Arrow.SetActive(traders);
            row.ArrowIcon.localEulerAngles = new Vector3(0f, 0f, _tradersOpen ? 180f : -90f);
            row.Wrench.SetActive(key.IsModded);
        }

        private Row CreateRow()
        {
            RectTransform root = UiHelpers.Rect("Row", _content);
            LayoutElement layout = root.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = NavigatorRow.Height;
            layout.preferredHeight = NavigatorRow.Height;

            Row row = new Row { Root = root.gameObject };
            float originRight = NavigatorWindow.OriginColumn - NavigatorWindow.RowInset;

            RectTransform arrow = UiHelpers.Pin(UiHelpers.Rect("Open", root), new Vector2(0f, 0.5f), new Vector2(NavigatorWindow.Margin, 0f),
                new Vector2(UiHelpers.ButtonSize, UiHelpers.ButtonSize));
            Image arrowBackground = UiHelpers.Image(arrow, Color.white, true);
            row.ArrowIcon = UiHelpers.Rect("Icon", arrow);
            UiHelpers.Stretch(row.ArrowIcon, 6f, 6f, 6f, 6f);
            Image arrowImage = UiHelpers.Image(row.ArrowIcon, Color.white, false);
            arrowImage.sprite = UiHelpers.Arrow;
            UiButton.Attach(arrow.gameObject, arrowBackground, arrowImage, ToggleTraders);
            row.Arrow = arrow.gameObject;

            row.NameRect = UiHelpers.Rect("Name", root);
            UiHelpers.Stretch(row.NameRect, NameLeft, -NavigatorWindow.BaselineDrop, originRight + WrenchSize + 8f, NavigatorWindow.BaselineDrop);
            row.Name = UiHelpers.Label(row.NameRect, _font, string.Empty, 14f, UiHelpers.Text, TextAlignmentOptions.BaselineLeft);

            RectTransform wrench = UiHelpers.Pin(UiHelpers.Rect("Wrench", root), new Vector2(1f, 0.5f), new Vector2(-originRight, 0f),
                new Vector2(WrenchSize, WrenchSize));
            Image wrenchImage = UiHelpers.Image(wrench, UiHelpers.Accent, true);
            wrenchImage.sprite = UiHelpers.Wrench;
            wrenchImage.preserveAspect = true;
            wrench.gameObject.AddComponent<HoverTooltip>().Text = () => TraderOwners.NameOf(row.TraderId) ?? UiText.Get(UiText.Mod);
            row.Wrench = wrench.gameObject;

            RectTransform key = UiHelpers.Pin(UiHelpers.Rect("Key", root), new Vector2(1f, 0.5f),
                new Vector2(-(NavigatorWindow.KeyColumn - NavigatorWindow.RowInset), 0f), new Vector2(NavigatorRow.KeyWidth, UiHelpers.ButtonSize));
            Image background = UiHelpers.Image(key, Color.white, true);
            RectTransform text = UiHelpers.Rect("Text", key);
            UiHelpers.Stretch(text, 2f, 0f, 2f, 0f);
            row.KeyLabel = UiHelpers.Label(text, _font, string.Empty, 10f, Color.white, TextAlignmentOptions.Center);
            UiButton.Attach(key.gameObject, background, row.KeyLabel, delegate { BeginCapture(row); });
            return row;
        }

        private void ToggleTraders()
        {
            _tradersOpen = !_tradersOpen;
            _window.Refresh();
        }

        private void BeginCapture(Row row)
        {
            _window.BeginKeyCapture(row.Key, delegate(bool capturing)
            {
                row.Capturing = capturing;
                row.KeyLabel.text = capturing ? "?" : KeyText(row.Key);
            });
        }

        private static string KeyText(ConfigEntry<KeyboardShortcut> key)
        {
            string text = key != null ? UiInput.KeyText(key.Value) : string.Empty;
            return text.Length > 0 ? text : "+";
        }
    }
}
