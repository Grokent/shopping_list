using System;
using System.Collections.Generic;
using System.Reflection;
using Extensions;
using Game.UI;
using Game.UI.Windows.Elements.SpaceCraftConstructElements;
using HarmonyLib;
using Manager;
using ScriptableObjectScripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SolarExpanse.ShoppingList
{
    internal sealed class ShoppingListRuntime : MonoBehaviour
    {
        private sealed class Entry
        {
            public string Id;
            public ResourceDefinition Definition;
            public long Amount;
        }

        private sealed class Contribution
        {
            public string Key;
            public ResourcePrice Price;
        }

        private static readonly FieldInfo NotificationParentField =
            AccessTools.Field(typeof(NotificationManager), "notificationParent");

        private static ShoppingListRuntime _instance;

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Dictionary<string, Entry> _byId =
            new Dictionary<string, Entry>();
        private readonly List<Contribution> _contributions =
            new List<Contribution>();

        private RectTransform _panel;
        private TMP_FontAsset _font;
        private Color _textColor = Color.white;
        private Transform _parent;
        private int _lastWidth;
        private int _lastHeight;
        private float _nextPosition;

        internal static ShoppingListRuntime Ensure()
        {
            if (_instance != null)
                return _instance;

            var go = new GameObject("ShoppingListRuntime");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ShoppingListRuntime>();
            return _instance;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        internal void Add(string key, ResourcePrice price)
        {
            if (price == null || price.ListResources == null ||
                string.IsNullOrEmpty(key))
                return;

            _contributions.Add(new Contribution
            {
                Key = key,
                Price = new ResourcePrice(price)
            });

            if (Plugin.Verbose.Value)
                Plugin.Log.LogInfo("Shopping list add: " + key);

            Rebuild();
        }

        internal void Remove(string key)
        {
            if (string.IsNullOrEmpty(key))
                return;

            for (var i = _contributions.Count - 1; i >= 0; i--)
            {
                if (_contributions[i].Key != key)
                    continue;

                _contributions.RemoveAt(i);
                if (Plugin.Verbose.Value)
                    Plugin.Log.LogInfo("Shopping list remove: " + key);
                Rebuild();
                return;
            }
        }

        private void Rebuild()
        {
            _entries.Clear();
            _byId.Clear();

            foreach (var contribution in _contributions)
            {
                if (contribution.Price == null ||
                    contribution.Price.ListResources == null)
                    continue;

                foreach (var one in contribution.Price.ListResources)
                {
                    if (one == null || one.ResourceDefinition == null)
                        continue;

                    var amount = (long)Math.Ceiling(one.Price);
                    if (amount <= 0)
                        continue;

                    var id = one.ResourceDefinition.ID;
                    if (string.IsNullOrEmpty(id))
                        id = one.ResourceDefinition.name;

                    if (!_byId.TryGetValue(id, out var entry))
                    {
                        entry = new Entry
                        {
                            Id = id,
                            Definition = one.ResourceDefinition,
                            Amount = 0
                        };
                        _byId[id] = entry;
                        _entries.Add(entry);
                    }

                    entry.Amount += amount;
                }
            }

            Refresh();
        }

        private void Clear()
        {
            Plugin.Log.LogInfo("Shopping list cleared.");
            _contributions.Clear();
            _entries.Clear();
            _byId.Clear();
            DestroyPanel();
        }

        private void DestroyPanel()
        {
            if (_panel == null)
                return;

            DumpNearbyImages();
            Plugin.Log.LogInfo("Shopping list panel destroyed.");
            _panel.gameObject.SetActive(false);
            Destroy(_panel.gameObject);
            _panel = null;
            _parent = null;
        }

        private void Refresh()
        {
            if (_entries.Count == 0)
            {
                DestroyPanel();
                return;
            }

            if (!EnsurePanel())
                return;

            for (var i = _panel.childCount - 1; i >= 0; i--)
            {
                var child = _panel.GetChild(i);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }

            CreateHeader();

            foreach (var entry in _entries)
                CreateEntry(entry);

            _panel.gameObject.SetActive(true);
            PositionPanel();
        }

        private bool EnsurePanel()
        {
            if (_panel != null)
                return true;

            var notificationManager = MonoBehaviourSingleton<NotificationManager>.Instance;
            var ui = SerializedMonoBehaviourSingleton<UIManager>.Instance;
            if (notificationManager == null || ui == null || ui.timeControlPanel == null)
                return false;

            var notificationParent = NotificationParentField != null
                ? NotificationParentField.GetValue(notificationManager) as Transform
                : null;
            if (notificationParent == null)
                return false;

            var parent = CanvasParent(notificationParent);
            if (parent == null)
                return false;

            var go = new GameObject("ShoppingListPanel",
                typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            go.transform.SetParent(parent, false);
            go.transform.SetAsLastSibling();

            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(170f, 0f);

            var background = go.GetComponent<Image>();
            background.sprite = null;
            background.type = Image.Type.Simple;
            background.color = new Color(0.07f, 0.11f, 0.15f,
                Plugin.PanelOpacity.Value);
            background.raycastTarget = false;

            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 4, 4);
            layout.spacing = 2f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = go.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _panel = rect;
            _parent = parent;
            Plugin.Log.LogInfo("Shopping list panel created.");
            CacheFontAndColour(ui);
            DumpNearbyImages();

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            return true;
        }

        private void CacheFontAndColour(UIManager ui)
        {
            var source = ui.timeControlPanel.GetComponentInChildren<TMP_Text>(true);
            if (source == null)
                source = FindObjectOfType<TMP_Text>();

            if (source != null)
            {
                _font = source.font;
                _textColor = source.color;
            }

            if (_font == null)
                _font = TMP_Settings.defaultFontAsset;
        }

        private void CreateHeader()
        {
            var header = new GameObject("Header",
                typeof(RectTransform), typeof(HorizontalLayoutGroup));
            header.transform.SetParent(_panel, false);

            var headerLayout = header.AddComponent<LayoutElement>();
            headerLayout.preferredHeight = 18f;
            headerLayout.minHeight = 18f;

            var layout = header.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var title = CreateText(header.transform, "COSTS", 14f,
                TextAlignmentOptions.Left);
            var titleLayout = title.gameObject.AddComponent<LayoutElement>();
            titleLayout.flexibleWidth = 1f;
            titleLayout.preferredHeight = 18f;

            CreateClearButton(header.transform);
        }

        private void CreateClearButton(Transform parent)
        {
            var go = new GameObject("Clear",
                typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            var ui = SerializedMonoBehaviourSingleton<UIManager>.Instance;
            var source = ui != null && ui.timeControlPanel != null &&
                         ui.timeControlPanel.buttonTimeScale0X != null
                ? ui.timeControlPanel.buttonTimeScale0X.GetComponent<Image>()
                : null;
            CopyImage(source, image);
            image.preserveAspect = false;
            image.raycastTarget = true;
            if (source == null || image.sprite == null)
                image.color = new Color(0.17f, 0.29f, 0.36f, 0.95f);

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredWidth = 48f;
            layout.preferredHeight = 18f;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(Clear);

            var label = CreateText(go.transform, "CLEAR", 13f,
                TextAlignmentOptions.Center);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void CreateEntry(Entry entry)
        {
            var row = new GameObject("Entry",
                typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_panel, false);

            var rowLayout = row.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 18f;
            rowLayout.minHeight = 18f;

            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var iconGo = new GameObject("Icon",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.transform.SetParent(row.transform, false);

            var iconLayout = iconGo.GetComponent<LayoutElement>();
            iconLayout.preferredWidth = 18f;
            iconLayout.preferredHeight = 18f;
            iconLayout.minWidth = 18f;
            iconLayout.minHeight = 18f;

            var icon = iconGo.GetComponent<Image>();
            icon.sprite = entry.Definition.Sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            if (icon.sprite == null)
                icon.color = new Color(0.3f, 0.5f, 0.6f, 0.8f);

            var amount = CreateText(row.transform,
                entry.Amount.ToPostfixString("{0}{1}"), 15f,
                TextAlignmentOptions.Left);
            var amountLayout = amount.gameObject.AddComponent<LayoutElement>();
            amountLayout.flexibleWidth = 1f;
            amountLayout.preferredHeight = 18f;
        }

        private TMP_Text CreateText(
            Transform parent,
            string text,
            float size,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var label = go.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.fontSize = size;
            label.color = _textColor;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private void PositionPanel()
        {
            if (_panel == null)
                return;

            var notificationManager = MonoBehaviourSingleton<NotificationManager>.Instance;
            var ui = SerializedMonoBehaviourSingleton<UIManager>.Instance;
            if (notificationManager == null || ui == null || ui.timeControlPanel == null)
                return;

            var notificationParent = NotificationParentField != null
                ? NotificationParentField.GetValue(notificationManager) as Transform
                : null;
            var speed = ui.timeControlPanel.GetForTutorial(
                TimeControlPanel.ETimeForTutorial.All);

            var notifRect = notificationParent as RectTransform;
            var speedRect = speed as RectTransform;
            if (notifRect == null || speedRect == null)
                return;

            var parent = CanvasParent(notificationParent);
            if (parent != null && parent != _parent)
            {
                _parent = parent;
                _panel.SetParent(_parent, false);
                _panel.SetAsLastSibling();
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);

            var canvas = _panel.GetComponentInParent<Canvas>();
            var camera = canvas != null &&
                         canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            var parentRect = canvas != null
                ? canvas.transform as RectTransform
                : _panel.parent as RectTransform;

            var speedTop = RectTransformUtility.WorldToScreenPoint(
                camera,
                speedRect.TransformPoint(new Vector3(
                    speedRect.rect.center.x, speedRect.rect.yMax, 0f)));
            var notifRight = RectTransformUtility.WorldToScreenPoint(
                camera,
                notifRect.TransformPoint(new Vector3(
                    notifRect.rect.xMax, notifRect.rect.center.y, 0f)));
            var speedLeft = RectTransformUtility.WorldToScreenPoint(
                camera,
                speedRect.TransformPoint(new Vector3(
                    speedRect.rect.xMin, speedRect.rect.center.y, 0f)));

            const float topPadding = 2f;
            const float gap = 12f;
            var width = _panel.rect.width;

            var topY = speedTop.y - topPadding;

            var minX = notifRight.x + gap + width * 0.5f;
            var maxX = speedLeft.x - gap - width * 0.5f;
            var centerX = maxX >= minX
                ? Mathf.Clamp((notifRight.x + speedLeft.x) * 0.5f - 12f,
                    minX, maxX)
                : maxX;

            var screen = new Vector2(centerX, topY);
            Vector3 world;
            if (parentRect != null)
            {
                RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    parentRect, screen, camera, out world);
            }
            else
            {
                world = new Vector3(screen.x, screen.y, 0f);
            }

            _panel.position = world;
        }

        private void LateUpdate()
        {
            if (_panel == null)
            {
                if (_entries.Count > 0)
                    Refresh();
                return;
            }

            if (_panel.parent == null)
            {
                _panel = null;
                if (_entries.Count > 0)
                    Refresh();
                return;
            }

            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                _lastWidth = Screen.width;
                _lastHeight = Screen.height;
                _nextPosition = 0f;
            }

            if (Time.unscaledTime < _nextPosition)
                return;

            _nextPosition = Time.unscaledTime + 0.5f;
            PositionPanel();
        }

        private void DumpNearbyImages()
        {
            try
            {
                var canvas = _panel != null
                    ? _panel.GetComponentInParent<Canvas>()
                    : null;
                if (canvas == null)
                    return;

                var camera = canvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? canvas.worldCamera
                    : null;
                var panelScreen = RectTransformUtility.WorldToScreenPoint(
                    camera, _panel.position);

                foreach (var image in canvas.GetComponentsInChildren<Image>(true))
                {
                    if (image == null || !image.isActiveAndEnabled)
                        continue;

                    var rect = image.rectTransform;
                    var screen = RectTransformUtility.WorldToScreenPoint(
                        camera, rect.position);
                    if (Mathf.Abs(screen.x - panelScreen.x) > 220f ||
                        Mathf.Abs(screen.y - panelScreen.y) > 140f)
                        continue;

                    Plugin.Log.LogInfo(
                        "Top UI image: " + PathOf(image.transform) +
                        " active=" + image.gameObject.activeInHierarchy +
                        " pos=" + screen.ToString("0") +
                        " size=" + rect.rect.size.ToString("0") +
                        " color=" + ColorUtility.ToHtmlStringRGBA(image.color) +
                        " sprite=" + (image.sprite != null ? image.sprite.name : "none"));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("UI image dump failed: " + e.Message);
            }
        }

        private static string PathOf(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                path = p.name + "/" + path;
            return path;
        }

        private static Transform CanvasParent(Transform source)
        {
            if (source == null)
                return null;

            var canvas = source.GetComponentInParent<Canvas>();
            return canvas != null ? canvas.transform : source.root;
        }

        private static void CopyImage(Image source, Image target)
        {
            if (source == null || target == null)
                return;

            target.sprite = source.sprite;
            target.color = source.color;
            target.type = source.type;
            target.material = source.material;
            target.preserveAspect = source.preserveAspect;
        }
    }
}
