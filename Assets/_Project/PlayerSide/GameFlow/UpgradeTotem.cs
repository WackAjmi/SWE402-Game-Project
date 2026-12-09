using System.Collections;
using System.Collections.Generic;
using Hollow.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hollow.PlayerSide.GameFlow
{
    /// <summary>
    /// The totem on the floating platform past the right gate. Once the boss is dead the Knight
    /// can talk to it (Interact): a speech bubble says "Make your choice" and two icons appear,
    /// the Mask (+1 max mask) and the Nail (+1 damage). Choosing one fades to black and restarts
    /// the arena with the upgrade. From the second kill on, Leave ends the run (victory screen).
    /// Built by Tools > Hollow Warden > Build Totem Room. Upgrades live in GameSession.
    /// </summary>
    public class UpgradeTotem : MonoBehaviour
    {
        enum Mode { Waiting, Ready, Talking, Choosing, Done }

        [SerializeField] MenuArt art;

        [Header("Icons")]
        [SerializeField] Sprite maskIcon;
        [Tooltip("The nail after each upgrade, in order: Sharpened, Channelled, Coiled, Pure.")]
        [SerializeField] Sprite[] nailIcons = new Sprite[4];
        [SerializeField] string[] nailNames = { "Sharpened Nail", "Channelled Nail", "Coiled Nail", "Pure Nail" };

        [Header("Talking")]
        [SerializeField] string line = "Make your choice";
        [Tooltip("World units above this object (the totem's base) where the bubble's tail points.")]
        [SerializeField] float bubbleHeight = 4.2f;
        [Tooltip("Real seconds per letter as the line appears.")]
        [SerializeField] float letterTime = 0.045f;
        [Tooltip("The Knight must stand within this many units (sideways) of the totem.")]
        [SerializeField] float range = 2.2f;
        [Tooltip("Leave (end the run with the victory screen) is offered from this kill on.")]
        [SerializeField] int leaveFromKill = 2;
        [Tooltip("Real seconds of fade to black before the arena restarts.")]
        [SerializeField] float fadeTime = 1.2f;

        /// <summary>True while a totem is in the scene: the victory screen then waits for its Leave option.</summary>
        public static bool InScene { get; private set; }
        /// <summary>True while the totem is talking or the choice is open: no pausing.</summary>
        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { InScene = false; IsOpen = false; }

        static readonly Color BubbleFill = new Color(0.03f, 0.03f, 0.05f, 0.92f);
        static readonly Color BubbleEdge = new Color(0.92f, 0.94f, 1f, 0.9f);
        static readonly Color Dimmed = new Color(0.45f, 0.45f, 0.5f, 0.45f);
        static Sprite rounded;

        class Option
        {
            public RectTransform rect;
            public Button button;
            public MenuItem item;
            public Image icon;
            public Text name, effect;
        }

        MenuBuilder ui;
        RectTransform canvasRect;
        CanvasGroup prompt, bubble, choices;
        RectTransform promptRect, bubbleRect, bubbleBox, bubbleEdge, choicesRect;
        Text promptText, bubbleText;
        Option maskOption, nailOption;
        Button leaveButton;
        Image black;

        InputAction interact;
        PlayerController knight;
        Camera cam;
        Mode mode = Mode.Waiting;
        bool usingPad;

        void Start()
        {
            if (art == null) { Debug.LogWarning("UpgradeTotem: assign the MenuArt asset.", this); enabled = false; return; }
            MenuKit.EnsureEventSystem();
            interact = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Interact", false) : null;
            if (interact == null) Debug.LogWarning("UpgradeTotem: no 'Interact' action in PlayerControls.", this);
            Build();
        }

        void OnEnable()
        {
            InScene = true;
            GameEvents.BossDied += OnBossDied;
        }

        void OnDisable()
        {
            InScene = false;
            GameEvents.BossDied -= OnBossDied;
        }

        void OnDestroy() => IsOpen = false;

        void OnBossDied()
        {
            if (mode == Mode.Waiting) mode = Mode.Ready;
        }

        // ---------- Every frame ----------

        void Update()
        {
            if (prompt == null) return;
            TrackDevice();

            bool canTalk = mode == Mode.Ready && KnightNear() && !PauseMenu.IsPaused
                           && !DeathScreen.IsShowing && !VictoryScreen.IsShowing;
            prompt.alpha = Mathf.MoveTowards(prompt.alpha, canTalk ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (canTalk)
            {
                string label = $"{KeyName()}   Listen";
                if (promptText.text != label) { promptText.text = label; FitPill(promptText, 40f, 64f); }
                if (interact != null && interact.WasPressedThisFrame()) StartCoroutine(Talk());
            }

            if (mode == Mode.Choosing && MenuKit.BackPressed()) StartCoroutine(Close());
        }

        void LateUpdate()
        {
            if (prompt == null) return;
            Vector3 head = transform.position + Vector3.up * bubbleHeight;
            Pin(promptRect, head);
            Pin(bubbleRect, head);
        }

        bool KnightNear()
        {
            var player = Services.Player;
            if (player == null) return false;
            if (knight == null || knight.transform != player) knight = player.GetComponent<PlayerController>();
            if (knight != null && (knight.IsDead || !knight.Grounded)) return false;
            Vector2 d = player.position - transform.position;
            return Mathf.Abs(d.x) <= range && d.y > -0.8f && d.y < 2.5f;
        }

        /// <summary>Keeps a UI element on a world point.</summary>
        void Pin(RectTransform r, Vector3 world)
        {
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (cam == null) return;
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0f) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
                r.anchoredPosition = local;
        }

        // ---------- Talking and choosing ----------

        IEnumerator Talk()
        {
            mode = Mode.Talking;
            IsOpen = true;
            SetKnightControls(false);
            ui.PlayConfirm();

            bubbleText.text = line;
            FitBubble();
            bubbleText.text = "";
            bubble.alpha = 0f;
            bubble.gameObject.SetActive(true);
            yield return MenuKit.Fade(bubble, 0f, 1f, 0.2f);

            // Letter by letter; the rest stays invisible so the line doesn't shift as it grows.
            for (int i = 1; i <= line.Length; i++)
            {
                bubbleText.text = line.Substring(0, i) + "<color=#00000000>" + line.Substring(i) + "</color>";
                yield return new WaitForSecondsRealtime(letterTime);
            }
            bubbleText.text = line;
            yield return new WaitForSecondsRealtime(0.25f);

            RefreshOptions(out Selectable first);
            choices.alpha = 0f;
            choices.gameObject.SetActive(true);
            mode = Mode.Choosing;
            MenuKit.Select(first);
            yield return MenuKit.Fade(choices, 0f, 1f, 0.3f);
        }

        void RefreshOptions(out Selectable first)
        {
            bool maskOpen = GameSession.BonusMasks < GameSession.MaxBonusMasks;
            bool nailOpen = GameSession.NailLevel < GameSession.MaxNailLevel;
            bool leaveOpen = GameSession.BossKills >= leaveFromKill;

            SetOption(maskOption, maskOpen, maskIcon, "Mask", maskOpen ? "+1 Mask" : "Masks are full");
            int next = Mathf.Max(0, Mathf.Min(GameSession.NailLevel, nailIcons.Length - 1));
            string nailName = next < nailNames.Length ? nailNames[next] : "Nail";
            SetOption(nailOption, nailOpen, nailIcons.Length > 0 ? nailIcons[next] : null, nailName,
                      nailOpen ? "+1 Damage" : "Fully forged");
            leaveButton.gameObject.SetActive(leaveOpen);

            // A shorter panel when there's no Leave row.
            choicesRect.sizeDelta = new Vector2(860f, leaveOpen ? 420f : 320f);
            float optionY = leaveOpen ? 50f : 0f;
            maskOption.rect.anchoredPosition = new Vector2(-200f, optionY);
            nailOption.rect.anchoredPosition = new Vector2(200f, optionY);

            // Left/right between the icons, down to Leave.
            var top = new List<Selectable>();
            if (maskOpen) top.Add(maskOption.button);
            if (nailOpen) top.Add(nailOption.button);
            for (int i = 0; i < top.Count; i++)
            {
                top[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = top.Count > 1 ? top[(i - 1 + top.Count) % top.Count] : null,
                    selectOnRight = top.Count > 1 ? top[(i + 1) % top.Count] : null,
                    selectOnDown = leaveOpen ? leaveButton : null,
                    selectOnUp = leaveOpen ? leaveButton : null,
                };
            }
            var back = top.Count > 0 ? top[0] : null;
            leaveButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = back, selectOnDown = back };

            first = top.Count > 0 ? top[0] : leaveButton;
        }

        void SetOption(Option o, bool open, Sprite icon, string name, string effect)
        {
            o.icon.sprite = icon;
            o.icon.enabled = icon != null;
            o.icon.color = open ? Color.white : Dimmed;
            o.name.text = name;
            o.effect.text = effect;
            o.button.interactable = open;
            o.item.enabled = open;   // a spent option can't be hovered or selected
        }

        void Choose(bool mask)
        {
            if (mode != Mode.Choosing) return;
            mode = Mode.Done;
            if (mask) GameSession.BonusMasks = Mathf.Min(GameSession.MaxBonusMasks, GameSession.BonusMasks + 1);
            else GameSession.NailLevel = Mathf.Min(GameSession.MaxNailLevel, GameSession.NailLevel + 1);
            StartCoroutine(Restart());
        }

        IEnumerator Restart()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            StartCoroutine(MenuKit.Fade(bubble, bubble.alpha, 0f, 0.4f));
            yield return MenuKit.Fade(choices, 1f, 0f, 0.4f);
            // The upgrade takes effect as the arena reloads: back to the tunnel for the rematch.
            yield return SceneFlow.FadeAndLoad(black, SceneManager.GetActiveScene().name, fadeTime);
        }

        void Leave()
        {
            if (mode != Mode.Choosing) return;
            mode = Mode.Done;
            StartCoroutine(EndRun());
        }

        IEnumerator EndRun()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            StartCoroutine(MenuKit.Fade(bubble, bubble.alpha, 0f, 0.3f));
            yield return MenuKit.Fade(choices, 1f, 0f, 0.3f);
            choices.gameObject.SetActive(false);
            bubble.gameObject.SetActive(false);

            var victory = FindAnyObjectByType<VictoryScreen>();
            if (victory != null) victory.ShowNow();
            else yield return SceneFlow.FadeAndLoad(black, SceneFlow.TitleScene, 0.6f);
        }

        IEnumerator Close()
        {
            mode = Mode.Done;   // no input while closing
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            StartCoroutine(MenuKit.Fade(bubble, bubble.alpha, 0f, 0.25f));
            yield return MenuKit.Fade(choices, 1f, 0f, 0.25f);
            choices.gameObject.SetActive(false);
            bubble.gameObject.SetActive(false);
            yield return null;   // the Back press must not reach the Knight
            SetKnightControls(true);
            IsOpen = false;
            mode = Mode.Ready;
        }

        static void SetKnightControls(bool on)
        {
            var map = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player") : null;
            if (map == null) return;
            if (on) map.Enable(); else map.Disable();
        }

        // ---------- Prompt key ----------

        void TrackDevice()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) usingPad = false;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                                pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
                                pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.dpad.ReadValue().sqrMagnitude > 0.25f))
                usingPad = true;
        }

        /// <summary>The Interact key for the device in use (E or Y by default, follows rebinding).</summary>
        string KeyName()
        {
            if (interact == null) return "";
            string wanted = usingPad ? "<Gamepad>" : "<Keyboard>";
            for (int i = 0; i < interact.bindings.Count; i++)
            {
                var b = interact.bindings[i];
                if (b.isComposite || b.isPartOfComposite) continue;
                if (b.effectivePath != null && b.effectivePath.StartsWith(wanted)) return interact.GetBindingDisplayString(i);
            }
            return interact.GetBindingDisplayString();
        }

        // ---------- Building the UI ----------

        void Build()
        {
            var canvas = MenuKit.MakeCanvas(transform, "Totem Canvas", 40);
            canvasRect = (RectTransform)canvas.transform;
            ui = new MenuBuilder(art, gameObject);

            // "E   Listen", over the totem's head while the Knight stands close.
            promptRect = MenuKit.Rect("Prompt", canvasRect);
            prompt = promptRect.gameObject.AddComponent<CanvasGroup>();
            prompt.alpha = 0f;
            prompt.blocksRaycasts = false;
            var pill = Pill("Pill", promptRect, 0f);
            promptText = MenuKit.Label("Text", pill, art.Font, "", 28, Vector2.zero, new Vector2(400f, 50f));
            promptText.color = Color.white;

            // The speech bubble: its tail points at the head point, the box sits above it.
            bubbleRect = MenuKit.Rect("Bubble", canvasRect);
            bubble = bubbleRect.gameObject.AddComponent<CanvasGroup>();
            bubble.blocksRaycasts = false;
            Diamond("Tail Edge", bubbleRect, 30f, BubbleEdge);
            bubbleEdge = Box("Box Edge", bubbleRect, BubbleEdge);
            Diamond("Tail", bubbleRect, 24f, BubbleFill);
            bubbleBox = Box("Box", bubbleRect, BubbleFill);
            bubbleText = MenuKit.Label("Line", bubbleBox, art.Font, "", 38, Vector2.zero, new Vector2(800f, 80f));
            bubbleText.rectTransform.anchorMin = bubbleText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            bubbleText.color = Color.white;
            bubbleText.supportRichText = true;
            bubble.gameObject.SetActive(false);

            // The choice: two icons side by side and, later in the run, Leave underneath.
            choicesRect = MenuKit.Rect("Choices", canvasRect);
            choicesRect.anchoredPosition = new Vector2(0f, -250f);
            choices = choicesRect.gameObject.AddComponent<CanvasGroup>();
            var panel = choicesRect.gameObject.AddComponent<Image>();
            panel.sprite = Rounded();
            panel.type = Image.Type.Sliced;
            panel.color = new Color(0f, 0f, 0f, 0.7f);
            panel.raycastTarget = false;
            choicesRect.sizeDelta = new Vector2(860f, 420f);

            maskOption = MakeOption(choicesRect, new Vector2(-200f, 40f), () => Choose(true));
            nailOption = MakeOption(choicesRect, new Vector2(200f, 40f), () => Choose(false));
            leaveButton = ui.Button(choicesRect, "Leave", -160f, Leave);
            MakeExitArrow(choicesRect);
            choices.gameObject.SetActive(false);

            black = MenuKit.FullScreen("Fade", canvasRect, Color.black);
            black.color = new Color(0f, 0f, 0f, 0f);
        }

        Option MakeOption(RectTransform parent, Vector2 position, System.Action onPick)
        {
            var o = new Option();
            var r = MenuKit.Rect("Option", parent);
            o.rect = r;
            r.anchoredPosition = position;
            r.sizeDelta = new Vector2(320f, 300f);

            var hit = r.gameObject.AddComponent<Image>();   // invisible, catches the mouse over the whole option
            hit.color = Color.clear;

            var iconRect = MenuKit.Rect("Icon", r);
            iconRect.anchoredPosition = new Vector2(0f, 45f);
            iconRect.sizeDelta = new Vector2(200f, 180f);
            o.icon = iconRect.gameObject.AddComponent<Image>();
            o.icon.preserveAspect = true;
            o.icon.raycastTarget = false;

            o.name = MenuKit.Label("Name", r, art.Font, "", 34, new Vector2(0f, -78f), new Vector2(320f, 50f));
            o.effect = MenuKit.Label("Effect", r, art.Font, "", 26, new Vector2(0f, -118f), new Vector2(320f, 40f));
            o.effect.color = new Color(0.7f, 0.72f, 0.78f, 1f);

            o.button = r.gameObject.AddComponent<Button>();
            o.button.targetGraphic = hit;
            o.button.transition = Selectable.Transition.None;
            o.button.onClick.AddListener(() => { ui.PlayConfirm(); onPick(); });

            // The HK pointers flank the icon.
            o.item = r.gameObject.AddComponent<MenuItem>();
            o.item.Setup(ui, o.name, () => 100f, new Vector2(0f, 45f));
            return o;
        }

        /// <summary>
        /// A back arrow in the panel's top-left corner: closes the choice without picking, like
        /// Esc / Circle. Mainly for touch screens, which have no Back button.
        /// </summary>
        void MakeExitArrow(RectTransform parent)
        {
            var r = MenuKit.Rect("Exit Arrow", parent);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);   // sticks to the corner as the panel resizes
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(52f, -46f);
            r.sizeDelta = new Vector2(96f, 96f);               // finger-sized hit area

            var hit = r.gameObject.AddComponent<Image>();
            hit.color = Color.clear;

            var iconRect = MenuKit.Rect("Arrow", r);
            iconRect.sizeDelta = new Vector2(58f, 58f);
            var icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = ArrowSprite();
            icon.raycastTarget = false;

            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = icon;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = new ColorBlock
            {
                normalColor = MenuKit.TextIdle,
                highlightedColor = Color.white,
                selectedColor = MenuKit.TextIdle,
                pressedColor = new Color(0.55f, 0.55f, 0.6f, 1f),
                disabledColor = Dimmed,
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            button.navigation = new Navigation { mode = Navigation.Mode.None };   // the pad uses Circle instead
            button.onClick.AddListener(() =>
            {
                if (mode == Mode.Choosing) StartCoroutine(Close());
            });
        }

        static Sprite arrow;

        /// <summary>A white left-pointing arrow (shaft and head, rounded ends) made in code.</summary>
        static Sprite ArrowSprite()
        {
            if (arrow != null) return arrow;
            const int size = 128;
            const float thick = 7f;   // half the stroke width, in pixels
            Vector2 tip = new Vector2(24f, 64f), tail = new Vector2(104f, 64f);
            Vector2 wingUp = new Vector2(58f, 98f), wingDown = new Vector2(58f, 30f);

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
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(Segment(p, tip, tail), Mathf.Min(Segment(p, tip, wingUp), Segment(p, tip, wingDown)));
                byte a = (byte)(Mathf.Clamp01(thick - d + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            arrow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            arrow.hideFlags = HideFlags.DontSave;
            return arrow;
        }

        /// <summary>Distance from p to the line segment a-b.</summary>
        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        void FitBubble()
        {
            float w = Mathf.Max(240f, bubbleText.preferredWidth + 80f);
            const float h = 84f;
            const float edge = 3f;
            bubbleBox.sizeDelta = new Vector2(w, h);
            bubbleEdge.sizeDelta = new Vector2(w + edge * 2f, h + edge * 2f);
            bubbleBox.anchoredPosition = new Vector2(0f, 26f + h * 0.5f);
            bubbleEdge.anchoredPosition = bubbleBox.anchoredPosition;
        }

        static void FitPill(Text t, float padding, float height)
        {
            var pill = (RectTransform)t.transform.parent;
            pill.sizeDelta = new Vector2(t.preferredWidth + padding * 2f, height);
        }

        RectTransform Pill(string name, RectTransform parent, float y)
        {
            var r = MenuKit.Rect(name, parent);
            r.anchoredPosition = new Vector2(0f, y + 40f);
            r.sizeDelta = new Vector2(220f, 64f);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = Rounded();
            img.type = Image.Type.Sliced;
            img.color = BubbleFill;
            img.raycastTarget = false;
            return r;
        }

        static RectTransform Box(string name, RectTransform parent, Color color)
        {
            var r = MenuKit.Rect(name, parent);
            r.pivot = new Vector2(0.5f, 0.5f);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = Rounded();
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return r;
        }

        static void Diamond(string name, RectTransform parent, float size, Color color)
        {
            var r = MenuKit.Rect(name, parent);
            r.anchoredPosition = new Vector2(0f, 26f);
            r.sizeDelta = new Vector2(size, size);
            r.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        /// <summary>A white rounded rectangle made in code, sliced so it stretches to any size.</summary>
        static Sprite Rounded()
        {
            if (rounded != null) return rounded;
            const int size = 64, radius = 22;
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
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            rounded.hideFlags = HideFlags.DontSave;
            return rounded;
        }
    }
}
