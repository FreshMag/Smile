using System.Collections.Generic;
using UnityEngine;

namespace Smile.API
{
    /// <summary>Punti del personaggio a cui agganciare un modello.</summary>
    public enum BodyPart { Head, Face, Neck, LeftHand, RightHand, Hip }

    /// <summary>Modelli 3D: oggetti in scena, accessori, aspetto dei personaggi.</summary>
    public sealed class ModModels
    {
        private readonly ModContext context;
        private readonly Dictionary<Character, Vector3> scaled = new Dictionary<Character, Vector3>();
        private readonly Dictionary<Character, Material> skinned = new Dictionary<Character, Material>();

        internal ModModels(ModContext context) { this.context = context; }

        /// <summary>
        /// Crea un oggetto visibile da una mesh, con lo stesso materiale "cartoon" dei cappelli del gioco.
        /// Il piano di gioco è X/Y; Z negativo è verso l'alto, cioè verso la telecamera.
        /// </summary>
        public GameObject Create(Mesh mesh, Texture2D texture = null, Color? color = null)
        {
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(ToonMaterial()) { name = mesh.name, mainTexture = texture != null ? texture : Texture2D.whiteTexture };
            material.color = color ?? Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            context.Assets.Own(material);
            return context.Assets.Own(go);
        }

        private static Material ToonMaterial() =>
            Game.Manager.GetHat(HatType.Chef).hatPrefab.GetComponentInChildren<Renderer>(true).sharedMaterial;

        /// <summary>Aggancia una copia di un oggetto a un personaggio. Segue le animazioni e sparisce con la mod.</summary>
        public GameObject Attach(Player player, GameObject model, BodyPart part,
            Vector3 offset = default, Vector3 rotation = default, float scale = 1f)
        {
            var copy = Object.Instantiate(model, Joint(player.character, part), false);
            copy.transform.localPosition = offset;
            copy.transform.localRotation = Quaternion.Euler(rotation);
            copy.transform.localScale = Vector3.one * scale;
            copy.SetActive(true);
            SetLayer(copy.transform, player.character.gameObject.layer);
            return context.Assets.Own(copy);
        }

        public static Transform Joint(Character character, BodyPart part)
        {
            switch (part)
            {
                case BodyPart.Head: return character.hatJoint;
                case BodyPart.Face: return character.faceJoint;
                case BodyPart.Neck: return character.neckJoint;
                case BodyPart.LeftHand: return character.leftHandJoint;
                case BodyPart.RightHand: return character.rightHandJoint;
                default: return character.hipJoint;
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        /// <summary>Ingrandisce o rimpicciolisce il personaggio (solo l'aspetto: le collisioni non cambiano). 1 = normale.</summary>
        public void SetScale(Player player, float factor)
        {
            var character = player.character;
            if (!scaled.TryGetValue(character, out var original))
            {
                scaled[character] = original = character.transform.localScale;
                context.OnUndo(() => { if (character != null) character.transform.localScale = original; scaled.Remove(character); });
            }
            character.transform.localScale = original * factor;
        }

        /// <summary>
        /// Cambia la texture del corpo di un solo giocatore; <c>null</c> per tornare all'originale.
        /// Per cambiare un personaggio ovunque si usa <see cref="ModAssets.ReplaceTexture"/>.
        /// </summary>
        public void SetSkin(Player player, Texture2D texture)
        {
            var character = player.character;
            if (!skinned.TryGetValue(character, out var original))
            {
                skinned[character] = original = character._bodyMatNormal;
                context.OnUndo(() => { if (character != null) Dress(character, original); skinned.Remove(character); });
            }
            Dress(character, texture == null ? original : context.Assets.Own(new Material(original) { mainTexture = texture }));
        }

        private static void Dress(Character character, Material material)
        {
            character._bodyMatNormal = material;
            if (character.IsBurnt) return;
            foreach (var bit in character.colorableBits) bit.material = character.BodyMatNormal;
        }
    }
}
