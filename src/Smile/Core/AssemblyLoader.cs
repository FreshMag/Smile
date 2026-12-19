using System.IO;
using System.Reflection;
using Mono.Cecil;

namespace Smile
{
    internal static class AssemblyLoader
    {
        /// <summary>
        /// Loads a DLL from memory: the file on disk stays free, so it can be rebuilt while the game is running.
        /// </summary>
        /// <param name="path">File to load.</param>
        /// <param name="rename">New assembly name: needed to reload a different version of the same DLL.</param>
        public static Assembly Load(string path, string rename)
        {
            byte[] dll = File.ReadAllBytes(path);
            string pdbPath = Path.ChangeExtension(path, ".pdb");
            if (rename != null)
            {
                using (var input = new MemoryStream(dll))
                using (var definition = AssemblyDefinition.ReadAssembly(input))
                using (var output = new MemoryStream())
                {
                    definition.Name.Name = rename;
                    definition.Write(output);
                    return Assembly.Load(output.ToArray());
                }
            }
            // With the .pdb, errors in the log show file and line.
            return File.Exists(pdbPath) ? Assembly.Load(dll, File.ReadAllBytes(pdbPath)) : Assembly.Load(dll);
        }
    }
}
