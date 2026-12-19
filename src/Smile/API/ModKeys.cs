using System;
using System.Collections.Generic;
using System.Linq;
using Rewired;
using UnityEngine;

namespace Smile.API
{
    /// <summary>Gamepad buttons, the same for every controller the game recognizes.</summary>
    public enum PadButton
    {
        None, A, B, X, Y, LeftBumper, RightBumper, LeftTrigger, RightTrigger, LeftStick, RightStick,
        DPadUp, DPadDown, DPadLeft, DPadRight, Back, Start,
    }

    /// <summary>
    /// A mod's key. It has one value for each of the game's two keyboard layouts (Keyboard 1 and Keyboard 2 in the options)
    /// and one for the gamepad, because several people can play together.
    /// </summary>
    public sealed class KeyBind
    {
        internal KeyBind(string id, string label, ConfigEntry<KeyCode> one, ConfigEntry<KeyCode> two, ConfigEntry<PadButton> pad)
        {
            Id = id; Label = label; KeyboardOne = one; KeyboardTwo = two; Gamepad = pad;
        }

        public string Id { get; }
        public string Label { get; }
        public ConfigEntry<KeyCode> KeyboardOne { get; }
        public ConfigEntry<KeyCode> KeyboardTwo { get; }
        public ConfigEntry<PadButton> Gamepad { get; }
        /// <summary>The mod placed it in one of its menus: it must not be repeated at the bottom of the page.</summary>
        internal bool InMenu;

        /// <summary>Goes back to the default keys.</summary>
        public void Reset() { KeyboardOne.Reset(); KeyboardTwo.Reset(); Gamepad.Reset(); }

        /// <summary>True while the player holds the key. Always false for bots.</summary>
        public bool IsHeld(global::Player player) => Check(player, Input.GetKey, b => b.value);
        /// <summary>True only on the frame it is pressed: use it in <see cref="ModBase.OnUpdate"/>.</summary>
        public bool WasPressed(global::Player player) => Check(player, Input.GetKeyDown, b => b.justPressed);
        /// <summary>True only on the frame it is released.</summary>
        public bool WasReleased(global::Player player) => Check(player, Input.GetKeyUp, b => b.justReleased);

        /// <summary>Same as <see cref="WasPressed"/>, but for anyone and in menus too.</summary>
        public bool WasPressedByAnyone() =>
            Input.GetKeyDown(KeyboardOne) || Input.GetKeyDown(KeyboardTwo)
            || ReInput.isReady && ReInput.controllers.Joysticks.Any(j => Pad(j, Gamepad, b => b.justPressed));

        private bool Check(global::Player player, Func<KeyCode, bool> key, Func<IControllerTemplateButton, bool> pad)
        {
            if (player == null || !player.IsHuman()) return false;
            var controllers = player.playerInput.rewiredController.rewiredPlayer.controllers;
            if (controllers.hasKeyboard)
            {
                if (key(KeyboardOne) && Uses(controllers, SettingsManager.Rewired_MapID_Keyboard_One)) return true;
                if (key(KeyboardTwo) && Uses(controllers, SettingsManager.Rewired_MapID_Keyboard_Two)) return true;
            }
            var joysticks = controllers.Joysticks;
            for (int i = 0; i < joysticks.Count; i++)
                if (Pad(joysticks[i], Gamepad, pad)) return true;
            return false;
        }

        private static bool Uses(Rewired.Player.ControllerHelper controllers, int mapCategory)
        {
            var map = controllers.maps.GetFirstMapInCategory(ControllerType.Keyboard, 0, mapCategory);
            return map != null && map.enabled;
        }

        internal static bool Pad(Joystick joystick, PadButton button, Func<IControllerTemplateButton, bool> test)
        {
            if (button == PadButton.None) return false;
            var pad = joystick.GetTemplate<IGamepadTemplate>();
            if (pad == null) return false;
            var source = Button(pad, button);
            return source != null && test(source);
        }

