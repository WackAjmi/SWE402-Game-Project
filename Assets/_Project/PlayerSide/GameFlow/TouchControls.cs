using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace Hollow.PlayerSide.GameFlow
{
    /// <summary>
    /// On-screen controls for phones and tablets: a joystick on the left and the action buttons on the
    /// right, plus a pause button. They are the Input System's On-Screen Stick and On-Screen Buttons,
    /// which act as a virtual gamepad, so every system that reads the PlayerControls actions (the
    /// Knight, the totem, the menus) works with them unchanged:
    ///   stick -> left stick (move, aim the up and down slashes)
    ///   Jump -> South (X)   Attack -> West (Square)   Dash -> Right Trigger (R2)
    ///   Heal  -> East (Circle)   Interact -> North (Triangle)
    /// Created by the pause menu on touch devices; hidden while a menu or the totem's choice is open.
    /// On a PC (or a desktop browser) they stay hidden until someone actually touches the screen, because
    /// many PCs report a touchscreen (touch monitors, drawing tablets, some drivers) that nobody plays on.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        /// <summary>
        /// Whether to create the controls at all: on phones and tablets, and on PCs that report a
        /// touchscreen. On a PC they then wait for a real touch before appearing.
        /// </summary>
        public static bool ShouldShow(bool force) =>
            force || Application.isMobilePlatform || Touchscreen.current != null;

        /// <summary>True once the screen has been touched this session (on the title screen too).</summary>
        public static bool TouchSeen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void WatchForTouch()
        {
            TouchSeen = false;
            InputSystem.onAfterUpdate -= CheckForTouch;
            InputSystem.onAfterUpdate += CheckForTouch;
        }

        static void CheckForTouch()
        {
            if (TouchSeen) return;
            var screen = Touchscreen.current;
            if (screen != null && screen.primaryTouch.press.isPressed) TouchSeen = true;
        }

        static readonly Color Fill = new Color(0.04f, 0.04f, 0.07f, 0.45f);
        static readonly Color Edge = new Color(0.92f, 0.94f, 1f, 0.55f);
        static readonly Color Pressed = new Color(0.92f, 0.94f, 1f, 0.35f);
        static Sprite disc;

        GameObject root;
        PauseMenu pauseMenu;
        bool forced;

        /// <summary>Phones and tablets, the Editor test option, or a PC whose screen has been touched.</summary>
        bool Wanted => forced || Application.isMobilePlatform || TouchSeen;

        /// <summary>Builds the controls under the given parent (the pause menu's object).</summary>
        public static TouchControls Create(Transform parent, MenuArt art, PauseMenu pause, bool force = false)
        {
            var go = new GameObject("Touch Controls");
            go.transform.SetParent(parent, false);
            var controls = go.AddComponent<TouchControls>();
            controls.pauseMenu = pause;
            controls.forced = force;
            controls.Build(art);
            controls.root.SetActive(controls.Wanted);   // no flash of the controls on a PC that wasn't touched
            return controls;
        }

        void Build(MenuArt art)
        {
            // Below the pause (50), death and victory (60) menus and the totem (40), above the HUD (10).
            var canvas = MenuKit.MakeCanvas(transform, "Touch Canvas", 20).transform;
            root = MenuKit.Stretch(MenuKit.Rect("Controls", canvas)).gameObject;
            Font font = art != null ? art.Font : MenuKit.DefaultFont;

            // Joystick, bottom left. The whole 300-unit circle can be grabbed; drag from where you touch.
            var stickBase = Circle("Stick Base", root.transform, new Vector2(0f, 0f), new Vector2(250f, 230f), 300f, raycast: false);
            stickBase.color = Fill;
            var knob = NewInactive("Stick", stickBase.transform);
            var knobRect = (RectTransform)knob.transform;
            knobRect.sizeDelta = new Vector2(300f, 300f);
            var hitArea = knob.AddComponent<Image>();
            hitArea.color = Color.clear;   // invisible, catches the touch
            var knobArt = Circle("Knob", knob.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 130f, raycast: false);
            knobArt.color = Edge;
            var stick = knob.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 110f;
            knob.SetActive(true);

            // Action buttons, bottom right: the thumb rests on Jump and Attack.
            Button(root.transform, font, "Jump", "<Gamepad>/buttonSouth", new Vector2(-165f, 165f), 200f);
            Button(root.transform, font, "Attack", "<Gamepad>/buttonWest", new Vector2(-400f, 140f), 175f);
            Button(root.transform, font, "Dash", "<Gamepad>/rightTrigger", new Vector2(-175f, 400f), 145f);
            Button(root.transform, font, "Heal", "<Gamepad>/buttonEast", new Vector2(-405f, 365f), 135f);
            Button(root.transform, font, "Interact", "<Gamepad>/buttonNorth", new Vector2(-615f, 165f), 125f);

            // Pause, top right (the HUD and the boss bar use the top left and top centre).
            var pause = Circle("Pause", root.transform, new Vector2(1f, 1f), new Vector2(-90f, -90f), 100f, raycast: true);
            pause.color = Fill;
            var pauseLabel = MenuKit.Label("Label", pause.transform, font, "II", 40, Vector2.zero, new Vector2(100f, 100f));
            pauseLabel.color = Edge;
            var pauseButton = pause.gameObject.AddComponent<Button>();
            pauseButton.transition = Selectable.Transition.None;
            pauseButton.navigation = new Navigation { mode = Navigation.Mode.None };
            pauseButton.onClick.AddListener(() => { if (pauseMenu != null) pauseMenu.TryPause(); });
        }

        void Update()
        {
            // Out of the way while a menu or the totem's choice is up. Hiding them also releases
            // every on-screen control, so nothing stays held down.
            bool hide = !Wanted || PauseMenu.IsPaused || DeathScreen.IsShowing || VictoryScreen.IsShowing || UpgradeTotem.IsOpen;
            if (root.activeSelf == hide) root.SetActive(!hide);
        }

        void Button(Transform parent, Font font, string label, string controlPath, Vector2 position, float size)
        {
            var img = Circle(label, parent, new Vector2(1f, 0f), position, size, raycast: true);
            img.color = Fill;
            var go = img.gameObject;
            go.SetActive(false);   // the control path must be set before the control switches on

            var ring = Circle("Ring", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, raycast: false);
            ring.color = Edge;
            ring.type = Image.Type.Simple;
            ring.sprite = Ring();
            var text = MenuKit.Label("Label", go.transform, font, label, Mathf.RoundToInt(size * 0.17f), Vector2.zero,
                                     new Vector2(size, size * 0.4f));
            text.color = Edge;

            var button = go.AddComponent<OnScreenButton>();
            button.controlPath = controlPath;
            go.AddComponent<TouchPressLight>().Setup(img, Fill, Pressed);
            go.SetActive(true);
        }

        static Image Circle(string name, Transform parent, Vector2 anchor, Vector2 position, float size, bool raycast)
        {
            var r = MenuKit.Rect(name, parent);
            r.anchorMin = r.anchorMax = anchor;
            r.anchoredPosition = position;
            r.sizeDelta = new Vector2(size, size);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = Disc();
            img.raycastTarget = raycast;
            return img;
        }

        static GameObject NewInactive(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            return go;
        }

        // ---------- Sprites made in code (no art needed) ----------

        static Sprite Disc() => disc != null ? disc : disc = MakeCircle(false);

        static Sprite ring;
        static Sprite Ring() => ring != null ? ring : ring = MakeCircle(true);

        static Sprite MakeCircle(bool outline)
        {
            const int size = 128;
            const float r = size * 0.5f - 1f, width = 5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (outline) a *= Mathf.Clamp01(d - (r - width) + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

    }

    /// <summary>Lights an on-screen button up while a finger is on it.</summary>
    public class TouchPressLight : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        Image target;
        Color idle, pressed;

        public void Setup(Image image, Color idleColour, Color pressedColour)
        {
            target = image;
            idle = idleColour;
            pressed = pressedColour;
        }

        public void OnPointerDown(PointerEventData e) => target.color = pressed;
        public void OnPointerUp(PointerEventData e) => target.color = idle;
        void OnDisable() { if (target != null) target.color = idle; }
    }
}
