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
    /// File della mod (cartella <c>assets/</c>) e sostituzione della grafica del gioco.
    /// I percorsi sono sempre relativi ad <c>assets/</c>. Gli oggetti caricati vengono liberati alla disattivazione.
    /// </summary>
    public sealed class ModAssets
    {
        private readonly ModContext context;
        internal ModAssets(ModContext context) { this.context = context; }

        /// <summary>Percorso completo di un file della mod. Errore chiaro se manca.</summary>
        public string PathOf(string file)
        {
            string root = Path.GetFullPath(Path.Combine(context.Folder, "assets"));
            string path = Path.GetFullPath(Path.Combine(root, file));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Il percorso esce dalla cartella assets: " + file);
            if (!File.Exists(path)) throw new FileNotFoundException("File mancante nella mod: assets/" + file);
            return path;
        }

        public bool Exists(string file) => File.Exists(Path.Combine(context.Folder, "assets", file));

        public string LoadText(string file) => File.ReadAllText(PathOf(file));
        public T LoadJson<T>(string file) => JsonConvert.DeserializeObject<T>(LoadText(file));

        /// <summary>Immagine PNG o JPG.</summary>
        public Texture2D LoadTexture(string file)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileNameWithoutExtension(file) };
            if (!texture.LoadImage(File.ReadAllBytes(PathOf(file)), false))
            {
                Object.Destroy(texture);
                throw new InvalidDataException("Immagine non leggibile: " + file);
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            return Own(texture);
        }

        /// <summary>Immagine pronta per l'interfaccia e per le icone dei power-up.</summary>
        public Sprite LoadSprite(string file, float pixelsPerUnit = 100f)
        {
            var t = LoadTexture(file);
            return Own(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), pixelsPerUnit));
        }

        /// <summary>Modello OBJ (esportabile da Blender).</summary>
        public Mesh LoadMesh(string file) => Own(ObjMesh.Read(PathOf(file)));

        /// <summary>
        /// AssetBundle creato con Unity 2022.3 per Windows: prefab, animazioni, shader, scene.
        /// </summary>
        public AssetBundle LoadBundle(string file)
        {
            var bundle = AssetBundle.LoadFromFile(PathOf(file));
            if (bundle == null) throw new InvalidDataException("AssetBundle non compatibile: " + file);
            context.OnUndo(() => bundle.Unload(false));
            return bundle;
        }

        /// <summary>Affida un oggetto creato dalla mod a Smile, che lo distruggerà alla disattivazione.</summary>
        public T Own<T>(T thing) where T : Object
        {
            context.OnUndo(() => { if (thing != null) Object.Destroy(thing); });
            return thing;
        }

        // ---- Sostituzioni ----

        /// <summary>
        /// Sostituisce ovunque una texture del gioco (personaggi, oggetti, interfaccia).
        /// Stesso effetto senza codice: <c>assets/replace/textures/&lt;nome&gt;.png</c>.
        /// </summary>
        /// <param name="gameTexture">Nome della texture nel gioco, es. <c>Eggplant_DIFF</c>.</param>
        public void ReplaceTexture(string gameTexture, string file) => Replace(AssetSwap.Textures, gameTexture, PathOf(file));

        /// <summary>
        /// Sostituisce ovunque un modello del gioco con un OBJ. Le parti animate dei personaggi ereditano le ossa
        /// dal punto più vicino del modello originale.
        /// Stesso effetto senza codice: <c>assets/replace/models/&lt;nome&gt;.obj</c>.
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
    /// Sostituzione sul posto di texture e modelli: cambia il contenuto dell'oggetto già usato dal gioco, così vale per
    /// tutti i materiali, i prefab e le copie future. L'originale viene conservato per poterlo ripristinare.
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

        /// <summary>Le mappe portano nuovi oggetti: vanno ricontrollate a ogni caricamento.</summary>
        public static void MarkAllDirty() { Textures.dirty = Meshes.dirty = true; }

        /// <summary>Applica le modifiche in sospeso, una volta sola per frame anche se le mod sono tante.</summary>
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
                // L'ultima mod nell'ordine di caricamento vince.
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
            if (owner != null) owner.Run("sostituzione di " + name, action);
            else Plugin.Guard("ripristino di " + name, action);
        }

        protected abstract IEnumerable<Object> FindAll();
        protected abstract object Backup(Object target);
        protected abstract void Write(Object target, string file);
        protected abstract void Restore(Object target, object original);

        private sealed class TextureSwap : AssetSwap
        {
            protected override IEnumerable<Object> FindAll() => Resources.FindObjectsOfTypeAll<Texture2D>();
            protected override object Backup(Object target) => TextureTools.ToPng((Texture2D)target);
            protected override void Restore(Object target, object original) => Load((Texture2D)target, (byte[])original, "copia originale");
            protected override void Write(Object target, string file) => Load((Texture2D)target, File.ReadAllBytes(file), Path.GetFileName(file));

            private static void Load(Texture2D target, byte[] image, string source)
            {
                if (!target.LoadImage(image, false)) throw new InvalidDataException("Immagine non leggibile: " + source);
            }
        }

        private sealed class MeshSwap : AssetSwap
        {
            protected override IEnumerable<Object> FindAll() => Resources.FindObjectsOfTypeAll<Mesh>();

            protected override object Backup(Object target)
            {
                var mesh = (Mesh)target;
                if (!mesh.isReadable) throw new InvalidOperationException("Il gioco non permette di leggere questo modello");
                var copy = Object.Instantiate(mesh);
                copy.name = mesh.name + " (originale)";
                copy.hideFlags = HideFlags.HideAndDontSave;
                return copy;
            }

            protected override void Restore(Object target, object original) => Copy((Mesh)original, (Mesh)target, null);

            protected override void Write(Object target, string file)
            {
                var mesh = (Mesh)target;
                var replacement = ObjMesh.Read(file);
                // Il gioco assegna un materiale per parte: le parti in più non si vedrebbero.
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

    /// <summary>Operazioni sulle texture, anche su quelle che il gioco tiene solo nella scheda video.</summary>
    public static class TextureTools
    {
        /// <summary>Copia leggibile e modificabile di una texture qualsiasi.</summary>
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