        private static IControllerTemplateButton Button(IGamepadTemplate pad, PadButton button)
        {
            switch (button)
            {
                case PadButton.A: return pad.a;
                case PadButton.B: return pad.b;
                case PadButton.X: return pad.x;
                case PadButton.Y: return pad.y;
                case PadButton.LeftBumper: return pad.leftBumper;
                case PadButton.RightBumper: return pad.rightBumper;
                case PadButton.LeftTrigger: return pad.leftTrigger.AsButton;
                case PadButton.RightTrigger: return pad.rightTrigger.AsButton;
                case PadButton.LeftStick: return pad.leftStick.press;
                case PadButton.RightStick: return pad.rightStick.press;
                case PadButton.DPadUp: return pad.dPad.up;
                case PadButton.DPadDown: return pad.dPad.down;
                case PadButton.DPadLeft: return pad.dPad.left;
                case PadButton.DPadRight: return pad.dPad.right;
                case PadButton.Back: return pad.back;
                case PadButton.Start: return pad.start;
                default: return null;
            }
        }
    }

    /// <summary>The mod's keys. Define them in <see cref="ModBase.OnLoad"/>; players change them in the Mods menu.</summary>
    public sealed class ModKeys
    {
        private readonly ModContext context;
        private readonly List<KeyBind> all = new List<KeyBind>();

        internal ModKeys(ModContext context) { this.context = context; }

        public IReadOnlyList<KeyBind> All => all;

        /// <summary>Defines a key.</summary>
        /// <param name="id">Internal name, used in the settings file.</param>
        /// <param name="label">Text shown (or translation key).</param>
        /// <param name="keyboardOne">Key for whoever uses Keyboard 1.</param>
        /// <param name="keyboardTwo">Key for whoever uses Keyboard 2. Someone playing alone on the keyboard can use both.</param>
        /// <param name="gamepad">Gamepad button. Not used by the game: pressed sticks and Back.</param>
        public KeyBind Add(string id, string label, KeyCode keyboardOne, KeyCode keyboardTwo = KeyCode.None, PadButton gamepad = PadButton.None)
        {
            var bind = new KeyBind(id, label,
                Entry("key." + id + ".keyboard1", keyboardOne),
                Entry("key." + id + ".keyboard2", keyboardTwo),
                Entry("key." + id + ".gamepad", gamepad));
            all.Add(bind);
            return bind;
        }

        private ConfigEntry<T> Entry<T>(string key, T initial) where T : struct, Enum
        {
            var entry = context.Config.Choice(key, initial, key);
            entry.Visible = false;
            return entry;
        }

        internal void ResetAll() { foreach (var b in all) b.Reset(); }

        /// <summary>Readable name of a key, as the game writes it.</summary>
        public static string NameOf(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.None: return Texts.NoKey;
                case KeyCode.LeftShift: return Texts.LeftShift;
                case KeyCode.RightShift: return Texts.RightShift;
                case KeyCode.LeftControl: return Texts.LeftCtrl;
                case KeyCode.RightControl: return Texts.RightCtrl;
                case KeyCode.Space: return Texts.Space;
            }
            string name = Game.IsReady ? ControllerGlyphs.GetKeyboardKeyName((KeyboardKeyCode)(int)key) : null;
            return string.IsNullOrEmpty(name) ? key.ToString() : name;
        }

        public static string NameOf(PadButton button)
        {
            switch (button)
            {
                case PadButton.None: return Texts.NoKey;
                case PadButton.LeftBumper: return "LB";
                case PadButton.RightBumper: return "RB";
                case PadButton.LeftTrigger: return "LT";
                case PadButton.RightTrigger: return "RT";
                case PadButton.LeftStick: return Texts.LeftStick;
                case PadButton.RightStick: return Texts.RightStick;
                default: return button.ToString();
            }
        }
    }
}
