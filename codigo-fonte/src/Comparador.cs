// Take3 - comparador de fontes lado a lado (origem x destino, com a base nos bastidores) e gravacao com backup.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Comparador
    {
        static readonly Encoding Cp1252 = Encoding.GetEncoding(1252);
        static readonly Encoding Cp1252Estrito = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
        static readonly Encoding Utf8Estrito = new UTF8Encoding(false, true);
        static readonly string[] Lados = { "base", "origem", "destino" };
        const int LimiteBytes = 8 * 1024 * 1024;
        const int LimitePares = 250000;      // linhas x linhas de um trecho; acima disso casa na ordem
        const float MinimoParecida = 0.5f;   // semelhanca minima para duas linhas ficarem lado a lado

        sealed class Texto
        {
            public string Caminho = "", Enc = "", Eol = "CRLF", Hash = "";
            public bool Existe, FimLinha = true;
            public string[] Linhas = new string[0];
        }

        /// <summary>Abre o arquivo nas tres versoes do projeto e calcula as diferencas.</summary>
        public static Dictionary<string, object> Abrir(Dictionary<string, object> cfg, string rel, bool comDiferencas = true)
        {
            Perfil perfil;
            string[] raizes = Raizes(cfg, out perfil);
            var ts = new Texto[3];
            for (int v = 0; v < 3; v++) ts[v] = Ler(Local(cfg, raizes, v, rel, perfil, false));
            if (!ts[1].Existe && !ts[2].Existe) throw new Exception("O arquivo não existe na origem nem no destino.");
            var r = new Dictionary<string, object> { { "arquivo", rel }, { "tipo", perfil.Tipo(Path.GetExtension(rel)) } };
            for (int v = 0; v < 3; v++)
            {
                r[Lados[v]] = new Dictionary<string, object>
                {
                    { "caminho", ts[v].Caminho }, { "existe", ts[v].Existe }, { "enc", ts[v].Enc }, { "eol", ts[v].Eol },
                    { "hash", ts[v].Hash }, { "linhas", ts[v].Linhas }, { "data", ts[v].Existe ? DataArquivo(ts[v].Caminho) : "" }
                };
            }
            if (comDiferencas) r["diff"] = Calcular(ts[0].Linhas, ts[1].Linhas, ts[2].Linhas);
            return r;
        }

        /// <summary>
        /// Diferencas origem x destino (mo/md: linha sem par igual do outro lado), par de cada linha da origem no destino (par: igual ou parecida,
        /// -1 se nao ha) e correspondencia de cada linha com a base (bo/bd: -1 se mudou desde a base). Espacos e TABs das pontas nao contam.
        /// </summary>
        public static Dictionary<string, object> Calcular(string[] b, string[] o, string[] d)
        {
            string[] tb = Aparar(b), to = Aparar(o), td = Aparar(d);
            bool[] mo, md;
            Diff.Marcas(to, td, out mo, out md);
            return new Dictionary<string, object>
            {
                { "mo", Bits(mo, o.Length) }, { "md", Bits(md, d.Length) }, { "par", Pares(to, td, mo, md) },
                { "bo", Diff.Correspondencia(tb, to) }, { "bd", Diff.Correspondencia(tb, td) }
            };
        }

        /// <summary>Par de cada linha de o em d. Dentro dos trechos diferentes, junta as linhas parecidas, mantendo a ordem.</summary>
        static int[] Pares(string[] o, string[] d, bool[] mo, bool[] md)
        {
            var par = new int[o.Length];
            int i = 0, j = 0;
            while (i < o.Length || j < d.Length)
            {
                if (i < o.Length && j < d.Length && !mo[i] && !md[j]) { par[i++] = j++; continue; }
                int i0 = i, j0 = j;
                while (i < o.Length && mo[i]) par[i++] = -1;
                while (j < d.Length && md[j]) j++;
                if (i == i0 && j == j0) { if (i < o.Length) par[i++] = -1; if (j < d.Length) j++; continue; } // protecao: nunca deve acontecer
                Parecidas(o, i0, i, d, j0, j, par);
            }
            return par;
        }

        internal static void Parecidas(string[] o, int i0, int i1, string[] d, int j0, int j1, int[] par)
        {
            int n = i1 - i0, m = j1 - j0;
            if (n == 0 || m == 0) return;
            if ((long)n * m > LimitePares) { for (int k = 0; k < Math.Min(n, m); k++) par[i0 + k] = j0 + k; return; }
            var po = new int[n][];
            var pd = new int[m][];
            for (int i = 0; i < n; i++) po[i] = Bigramas(o[i0 + i]);
            for (int j = 0; j < m; j++) pd[j] = Bigramas(d[j0 + j]);
            var soma = new float[n + 1, m + 1];
            var sim = new float[n, m];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                {
                    float s = Semelhanca(po[i], pd[j]);
                    sim[i, j] = s;
                    float melhor = Math.Max(soma[i + 1, j], soma[i, j + 1]);
                    if (s >= MinimoParecida) melhor = Math.Max(melhor, soma[i + 1, j + 1] + s);
                    soma[i, j] = melhor;
                }
            for (int i = 0, j = 0; i < n && j < m; )
            {
                if (sim[i, j] >= MinimoParecida && soma[i, j] == soma[i + 1, j + 1] + sim[i, j]) { par[i0 + i++] = j0 + j++; }
                else if (soma[i, j] == soma[i + 1, j]) i++;
                else j++;
            }
        }

        /// <summary>Pares de letras vizinhas da linha, em ordem (sem diferenciar maiusculas nem espacos).</summary>
        static int[] Bigramas(string s)
        {
            var l = new List<int>();
            int ant = 0;
            foreach (char c0 in s)
            {
                if (c0 == ' ' || c0 == '\t') continue;
                int c = char.ToLowerInvariant(c0);
                l.Add((ant << 16) | c);
                ant = c;
                if (l.Count >= 300) break;
            }
            l.Sort();
            return l.ToArray();
        }

        static float Semelhanca(int[] a, int[] b)
        {
            if (a.Length == 0 || b.Length == 0 || Math.Min(a.Length, b.Length) * 3 < Math.Max(a.Length, b.Length)) return 0;
            int i = 0, j = 0, n = 0;
            while (i < a.Length && j < b.Length)
            {
                if (a[i] == b[j]) { n++; i++; j++; }
                else if (a[i] < b[j]) i++;
                else j++;
            }
            return 2f * n / (a.Length + b.Length);
        }

        /// <summary>Grava a origem ou o destino, com backup do original e a mesma codificacao e fim de linha.</summary>
        public static Dictionary<string, object> Gravar(Dictionary<string, object> cfg, string pastaProjeto, string rel, string lado, List<string> linhas,
            string hashLido)
        {
            int v = lado == "origem" ? 1 : lado == "destino" ? 2 : -1;
            if (v < 0) throw new Exception("Lado inválido.");
            if (v == 1 && Util.Bool(cfg, "travarOrigem")) throw new Exception("A origem está travada contra gravação neste projeto.");
            int marcador = Marcador(linhas);
            if (marcador >= 0) throw new Exception("A linha " + (marcador + 1) + " ainda tem marcador de conflito (" + linhas[marcador].Split(' ')[0] +
                "). Resolva o trecho antes de gravar.");
            Perfil perfil;
            string[] raizes = Raizes(cfg, out perfil);
            string f = Local(cfg, raizes, v, rel, perfil, true);
            Texto t;
            if (File.Exists(f))
            {
                if (Util.Sha1(File.ReadAllBytes(f)) != hashLido)
                    throw new Exception("O arquivo foi alterado fora do Take3 depois de aberto. Recarregue a comparação antes de gravar.");
                t = Ler(f);
            }
            else
            {
                if (hashLido.Length > 0) throw new Exception("O arquivo foi apagado fora do Take3 depois de aberto. Recarregue a comparação.");
                if (perfil.Tipo(Path.GetExtension(f)) == "form") throw new Exception("Tela em formato diferente: crie a tela no editor da linguagem.");
                t = Ler(Local(cfg, raizes, 3 - v, rel, perfil, false));
                t.Existe = false;
            }

            string eol = t.Eol == "LF" ? "\n" : "\r\n";
            string texto = string.Join(eol, linhas) + (t.FimLinha && linhas.Count > 0 ? eol : "");
            byte[] corpo;
            try { corpo = Codificar(texto, t.Enc); }
            catch (EncoderFallbackException)
            {
                throw new Exception("Há caracteres que não existem na codificação do arquivo (ANSI/cp1252). Troque-os antes de gravar.");
            }

            string backup = "";
            if (File.Exists(f))
            {
                backup = Guardar(pastaProjeto, lado, raizes[v], f);
            }
            else Directory.CreateDirectory(Path.GetDirectoryName(f));
            string tmp = f + ".take3tmp";
            File.WriteAllBytes(tmp, corpo);
            if (File.Exists(f)) File.Replace(tmp, f, null);
            else File.Move(tmp, f);
            return new Dictionary<string, object> { { "ok", true }, { "hash", Util.Sha1(corpo) }, { "backup", backup }, { "caminho", f }, { "data", DataArquivo(f) } };
        }

        /// <summary>Copia o arquivo para backup\<data_hora>\<lado>, sem nunca trocar um backup que ja existe. Devolve o caminho da copia.</summary>
        internal static string Guardar(string pastaProjeto, string lado, string raiz, string f)
        {
            string topo = Path.Combine(pastaProjeto, "backup", DateTime.Now.ToString("yyyy-MM-dd_HHmmss")), rel = f.Substring(Path.GetFullPath(raiz).TrimEnd('\\').Length + 1);
            string b = Path.Combine(topo, lado, rel);
            for (int n = 2; File.Exists(b); n++) b = Path.Combine(topo + "-" + n, lado, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(b));
            File.Copy(f, b, false);
            return b;
        }

        /// <summary>Indice da primeira linha com marcador de conflito esquecido, ou -1.</summary>
        internal static int Marcador(IList<string> linhas)
        {
            for (int i = 0; i < linhas.Count; i++)
                foreach (string m in new[] { "<<<<<<< ", "||||||| ", ">>>>>>> " })
                    if ((linhas[i] ?? "").StartsWith(m, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>Data e hora da ultima alteracao do arquivo, so para informacao na tela.</summary>
        static string DataArquivo(string f) { return File.GetLastWriteTime(f).ToString("dd/MM/yyyy HH:mm"); }

        static byte[] Codificar(string texto, string enc)
        {
            switch (enc)
            {
                case "utf8bom": return Util.Utf8Bom.GetPreamble().Concat(Util.Utf8.GetBytes(texto)).ToArray();
                case "utf16": return Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(texto)).ToArray();
                case "utf8": return Util.Utf8.GetBytes(texto);
                default: return Cp1252Estrito.GetBytes(texto); // ascii e cp1252: o padrao ANSI do Windows
            }
        }

        /// <summary>Caminho do arquivo nas tres versoes (null onde nao existe).</summary>
        public static string[] Caminhos(Dictionary<string, object> cfg, string rel)
        {
            Perfil perfil;
            string[] raizes = Raizes(cfg, out perfil);
            return Enumerable.Range(0, 3).Select(v => Local(cfg, raizes, v, rel, perfil, false)).ToArray();
        }

        /// <summary>Caminho do arquivo em uma versao, usando o nome dele ali quando o arquivo foi associado como renomeado.</summary>
        internal static string Local(Dictionary<string, object> cfg, string[] raizes, int v, string rel, Perfil perfil, bool aceitarNovo)
        {
            Associado a = Associado.Ler(Util.Str(cfg, "_pasta")).FirstOrDefault(x => x.Nome.Equals(rel, StringComparison.OrdinalIgnoreCase));
            if (a != null && a.Rel[v].Length == 0) return aceitarNovo ? Caminho(raizes[v], rel, perfil, true) : null;
            return Caminho(raizes[v], a == null ? rel : a.Rel[v], perfil, aceitarNovo);
        }

        internal static bool Binario(string f)
        {
            byte[] b = File.ReadAllBytes(f);
            return !(b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) && Array.IndexOf(b, (byte)0) >= 0;
        }

        /// <summary>O arquivo de texto tem marcador de conflito esquecido? Binarios nunca tem.</summary>
        internal static bool TemMarcador(string f)
        {
            byte[] b = File.ReadAllBytes(f);
            bool u16 = b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE;
            if (!u16 && Array.IndexOf(b, (byte)0) >= 0) return false;
            return Marcador((u16 ? Encoding.Unicode : Cp1252).GetString(b).Replace("\r\n", "\n").Split('\n')) >= 0;
        }

        internal static string[] Raizes(Dictionary<string, object> cfg, out Perfil perfil)
        {
            perfil = Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil"));
            // Identificar a pasta le todos os nomes dela: faz uma vez so por pedido (a configuracao e carregada a cada um).
            if (cfg.ContainsKey("_raizes")) return (string[])cfg["_raizes"];
            var r = new string[3];
            string[] nomes = { "Base", "Origem", "Destino" };
            for (int v = 0; v < 3; v++)
            {
                InfoPasta inf = Identificador.Pasta(Util.Str(cfg, Lados[v]), new List<Perfil> { perfil });
                if (inf.Erro.Length > 0) throw new Exception(nomes[v] + ": " + inf.Erro);
                r[v] = inf.Fontes;
            }
            cfg["_raizes"] = r;
            return r;
        }

        /// <summary>Caminho do arquivo dentro da pasta da versao. Telas podem estar em outro formato (.xfm x .fmx).</summary>
        internal static string Caminho(string raiz, string rel, Perfil perfil, bool aceitarNovo)
        {
            rel = (rel ?? "").Replace('/', '\\').Trim();
            if (rel.Length == 0 || Path.IsPathRooted(rel) || rel.Split('\\').Any(p => p == ".." || p == ".")) throw new Exception("Arquivo inválido.");
            string topo = Path.GetFullPath(raiz).TrimEnd('\\') + "\\";
            string f = Path.GetFullPath(Path.Combine(raiz, rel));
            if (!f.StartsWith(topo, StringComparison.OrdinalIgnoreCase)) throw new Exception("Arquivo inválido.");
            if (File.Exists(f)) return f;
            if (perfil.Tipo(Path.GetExtension(f)) == "form")
                foreach (string e in perfil.ExtTela)
                {
                    string g = Path.ChangeExtension(f, e);
                    if (File.Exists(g)) return g;
                }
            return aceitarNovo ? f : null;
        }

        static Texto Ler(string f)
        {
            var t = new Texto { Caminho = f ?? "" };
            if (f == null || !File.Exists(f)) return t;
            byte[] b = File.ReadAllBytes(f);
            if (b.Length > LimiteBytes) throw new Exception("Arquivo grande demais para o comparador (mais de 8 MB): " + Path.GetFileName(f));
            bool u16 = b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE;
            if (!u16 && Array.IndexOf(b, (byte)0) >= 0) throw new Exception("Arquivo binário: o comparador só abre arquivos de texto.");
            t.Existe = true;
            t.Hash = Util.Sha1(b);
            string s;
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { t.Enc = "utf8bom"; s = Util.Utf8.GetString(b, 3, b.Length - 3); }
            else if (u16) { t.Enc = "utf16"; s = Encoding.Unicode.GetString(b, 2, b.Length - 2); }
            else
            {
                try { s = Utf8Estrito.GetString(b); t.Enc = s.Any(c => c > 127) ? "utf8" : "ascii"; }
                catch (DecoderFallbackException) { s = Cp1252.GetString(b); t.Enc = "cp1252"; }
            }
            t.Eol = s.Contains("\r\n") ? "CRLF" : s.Contains("\n") ? "LF" : "CRLF";
            t.FimLinha = s.Length == 0 || s.EndsWith("\n") || s.EndsWith("\r");
            var ls = s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
            if (t.FimLinha && ls.Count > 0 && ls[ls.Count - 1].Length == 0) ls.RemoveAt(ls.Count - 1);
            t.Linhas = ls.ToArray();
            return t;
        }

        static string[] Aparar(string[] ls)
        {
            var r = new string[ls.Length];
            for (int i = 0; i < ls.Length; i++) r[i] = (ls[i] ?? "").Trim(' ', '\t');
            return r;
        }

        static string Bits(bool[] m, int n)
        {
            var sb = new StringBuilder(n);
            for (int i = 0; i < n; i++) sb.Append(m[i] ? '1' : '0');
            return sb.ToString();
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
