using System;
using System.Collections.Generic;
using System.Linq;
using Rewired;
using UnityEngine;

namespace Smile.API
{
    /// <summary>Pulsanti del gamepad, uguali per tutti i controller riconosciuti dal gioco.</summary>
    public enum PadButton
    {
        None, A, B, X, Y, LeftBumper, RightBumper, LeftTrigger, RightTrigger, LeftStick, RightStick,
        DPadUp, DPadDown, DPadLeft, DPadRight, Back, Start,
    }

    /// <summary>
    /// Tasto di una mod. Ha un valore per ognuna delle due tastiere del gioco (Tastiera 1 e Tastiera 2 delle opzioni)
    /// e uno per il gamepad, perché più persone possono giocare insieme.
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
        /// <summary>La mod lo ha messo in uno dei suoi menu: non va ripetuto in fondo alla pagina.</summary>
        internal bool InMenu;

        /// <summary>Torna ai tasti iniziali.</summary>
        public void Reset() { KeyboardOne.Reset(); KeyboardTwo.Reset(); Gamepad.Reset(); }

        /// <summary>Vero finché il giocatore tiene premuto il tasto. Sempre falso per i bot.</summary>
        public bool IsHeld(global::Player player) => Check(player, Input.GetKey, b => b.value);
        /// <summary>Vero solo nel frame in cui viene premuto: da usare in <see cref="ModBase.OnUpdate"/>.</summary>
        public bool WasPressed(global::Player player) => Check(player, Input.GetKeyDown, b => b.justPressed);
        /// <summary>Vero solo nel frame in cui viene rilasciato.</summary>
        public bool WasReleased(global::Player player) => Check(player, Input.GetKeyUp, b => b.justReleased);

        /// <summary>Come <see cref="WasPressed"/>, ma per chiunque e anche nei menu.</summary>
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

    /// <summary>Tasti della mod. Si definiscono in <see cref="ModBase.OnLoad"/> e si cambiano dal menu Mods.</summary>
    public sealed class ModKeys
    {
        private readonly ModContext context;
        private readonly List<KeyBind> all = new List<KeyBind>();

        internal ModKeys(ModContext context) { this.context = context; }

        public IReadOnlyList<KeyBind> All => all;

        /// <summary>Definisce un tasto.</summary>
        /// <param name="id">Nome interno, usato nel file di configurazione.</param>
        /// <param name="label">Testo mostrato (o chiave di traduzione).</param>
        /// <param name="keyboardOne">Tasto per chi usa la Tastiera 1.</param>
        /// <param name="keyboardTwo">Tasto per chi usa la Tastiera 2. Chi gioca da solo alla tastiera può usarli entrambi.</param>
        /// <param name="gamepad">Pulsante del gamepad. Liberi nel gioco: levette premute e Back.</param>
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

        /// <summary>Nome leggibile di un tasto, con le scritte usate dal gioco.</summary>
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
