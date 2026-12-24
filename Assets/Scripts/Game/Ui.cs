using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Krotoboom.Game
{
    /// <summary>A plate one can press: hit-tested by GameManager, springs a little when tapped.</summary>
    public sealed class Btn
    {
        public RectTransform Rt; public Image Plate, Icon; public Text Label;
        internal float Press;
        public GameObject Go => Rt.gameObject;
        public bool Hit(Vector2 screen) => Rt != null && Rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(Rt, screen, Ui.HitCamera);
        /// <summary>Hit and pressed: plays the little spring.</summary>
        public bool Tap(Vector2 screen) { if (!Hit(screen)) return false; Ui.Spring(this); return true; }
        public void Show(bool on) { if (Rt.gameObject.activeSelf != on) Rt.gameObject.SetActive(on); }
    }

    /// <summary>Bricks for building screens in code: plates, pictures and Rubik letters.</summary>
    public static class Ui
    {
        /// <summary>Null for an overlay canvas; the tests draw the canvas through a camera.</summary>
        public static Camera HitCamera;
        static readonly List<Btn> _pressed = new List<Btn>();
        public static readonly Vector2 Mid = new Vector2(.5f, .5f);

        internal static void Spring(Btn b) { b.Press = 1; if (!_pressed.Contains(b)) _pressed.Add(b); }

        public static void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _pressed.Count - 1; i >= 0; i--)
            {
                var b = _pressed[i];
                b.Press -= dt * 5f;
                if (b.Rt == null || b.Press <= 0) { if (b.Rt != null) b.Rt.localScale = Vector3.one; _pressed.RemoveAt(i); continue; }
                float k = 1 - .10f * Mathf.Sin(Mathf.Clamp01(b.Press) * Mathf.PI);
                b.Rt.localScale = new Vector3(k, k, 1);
            }
        }

        public static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot ?? Mid; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>A node that covers its parent.</summary>
        public static RectTransform Fill(Transform parent, string name, float margin = 0)
        {
            var rt = Node(parent, name, Mid, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(margin, margin); rt.offsetMax = new Vector2(-margin, -margin);
            return rt;
        }

        static Image Paint(RectTransform rt, string sprite, Color c)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false; img.color = c;
            if (!string.IsNullOrEmpty(sprite))
            {
                var s = Comic.Get(sprite);
                img.sprite = s.Sprite;
                if (s.Border != Vector4.zero) img.type = Image.Type.Sliced;
                else img.preserveAspect = true;
            }
            return img;
        }

        /// <summary>A picture from the interface atlas; null = a plain rectangle.</summary>
        public static Image Pic(Transform parent, string sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color? c = null, Vector2? pivot = null) =>
            Paint(Node(parent, sprite ?? "Rect", anchor, pos, size, pivot), sprite, c ?? Color.white);
        /// <summary>A picture that is a file of its own; null = nothing to show yet.</summary>
        public static RawImage Photo(Transform parent, Texture tex, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = Node(parent, "Photo", anchor, pos, size).gameObject.AddComponent<RawImage>();
            img.raycastTarget = false; img.texture = tex; img.enabled = tex != null;
            return img;
        }
        /// <summary>Covers everything behind it, also what lies outside the safe area of the screen.</summary>
        public static Image Cover(Transform parent, string name, Color c) => Paint(Fill(parent, name, -500), null, c);

        public static Text Label(Transform parent, string s, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool black = false, float outline = 0, Vector2? pivot = null)
        {
            var rt = Node(parent, "Text", anchor, pos, box, pivot);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = black ? Comic.Black : Comic.Bold; t.fontSize = size; t.text = s; t.color = c; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            if (outline > 0)
            {
                var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = Comic.Ink; o.effectDistance = new Vector2(outline, -outline); o.useGraphicAlpha = true;
                if (outline >= 3) { var o2 = rt.gameObject.AddComponent<Shadow>(); o2.effectColor = Comic.Ink; o2.effectDistance = new Vector2(0, -outline * 1.6f); }
            }
            return t;
        }

        /// <summary>Lets a long text break into lines and shrink to fit its box.</summary>
        public static Text Fit(Text t, int min)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = t.fontSize; t.lineSpacing = .86f;
            return t;
        }

        public static Btn Button(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label = null, int font = 34, string icon = null, float iconSize = .5f, string plate = "plate", float alpha = 1)
        {
            var b = new Btn();
            b.Plate = Pic(parent, plate, anchor, pos, size, new Color(1, 1, 1, alpha));
            b.Rt = b.Plate.rectTransform;
            if (icon != null) b.Icon = Pic(b.Rt, icon, Mid, Vector2.zero, size * iconSize);
            if (label != null) b.Label = Label(b.Rt, label, font, Mid, Vector2.zero, size - new Vector2(28, 12), plate == "plate_bone" ? Comic.Ink : Comic.Cream);
            return b;
        }
    }
}
