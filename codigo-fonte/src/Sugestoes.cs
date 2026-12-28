// Take3 - Sugerir Regras: trocas que se repetem entre a base e o destino e que nenhuma regra faz ainda. So sugere; quem cria e o usuario.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.Linq;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    /// <summary>Troca aprendida. "De" com ponto na frente (".Cor") vale so para membro de outro nome, como em "Tela.Cor".</summary>
    internal sealed class Sugestao
    {
        public string De, Para, Antes, Depois, Arquivo;
        /// <summary>Quantas vezes o destino fez a troca, e quantas vezes o termo aparece na base em linhas que existem no destino.</summary>
        public int Vezes, Total, Linha;
        public HashSet<string> Arquivos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class Sugestoes
    {
        const int MinimoVezes = 3;
        const double MinimoIguais = 0.9;

        /// <summary>Linha da base e a correspondente do destino, so com o codigo. A base vem convertida: o que as regras ja fazem nao aparece como troca.</summary>
        internal sealed class Par
        {
            public string Bruta, Base, Destino, Arquivo, TextoDestino;
            public int Linha;
        }

        public static List<Par> Pares(List<RegraConv> regras, string arquivo, string[] b, string[] d)
        {
            string[] cb, kb, kd;
            List<Bloco> blocos = Conversor.Blocos(regras, b, b, d, out cb, out kb, out kd);
            int[] par = Adaptacoes.Parear(blocos, kb, kd, new bool[d.Length]);
            string[] sb = Conversor.SoCodigo(cb), sd = Conversor.SoCodigo(d);
            var r = new List<Par>();
            for (int i = 0; i < b.Length; i++)
                if (par[i] >= 0 && sb[i].Trim().Length > 0 && sd[par[i]].Trim().Length > 0)
                    r.Add(new Par { Bruta = b[i], Base = sb[i], Destino = sd[par[i]], TextoDestino = d[par[i]], Arquivo = arquivo, Linha = par[i] + 1 });
            return r;
        }

        /// <summary>Trocas que se repetem ao menos 3 vezes e em 90% das vezes em que o termo aparece. As que ficaram como na base contam contra.</summary>
        public static List<Sugestao> Aprender(List<RegraConv> regras, List<Par> pares, ICollection<string> desligadas)
        {
            // 1) Candidatas: linhas de mesma forma em que so nomes mudaram.
            var formas = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
            foreach (Par p in pares)
                foreach (var t in Trocas(p.Base, p.Destino))
                {
                    if (Conversor.Comuns.Contains(t.Key) || desligadas.Contains(t.Key) || Contar(p.Bruta, t.Key) == 0) continue;
                    Dictionary<string, int> f;
                    if (!formas.TryGetValue(t.Key, out f)) formas[t.Key] = f = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    int n;
                    f.TryGetValue(t.Value, out n);
                    f[t.Value] = n + 1;
                }
            var porNome = formas.Select(x => new { x.Key, Maior = x.Value.OrderByDescending(y => y.Value).First() }).Where(x => x.Maior.Value >= 2)
                .Select(x => new Sugestao { De = x.Key, Para = x.Maior.Key }).ToLookup(x => x.De.TrimStart('.').Split('.')[0], StringComparer.OrdinalIgnoreCase);

            // 2) Conta cada candidata em todas as linhas, inclusive onde o destino manteve o termo.
            foreach (Par p in pares)
                foreach (string nome in new HashSet<string>(Nomes(p.Base), StringComparer.OrdinalIgnoreCase))
                    foreach (Sugestao s in porNome[nome])
                    {
                        int n = Contar(p.Base, s.De);
                        if (n == 0) continue;
                        int feitas = Math.Min(n, Contar(p.Destino, s.Para));
                        s.Total += n;
                        s.Vezes += feitas;
                        if (feitas == 0) continue;
                        s.Arquivos.Add(p.Arquivo);
                        if (s.Antes == null && Contar(p.Bruta, s.De) > 0) { s.Antes = p.Bruta.Trim(); s.Depois = p.TextoDestino.Trim(); s.Arquivo = p.Arquivo; s.Linha = p.Linha; }
                    }
            // 3) So o que a regra criada faria mesmo: outra regra (um aviso, por exemplo) pode ja ocupar o lugar.
            return porNome.SelectMany(x => x).Where(s => s.Vezes >= MinimoVezes && s.Vezes >= MinimoIguais * s.Total && s.Antes != null
                    && Contar(Conversor.Convertidas(new[] { s.Antes }, Conversor.Com(regras, new[] { Regra(s.De, s.Para) }))[0], s.Para) > 0)
                .OrderByDescending(s => s.Vezes).ThenBy(s => s.De, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static Dictionary<string, object> Regra(string de, string para, string motivo = "")
        {
            return new Dictionary<string, object> { { "nome", de.TrimStart('.') }, { "de", de }, { "para", para }, { "literal", true }, { "tipo", "auto" }, { "onde", "codigo" }, { "motivo", motivo } };
        }

        /// <summary>Nomes trocados entre duas linhas de mesma forma. O comeco e o fim em comum de um nome composto nao contam.</summary>
        static IEnumerable<KeyValuePair<string, string>> Trocas(string a, string b)
        {
            var r = new List<KeyValuePair<string, string>>();
            if (a.Trim() == b.Trim()) return r;
            string[] x = Adaptacoes.Quebrar(a), y = Adaptacoes.Quebrar(b);
            if (x.Length != y.Length) return r;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i].Equals(y[i], StringComparison.OrdinalIgnoreCase) || Adaptacoes.Literal(x[i]) && Adaptacoes.Literal(y[i])) continue;
                if (!Adaptacoes.Nome(x[i]) || !Adaptacoes.Nome(y[i])) return new KeyValuePair<string, string>[0];
                List<string> p = x[i].Split('.').ToList(), q = y[i].Split('.').ToList();
                bool membro = i > 0 && x[i - 1] == ".";
                while (p.Count > 1 && q.Count > 1 && p[0].Equals(q[0], StringComparison.OrdinalIgnoreCase)) { p.RemoveAt(0); q.RemoveAt(0); membro = true; }
                while (p.Count > 1 && q.Count > 1 && p[p.Count - 1].Equals(q[q.Count - 1], StringComparison.OrdinalIgnoreCase)) { p.RemoveAt(p.Count - 1); q.RemoveAt(q.Count - 1); }
                string ponto = membro ? "." : "";
                r.Add(new KeyValuePair<string, string>(ponto + string.Join(".", p), ponto + string.Join(".", q)));
            }
            return r;
        }

        static bool Letra(char c) { return char.IsLetterOrDigit(c) || c == '_'; }

        static IEnumerable<string> Nomes(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (!char.IsLetter(s[i]) && s[i] != '_') { if (char.IsDigit(s[i])) while (i + 1 < s.Length && Letra(s[i + 1])) i++; continue; }
                int ini = i;
                while (i + 1 < s.Length && Letra(s[i + 1])) i++;
                yield return s.Substring(ini, i - ini + 1);
            }
        }

        /// <summary>Vezes em que o termo aparece na linha, pelo mesmo criterio da regra de texto (palavra inteira; depois do ponto, so se o termo pede).</summary>
        static int Contar(string s, string termo)
        {
            int n = 0;
            for (int p = s.IndexOf(termo, StringComparison.OrdinalIgnoreCase); p >= 0; p = s.IndexOf(termo, p + 1, StringComparison.OrdinalIgnoreCase))
            {
                int fim = p + termo.Length;
                if (fim < s.Length && Letra(s[fim])) continue;
                if (termo[0] != '.' && p > 0 && (Letra(s[p - 1]) || s[p - 1] == '.' && termo.IndexOf('.') < 0)) continue;
                n++;
            }
            return n;
        }

        // ---------- projeto ----------
        static ParallelQuery<string> Dividir(IEnumerable<string> arquivos)
        {
            return arquivos.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, Math.Min(8, Environment.ProcessorCount - 1)));
        }

        static string[] Linhas(Dictionary<string, object> aberto, string lado)
        {
            var l = (Dictionary<string, object>)aberto[lado];
            return Util.Bool(l, "existe") ? (string[])l["linhas"] : null;
        }

        /// <summary>Le a base e o destino dos arquivos e devolve as trocas repetidas. Nada e gravado.</summary>
        public static Dictionary<string, object> Sugerir(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<string> arquivos)
        {
            Perfil perfil;
            Comparador.Raizes(cfg, out perfil);
            List<RegraConv> regras = Conversor.Regras(perfil, pastaProjeto);
            var copias = Conversor.PorThread(regras);
            var erros = new System.Collections.Concurrent.ConcurrentBag<string>();
            List<Par> pares = Dividir(arquivos.Where(x => Adaptacoes.Serve(perfil, x))).SelectMany(rel =>
            {
                try
                {
                    var a = Comparador.Abrir(cfg, rel, false);
                    string[] b = Linhas(a, "base"), d = Linhas(a, "destino");
                    return b == null || d == null ? new List<Par>() : Pares(copias.Value, rel, b, d);
                }
                catch (Exception e) { erros.Add(rel + ": " + e.Message); return new List<Par>(); }
            }).ToList();
            // Regra que o usuario desligou ou excluiu nao volta como sugestao.
            var desligadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in Conversor.Listar(perfil, pastaProjeto).Where(x => !Util.Bool(x, "ativa")))
            {
                desligadas.Add(Util.Str(x, "de"));
                desligadas.UnionWith(Util.Obj(x, "mapa").Keys);
            }
            return new Dictionary<string, object>
            {
                { "sugestoes", Aprender(regras, pares, desligadas).Select(s => new Dictionary<string, object> { { "de", s.De }, { "para", s.Para }, { "vezes", s.Vezes }, { "total", s.Total },
                    { "arquivos", s.Arquivos.Count }, { "antes", s.Antes }, { "depois", s.Depois }, { "arquivo", s.Arquivo }, { "linha", s.Linha } }).ToList() },
                { "erros", erros.OrderBy(x => x).ToList() }
            };
        }

        static Dictionary<string, object>[] Marcadas(List<Dictionary<string, object>> l)
        {
            if (l.Count == 0) throw new Exception("Marque pelo menos uma troca.");
            return l.Select(x => Regra(Util.Str(x, "de"), Util.Str(x, "para"), Util.Str(x, "motivo"))).ToArray();
        }

        /// <summary>Conflitos do merge com as regras de hoje e com as marcadas. Nada e gravado.</summary>
        public static Dictionary<string, object> Simular(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<string> arquivos, List<Dictionary<string, object>> marcadas)
        {
            Perfil perfil;
            Comparador.Raizes(cfg, out perfil);
            List<RegraConv> hoje = Conversor.Regras(perfil, pastaProjeto), novas = Conversor.Com(hoje, Marcadas(marcadas));
            var ch = Conversor.PorThread(hoje);
            var cn = Conversor.PorThread(novas);
            var l = Dividir(arquivos).Select(rel =>
            {
                string[] b, o, d;
                try
                {
                    var a = Comparador.Abrir(cfg, rel, false);
                    b = Linhas(a, "base"); o = Linhas(a, "origem"); d = Linhas(a, "destino");
                }
                catch (Exception) { return null; } // binario ou ilegivel: nao tem decisao por trecho
                if (b == null || o == null || d == null || b.SequenceEqual(o)) return null;
                Func<List<RegraConv>, int> conta = r => Conversor.Juntar(Conversor.RegrasDe(r, perfil, rel), b, o, d, "O", null, "D").Decisoes.Count;
                return new { rel, antes = conta(ch.Value), depois = conta(cn.Value) };
            }).Where(x => x != null).ToList();
            return new Dictionary<string, object>
            {
                { "antes", l.Sum(x => x.antes) }, { "depois", l.Sum(x => x.depois) },
                { "arquivos", l.Where(x => x.antes != x.depois).OrderByDescending(x => x.depois - x.antes)
                    .Select(x => new Dictionary<string, object> { { "arquivo", x.rel }, { "antes", x.antes }, { "depois", x.depois } }).ToList() }
            };
        }

        /// <summary>Cria no projeto so as trocas que o usuario marcou.</summary>
        public static void Criar(Dictionary<string, object> cfg, string pastaProjeto, List<Dictionary<string, object>> marcadas)
        {
            Conversor.Criar(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")), pastaProjeto, Marcadas(marcadas));
        }

        /// <summary>Arquivos do inventario em que o merge pode ter conflito: de texto, nas tres versoes, nem ignorados nem resolvidos.</summary>
        public static IEnumerable<string> ParaSimular(List<Dictionary<string, string>> inventario)
        {
            var ok = new HashSet<string>(inventario.Where(x => x["Classe"] != "A-resolvido").Select(x => x["Arquivo"]));
            return Adaptacoes.Alvos(inventario).Where(ok.Contains);
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
