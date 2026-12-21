using Krotoboom.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>Screen UI built in code. Buttons are hit-tested by GameManager (no EventSystem).</summary>
    public sealed class Hud
    {
        public RectTransform Root;
        public Text Timer, TurnLabel, WindLabel, WeaponLabel, FuseLabel, CurtainTitle, CurtainHint, Center, Loading;
        public RectTransform WindArrow, WindBar;
        public RectTransform BtnLeft, BtnRight, BtnJump, BtnWeapon, BtnFuse, BtnSkip, BtnHotseat, BtnVsBot;
        public GameObject Curtain, FuseGo, RestartGo, WeaponMenuGo;
        public static readonly WeaponType[] MenuWeapons =
        {
            WeaponType.Rocket, WeaponType.Grenade, WeaponType.Dynamite, WeaponType.Airstrike, WeaponType.Orbital, WeaponType.MegaBomb,
            WeaponType.Blaster, WeaponType.Cluster, WeaponType.Molotov, WeaponType.Drill, WeaponType.Dig,
        };
        public static string WeaponName(WeaponType w) => w switch
        {
            WeaponType.Grenade => "Граната", WeaponType.Dynamite => "Динамит", WeaponType.Airstrike => "Авиаудар",
            WeaponType.MegaBomb => "Мегабомба", WeaponType.Blaster => "Бластер", WeaponType.Cluster => "Кассетная бомба",
            WeaponType.Molotov => "Коктейль Молотова", WeaponType.Drill => "Бур", WeaponType.Orbital => "Орбитальный лазер",
            WeaponType.Dig => "Копать", _ => "Ракетница",
        };
        public readonly RectTransform[] BtnWeapons = new RectTransform[MenuWeapons.Length];
        public Image[] TeamBars = new Image[2];
        public Text[] TeamBarLabels = new Text[2];
        readonly Font _font;
        readonly List<(Text t, float life, Vector3 world, float rise)> _popups = new List<(Text, float, Vector3, float)>();
        public readonly Dictionary<int, Text> MoleLabels = new Dictionary<int, Text>();

        public Hud()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            Root = canvasGo.GetComponent<RectTransform>();

            // Top bar
            Timer = MakeText(Root, "45", 64, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(160, 90), Color.white);
            TurnLabel = MakeText(Root, "", 34, new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(700, 50), Color.white);

            // Wind indicator
            var windBg = MakeImage(Root, Art.RoundRect, new Color(0, 0, 0, 0.45f), new Vector2(0.5f, 1), new Vector2(330, -60), new Vector2(300, 56));
            WindBar = MakeImage(windBg, Art.White, new Color(0.6f, 0.85f, 1f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 16)).rectTransform;
            WindArrow = MakeImage(windBg, Art.Triangle, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 30)).rectTransform;
            WindLabel = MakeText(Root, "Ветер", 26, new Vector2(0.5f, 1), new Vector2(330, -108), new Vector2(460, 36), Color.white);

            // Team bars (top-left)
            for (int t = 0; t < 2; t++)
            {
                var bg = MakeImage(Root, Art.RoundRect, new Color(0, 0, 0, 0.45f), new Vector2(0, 1), new Vector2(230, -50 - t * 60), new Vector2(380, 46));
                TeamBars[t] = MakeImage(bg, Art.White, Art.TeamColors[t], new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(360, 26));
                TeamBars[t].rectTransform.pivot = new Vector2(0, 0.5f);
                TeamBarLabels[t] = MakeText(bg.rectTransform, Art.TeamNames[t], 26, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 40), Color.white);
            }

            // Skip turn (top-right)
            BtnSkip = Button(Root, "Пропустить", new Vector2(1, 1), new Vector2(-150, -60), new Vector2(240, 80), new Color(0.3f, 0.3f, 0.35f, 0.8f), 30, out _);

            // Movement (bottom-left)
            BtnLeft = IconButton(Root, Art.Triangle, true, new Vector2(0, 0), new Vector2(120, 120), new Vector2(170, 170));
            BtnRight = IconButton(Root, Art.Triangle, false, new Vector2(0, 0), new Vector2(310, 120), new Vector2(170, 170));

            // Right thumb: jump in the corner (double tap = backflip), weapon beside it.
            BtnJump = Button(Root, "Прыжок", new Vector2(1, 0), new Vector2(-135, 135), new Vector2(200, 200), new Color(0.15f, 0.15f, 0.2f, 0.6f), 34, out _);
            BtnWeapon = Button(Root, "Ракетница", new Vector2(1, 0), new Vector2(-425, 105), new Vector2(300, 140), new Color(0.95f, 0.6f, 0.15f, 0.9f), 36, out WeaponLabel);
            BtnFuse = Button(Root, "Таймер 3 с", new Vector2(1, 0), new Vector2(-425, 245), new Vector2(300, 90), new Color(0.3f, 0.55f, 0.25f, 0.9f), 30, out FuseLabel);
            FuseGo = BtnFuse.gameObject;

            // Weapon menu: a column above the weapon button.
            var menu = new GameObject("WeaponMenu", typeof(RectTransform)).GetComponent<RectTransform>();
            menu.SetParent(Root, false);
            menu.anchorMin = menu.anchorMax = new Vector2(1, 0); menu.sizeDelta = Vector2.zero;
            for (int i = 0; i < MenuWeapons.Length; i++)
            {
                var w = MenuWeapons[i];
                var c = w == WeaponType.MegaBomb ? new Color(0.75f, 0.2f, 0.25f, 0.95f)
                    : w == WeaponType.Dig ? new Color(0.45f, 0.32f, 0.18f, 0.95f)
                    : w == WeaponType.Blaster || w == WeaponType.Orbital ? new Color(0.12f, 0.35f, 0.4f, 0.95f)
                    : new Color(0.2f, 0.2f, 0.27f, 0.92f);
                int col = i / 6, row = i % 6;
                BtnWeapons[i] = Button(menu, WeaponName(w), Vector2.zero, new Vector2(-425 - col * 320, 250 + row * 105), new Vector2(300, 95), c, 28, out _);
            }
            WeaponMenuGo = menu.gameObject;
            WeaponMenuGo.SetActive(false);

            Center = MakeText(Root, "", 44, new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(1400, 80), Color.white);

            // Hot-seat curtain
            var cur = MakeImage(Root, Art.White, new Color(0.08f, 0.06f, 0.12f, 0.92f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            cur.rectTransform.anchorMin = Vector2.zero; cur.rectTransform.anchorMax = Vector2.one; cur.rectTransform.sizeDelta = Vector2.zero;
            Curtain = cur.gameObject;
            CurtainTitle = MakeText(cur.rectTransform, "", 90, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1600, 140), Color.white);
            CurtainHint = MakeText(cur.rectTransform, "Нажмите, чтобы начать ход", 40, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1400, 70), new Color(1, 1, 1, 0.8f));
            // Mode choice: at start and after a match.
            var modes = new GameObject("Modes", typeof(RectTransform)).GetComponent<RectTransform>();
            modes.SetParent(cur.rectTransform, false);
            modes.anchorMin = modes.anchorMax = new Vector2(0.5f, 0.5f); modes.sizeDelta = Vector2.zero;
            BtnHotseat = Button(modes, "Двое на одном телефоне", new Vector2(0.5f, 0.5f), new Vector2(-300, -210), new Vector2(540, 130), new Color(0.3f, 0.55f, 0.85f, 1f), 38, out _);
            BtnVsBot = Button(modes, "Против бота", new Vector2(0.5f, 0.5f), new Vector2(300, -210), new Vector2(540, 130), new Color(0.95f, 0.6f, 0.15f, 1f), 38, out _);
            RestartGo = modes.gameObject;
            RestartGo.SetActive(false);

            Loading = MakeText(Root, "Загрузка…", 60, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 100), Color.white);
        }

        public Text MoleLabel(int id, Color c)
        {
            if (MoleLabels.TryGetValue(id, out var t)) return t;
            t = MakeText(Root, "", 24, new Vector2(0, 0), Vector2.zero, new Vector2(220, 60), c);
            t.transform.SetAsFirstSibling();
            MoleLabels[id] = t;
            return t;
        }

        public void Popup(string text, Vector3 world, Color c)
        {
            var t = MakeText(Root, text, 44, new Vector2(0, 0), Vector2.zero, new Vector2(200, 60), c);
            _popups.Add((t, 1.4f, world, 0));
        }

        public void UpdatePopups(Camera cam, float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.life -= dt; p.rise += dt * 60f;
                if (p.life <= 0) { Object.Destroy(p.t.gameObject); _popups.RemoveAt(i); continue; }
                PlaceAtWorld(p.t.rectTransform, cam, p.world + Vector3.up * (40 + p.rise));
                var col = p.t.color; col.a = Mathf.Clamp01(p.life / 0.4f); p.t.color = col;
                _popups[i] = p;
            }
        }

        public void PlaceAtWorld(RectTransform rt, Camera cam, Vector3 world)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sp, null, out var local);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = local;
        }

        public bool Hit(RectTransform rt, Vector2 screen) =>
            rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null);

        // ---------- builders ----------

        Text MakeText(RectTransform parent, string s, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color c)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = size; t.text = s; t.color = c;
            t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(2.5f, -2.5f);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = box;
            return t;
        }

        Image MakeImage(RectTransform parent, Sprite s, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Image");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = s; img.color = c; img.raycastTarget = false;
            if (s == Art.RoundRect) img.type = Image.Type.Sliced;
            var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return img;
        }

        Image MakeImage(Image parent, Sprite s, Color c, Vector2 anchor, Vector2 pos, Vector2 size) => MakeImage(parent.rectTransform, s, c, anchor, pos, size);

        RectTransform Button(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color c, int font, out Text text)
        {
            var img = MakeImage(parent, Art.RoundRect, c, anchor, pos, size);
            text = MakeText(img.rectTransform, label, font, new Vector2(0.5f, 0.5f), Vector2.zero, size, Color.white);
            return img.rectTransform;
        }

        RectTransform IconButton(RectTransform parent, Sprite icon, bool flip, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = MakeImage(parent, Art.RoundRect, new Color(0.15f, 0.15f, 0.2f, 0.55f), anchor, pos, size);
            var ic = MakeImage(img.rectTransform, icon, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, size * 0.45f);
            if (flip) ic.rectTransform.localScale = new Vector3(-1, 1, 1);
            return img.rectTransform;
        }
    }
}
