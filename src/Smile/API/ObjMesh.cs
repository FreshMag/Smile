using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Smile.API
{
    /// <summary>
    /// Lettura e scrittura di modelli Wavefront OBJ, il formato più semplice da scambiare con Blender.
    /// Nell'OBJ l'asse X è invertito rispetto a Unity: esportando e reimportando si torna al punto di partenza.
    /// </summary>
    public static class ObjMesh
    {
        public static Mesh Read(string path)
        {
            var positions = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var vertices = new List<Vector3>();
            var vertexUv = new List<Vector2>();
            var vertexNormals = new List<Vector3>();
            var known = new Dictionary<string, int>();
            var parts = new List<List<int>> { new List<int>() };
            var partByMaterial = new Dictionary<string, List<int>>();
            var current = parts[0];
            bool allNormals = true;

            float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

            int Corner(string token)
            {
                if (known.TryGetValue(token, out int at)) return at;
                var f = token.Split('/');
                int Pick(int k, int count)
                {
                    if (f.Length <= k || f[k].Length == 0) return -1;
                    int i = int.Parse(f[k], CultureInfo.InvariantCulture);
                    return i < 0 ? count + i : i - 1;
                }
                int v = Pick(0, positions.Count), t = Pick(1, uvs.Count), n = Pick(2, normals.Count);
                vertices.Add(positions[v]);
                vertexUv.Add(t >= 0 ? uvs[t] : Vector2.zero);
                if (n >= 0) vertexNormals.Add(normals[n]); else { vertexNormals.Add(Vector3.up); allNormals = false; }
                return known[token] = vertices.Count - 1;
            }

            int line = 0;
            foreach (var raw in File.ReadLines(path))
            {
                line++;
                var p = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                try
                {
                    switch (p[0])
                    {
                        case "v": positions.Add(new Vector3(-F(p[1]), F(p[2]), F(p[3]))); break;
                        case "vt": uvs.Add(new Vector2(F(p[1]), F(p[2]))); break;
                        case "vn": normals.Add(new Vector3(-F(p[1]), F(p[2]), F(p[3]))); break;
                        case "usemtl":
                            string material = raw.Trim().Substring(6).Trim();
                            if (!partByMaterial.TryGetValue(material, out current))
                            {
                                current = partByMaterial.Count == 0 && parts[0].Count == 0 ? parts[0] : new List<int>();
                                if (current != parts[0]) parts.Add(current);
                                partByMaterial[material] = current;
                            }
                            break;
                        case "f":
                            int first = Corner(p[1]), previous = Corner(p[2]);
                            for (int i = 3; i < p.Length; i++)
                            {
                                int next = Corner(p[i]);
                                // L'asse invertito ribalta le facce: si inverte anche il verso dei vertici.
                                current.Add(first); current.Add(next); current.Add(previous);
                                previous = next;
                            }
                            break;
                    }
                }
                catch (Exception e) when (e is FormatException || e is ArgumentOutOfRangeException || e is IndexOutOfRangeException)
                {
                    throw new InvalidDataException(Path.GetFileName(path) + ", riga " + line + ": contenuto OBJ non valido");
                }
            }
            if (vertices.Count == 0) throw new InvalidDataException(Path.GetFileName(path) + ": nessuna faccia nel modello");

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertexUv);
            mesh.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i);
            if (allNormals) mesh.SetNormals(vertexNormals); else mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Write(Mesh mesh, string path)
        {
            var text = new StringBuilder("# Boomerang Fu: " + mesh.name + "\no " + mesh.name.Replace(' ', '_') + "\n");
            string N(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);
            foreach (var v in mesh.vertices) text.Append("v ").Append(N(-v.x)).Append(' ').Append(N(v.y)).Append(' ').Append(N(v.z)).Append('\n');
            var uv = mesh.uv;
            foreach (var t in uv) text.Append("vt ").Append(N(t.x)).Append(' ').Append(N(t.y)).Append('\n');
            var normals = mesh.normals;
            foreach (var n in normals) text.Append("vn ").Append(N(-n.x)).Append(' ').Append(N(n.y)).Append(' ').Append(N(n.z)).Append('\n');
            string Corner(int i)
            {
                string k = (i + 1).ToString(CultureInfo.InvariantCulture);
                return k + "/" + (uv.Length > 0 ? k : "") + (normals.Length > 0 ? "/" + k : "");
            }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                text.Append("usemtl parte").Append(s).Append('\n');
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                    text.Append("f ").Append(Corner(t[i])).Append(' ').Append(Corner(t[i + 2])).Append(' ').Append(Corner(t[i + 1])).Append('\n');
            }
            File.WriteAllText(path, text.ToString());
        }
    }
}
