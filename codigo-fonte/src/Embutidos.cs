using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde
namespace Take3
{
    /// <summary>
    /// A pasta "app" vai dentro do executável (ver compilar.bat) e é criada ao abrir, então basta o Take3.exe.
    /// Cria o que faltar e atualiza o que continua como foi instalado; o que o usuário alterou fica como está.
    /// </summary>
    internal static class Embutidos
    {
        public static void Extrair(string raiz) { Extrair(raiz, Recursos()); }

        static IEnumerable<KeyValuePair<string, byte[]>> Recursos()
        {
            var exe = Assembly.GetExecutingAssembly();
            foreach (string nome in exe.GetManifestResourceNames())
            {
                if (!nome.StartsWith("app\\", StringComparison.OrdinalIgnoreCase)) continue;
                using (Stream s = exe.GetManifestResourceStream(nome))
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    yield return new KeyValuePair<string, byte[]>(nome, m.ToArray());
                }
            }
        }

        internal static void Extrair(string raiz, IEnumerable<KeyValuePair<string, byte[]>> arquivos)
        {
            string registro = Path.Combine(raiz, "app", "instalado.json");
            var instalado = new Dictionary<string, object>(Util.LerJsonArquivo(registro), StringComparer.OrdinalIgnoreCase);
            bool mudou = false;
            foreach (var a in arquivos)
            {
                string destino = Path.Combine(raiz, a.Key), novo = Util.Sha1(a.Value);
                string atual = File.Exists(destino) ? Util.Sha1(File.ReadAllBytes(destino)) : null;
                if (atual != novo)
                {
                    if (atual != null && atual != Util.Str(instalado, a.Key)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    File.WriteAllBytes(destino, a.Value);
                }
                if (Util.Str(instalado, a.Key) == novo) continue;
                instalado[a.Key] = novo;
                mudou = true;
            }
            if (mudou) Util.GravarJson(registro, instalado);
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
