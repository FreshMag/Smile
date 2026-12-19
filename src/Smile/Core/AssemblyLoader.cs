using System.IO;
using System.Reflection;
using Mono.Cecil;

namespace Smile
{
    internal static class AssemblyLoader
    {
        /// <summary>
        /// Carica una DLL dalla memoria: il file su disco resta libero, quindi si può ricompilare a gioco aperto.
        /// </summary>
        /// <param name="path">File da caricare.</param>
        /// <param name="rename">Nuovo nome dell'assembly: serve a ricaricare una versione diversa della stessa DLL.</param>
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
            // Con il .pdb gli errori nel log riportano file e riga.
            return File.Exists(pdbPath) ? Assembly.Load(dll, File.ReadAllBytes(pdbPath)) : Assembly.Load(dll);
        }
    }
}
