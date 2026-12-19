using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Smile.API
{
    /// <summary>
    /// The mod's files (<c>assets/</c> folder) and replacement of the game's graphics.
    /// Paths are always relative to <c>assets/</c>. Loaded objects are released when the mod is turned off.
    /// </summary>
    public sealed class ModAssets
    {
        private readonly ModContext context;
        internal ModAssets(ModContext context) { this.context = context; }

        /// <summary>Full path of one of the mod's files. Fails with a clear error if it is missing.</summary>
        public string PathOf(string file)
        {
            string root = Path.GetFullPath(Path.Combine(context.Folder, "assets"));
            string path = Path.GetFullPath(Path.Combine(root, file));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The path leaves the assets folder: " + file);
            if (!File.Exists(path)) throw new FileNotFoundException("File missing from the mod:assets/" + file);
            return path;
        }

        public bool Exists(string file) => File.Exists(Path.Combine(context.Folder, "assets", file));

        public string LoadText(string file) => File.ReadAllText(PathOf(file));
        public T LoadJson<T>(string file) => JsonConvert.DeserializeObject<T>(LoadText(file));

        /// <summary>PNG or JPG image.</summary>
        public Texture2D LoadTexture(string file)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileNameWithoutExtension(file) };
            if (!texture.LoadImage(File.ReadAllBytes(PathOf(file)), false))
            {
                Object.Destroy(texture);
                throw new InvalidDataException("Unreadable image: " + file);
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            return Own(texture);
        }

        /// <summary>Image ready for the interface and for power-up icons.</summary>
        public Sprite LoadSprite(string file, float pixelsPerUnit = 100f)
        {
            var t = LoadTexture(file);
            return Own(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), pixelsPerUnit));
        }

        /// <summary>OBJ model (can be exported from Blender).</summary>
        public Mesh LoadMesh(string file) => Own(ObjMesh.Read(PathOf(file)));

        /// <summary>
        /// AssetBundle made with Unity 2022.3 for Windows: prefabs, animations, shaders, scenes.
        /// </summary>
        public AssetBundle LoadBundle(string file)
        {
            var bundle = AssetBundle.LoadFromFile(PathOf(file));
            if (bundle == null) throw new InvalidDataException("Incompatible AssetBundle: " + file);
            context.OnUndo(() => bundle.Unload(false));
            return bundle;
        }

        /// <summary>Hands an object created by the mod over to Smile, which destroys it when the mod is turned off.</summary>
        public T Own<T>(T thing) where T : Object
        {
            context.OnUndo(() => { if (thing != null) Object.Destroy(thing); });
            return thing;
        }

        // ---- Replacements ----

        /// <summary>
        /// Replaces a game texture everywhere (characters, objects, interface).
        /// Same effect without code: <c>assets/replace/textures/&lt;name&gt;.png</c>.
        /// </summary>
        /// <param name="gameTexture">Name of the texture in the game, e.g. <c>Eggplant_DIFF</c>.</param>
        public void ReplaceTexture(string gameTexture, string file) => Replace(AssetSwap.Textures, gameTexture, PathOf(file));

        /// <summary>
        /// Replaces a game model everywhere with an OBJ. Animated character parts inherit their bones
        /// from the closest point of the original model.
        /// Same effect without code: <c>assets/replace/models/&lt;name&gt;.obj</c>.
        /// </summary>
        public void ReplaceMesh(string gameMesh, string file) => Replace(AssetSwap.Meshes, gameMesh, PathOf(file));

        private void Replace(AssetSwap kind, string name, string path)
        {
            kind.Add(context, name, path);
            context.OnUndo(() => kind.Remove(context, name));
        }

        internal void ApplyReplaceFolder()
        {
            string root = Path.Combine(context.Folder, "assets", "replace");
            if (!Directory.Exists(root)) return;
            foreach (var f in Files(root, "textures", "*.png")) Replace(AssetSwap.Textures, Path.GetFileNameWithoutExtension(f), f);
            foreach (var f in Files(root, "models", "*.obj")) Replace(AssetSwap.Meshes, Path.GetFileNameWithoutExtension(f), f);
            string assets = Path.Combine(context.Folder, "assets") + Path.DirectorySeparatorChar;
            foreach (var f in Files(root, "sounds", "*.*"))
            {
                string inside = Path.ChangeExtension(f, null).Substring(Path.Combine(root, "sounds").Length + 1).Replace('\\', '/');
                context.Audio.Replace("event:/" + inside, f.Substring(assets.Length));
            }
        }

        private static IEnumerable<string> Files(string root, string folder, string pattern)
        {
            string dir = Path.Combine(root, folder);
            return Directory.Exists(dir) ? Directory.GetFiles(dir, pattern, SearchOption.AllDirectories) : new string[0];
        }
    }

    /// <summary>
    /// In-place replacement of textures and models: it changes the contents of the object the game already uses, so it applies
    /// to every material, prefab and future copy. The original is kept so that it can be restored.
    /// </summary>
    internal abstract class AssetSwap
    {
        public static readonly AssetSwap Textures = new TextureSwap();
        public static readonly AssetSwap Meshes = new MeshSwap();

        private sealed class Request { public ModContext Owner; public string File; }
        private sealed class Changed { public Object Target; public object Original; public string File; }

        private readonly Dictionary<string, List<Request>> requests = new Dictionary<string, List<Request>>();
        private readonly Dictionary<int, Changed> changed = new Dictionary<int, Changed>();
        private bool dirty;

        public void Add(ModContext owner, string name, string file)
        {
            if (!requests.TryGetValue(name, out var list)) requests[name] = list = new List<Request>();
            list.RemoveAll(r => r.Owner == owner);
            list.Add(new Request { Owner = owner, File = file });
            dirty = true;
        }

        public void Remove(ModContext owner, string name)
        {
            if (!requests.TryGetValue(name, out var list)) return;
            list.RemoveAll(r => r.Owner == owner);
            if (list.Count == 0) requests.Remove(name);
            dirty = true;
        }

        /// <summary>Maps bring in new objects: they must be checked again on every load.</summary>
        public static void MarkAllDirty() { Textures.dirty = Meshes.dirty = true; }

        /// <summary>Applies pending changes, only once per frame however many mods there are.</summary>
        public static void Flush() { Textures.Apply(); Meshes.Apply(); }

        private void Apply()
        {
            if (!dirty) return;
            dirty = false;
            if (requests.Count == 0 && changed.Count == 0) return;

            foreach (var id in changed.Where(c => c.Value.Target == null).Select(c => c.Key).ToList()) changed.Remove(id);
            foreach (var entry in changed.Values.ToList())
            {
                if (requests.ContainsKey(entry.Target.name)) continue;
                Guarded(null, entry.Target.name, () => Restore(entry.Target, entry.Original));
                changed.Remove(entry.Target.GetInstanceID());
            }
            if (requests.Count == 0) return;
            foreach (var target in FindAll())
            {
                if (target == null || !requests.TryGetValue(target.name, out var list)) continue;
                // The last mod in the load order wins.
                var winner = list[list.Count - 1];
                bool known = changed.TryGetValue(target.GetInstanceID(), out var entry);
                if (known && entry.File == winner.File) continue;
                Guarded(winner.Owner, target.name, () =>
                {
                    if (!known) entry = new Changed { Target = target, Original = Backup(target) };
                    changed[target.GetInstanceID()] = entry;
                    if (known) Restore(target, entry.Original);
                    Write(target, winner.File);
                    entry.File = winner.File;
                });
            }
        }

        private static void Guarded(ModContext owner, string name, Action action)
        {
            if (owner != null) owner.Run("replacement of " + name, action);
            else Plugin.Guard("restoring " + name, action);
        }

        protected abstract IEnumerable<Object> FindAll();
        protected abstract object Backup(Object target);
        protected abstract void Write(Object target, string file);
        protected abstract void Restore(Object target, object original);

        private sealed class TextureSwap : AssetSwap
        {
            protected override IEnumerable<Object> FindAll() => Resources.FindObjectsOfTypeAll<Texture2D>();
            protected override object Backup(Object target) => TextureTools.ToPng((Texture2D)target);
            protected override void Restore(Object target, object original) => Load((Texture2D)target, (byte[])original, "original copy");
            protected override void Write(Object target, string file) => Load((Texture2D)target, File.ReadAllBytes(file), Path.GetFileName(file));

            private static void Load(Texture2D target, byte[] image, string source)
            {
                if (!target.LoadImage(image, false)) throw new InvalidDataException("Unreadable image: " + source);
            }
        }

        private sealed class MeshSwap : AssetSwap
        {
            protected override IEnumerable<Object> FindAll() => Resources.FindObjectsOfTypeAll<Mesh>();

            protected override object Backup(Object target)
            {
                var mesh = (Mesh)target;
                if (!mesh.isReadable) throw new InvalidOperationException("The game doesn't allow this model to be read");
                var copy = Object.Instantiate(mesh);
                copy.name = mesh.name + " (original)";
                copy.hideFlags = HideFlags.HideAndDontSave;
                return copy;
            }

            protected override void Restore(Object target, object original) => Copy((Mesh)original, (Mesh)target, null);

            protected override void Write(Object target, string file)
            {
                var mesh = (Mesh)target;
                var replacement = ObjMesh.Read(file);
                // The game assigns one material per part: extra parts wouldn't be visible.
                if (replacement.subMeshCount > mesh.subMeshCount)
                {
                    var all = Enumerable.Range(0, replacement.subMeshCount).SelectMany(i => replacement.GetTriangles(i)).ToArray();
                    if (mesh.subMeshCount == 1) { replacement.subMeshCount = 1; replacement.SetTriangles(all, 0); }
                }
                Copy(replacement, mesh, mesh.boneWeights.Length > 0 ? NearestWeights(mesh, replacement.vertices) : null);
                Object.Destroy(replacement);
            }

            private static BoneWeight[] NearestWeights(Mesh original, Vector3[] vertices)
            {
                var from = original.vertices;
                var weights = original.boneWeights;
                var result = new BoneWeight[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    int best = 0;
                    float distance = float.MaxValue;
                    for (int k = 0; k < from.Length; k++)
                    {
                        float d = (from[k] - vertices[i]).sqrMagnitude;
                        if (d < distance) { distance = d; best = k; }
                    }
                    result[i] = weights[best];
                }
                return result;
            }

            private static void Copy(Mesh from, Mesh to, BoneWeight[] weights)
            {
                var poses = to.bindposes;
                to.Clear();
                to.indexFormat = from.indexFormat;
                to.vertices = from.vertices;
                to.normals = from.normals;
                to.tangents = from.tangents;
                to.uv = from.uv;
                to.uv2 = from.uv2;
                to.colors32 = from.colors32;
                to.boneWeights = weights ?? from.boneWeights;
                to.bindposes = weights != null ? poses : from.bindposes;
                to.subMeshCount = from.subMeshCount;
                for (int i = 0; i < from.subMeshCount; i++) to.SetTriangles(from.GetTriangles(i), i);
                to.RecalculateBounds();
            }
        }
    }

    /// <summary>Operations on textures, including the ones the game only keeps on the graphics card.</summary>
    public static class TextureTools
    {
        /// <summary>Readable and editable copy of any texture.</summary>
        public static Texture2D ReadableCopy(Texture source)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false) { name = source.name };
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        public static byte[] ToPng(Texture source)
        {
            var copy = ReadableCopy(source);
            var png = copy.EncodeToPNG();
            Object.Destroy(copy);
            return png;
        }
    }
}
