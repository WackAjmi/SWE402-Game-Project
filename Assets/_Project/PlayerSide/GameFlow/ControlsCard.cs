using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hollow.PlayerSide.GameFlow
{
    /// <summary>
    /// The controls screen: a picture of the controller, and a list of
    /// every action with its gamepad button and keyboard key. The buttons and keys are read from the
    /// PlayerControls bindings, so the screen stays right if they change. Built in code like the other menus;
    /// the title screen shows it after Start Game.
    /// </summary>
    public static class ControlsCard
    {
        struct Row
        {
            public string label, action, padText, keys;
            public Row(string label, string action, string padText = null, string keys = null)
            { this.label = label; this.action = action; this.padText = padText; this.keys = keys; }
        }

        static readonly Row[] Rows =
        {
            new Row("Move", "Player/Move", "Left Stick", "WASD / Arrows"),
            new Row("Jump", "Player/Jump"),
            new Row("Attack", "Player/Attack"),
            new Row("Dash", "Player/Dash"),
            new Row("Heal", "Player/Focus"),
            new Row("Interact", "Player/Interact"),
            new Row("Pause", null, "Options", "Esc"),
        };

        // Layout, in the 1920 x 1080 reference canvas (centre = 0,0).
        const float TitleY = 400f, FleurTopY = 470f, DividerY = 330f;
        static readonly Vector2 ControllerPos = new Vector2(-440f, 15f);
        const float ControllerWidth = 660f;
        const float LegendX = 0f, LegendTop = 235f, RowStep = 72f, HeaderY = 300f;
        const float IconX = 40f, NameX = 130f, KeyX = 500f, RowIcon = 54f, RowShoulderIcon = 72f;

        static readonly Color HeaderColour = new Color(0.55f, 0.55f, 0.6f, 1f);
        static readonly Color NameColour = new Color(0.93f, 0.93f, 0.95f, 1f);
        static readonly Color KeyColour = new Color(0.66f, 0.66f, 0.7f, 1f);

        /// <summary>Builds the screen's content under parent (a full-screen rect). Returns its root.</summary>
        public static RectTransform Build(Transform parent, MenuArt art)
        {
            var root = MenuKit.Stretch(MenuKit.Rect("Controls Card", parent));

            MenuKit.Picture("Fleur Top", root, art.menuFleurTop, new Vector2(0f, FleurTopY), 420f);
            var title = MenuKit.Label("Title", root, art.Font, "CONTROLS", 72, new Vector2(0f, TitleY), new Vector2(1000f, 100f));
            title.color = Color.white;
            MenuKit.Picture("Divider", root, art.divider, new Vector2(0f, DividerY), 1100f);

            MenuKit.Picture("Controller", root, art.controllerOutline, ControllerPos, ControllerWidth);
            var actions = InputSystem.actions;

            MenuKit.Label("Pad Header", root, art.Font, "Controller", 26, new Vector2(LegendX + IconX, HeaderY),
                          new Vector2(240f, 40f)).color = HeaderColour;
            MenuKit.Label("Key Header", root, art.Font, "Keyboard", 26, new Vector2(LegendX + KeyX + 200f, HeaderY),
                          new Vector2(400f, 40f), TextAnchor.MiddleLeft).color = HeaderColour;

            for (int i = 0; i < Rows.Length; i++)
            {
                var row = Rows[i];
                float y = LegendTop - i * RowStep;
                var action = row.action != null && actions != null ? actions.FindAction(row.action, false) : null;

                // Gamepad: the button's picture, or its name when there's no picture for it.
                int padIndex = -1;
                string control = action != null ? PadControl(action, out padIndex) : null;
                Sprite icon = IconFor(art, control);
                if (icon != null)
                {
                    bool shoulder = control == "rightTrigger";
                    MenuKit.Picture(row.label + " Button", root, icon, new Vector2(LegendX + IconX, y), shoulder ? RowShoulderIcon : RowIcon);
                }
                else
                {
                    string padText = row.padText ?? (action != null && control != null ? action.GetBindingDisplayString(padIndex) : "");
                    MenuKit.Label(row.label + " Button", root, art.Font, padText, 22, new Vector2(LegendX + IconX, y),
                                  new Vector2(200f, 40f)).color = KeyColour;
                }

                MenuKit.Label(row.label, root, art.Font, row.label, 36, new Vector2(LegendX + NameX + 150f, y),
                              new Vector2(300f, 50f), TextAnchor.MiddleLeft).color = NameColour;

                string keys = row.keys ?? (action != null ? KeyboardKeys(action) : "");
                MenuKit.Label(row.label + " Keys", root, art.Font, keys, 28, new Vector2(LegendX + KeyX + 200f, y),
                              new Vector2(400f, 50f), TextAnchor.MiddleLeft).color = KeyColour;
            }
            return root;
        }

        /// <summary>The gamepad control bound to the action, e.g. "buttonSouth".</summary>
        static string PadControl(InputAction action, out int index)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var b = action.bindings[i];
                if (b.isComposite || b.isPartOfComposite || string.IsNullOrEmpty(b.effectivePath)) continue;
                if (b.effectivePath.StartsWith("<Gamepad>/")) { index = i; return b.effectivePath.Substring("<Gamepad>/".Length); }
            }
            index = -1;
            return null;
        }

        static Sprite IconFor(MenuArt art, string control)
        {
            switch (control)
            {
                case "buttonSouth": return art.buttonCross;
                case "buttonWest": return art.buttonSquare;
                case "buttonNorth": return art.buttonTriangle;
                case "buttonEast": return art.buttonCircle;
                case "rightTrigger": return art.buttonR2;
                default: return null;
            }
        }

        /// <summary>Every keyboard and mouse binding of the action, e.g. "Enter / LMB".</summary>
        static string KeyboardKeys(InputAction action)
        {
            var names = new List<string>();
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var b = action.bindings[i];
                if (b.isComposite || b.isPartOfComposite || string.IsNullOrEmpty(b.effectivePath)) continue;
                if (!b.effectivePath.StartsWith("<Keyboard>/") && !b.effectivePath.StartsWith("<Mouse>/")) continue;
                string name = action.GetBindingDisplayString(i);
                if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
            }
            return string.Join(" / ", names);
        }
    }
}
