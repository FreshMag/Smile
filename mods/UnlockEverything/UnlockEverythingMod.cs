using System.Collections.Generic;
using System.Linq;
using Smile;
using Smile.API;
using UnityEngine;

namespace UnlockEverything
{
    /// <summary>
    /// Every character and hat is available while the mod is on. The unlocks only exist in memory:
    /// what reaches the save file is the player's real progress.
    /// </summary>
    public sealed class UnlockEverythingMod : ModBase
    {
        private static UnlockEverythingMod mod;

        /// <summary>Hats chosen among the ones unlocked by the mod, as "character:hat" numbers. The save can't hold them.</summary>
        private ConfigEntry<string> chosenHats;

        private UnlockedItems items;
        private readonly HashSet<CharacterType> addedCharacters = new HashSet<CharacterType>();
        private readonly Dictionary<CharacterType, HashSet<int>> addedHats = new Dictionary<CharacterType, HashSet<int>>();

        protected override void OnLoad()
        {
            mod = this;
            chosenHats = Config.Hidden("chosenHats", "");
        }

        protected override void OnEnable()
        {
            // The game calls it right after reading the save, before the main menu.
            Patches.Postfix(typeof(GameManager), "UnlockDLCItems", nameof(AfterUnlockDLCItems));
            Patches.Prefix(typeof(DataManager), "SaveUnlockedItemsToDisk", nameof(BeforeSave));
        }

        protected override void OnGameReady() => Unlock();

        protected override void OnDisable()
        {
            if (items == null) return;
            RememberHats();
            RemoveAdded(items);
            Forget();
        }

        private static void AfterUnlockDLCItems() => mod.Unlock();

        private static void BeforeSave(ref UnlockedItems unlockedItems)
        {
            if (unlockedItems == null || unlockedItems != mod.items) return;
            mod.RememberHats();
            var real = JsonUtility.FromJson<UnlockedItems>(JsonUtility.ToJson(unlockedItems));
            mod.RemoveAdded(real);
            unlockedItems = real;
        }

        private void Unlock()
        {
            var game = Game.Manager;
            var current = Game.Settings.UnlockedItems;
            if (current?.unlockedCharacters == null || current.unlockedCharacterHats == null) return;
            // Reading the save creates a new object, without the mod's unlocks.
            if (current != items) Forget();
            items = current;

            foreach (var character in game.characters)
            {
                var type = character.characterType;
                // Characters from DLC depend on owning it: the game takes care of them.
                if (!game.IsCharacterUnlocked(type) && !game.IsCharacterInDLC(type))
                {
                    items.unlockedCharacters.Add(type);
                    addedCharacters.Add(type);
                }
                if (game.IsCharacterUnlocked(type)) UnlockHats(game, type);
            }
            Log.Info("Unlocked " + addedCharacters.Count + " characters and " + addedHats.Values.Sum(h => h.Count) + " hats");
        }

        private void UnlockHats(GameManager game, CharacterType type)
        {
            var owned = HatsOf(items, type);
            if (owned == null) items.unlockedCharacterHats.Add(owned = new UnlockedCharacterHats(type));
            if (!addedHats.TryGetValue(type, out var added)) addedHats[type] = added = new HashSet<int>();
            foreach (var hat in game.hatLibrary)
            {
                // The crown belongs to the winner. Hats from DLC are up to the game, like the characters.
                if (hat.hatType == HatType.None || hat.hatType == HatType.Crown || hat.dlcID != DownloadableContentID.None) continue;
                if (owned.unlockedHats.Contains((int)hat.hatType) || !game.CanCharacterWearHat(type, hat.hatType)) continue;
                owned.unlockedHats.Add((int)hat.hatType);
                added.Add((int)hat.hatType);
            }
            if (Remembered().TryGetValue((int)type, out int chosen) && added.Contains(chosen)) owned.lastSelectedHat = (HatType)chosen;
        }

        /// <summary>Leaves only what the player has really unlocked.</summary>
        private void RemoveAdded(UnlockedItems from)
        {
            from.unlockedCharacters.RemoveAll(addedCharacters.Contains);
            foreach (var pair in addedHats)
            {
                var owned = HatsOf(from, pair.Key);
                if (owned == null) continue;
                owned.unlockedHats.RemoveAll(pair.Value.Contains);
                if (pair.Value.Contains((int)owned.lastSelectedHat)) owned.lastSelectedHat = HatType.None;
            }
        }

        private void RememberHats() => chosenHats.Value = string.Join(",", addedHats
            .Select(pair => new { Character = (int)pair.Key, Hat = (int)HatsOf(items, pair.Key).lastSelectedHat, Added = pair.Value })
            .Where(x => x.Added.Contains(x.Hat))
            .OrderBy(x => x.Character)
            .Select(x => x.Character + ":" + x.Hat).ToArray());

        private Dictionary<int, int> Remembered()
        {
            var result = new Dictionary<int, int>();
            foreach (var pair in chosenHats.Value.Split(','))
            {
                var parts = pair.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out int character) && int.TryParse(parts[1], out int hat)) result[character] = hat;
            }
            return result;
        }

        private static UnlockedCharacterHats HatsOf(UnlockedItems from, CharacterType type)
        {
            // Like the game does: the save can list a character twice, and the first one counts.
            foreach (var hats in from.unlockedCharacterHats) if (hats.characterType == type) return hats;
            return null;
        }

        private void Forget()
        {
            items = null;
            addedCharacters.Clear();
            addedHats.Clear();
        }
    }
}
