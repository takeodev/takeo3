// Take3 - registros do projeto: arquivos resolvidos (resolvidos.json), renomeados entre versoes (associados.json) e merges concluidos (merges.json).
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    /// <summary>
    /// Arquivos marcados como resolvidos, com o hash da origem e o do destino no momento da marca. Se um dos dois mudar, a marca deixa de valer.
    /// </summary>
    internal static class Resolvidos
    {
        static string Arq(string pastaProjeto) { return Path.Combine(pastaProjeto, "resolvidos.json"); }

        public static Dictionary<string, object> Ler(string pastaProjeto)
        {
            return new Dictionary<string, object>(Util.Obj(Util.LerJsonArquivo(Arq(pastaProjeto)), "resolvidos"), StringComparer.OrdinalIgnoreCase);
        }

        public static string Hash(string caminho) { return caminho != null && File.Exists(caminho) ? Util.Sha1(File.ReadAllBytes(caminho)) : ""; }

        public static bool Vale(Dictionary<string, object> resolvidos, string rel, string origem, string destino)
        {
            if (!resolvidos.ContainsKey(rel)) return false;
            var r = Util.Obj(resolvidos, rel);
            return Util.Str(r, "origem") == Hash(origem) && Util.Str(r, "destino") == Hash(destino);
        }

        public static void Marcar(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<string> arquivos, bool resolvido)
        {
            var r = Ler(pastaProjeto);
            foreach (string rel in arquivos)
            {
                if (!resolvido) { r.Remove(rel); continue; }
                string[] c = Comparador.Caminhos(cfg, rel);
                if (c[1] == null && c[2] == null) throw new Exception("O arquivo não existe na origem nem no destino: " + rel);
                if (c[2] != null && Path.GetExtension(c[2]).Length > 0 && Comparador.TemMarcador(c[2])) throw new Exception("Ainda há marcador de conflito no destino: " + rel);
                r[rel] = new Dictionary<string, object> { { "origem", Hash(c[1]) }, { "destino", Hash(c[2]) }, { "data", DateTime.Now.ToString("yyyy-MM-dd HH:mm") } };
            }
            Util.GravarJson(Arq(pastaProjeto), new Dictionary<string, object> { { "resolvidos", r } });
        }

        /// <summary>O merge foi concluido: as marcas saem do projeto e ficam guardadas no backup.</summary>
        public static void Arquivar(string pastaProjeto)
        {
            string a = Arq(pastaProjeto);
            if (File.Exists(a)) { Comparador.Guardar(pastaProjeto, "projeto", pastaProjeto, a); File.Delete(a); }
        }
    }

    /// <summary>O mesmo arquivo com nomes diferentes nas versoes. O nome usado no inventario e o do destino (sem ele, o da base).</summary>
    internal sealed class Associado
    {
        public string[] Rel = new string[3]; // base, origem, destino ("" = nao existe naquela versao)

        public string Nome { get { return Rel[2].Length > 0 ? Rel[2] : Rel[0].Length > 0 ? Rel[0] : Rel[1]; } }

        static readonly string[] Lados = { "base", "origem", "destino" };

        static string Arq(string pastaProjeto) { return Path.Combine(pastaProjeto, "associados.json"); }

        public static List<Associado> Ler(string pastaProjeto)
        {
            if (string.IsNullOrEmpty(pastaProjeto)) return new List<Associado>();
            return Util.ListaObj(Util.LerJsonArquivo(Arq(pastaProjeto)), "associados").Select(d => new Associado { Rel = Lados.Select(l => Util.Str(d, l)).ToArray() }).ToList();
        }

        public static void Gravar(string pastaProjeto, List<Associado> l)
        {
            Util.GravarJson(Arq(pastaProjeto), new Dictionary<string, object> { { "associados", l.Select(a => a.ParaJson()).ToList() } });
        }

        /// <summary>Troca a lista do projeto, conferindo cada item: o arquivo precisa existir na versao e o nome usado nao pode ser de outro arquivo.</summary>
        public static void Trocar(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<Dictionary<string, object>> itens)
        {
            Perfil perfil;
            string[] raizes = Comparador.Raizes(cfg, out perfil);
            var l = new List<Associado>();
            foreach (var d in itens)
            {
                var a = new Associado { Rel = Lados.Select(x => Util.Str(d, x).Replace('/', '\\')).ToArray() };
                if (a.Rel.Count(x => x.Length > 0) < 2 || a.Rel.Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count() < 2)
                    throw new Exception("Escolha o arquivo em pelo menos duas versões, com nomes diferentes.");
                for (int v = 0; v < 3; v++)
                {
                    string f = Comparador.Caminho(raizes[v], a.Rel[v].Length > 0 ? a.Rel[v] : a.Nome, perfil, false);
                    if (a.Rel[v].Length > 0 && f == null) throw new Exception("O arquivo não existe na versão escolhida: " + a.Rel[v]);
                    if (!a.Rel[v].Equals(a.Nome, StringComparison.OrdinalIgnoreCase) && Comparador.Caminho(raizes[v], a.Nome, perfil, false) != null)
                        throw new Exception("O nome " + a.Nome + " já é de outro arquivo na " + (v == 1 ? "origem" : v == 2 ? "versão de destino" : "base") + ".");
                    if (a.Rel[v].Length > 0 && l.Any(x => x.Rel[v].Equals(a.Rel[v], StringComparison.OrdinalIgnoreCase))) throw new Exception("Arquivo repetido nas associações: " + a.Rel[v]);
                }
                l.Add(a);
            }
            Gravar(pastaProjeto, l);
        }

        const double Minimo = 0.5; // parte das linhas em comum para sugerir que e o mesmo arquivo

        /// <summary>
        /// Procura, no ultimo inventario, arquivos da base que sumiram da origem ou do destino e um novo parecido com eles (mesma extensao e boa parte
        /// das linhas em comum). Devolve as sugestoes, as associacoes atuais e os arquivos sem par, para associar a mao.
        /// </summary>
        public static Dictionary<string, object> Sugerir(Dictionary<string, object> cfg, string pastaProjeto, List<Dictionary<string, string>> inventario)
        {
            Perfil perfil;
            string[] raizes = Comparador.Raizes(cfg, out perfil);
            string[] col = { "Base", "D6", "D13" };
            Func<Dictionary<string, string>, int, bool> tem = (r, v) => r[col[v]].Equals("True", StringComparison.OrdinalIgnoreCase);
            var uteis = inventario.Where(r => !r["Classe"].StartsWith("X")).ToList();
            var linhas = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            Func<int, string, HashSet<string>> ler = (v, rel) =>
            {
                HashSet<string> h;
                string k = v + "|" + rel;
                if (linhas.TryGetValue(k, out h)) return h;
                h = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string f = Comparador.Caminho(raizes[v], rel, perfil, false);
                    if (Comparador.Binario(f)) h.Add(Resolvidos.Hash(f)); // binario: so o mesmo conteudo serve
                    else foreach (string s in File.ReadAllLines(f, System.Text.Encoding.GetEncoding(1252))) if (s.Trim().Length > 0) h.Add(s.Trim());
                }
                catch { }
                return linhas[k] = h;
            };
            var achados = new Dictionary<string, Associado>(StringComparer.OrdinalIgnoreCase);
            var nota = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            for (int v = 1; v < 3; v++)
            {
                var sumiu = uteis.Where(r => tem(r, 0) && !tem(r, v)).Select(r => r["Arquivo"]).ToList();
                var novo = uteis.Where(r => !tem(r, 0) && tem(r, v)).Select(r => r["Arquivo"]).ToList();
                // Configuracao local do editor nao acompanha a versao: associar so criaria pendencia.
                sumiu.RemoveAll(x => perfil.ExtLocais.Contains(Path.GetExtension(x).ToLowerInvariant()));
                var pares = new List<Tuple<double, string, string>>();
                foreach (string x in sumiu)
                    foreach (string y in novo)
                    {
                        if (!Path.GetExtension(x).Equals(Path.GetExtension(y), StringComparison.OrdinalIgnoreCase) || pares.Count > 40000) continue;
                        HashSet<string> a = ler(0, x), b = ler(v, y);
                        // Arquivo de projeto muda muito de uma geracao para outra: vale quanto do menor esta no maior. Nos demais, a semelhanca dos dois.
                        bool projeto = perfil.ArquivosProjeto.Any(z => Util.Curinga(z).IsMatch(Path.GetFileName(x)));
                        int menor = Math.Min(a.Count, b.Count);
                        if (menor == 0 || !projeto && menor < Minimo / 2 * Math.Max(a.Count, b.Count)) continue;
                        double s = a.Count(b.Contains) / (projeto ? (double)menor : (a.Count + b.Count) / 2.0);
                        if (s >= Minimo) pares.Add(Tuple.Create(s, x, y));
                    }
                var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var t in pares.OrderByDescending(t => t.Item1))
                {
                    Associado a;
                    if (usados.Contains(t.Item3) || achados.TryGetValue(t.Item2, out a) && !a.Rel[v].Equals("", StringComparison.Ordinal) && a.Rel[v] != t.Item2) continue;
                    if (!achados.TryGetValue(t.Item2, out a))
                    {
                        var linha = uteis.First(r => r["Arquivo"] == t.Item2);
                        achados[t.Item2] = a = new Associado { Rel = Enumerable.Range(0, 3).Select(k => tem(linha, k) ? t.Item2 : "").ToArray() };
                    }
                    a.Rel[v] = t.Item3;
                    usados.Add(t.Item3);
                    double n;
                    nota[t.Item2] = nota.TryGetValue(t.Item2, out n) ? Math.Min(n, t.Item1) : t.Item1;
                }
            }
            return new Dictionary<string, object>
            {
                { "atuais", Ler(pastaProjeto).Select(a => a.ParaJson()).ToList() },
                { "sugestoes", achados.OrderByDescending(x => nota[x.Key]).Select(x => { var d = x.Value.ParaJson(); d["pct"] = (int)Math.Round(nota[x.Key] * 100); return d; }).ToList() },
                { "semPar", Enumerable.Range(0, 3).ToDictionary(v => Lados[v], v => (object)uteis.Where(r => tem(r, v) && !(tem(r, 0) && tem(r, 1) && tem(r, 2)))
                    .Select(r => r["Arquivo"]).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()) }
            };
        }

        public Dictionary<string, object> ParaJson()
        {
            return new Dictionary<string, object> { { "base", Rel[0] }, { "origem", Rel[1] }, { "destino", Rel[2] }, { "nome", Nome } };
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
