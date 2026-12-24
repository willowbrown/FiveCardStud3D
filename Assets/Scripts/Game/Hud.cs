using System;
using Stud.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Stud.Game
{
    /// <summary>The on-screen controls and name plates. Sized for phones and desktops alike.</summary>
    public sealed class Hud
    {
        public sealed class Plate
        {
            public RectTransform Root;
            public Image Back;
            public Text Title, Status;
        }

        public readonly RectTransform Root;
        public readonly Text Message, Pot, Info;
        public readonly Button Fold, Call, Raise, Deal, View, Sound, Menu, Rules;
        public readonly GameObject RulesPanel;
        public readonly Plate[] Plates = new Plate[6];
        private readonly RawImage[] mine = new RawImage[5];
        private readonly Text mineLabel;
        private readonly Font font;
        private readonly Sprite rounded;
        public RectTransform Safe => safe;
        private readonly RectTransform safe;
        private Rect lastSafe;

        public Hud()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var r = new Raster(64, 64, new Color32(0, 0, 0, 0));
            r.RoundRect(0, 0, 64, 64, 18, Color.white);
            rounded = Sprite.Create(r.ToTexture(false), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));

            var canvas = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            Root = (RectTransform)canvas.transform;

            var events = new GameObject("EventSystem", typeof(EventSystem));
            events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            safe = Rect("Safe", Root, Vector2.zero, Vector2.zero, Vector2.zero);
            for (int i = 0; i < Plates.Length; i++) Plates[i] = NewPlate();

            var top = new Vector2(0.5f, 1);
            Message = Label(Panel("Banner", safe, top, new Vector2(0, -16), new Vector2(900, 62)).transform, 30);
            var potPanel = Panel("Pot", safe, new Vector2(0, 1), new Vector2(20, -16), new Vector2(240, 62));
            Pot = Label(potPanel.transform, 32);
            Pot.color = new Color(1f, 0.85f, 0.45f);
            Info = Label(Panel("Info", safe, new Vector2(0.5f, 0), new Vector2(170, 24), new Vector2(350, 78)).transform, 24);

            var right = new Vector2(1, 1);
            Menu = NewButton("Menu", right, new Vector2(-20, -16), new Vector2(120, 62), new Color(0.35f, 0.1f, 0.1f), 26);
            Sound = NewButton("Sound on", right, new Vector2(-150, -16), new Vector2(160, 62), new Color(0.15f, 0.17f, 0.22f), 26);
            View = NewButton("View", right, new Vector2(-320, -16), new Vector2(120, 62), new Color(0.15f, 0.17f, 0.22f), 26);
            Rules = NewButton("Hands", right, new Vector2(-20, -90), new Vector2(120, 62), new Color(0.15f, 0.17f, 0.22f), 26);

            var br = new Vector2(1, 0);
            Raise = NewButton("Raise", br, new Vector2(-20, 24), new Vector2(230, 110), new Color(0.62f, 0.42f, 0.08f), 34);
            Call = NewButton("Call", br, new Vector2(-265, 24), new Vector2(230, 110), new Color(0.1f, 0.42f, 0.24f), 34);
            Fold = NewButton("Fold", br, new Vector2(-510, 24), new Vector2(230, 110), new Color(0.5f, 0.13f, 0.13f), 34);
            Deal = NewButton("Deal", br, new Vector2(-20, 24), new Vector2(330, 110), new Color(0.1f, 0.42f, 0.24f), 38);

            var bl = new Vector2(0, 0);
            for (int i = 0; i < 5; i++)
            {
                var rect = Rect("Mine" + i, safe, bl, new Vector2(24 + i * 92, 24), new Vector2(120, 168));
                mine[i] = rect.gameObject.AddComponent<RawImage>();
                mine[i].raycastTarget = false;
                mine[i].enabled = false;
            }
            mineLabel = Label(Panel("MineLabel", safe, bl, new Vector2(24, 200), new Vector2(430, 48)).transform, 26);

            var panel = Panel("Hands", safe, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 640));
            panel.color = new Color(0.04f, 0.05f, 0.08f, 0.96f);
            panel.raycastTarget = true;
            var text = Label(panel.transform, 34);
            text.text = "<b>Best to worst</b>\n\nStraight flush\nFour of a kind\nFull house\nFlush\nStraight\nThree of a kind\nTwo pair\nPair\nHigh card";
            RulesPanel = panel.gameObject;
            RulesPanel.SetActive(false);
            Rules.onClick.AddListener(() => RulesPanel.SetActive(!RulesPanel.activeSelf));
            var close = RulesPanel.AddComponent<Button>();
            close.onClick.AddListener(() => RulesPanel.SetActive(false));

            ShowActions(false);
        }

        /// <summary>Keeps everything clear of notches and rounded corners.</summary>
        public void FitSafeArea()
        {
            if (lastSafe == Screen.safeArea) return;
            lastSafe = Screen.safeArea;
            safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        public void ShowActions(bool show, string call = "Check", string raise = "Raise", bool canFold = true, bool canRaise = true)
        {
            Fold.gameObject.SetActive(show);
            Call.gameObject.SetActive(show);
            Raise.gameObject.SetActive(show);
            if (!show) return;
            Caption(Call, call);
            Caption(Raise, raise);
            Fold.interactable = canFold;
            Raise.interactable = canRaise;
        }

        public static void Caption(Button button, string text) => button.GetComponentInChildren<Text>().text = text;

        public void ShowMine(System.Collections.Generic.IReadOnlyList<Card> cards, int count)
        {
            for (int i = 0; i < 5; i++)
            {
                mine[i].enabled = i < count;
                if (i >= count) continue;
                mine[i].texture = Art.CardFace(cards[i]);
                mine[i].color = i == 0 ? new Color(0.86f, 0.9f, 1f) : Color.white;
            }
            var held = new System.Collections.Generic.List<Card>();
            for (int i = 0; i < count; i++) held.Add(cards[i]);
            mineLabel.transform.parent.gameObject.SetActive(count > 0);
            if (count > 0) mineLabel.text = HandEvaluator.Describe(held) + "  (1st card hidden)";
        }

        public void HideMine()
        {
            foreach (var image in mine) image.enabled = false;
            mineLabel.transform.parent.gameObject.SetActive(false);
        }

        private Plate NewPlate()
        {
            var back = Panel("Plate", safe, new Vector2(0, 0), Vector2.zero, new Vector2(230, 78));
            var plate = new Plate { Root = back.rectTransform, Back = back };
            plate.Root.pivot = new Vector2(0.5f, 0);
            plate.Title = Label(back.transform, 24);
            plate.Title.rectTransform.anchorMin = new Vector2(0, 0.5f);
            plate.Status = Label(back.transform, 22);
            plate.Status.rectTransform.anchorMax = new Vector2(1, 0.5f);
            plate.Status.color = new Color(1f, 0.85f, 0.45f);
            return plate;
        }

        /// <summary>Moves a name plate above a point in the 3D scene.</summary>
        public void Place(Plate plate, Camera camera, Vector3 world)
        {
            var screen = camera.WorldToScreenPoint(world);
            plate.Root.gameObject.SetActive(screen.z > 0);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, screen, null, out var local)) return;
            var area = safe.rect;
            local.x = Mathf.Clamp(local.x, area.xMin + 120, area.xMax - 120);
            local.y = Mathf.Clamp(local.y, area.yMin + 265, area.yMax - 165);
            if (local.y > area.yMax - 250) local.x = Mathf.Min(local.x, area.xMax - 280);   // clear of the buttons
            plate.Root.anchorMin = plate.Root.anchorMax = new Vector2(0.5f, 0.5f);
            plate.Root.anchoredPosition = local - area.center;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public Image Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.04f, 0.05f, 0.08f, 0.78f);
            image.raycastTarget = false;
            return image;
        }

        public Text Label(Transform parent, int size)
        {
            var rect = Rect("Text", parent, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = size;
            text.resizeTextMinSize = 14;
            return text;
        }

        public InputField NewInput(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string hint, int limit)
        {
            var image = Panel("Input", parent, anchor, position, size);
            image.color = new Color(0.92f, 0.92f, 0.9f);
            image.raycastTarget = true;
            var field = image.gameObject.AddComponent<InputField>();
            var text = Label(image.transform, 32);
            var placeholder = Label(image.transform, 30);
            foreach (var t in new[] { text, placeholder })
            {
                t.resizeTextForBestFit = false;
                t.supportRichText = false;
                t.color = new Color(0.08f, 0.08f, 0.1f);
                t.rectTransform.offsetMin = new Vector2(20, 4);
                t.rectTransform.offsetMax = new Vector2(-20, -4);
                t.alignment = TextAnchor.MiddleLeft;
            }
            placeholder.color = new Color(0.4f, 0.4f, 0.42f);
            placeholder.text = hint;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = limit;
            return field;
        }
        public Button NewButton(string caption, Vector2 anchor, Vector2 position, Vector2 size, Color color, int textSize, Transform parent = null)
        {
            var image = Panel(caption, parent != null ? parent : safe, anchor, position, size);
            image.color = color;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            button.colors = colors;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            Label(image.transform, textSize).text = caption;
            return button;
        }
    }
}
