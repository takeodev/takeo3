// Take3 - nova versao do destino: copia a pasta para outra, com data no nome, sem o que a compilacao gera.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class CopiaDestino
    {
        static readonly string[] Genericas = { "fontes", "fonte", "src", "source", "sources" };

        /// <summary>Pasta da versao: quem escolheu a subpasta "fontes" copia a versao inteira, com o que ha ao lado dela.</summary>
        static string Versao(string destino, out string sub)
        {
            string full = (destino ?? "").Trim().Trim('"');
            if (full.Length == 0 || !Directory.Exists(full)) throw new Exception("Pasta de destino não encontrada.");
            full = Path.GetFullPath(full).TrimEnd('\\');
            string pai = Path.GetDirectoryName(full);
            sub = "";
            if (pai != null && Genericas.Contains(Path.GetFileName(full), StringComparer.OrdinalIgnoreCase)) { sub = Path.GetFileName(full); full = pai; pai = Path.GetDirectoryName(full); }
            if (pai == null) throw new Exception("O destino é a raiz do disco. Escolha uma pasta dentro dela.");
            return full;
        }

        static string SemData(string nome) { return Regex.Replace(nome, @"^\d{4}-\d{2}-\d{2}(_\d{4})?\s*-?\s*", "").Trim(); }

        public static Dictionary<string, object> Info(string destino)
        {
            string sub, v = Versao(destino, out sub), nome = SemData(Path.GetFileName(v));
            return new Dictionary<string, object> { { "pasta", v }, { "pai", Path.GetDirectoryName(v) }, { "nome", nome.Length > 0 ? nome : Path.GetFileName(v) },
                { "data", DateTime.Now.ToString("yyyy-MM-dd_HHmm") } };
        }

        /// <summary>
        /// Copia a pasta para "AAAA-MM-DD_HHMM - nome", ao lado dela. A pasta copiada so e lida, e uma pasta que ja existe nunca e usada. Nas pastas de
        /// compilacao, so o que o compilador gera fica de fora: bibliotecas do projeto (.dll, .so) sao copiadas.
        /// </summary>
        public static Dictionary<string, object> Copiar(string destino, string nome, string perfilId)
        {
            string sub, v = Versao(destino, out sub);
            nome = SemData((nome ?? "").Trim());
            if (nome.Length == 0) throw new Exception("Informe o nome da nova versão.");
            string nova = Path.Combine(Path.GetDirectoryName(v), Util.NomeSeguro(DateTime.Now.ToString("yyyy-MM-dd_HHmm") + " - " + nome));
            if (Directory.Exists(nova) || File.Exists(nova)) throw new Exception("Já existe uma pasta com esse nome: " + nova);
            Perfil perfil = Perfil.Por(Perfil.Carregar(), perfilId);
            // Copia para uma pasta provisoria e so no fim da o nome certo: uma falha no meio nao deixa uma versao incompleta com cara de pronta.
            string tmp = nova + ".take3tmp";
            if (Directory.Exists(tmp)) throw new Exception("Há uma cópia interrompida: confira e apague a pasta " + tmp);
            int n = 0, fora = 0;
            try
            {
                Pasta(new DirectoryInfo(v), tmp, perfil, false, ref n, ref fora);
                Directory.Move(tmp, nova);
            }
            catch
            {
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
                throw;
            }
            return new Dictionary<string, object> { { "destino", sub.Length > 0 ? Path.Combine(nova, sub) : nova }, { "arquivos", n }, { "fora", fora } };
        }

        static void Pasta(DirectoryInfo de, string para, Perfil perfil, bool compilacao, ref int n, ref int fora)
        {
            if (!compilacao) Directory.CreateDirectory(para);
            foreach (FileInfo f in de.GetFiles())
            {
                string ext = f.Extension.ToLowerInvariant();
                // Configuracao local (.local, .identcache) e da maquina de quem compila: a ferramenta cria de novo.
                if (perfil.ExtLocais.Contains(ext) || compilacao && perfil.ExtCompilacao.Contains(ext)) { fora++; continue; }
                Directory.CreateDirectory(para);
                string alvo = Path.Combine(para, f.Name);
                f.CopyTo(alvo, false);
                File.SetAttributes(alvo, File.GetAttributes(alvo) & ~FileAttributes.ReadOnly);
                n++;
            }
            foreach (DirectoryInfo d in de.GetDirectories())
            {
                // Atalho de pasta (junction) apontaria para fora da versao; historico do editor nao faz parte dela.
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0 || perfil.PastasIgnoradas.Contains(d.Name, StringComparer.OrdinalIgnoreCase)) continue;
                Pasta(d, Path.Combine(para, d.Name), perfil, compilacao || perfil.PastasCompilacao.Contains(d.Name, StringComparer.OrdinalIgnoreCase), ref n, ref fora);
            }
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
